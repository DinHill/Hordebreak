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
    /// The run log (GDD: Balancing workflow): records one run from the game's events into a <see cref="RunLog"/> and, when
    /// the run ends, writes it as JSON to a <c>runlogs</c> folder next to the save file, with a one-line summary in the
    /// Console. The log holds level-ups, Break pace, damage by source and minute, the cause of death, boss time-to-kill,
    /// the crowd every <see cref="CrowdEverySeconds"/> seconds, keeper deals, lantern drops and the final build. Off in the
    /// browser for now: the web build gets a download for playtests later (0.1 phase C).
    /// </summary>
    public sealed class RunLogService : MonoBehaviour, IGameService, ITickService
    {
        /// <summary>Seconds of run clock between two crowd counts.</summary>
        public const float CrowdEverySeconds = 30f;

        /// <summary>The folder name, inside the save folder.</summary>
        public const string FolderName = "runlogs";

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartRunLog;
        [SerializeField] private int tickPriority = ServicePriorities.TickRunLog;

        private GameSession session;
        private PlayerService player;
        private EnemyService enemies;
        private ProgressionService progression;
        private WeaponService weapons;
        private BreakService breaker;
        private BossService bosses;
        private KeeperService keepers;
        private LanternService lanterns;
        private SaveService save;
        private RunLog log;
        private DateTime startedAt;
        private float nextCrowd;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        /// <summary>The run being recorded; null in a scene with no run.</summary>
        public RunLog Log => log;

        /// <summary>Where the last log was written, or empty.</summary>
        public string LastPath { get; private set; } = "";

        /// <summary>The folder logs are written to: <c>runlogs</c> next to the save file.</summary>
        public static string Folder => Path.Combine(
            string.IsNullOrEmpty(SaveService.FolderOverride) ? Application.persistentDataPath : SaveService.FolderOverride, FolderName);

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            if (!services.TryGet(out enemies) || !services.TryGet(out player)) return; // the lobby has no run to record

            services.TryGet(out progression);
            services.TryGet(out weapons);
            services.TryGet(out breaker);
            services.TryGet(out bosses);
            services.TryGet(out keepers);
            services.TryGet(out lanterns);
            services.TryGet(out save);
            services.TryGet(out StageService stages);
            services.TryGet(out WeatherService weather);

            startedAt = DateTime.Now;
            log = new RunLog(player.Hero != null ? player.Hero.DisplayName : "",
                stages != null && stages.Stage != null ? stages.Stage.DisplayName : "",
                weather != null ? weather.Kind.ToString() : "",
                startedAt.ToString("s"), Application.version);
            nextCrowd = 0f;
            LastPath = "";

            player.OnDamaged += OnDamaged;
            session.OnPhaseChanged += OnPhaseChanged;
            session.OnDawn += OnDawn;
            if (progression != null) progression.OnUpgradeChosen += OnUpgradeChosen;
            if (breaker != null)
            {
                breaker.OnReady += OnBreakReady;
                breaker.OnBurst += OnBurst;
            }
            if (bosses != null)
            {
                bosses.OnBossArrived += OnBossArrived;
                bosses.OnBossDefeated += OnBossDefeated;
            }
            if (keepers != null)
            {
                keepers.OnOffered += OnKeeperOffered;
                keepers.OnTrialStarted += OnTrialStarted;
                keepers.OnTrialEnded += OnTrialEnded;
            }
            if (lanterns != null) lanterns.OnPickedUp += OnLanternPickedUp;
        }

        public void Tick(float deltaTime)
        {
            if (log == null || log.Finished || !session.IsRunning || session.Elapsed < nextCrowd) return;
            log.Crowd(session.Elapsed, enemies.AliveCount);
            nextCrowd += CrowdEverySeconds;
        }

        private void OnDamaged(float amount) => log.Damage(session.Elapsed, amount, player.LastDamageSource);
        private void OnUpgradeChosen(UpgradeOffer offer) => log.LevelUp(session.Elapsed, offer.Title, offer.Level);
        private void OnBreakReady() => log.BreakReady(session.Elapsed);
        private void OnBurst(int kills) => log.Burst(session.Elapsed, kills);
        private void OnBossArrived(Enemy boss) => log.BossArrived(session.Elapsed, boss.Definition.DisplayName);
        private void OnBossDefeated(Enemy boss) => log.BossDefeated(session.Elapsed, boss.Definition.DisplayName);
        private void OnKeeperOffered() => log.KeeperOffered(session.Elapsed);
        private void OnTrialStarted(KeeperDeal deal) => log.KeeperTaken(deal.Curse.Curse + " for " + deal.Reward.Reward);
        private void OnTrialEnded(bool passed) => log.KeeperEnded(passed);
        private void OnLanternPickedUp(LanternDrop drop) => log.Lantern(session.Elapsed, drop.ToString());
        private void OnDawn() => log.Dawn(session.Elapsed);

        private void OnPhaseChanged(RunPhase phase)
        {
            if (log.Finished || (phase != RunPhase.Won && phase != RunPhase.Lost)) return;

            bool lost = phase == RunPhase.Lost;
            string result = !lost ? "Won" : session.Endless ? "Night ended" : "Lost";
            int gold = save != null && save.LastRunGold > 0 ? save.LastRunGold : session.Gold;
            log.Finish(result, session.Elapsed, progression != null ? progression.Level : 0, session.Kills, gold, session.Loop,
                WeaponItems(), PassiveItems(), lost);
            Write();
        }

        private List<RunLogItem> WeaponItems()
        {
            var items = new List<RunLogItem>();
            if (weapons == null) return items;
            foreach (WeaponDefinition w in weapons.Owned) items.Add(new RunLogItem { Name = w.DisplayName, Level = weapons.LevelOf(w) });
            return items;
        }

        private List<RunLogItem> PassiveItems()
        {
            var items = new List<RunLogItem>();
            if (progression == null || progression.Build == null) return items;
            foreach (UpgradeDefinition p in progression.Build.Passives) items.Add(new RunLogItem { Name = p.Title, Level = progression.StacksOf(p) });
            return items;
        }

        private void Write()
        {
            string summary = RunLog.Summary(log.Data);
            if (Application.platform == RuntimePlatform.WebGLPlayer)
            {
                Debug.Log("[Hordebreak] Run log: " + summary, this);
                return;
            }
            try
            {
                Directory.CreateDirectory(Folder);
                LastPath = Path.Combine(Folder, RunLog.FileName(startedAt, log.Data.Stage, log.Data.Hero));
                File.WriteAllText(LastPath, RunLog.ToJson(log.Data));
                Debug.Log("[Hordebreak] Run log: " + summary + ". Written to " + LastPath, this);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[Hordebreak] Run log not written: " + e.Message + ". " + summary, this);
            }
        }

        private void OnDestroy()
        {
            if (log == null) return;
            if (player != null) player.OnDamaged -= OnDamaged;
            if (session != null)
            {
                session.OnPhaseChanged -= OnPhaseChanged;
                session.OnDawn -= OnDawn;
            }
            if (progression != null) progression.OnUpgradeChosen -= OnUpgradeChosen;
            if (breaker != null)
            {
                breaker.OnReady -= OnBreakReady;
                breaker.OnBurst -= OnBurst;
            }
            if (bosses != null)
            {
                bosses.OnBossArrived -= OnBossArrived;
                bosses.OnBossDefeated -= OnBossDefeated;
            }
            if (keepers != null)
            {
                keepers.OnOffered -= OnKeeperOffered;
                keepers.OnTrialStarted -= OnTrialStarted;
                keepers.OnTrialEnded -= OnTrialEnded;
            }
            if (lanterns != null) lanterns.OnPickedUp -= OnLanternPickedUp;
        }
    }
}
