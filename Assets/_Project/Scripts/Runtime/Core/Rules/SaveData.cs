using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>One stage's record in the save file.</summary>
    [Serializable]
    public sealed class StageRecord
    {
        /// <summary>The stage's id: its asset name.</summary>
        public string stage = "";
        /// <summary>The longest run, in seconds.</summary>
        public float bestSeconds;
        /// <summary>Survived to the end (and beat its last boss) at least once: the next stage opens.</summary>
        public bool cleared;
        public int runs;
        /// <summary>The latest clock time reached in endless mode, in seconds (0: never stayed the night). Added in 0.0.10.</summary>
        public float longestNight;
    }

    /// <summary>The player's options, kept in the save file.</summary>
    [Serializable]
    public sealed class GameSettings
    {
        public float masterVolume = 0.8f;
        public float sfxVolume = 1f;
        public float musicVolume = 0.6f;
        /// <summary>Multiplies every camera shake: 0 turns it off.</summary>
        public float screenShake = 1f;
        public bool damageNumbers = true;
        /// <summary>The browser or the window fills the screen.</summary>
        public bool fullscreen;
        /// <summary>The light tier for slow machines: no post-processing, no moon shadows, a smaller render in builds.</summary>
        public bool lowQuality;
        /// <summary>Strength of the white and red flash on a hit, 0..1: 0 turns flashing off.</summary>
        public float flashes = 1f;
        /// <summary>How solid the player's weapon effects and one-shot effects draw, <see cref="MinEffectOpacity"/>..1.</summary>
        public float effectOpacity = 1f;
        /// <summary>The whole game runs slower (OptionsService's slow speed, 75%).</summary>
        public bool slowMode;
        /// <summary>A run pauses when the window or the browser tab loses focus.</summary>
        public bool pauseOnFocusLoss = true;
        /// <summary>Rebound keys, as the Input System's override JSON (GameInput.SaveOverrides); empty for the defaults.</summary>
        public string keyBindings = "";
        /// <summary>Waits for the screen's refresh before showing a frame (the Windows build; a browser always does).</summary>
        public bool vSync = true;
        /// <summary>Frames per second at most with VSync off; 0 for no cap (the Windows build).</summary>
        public int frameCap;
        /// <summary>The window's or fullscreen size in pixels; 0 for the screen's own (the Windows build).</summary>
        public int resolutionWidth, resolutionHeight;
        /// <summary>How much of the screen's pixels the world draws at, <see cref="MinRenderScale"/>..1 (builds only).</summary>
        public float renderScale = 1f;
        /// <summary>The size of the text and menus, <see cref="MinInterfaceScale"/>..<see cref="MaxInterfaceScale"/>.</summary>
        public float interfaceScale = 1f;
        /// <summary>Firmer text outlines and solid panels; telegraphs and enemy shots drawn bolder.</summary>
        public bool highContrast;
        /// <summary>Telegraphs and enemy shots in a colour that reads with every common colour blindness.</summary>
        public bool colorSafe;

        /// <summary>The faintest the effect opacity option goes, so weapons never vanish entirely.</summary>
        public const float MinEffectOpacity = 0.25f;
        /// <summary>The lowest render scale: half the screen's pixels each way.</summary>
        public const float MinRenderScale = 0.5f;
        /// <summary>The interface size option's range.</summary>
        public const float MinInterfaceScale = 0.85f, MaxInterfaceScale = 1.15f;
        /// <summary>The frame cap's range when it is on.</summary>
        public const int MinFrameCap = 30, MaxFrameCap = 360;

        /// <summary>Keeps every value in its range (a hand-edited file).</summary>
        public void Clamp()
        {
            masterVolume = Mathf.Clamp01(masterVolume);
            sfxVolume = Mathf.Clamp01(sfxVolume);
            musicVolume = Mathf.Clamp01(musicVolume);
            screenShake = Mathf.Clamp01(screenShake);
            flashes = Mathf.Clamp01(flashes);
            effectOpacity = Mathf.Clamp(effectOpacity, MinEffectOpacity, 1f);
            if (keyBindings == null) keyBindings = "";
            frameCap = frameCap <= 0 ? 0 : Mathf.Clamp(frameCap, MinFrameCap, MaxFrameCap);
            if (resolutionWidth <= 0 || resolutionHeight <= 0) resolutionWidth = resolutionHeight = 0;
            renderScale = Mathf.Clamp(renderScale, MinRenderScale, 1f);
            interfaceScale = Mathf.Clamp(interfaceScale, MinInterfaceScale, MaxInterfaceScale);
        }
    }

    /// <summary>
    /// Everything kept between runs: banked gold, each stage's best time and whether it was cleared, the shop's levels,
    /// the chosen hero, the boss kills that unlock heroes, and the options. Version 2 (0.0.5) added the shop, the hero and
    /// boss kills; a version 1 file loads with them empty.
    /// The rules (what a run records, which stages are open) are here, with no file access, so tests cover them; the
    /// file is <c>SaveService</c>'s. Stages open in the catalog's order: the first always, each later one once the one
    /// before it is cleared. Design: GDD "Save and meta".
    /// <code>
    /// SaveData save = SaveData.FromJson(text) ?? new SaveData();
    /// save.RecordRun("Stage_Graveyard", 600f, won: true, gold: 120, kills: 2400);
    /// bool open = save.IsUnlocked(stageIds, 1);
    /// </code>
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 2;

        public int version = CurrentVersion;
        public int gold;
        public int totalKills;
        public int totalRuns;
        /// <summary>Bosses killed in every run: a hero's unlock goal (GDD, "Characters").</summary>
        public int bossKills;
        /// <summary>The chosen hero's id (its asset name); empty for the first hero.</summary>
        public string hero = "";
        public List<StageRecord> stages = new List<StageRecord>();
        public List<ShopLevel> shop = new List<ShopLevel>();
        public GameSettings settings = new GameSettings();

        /// <summary>The shop record of upgrade <paramref name="id"/>, or null if none was bought.</summary>
        public ShopLevel FindShop(string id)
        {
            if (string.IsNullOrEmpty(id) || shop == null) return null;
            for (int i = 0; i < shop.Count; i++)
            {
                if (shop[i] != null && shop[i].id == id) return shop[i];
            }
            return null;
        }

        /// <summary>The level bought of shop upgrade <paramref name="id"/> (0: none).</summary>
        public int ShopLevelOf(string id) => FindShop(id)?.level ?? 0;

        /// <summary>The longest run on any stage, in seconds.</summary>
        public float LongestRun()
        {
            float best = 0f;
            if (stages == null) return best;
            foreach (StageRecord record in stages) best = Math.Max(best, record.bestSeconds);
            return best;
        }

        /// <summary>The record of <paramref name="stage"/>, or null if it was never played.</summary>
        public StageRecord Find(string stage)
        {
            if (string.IsNullOrEmpty(stage) || stages == null) return null;
            for (int i = 0; i < stages.Count; i++)
            {
                if (stages[i] != null && stages[i].stage == stage) return stages[i];
            }
            return null;
        }

        public bool IsCleared(string stage) => Find(stage)?.cleared ?? false;

        public float BestSeconds(string stage) => Find(stage)?.bestSeconds ?? 0f;

        /// <summary>The latest time reached in endless mode on <paramref name="stage"/>, in seconds (0: never).</summary>
        public float LongestNight(string stage) => Find(stage)?.longestNight ?? 0f;

        /// <summary>True if stage <paramref name="index"/> in <paramref name="order"/> is open: the first, or the one after a cleared stage.</summary>
        public bool IsUnlocked(IReadOnlyList<string> order, int index)
        {
            if (order == null || index < 0 || index >= order.Count) return false;
            return index == 0 || IsCleared(order[index - 1]);
        }

        /// <summary>
        /// Records a finished run on <paramref name="stage"/>: banks its gold, counts it, keeps the best time and marks the
        /// stage cleared on a win. Returns true when the time is a new best.
        /// </summary>
        public bool RecordRun(string stage, float seconds, bool won, int gold, int kills)
        {
            this.gold += Math.Max(0, gold);
            totalKills += Math.Max(0, kills);
            totalRuns++;
            if (string.IsNullOrEmpty(stage)) return false;

            StageRecord record = Find(stage);
            if (record == null)
            {
                record = new StageRecord { stage = stage };
                stages.Add(record);
            }
            record.runs++;
            record.cleared |= won;
            if (seconds <= record.bestSeconds) return false;
            record.bestSeconds = seconds;
            return true;
        }

        /// <summary>
        /// Records the endless part of a run that stayed the night on <paramref name="stage"/> (GDD 1.19): banks the gold
        /// and adds the kills earned after the win, which <see cref="RecordRun"/> already counted as a run, and keeps the
        /// stage's Longest night. Returns true when <paramref name="seconds"/> is a new Longest night.
        /// <code>
        /// save.RecordRun(stage, 600f, won: true, gold: winGold, kills: killsAtDawn);   // at dawn
        /// bool record = save.RecordNight(stage, session.Elapsed, endlessGold, endlessKills); // when the run ends
        /// </code>
        /// </summary>
        public bool RecordNight(string stage, float seconds, int gold, int kills)
        {
            this.gold += Math.Max(0, gold);
            totalKills += Math.Max(0, kills);
            if (string.IsNullOrEmpty(stage)) return false;

            StageRecord record = Find(stage);
            if (record == null)
            {
                record = new StageRecord { stage = stage };
                stages.Add(record);
            }
            if (seconds <= record.longestNight) return false;
            record.longestNight = seconds;
            return true;
        }

        /// <summary>Fills in what an older or hand-edited file left out, and clamps the options.</summary>
        public void Repair()
        {
            if (stages == null) stages = new List<StageRecord>();
            stages.RemoveAll(s => s == null || string.IsNullOrEmpty(s.stage));
            foreach (StageRecord record in stages) record.longestNight = Math.Max(0f, record.longestNight);
            if (shop == null) shop = new List<ShopLevel>();
            shop.RemoveAll(s => s == null || string.IsNullOrEmpty(s.id));
            foreach (ShopLevel record in shop)
            {
                record.level = Math.Max(0, record.level);
                record.spent = Math.Max(0, record.spent);
            }
            if (hero == null) hero = "";
            if (settings == null) settings = new GameSettings();
            settings.Clamp();
            gold = Math.Max(0, gold);
            bossKills = Math.Max(0, bossKills);
            version = CurrentVersion;
        }

        public string ToJson() => JsonUtility.ToJson(this, true);

        /// <summary>Reads a save file's text. Null when it is empty or not a save file.</summary>
        public static SaveData FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                SaveData data = JsonUtility.FromJson<SaveData>(json);
                if (data == null || data.version <= 0) return null;
                data.Repair();
                return data;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}
