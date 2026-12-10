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

        /// <summary>Keeps every value in its range (a hand-edited file).</summary>
        public void Clamp()
        {
            masterVolume = Mathf.Clamp01(masterVolume);
            sfxVolume = Mathf.Clamp01(sfxVolume);
            musicVolume = Mathf.Clamp01(musicVolume);
            screenShake = Mathf.Clamp01(screenShake);
        }
    }

    /// <summary>
    /// Everything kept between runs: banked gold, each stage's best time and whether it was cleared, and the options.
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
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public int gold;
        public int totalKills;
        public int totalRuns;
        public List<StageRecord> stages = new List<StageRecord>();
        public GameSettings settings = new GameSettings();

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

        /// <summary>Fills in what an older or hand-edited file left out, and clamps the options.</summary>
        public void Repair()
        {
            if (stages == null) stages = new List<StageRecord>();
            stages.RemoveAll(s => s == null || string.IsNullOrEmpty(s.stage));
            if (settings == null) settings = new GameSettings();
            settings.Clamp();
            gold = Math.Max(0, gold);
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
