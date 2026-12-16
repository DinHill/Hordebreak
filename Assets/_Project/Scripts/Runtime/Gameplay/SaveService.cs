using System;
using System.Collections.Generic;
using System.IO;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// The save file: loads <see cref="SaveData"/> when the scene starts and writes it when a run ends or an option
    /// changes. On desktop the file lives in <see cref="Application.persistentDataPath"/>; each write goes to a temporary
    /// file first and the previous save is kept as a backup, which is read if the main file is missing or damaged. In a
    /// web build the same JSON text and its backup are kept in PlayerPrefs, which the browser stores in IndexedDB: the
    /// browser's file system is in memory and would be lost on reload. Records each
    /// finished run on its stage (gold banked, best time, cleared), and says which stages are open. It also keeps the
    /// profile between runs: the shop (<see cref="TryBuy"/>, <see cref="RefundAll"/>, and the <see cref="Bonuses"/> every
    /// run starts with), the chosen hero (<see cref="Hero"/>) and the boss kills that unlock heroes. A finished run banks
    /// the gold it picked up plus its end-of-run gold, raised by Greed. Staying the night banks the win first; when the night
    /// ends its own gold (picked up since dawn plus the night's end-of-run gold, times the last loop's gold multiplier, with
    /// Greed) is banked and the stage's Longest night kept. Design: GDD "Save data", "Meta-progression", "Characters" and
    /// "End of run and endless mode".
    /// <code>
    /// var save = services.Get&lt;SaveService&gt;();
    /// if (!save.IsUnlocked(stage)) return;            // a locked lobby gate
    /// save.Settings.sfxVolume = 0.5f; save.SaveSettings();
    /// </code>
    /// </summary>
    public sealed class SaveService : MonoBehaviour, IGameService
    {
        public const string FileName = "hordebreak_save.json";
        private const string BackupSuffix = ".bak";
        private const string TempSuffix = ".tmp";
        private const string PrefsKey = "hordebreak_save";

        /// <summary>True in a web build: the save goes to PlayerPrefs (the browser's IndexedDB) instead of a file.</summary>
        private static bool InBrowser => Application.platform == RuntimePlatform.WebGLPlayer;

        /// <summary>
        /// Tests only: a folder to read and write the save in instead of <see cref="Application.persistentDataPath"/>, so a
        /// test that starts the real scene runs on a fresh save rather than the developer's own. Null (the default) for the
        /// real folder. Read when the service initialises.
        /// <code>SaveService.FolderOverride = emptyTempFolder; runner.Start(services); ... SaveService.FolderOverride = null;</code>
        /// </summary>
        public static string FolderOverride { get; set; }

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartSave;

        [Header("Profile")]
        [Tooltip("The shop between runs and the end-of-run gold.")]
        [SerializeField] private MetaShopConfig shop;
        [Tooltip("Every playable hero; the first is the default.")]
        [SerializeField] private HeroCatalog heroes;

        private GameSession session;
        private StageService stages;
        private EnemyService enemies;
        private string path;
        private bool recorded;
        private int goldAtDawn, killsAtDawn;
        private float nightFrom;
        private readonly List<string> order = new List<string>(8);

        public int StartPriority => startPriority;

        /// <summary>Everything saved. Change it, then call <see cref="Save"/> (or <see cref="SaveSettings"/>).</summary>
        public SaveData Data { get; private set; } = new SaveData();

        public GameSettings Settings => Data.settings;

        /// <summary>
        /// True when this run beat its stage's best time (set when the run ends); for an endless night, its Longest night.
        /// </summary>
        public bool NewBest { get; private set; }

        /// <summary>Raised after the options change, so audio and the camera pick them up.</summary>
        public event Action<GameSettings> OnSettingsChanged;

        public MetaShopConfig Shop => shop;
        public HeroCatalog Heroes => heroes;

        /// <summary>What the shop adds to a run, from the levels bought. Updated after every purchase or refund.</summary>
        public MetaBonuses Bonuses { get; private set; } = new MetaBonuses();

        /// <summary>The gold the last finished run banked (picked up + end-of-run gold, with Greed).</summary>
        public int LastRunGold { get; private set; }

        /// <summary>The part of <see cref="LastRunGold"/> earned at the end of the run, Greed included.</summary>
        public int LastRunBonus { get; private set; }

        /// <summary>Raised after a purchase or a refund.</summary>
        public event Action OnShopChanged;

        /// <summary>Raised when a boss kill meets a hero's goal, with the hero.</summary>
        public event Action<HeroDefinition> OnHeroUnlocked;

        /// <summary>Raised when the lobby picks another hero, with the hero (PlayerService changes them on the spot).</summary>
        public event Action<HeroDefinition> OnHeroSelected;

        /// <summary>The hero chosen in the lobby if they are unlocked, else the catalog's first; null with no catalog.</summary>
        public HeroDefinition Hero
        {
            get
            {
                if (heroes == null) return null;
                HeroDefinition chosen = heroes.Find(Data.hero);
                return chosen != null && IsUnlocked(chosen) ? chosen : heroes.First;
            }
        }

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            services.TryGet(out stages);
            services.TryGet(out enemies);
            path = Path.Combine(FolderOverride ?? Application.persistentDataPath, FileName);
            recorded = false;
            NewBest = false;
            Data = Load(path);
            LastRunGold = LastRunBonus = 0;
            RefreshBonuses();

            order.Clear();
            if (stages != null && stages.Catalog != null)
            {
                foreach (StageDefinition stage in stages.Catalog.Stages) order.Add(stage != null ? stage.name : "");
            }
            session.OnPhaseChanged += OnPhaseChanged;
            session.OnNightBegan += OnNightBegan;
            if (enemies != null) enemies.OnEnemyKilled += OnEnemyKilled;
        }

        /// <summary>True if <paramref name="hero"/>'s unlock goal is met.</summary>
        public bool IsUnlocked(HeroDefinition hero) => hero != null && HeroUnlocks.IsMet(hero.Goal, hero.GoalAmount, Data);

        /// <summary>Chooses the hero for the next runs and saves. False if they are locked.</summary>
        public bool SelectHero(HeroDefinition hero)
        {
            if (!IsUnlocked(hero)) return false;
            Data.hero = hero.Id;
            Save();
            OnHeroSelected?.Invoke(hero);
            return true;
        }

        /// <summary>The level bought of <paramref name="upgrade"/>.</summary>
        public int LevelOf(MetaUpgradeDefinition upgrade) => upgrade != null ? Mathf.Min(Data.ShopLevelOf(upgrade.Id), upgrade.Levels) : 0;

        /// <summary>The price of <paramref name="upgrade"/>'s next level, or -1 at its top level.</summary>
        public int NextPrice(MetaUpgradeDefinition upgrade) =>
            upgrade != null ? MetaShop.NextPrice(Data, upgrade.Id, upgrade.FirstPrice, upgrade.Levels) : -1;

        /// <summary>Buys <paramref name="upgrade"/>'s next level with banked gold and saves. False if it is maxed or too dear.</summary>
        public bool TryBuy(MetaUpgradeDefinition upgrade)
        {
            if (upgrade == null || !MetaShop.TryBuy(Data, upgrade.Id, upgrade.FirstPrice, upgrade.Levels)) return false;
            ShopChanged();
            return true;
        }

        /// <summary>Returns all the gold spent in the shop and saves. Returns the gold refunded.</summary>
        public int RefundAll()
        {
            int refunded = MetaShop.RefundAll(Data);
            ShopChanged();
            return refunded;
        }

        private void ShopChanged()
        {
            RefreshBonuses();
            Save();
            OnShopChanged?.Invoke();
        }

        private void RefreshBonuses() => Bonuses = shop != null ? shop.BonusesFor(Data) : new MetaBonuses();

        // A boss kill counts at once (and saves when it unlocks a hero), so leaving the run early keeps it.
        private void OnEnemyKilled(Enemy enemy)
        {
            if (enemy.Definition == null || !enemy.Definition.IsBoss) return;
            List<HeroDefinition> locked = LockedHeroes();
            Data.bossKills++;
            bool unlocked = false;
            foreach (HeroDefinition hero in locked)
            {
                if (!IsUnlocked(hero)) continue;
                unlocked = true;
                OnHeroUnlocked?.Invoke(hero);
            }
            if (unlocked) Save();
        }

        private List<HeroDefinition> LockedHeroes()
        {
            var locked = new List<HeroDefinition>(2);
            if (heroes == null) return locked;
            foreach (HeroDefinition hero in heroes.Heroes)
                if (hero != null && !IsUnlocked(hero)) locked.Add(hero);
            return locked;
        }

        /// <summary>True if <paramref name="stage"/> is open: the first stage, or one whose previous stage is cleared. Unknown stages are open.</summary>
        public bool IsUnlocked(StageDefinition stage)
        {
            if (stage == null) return false;
            int index = order.IndexOf(stage.name);
            return index < 0 || Data.IsUnlocked(order, index);
        }

        /// <summary>The best time on <paramref name="stage"/>, in seconds (0: never played).</summary>
        public float BestSeconds(StageDefinition stage) => stage != null ? Data.BestSeconds(stage.name) : 0f;

        public bool IsCleared(StageDefinition stage) => stage != null && Data.IsCleared(stage.name);

        /// <summary>The latest time reached on <paramref name="stage"/> in endless mode, in seconds (0: never stayed the night).</summary>
        public float LongestNight(StageDefinition stage) => stage != null ? Data.LongestNight(stage.name) : 0f;

        /// <summary>
        /// The gold the win banks if the run ended now: picked up plus the end-of-run gold, with Greed (the dawn panel).
        /// </summary>
        public int WinGoldNow()
        {
            int earned = shop != null ? shop.EndOfRunGold(session.Kills, session.Elapsed, true) : 0;
            return MetaShop.WithGreed(session.Gold + earned, Bonuses.GoldPercent);
        }

        /// <summary>
        /// Tells listeners the options changed without writing the file: for live sliders. Call <see cref="SaveSettings"/>
        /// once when the player is done.
        /// </summary>
        public void PreviewSettings()
        {
            Settings.Clamp();
            OnSettingsChanged?.Invoke(Settings);
        }

        /// <summary>Writes the options and tells listeners they changed.</summary>
        public void SaveSettings()
        {
            Settings.Clamp();
            Save();
            OnSettingsChanged?.Invoke(Settings);
        }

        private string StageId => stages != null && stages.Stage != null ? stages.Stage.name : "";

        private void OnPhaseChanged(RunPhase phase)
        {
            if (recorded || !RunPhaseRules.IsOver(phase)) return;
            if (stages != null && stages.IsLobby) return;
            recorded = true;
            if (session.Endless) RecordNightEnd();
            else RecordRunEnd(phase == RunPhase.Won);
        }

        private void RecordRunEnd(bool won)
        {
            int earned = shop != null ? shop.EndOfRunGold(session.Kills, session.Elapsed, won) : 0;
            LastRunGold = MetaShop.WithGreed(session.Gold + earned, Bonuses.GoldPercent);
            LastRunBonus = LastRunGold - session.Gold;
            NewBest = Data.RecordRun(StageId, session.Elapsed, won, LastRunGold, session.Kills);
            Save();
        }

        // Staying the night: the win is banked now, so falling in the night never costs it.
        private void OnNightBegan()
        {
            if (stages != null && stages.IsLobby) return;
            RecordRunEnd(true);
            goldAtDawn = session.Gold;
            killsAtDawn = session.Kills;
            nightFrom = session.Elapsed;
            Debug.Log($"[Hordebreak] The win is banked before the night: +{LastRunGold} gold.");
        }

        // The night's own gold and kills (the win's were banked at dawn), its gold raised by the last loop reached.
        private void RecordNightEnd()
        {
            int picked = Mathf.Max(0, session.Gold - goldAtDawn);
            int kills = Mathf.Max(0, session.Kills - killsAtDawn);
            int earned = shop != null ? shop.EndOfRunGold(kills, session.Elapsed - nightFrom, false) : 0;
            float multiplier = EndlessLoop.GoldMultiplier(session.Loop, session.EndlessTimings);
            LastRunGold = MetaShop.WithGreed(Mathf.RoundToInt((picked + earned) * multiplier), Bonuses.GoldPercent);
            LastRunBonus = LastRunGold - picked;
            NewBest = Data.RecordNight(StageId, session.Elapsed, LastRunGold, kills);
            Debug.Log($"[Hordebreak] Night over at loop {session.Loop}: +{LastRunGold} gold (x{multiplier:0.##}), {kills} kills.");
            Save();
        }

        // ---- Cheats (CheatPanel: Editor and development builds only). Each saves and raises OnShopChanged. ----

        /// <summary>Cheat: adds <paramref name="amount"/> banked gold.</summary>
        public void CheatAddGold(int amount)
        {
            SaveCheats.AddGold(Data, amount);
            ShopChanged();
        }

        /// <summary>Cheat: opens every stage (each one but the last is marked cleared).</summary>
        public void CheatUnlockStages()
        {
            SaveCheats.UnlockStages(Data, order);
            ShopChanged();
        }

        /// <summary>Cheat: meets every locked hero's unlock goal.</summary>
        public void CheatUnlockHeroes()
        {
            if (heroes == null) return;
            string timeStage = order.Count > 0 ? order[0] : "";
            foreach (HeroDefinition hero in heroes.Heroes)
            {
                if (hero != null && !IsUnlocked(hero)) SaveCheats.MeetGoal(Data, hero.Goal, hero.GoalAmount, timeStage);
            }
            ShopChanged();
        }

        /// <summary>Cheat: every shop upgrade at its top level, free (Refund all then pays out the full cost).</summary>
        public void CheatMaxShop()
        {
            if (shop == null) return;
            foreach (MetaUpgradeDefinition upgrade in shop.Upgrades)
            {
                if (upgrade != null) SaveCheats.MaxUpgrade(Data, upgrade.Id, upgrade.FirstPrice, upgrade.Levels);
            }
            ShopChanged();
        }

        /// <summary>Cheat: clears all progress and keeps the options and keys.</summary>
        public void CheatResetProgress()
        {
            SaveCheats.ResetProgress(Data);
            ShopChanged();
        }

        /// <summary>Writes the save file: to a temporary file, then over the old one, which becomes the backup.</summary>
        public void Save()
        {
            if (string.IsNullOrEmpty(path)) return;
            if (InBrowser)
            {
                string previous = PlayerPrefs.GetString(PrefsKey, "");
                if (previous.Length > 0) PlayerPrefs.SetString(PrefsKey + BackupSuffix, previous);
                PlayerPrefs.SetString(PrefsKey, Data.ToJson());
                PlayerPrefs.Save();
                return;
            }
            try
            {
                string temp = path + TempSuffix;
                File.WriteAllText(temp, Data.ToJson());
                if (File.Exists(path)) File.Replace(temp, path, path + BackupSuffix);
                else File.Move(temp, path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"[Hordebreak] Could not write the save file at {path}: {e.Message}", this);
            }
        }

        // The main file, else the backup, else a new save. A damaged file is reported, never thrown.
        private SaveData Load(string file)
        {
            if (InBrowser)
            {
                SaveData stored = SaveData.FromJson(PlayerPrefs.GetString(PrefsKey, ""))
                                  ?? SaveData.FromJson(PlayerPrefs.GetString(PrefsKey + BackupSuffix, ""));
                return stored ?? new SaveData();
            }
            SaveData data = Read(file) ?? Read(file + BackupSuffix);
            if (data != null) return data;
            if (File.Exists(file)) Debug.LogWarning($"[Hordebreak] The save file at {file} could not be read; starting a new one.", this);
            return new SaveData();
        }

        private static SaveData Read(string file)
        {
            try
            {
                return File.Exists(file) ? SaveData.FromJson(File.ReadAllText(file)) : null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return null;
            }
        }

        private void OnDestroy()
        {
            if (session != null) session.OnPhaseChanged -= OnPhaseChanged;
            if (enemies != null) enemies.OnEnemyKilled -= OnEnemyKilled;
            if (session != null) session.OnNightBegan -= OnNightBegan;
        }
    }
}
