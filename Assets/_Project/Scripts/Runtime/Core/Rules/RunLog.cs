using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>One level-up: when it came and the card taken.</summary>
    [Serializable]
    public struct RunLogLevelUp
    {
        public float Time;
        public string Card;
        public int Level;
    }

    /// <summary>One Break burst: when it went off and how many it killed.</summary>
    [Serializable]
    public struct RunLogBurst
    {
        public float Time;
        public int Kills;
    }

    /// <summary>All the damage one source dealt to the hero, and how many hits it took.</summary>
    [Serializable]
    public struct RunLogDamage
    {
        public string Source;
        public float Total;
        public int Hits;
    }

    /// <summary>One boss: when it arrived and when it fell (-1 while alive).</summary>
    [Serializable]
    public struct RunLogBoss
    {
        public string Name;
        public float Arrived;
        public float Defeated;
    }

    /// <summary>How many enemies were alive at one moment.</summary>
    [Serializable]
    public struct RunLogCrowd
    {
        public float Time;
        public int Alive;
    }

    /// <summary>
    /// One keeper: when it offered its deals, the deal taken (empty when refused or left waiting) and whether the trial
    /// passed.
    /// </summary>
    [Serializable]
    public struct RunLogKeeper
    {
        public float Offered;
        public string Deal;
        public bool Passed;
    }

    /// <summary>One lantern drop picked up.</summary>
    [Serializable]
    public struct RunLogPickup
    {
        public float Time;
        public string Drop;
    }

    /// <summary>One item of the final build: a weapon at its level, or a passive at its stacks.</summary>
    [Serializable]
    public struct RunLogItem
    {
        public string Name;
        public int Level;
    }

    /// <summary>
    /// The saved record of one run (GDD: Balancing workflow, the run log), written as JSON so playtests can be compared
    /// with the balance sheet. Times are run-clock seconds.
    /// </summary>
    [Serializable]
    public sealed class RunLogData
    {
        public string Version;
        public string StartedAt;
        public string Hero;
        public string Stage;
        public string Weather;
        /// <summary>Won (left at dawn), Lost, or Night ended (died in endless mode).</summary>
        public string Result;
        public float Seconds;
        public int Level;
        public int Kills;
        public int Gold;
        public int Loops;
        /// <summary>The run clock at dawn, or -1 when the run never reached it.</summary>
        public float Dawn = -1f;
        /// <summary>What dealt the killing blow; empty when the run was not lost.</summary>
        public string CauseOfDeath = "";
        public List<RunLogLevelUp> LevelUps = new List<RunLogLevelUp>();
        public List<float> BreakReady = new List<float>();
        public List<RunLogBurst> Bursts = new List<RunLogBurst>();
        public List<RunLogDamage> DamageBySource = new List<RunLogDamage>();
        /// <summary>Damage taken in each minute of the run clock: index 0 is 0:00 to 1:00.</summary>
        public List<float> DamageByMinute = new List<float>();
        public List<RunLogBoss> Bosses = new List<RunLogBoss>();
        public List<RunLogCrowd> Crowd = new List<RunLogCrowd>();
        public List<RunLogKeeper> Keepers = new List<RunLogKeeper>();
        public List<RunLogPickup> Lanterns = new List<RunLogPickup>();
        public List<RunLogItem> Weapons = new List<RunLogItem>();
        public List<RunLogItem> Passives = new List<RunLogItem>();
    }

    /// <summary>
    /// Records one run for the run log (GDD: Balancing workflow). RunLogService feeds it from the game's events; the rules
    /// here hold no scene state, so EditMode tests cover them. Example:
    /// <c>var log = new RunLog("Hunter", "Graveyard", "Fog", "2026-12-15T10:00:00"); log.LevelUp(21f, "Nova Ring", 2);</c>
    /// </summary>
    public sealed class RunLog
    {
        private const float SecondsPerMinute = 60f;

        /// <summary>The record so far.</summary>
        public RunLogData Data { get; }

        /// <summary>The source of the last hit, kept for the cause of death.</summary>
        public string LastSource { get; private set; } = "";

        /// <summary>True once <see cref="Finish"/> has run: later notes are ignored.</summary>
        public bool Finished { get; private set; }

        public RunLog(string hero, string stage, string weather, string startedAt, string version = "")
        {
            Data = new RunLogData
            {
                Version = version ?? "",
                StartedAt = startedAt ?? "",
                Hero = hero ?? "",
                Stage = stage ?? "",
                Weather = weather ?? ""
            };
        }

        /// <summary>A card was taken; <paramref name="level"/> is the level or stack count it brought the item to.</summary>
        public void LevelUp(float time, string card, int level)
        {
            if (Finished) return;
            Data.LevelUps.Add(new RunLogLevelUp { Time = time, Card = card ?? "", Level = level });
        }

        /// <summary>The Break meter filled.</summary>
        public void BreakReady(float time)
        {
            if (!Finished) Data.BreakReady.Add(time);
        }

        /// <summary>A Break burst went off and killed <paramref name="kills"/> enemies.</summary>
        public void Burst(float time, int kills)
        {
            if (!Finished) Data.Bursts.Add(new RunLogBurst { Time = time, Kills = kills });
        }

        /// <summary>The hero took <paramref name="amount"/> damage from <paramref name="source"/>.</summary>
        public void Damage(float time, float amount, string source)
        {
            if (Finished || amount <= 0f) return;
            source = string.IsNullOrEmpty(source) ? "Unknown" : source;
            LastSource = source;

            int index = -1;
            for (int i = 0; i < Data.DamageBySource.Count; i++)
            {
                if (Data.DamageBySource[i].Source == source) { index = i; break; }
            }
            if (index < 0)
            {
                Data.DamageBySource.Add(new RunLogDamage { Source = source, Total = amount, Hits = 1 });
            }
            else
            {
                RunLogDamage d = Data.DamageBySource[index];
                d.Total += amount;
                d.Hits++;
                Data.DamageBySource[index] = d;
            }

            int minute = Mathf.Max(0, Mathf.FloorToInt(time / SecondsPerMinute));
            while (Data.DamageByMinute.Count <= minute) Data.DamageByMinute.Add(0f);
            Data.DamageByMinute[minute] += amount;
        }

        /// <summary>A boss arrived.</summary>
        public void BossArrived(float time, string name)
        {
            if (!Finished) Data.Bosses.Add(new RunLogBoss { Name = name ?? "", Arrived = time, Defeated = -1f });
        }

        /// <summary>A boss fell: the earliest of that name still alive is marked.</summary>
        public void BossDefeated(float time, string name)
        {
            if (Finished) return;
            int index = Data.Bosses.FindIndex(b => b.Name == (name ?? "") && b.Defeated < 0f);
            if (index < 0) return;
            RunLogBoss boss = Data.Bosses[index];
            boss.Defeated = time;
            Data.Bosses[index] = boss;
        }

        /// <summary>A count of the enemies alive.</summary>
        public void Crowd(float time, int alive)
        {
            if (!Finished) Data.Crowd.Add(new RunLogCrowd { Time = time, Alive = alive });
        }

        /// <summary>A keeper offered its deals.</summary>
        public void KeeperOffered(float time)
        {
            if (!Finished) Data.Keepers.Add(new RunLogKeeper { Offered = time, Deal = "" });
        }

        /// <summary>The last keeper's deal was taken.</summary>
        public void KeeperTaken(string deal)
        {
            if (Finished || Data.Keepers.Count == 0) return;
            RunLogKeeper k = Data.Keepers[Data.Keepers.Count - 1];
            k.Deal = deal ?? "";
            Data.Keepers[Data.Keepers.Count - 1] = k;
        }

        /// <summary>The last keeper's trial ended.</summary>
        public void KeeperEnded(bool passed)
        {
            if (Finished || Data.Keepers.Count == 0) return;
            RunLogKeeper k = Data.Keepers[Data.Keepers.Count - 1];
            k.Passed = passed;
            Data.Keepers[Data.Keepers.Count - 1] = k;
        }

        /// <summary>A lantern drop was picked up.</summary>
        public void Lantern(float time, string drop)
        {
            if (!Finished) Data.Lanterns.Add(new RunLogPickup { Time = time, Drop = drop ?? "" });
        }

        /// <summary>Dawn broke.</summary>
        public void Dawn(float time)
        {
            if (!Finished && Data.Dawn < 0f) Data.Dawn = time;
        }

        /// <summary>
        /// Ends the record. A lost run takes the last hit's source as its cause of death. Later notes are ignored.
        /// </summary>
        public void Finish(string result, float seconds, int level, int kills, int gold, int loops,
            IEnumerable<RunLogItem> weapons, IEnumerable<RunLogItem> passives, bool lost)
        {
            if (Finished) return;
            Finished = true;
            Data.Result = result ?? "";
            Data.Seconds = seconds;
            Data.Level = level;
            Data.Kills = kills;
            Data.Gold = gold;
            Data.Loops = loops;
            Data.CauseOfDeath = lost ? (string.IsNullOrEmpty(LastSource) ? "Unknown" : LastSource) : "";
            if (weapons != null) Data.Weapons.AddRange(weapons);
            if (passives != null) Data.Passives.AddRange(passives);
        }

        /// <summary>Seconds between one Break ready and the next, counted from the burst that emptied the meter.</summary>
        public static List<float> BreakGaps(RunLogData data)
        {
            var gaps = new List<float>();
            for (int i = 0; i < data.BreakReady.Count; i++)
            {
                float from = 0f;
                for (int b = data.Bursts.Count - 1; b >= 0; b--)
                {
                    if (data.Bursts[b].Time <= data.BreakReady[i]) { from = data.Bursts[b].Time; break; }
                }
                gaps.Add(data.BreakReady[i] - from);
            }
            return gaps;
        }

        /// <summary>Average of the values, or 0 for none.</summary>
        public static float Mean(IReadOnlyList<float> values)
        {
            if (values == null || values.Count == 0) return 0f;
            float sum = 0f;
            for (int i = 0; i < values.Count; i++) sum += values[i];
            return sum / values.Count;
        }

        /// <summary>Seconds from arrival to defeat for each boss that fell.</summary>
        public static List<float> BossKillTimes(RunLogData data)
        {
            var times = new List<float>();
            foreach (RunLogBoss b in data.Bosses)
            {
                if (b.Defeated >= 0f) times.Add(b.Defeated - b.Arrived);
            }
            return times;
        }

        /// <summary>A clock time such as 6:05.</summary>
        public static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        /// <summary>One line for the Console: the result, the Break pace, boss time-to-kill and the worst damage source.</summary>
        public static string Summary(RunLogData data)
        {
            var text = new StringBuilder();
            text.Append(data.Hero).Append(" on ").Append(data.Stage).Append(": ").Append(data.Result).Append(" at ")
                .Append(Clock(data.Seconds)).Append(", level ").Append(data.Level).Append(", ").Append(data.Kills).Append(" kills");
            if (!string.IsNullOrEmpty(data.CauseOfDeath)) text.Append(", killed by ").Append(data.CauseOfDeath);

            List<float> gaps = BreakGaps(data);
            if (gaps.Count > 0) text.Append("; Break ready ").Append(gaps.Count).Append("x, every ").Append(Mean(gaps).ToString("0")).Append(" s");

            List<float> kills = BossKillTimes(data);
            if (kills.Count > 0) text.Append("; bosses fell in ").Append(Mean(kills).ToString("0")).Append(" s");

            RunLogDamage worst = default;
            foreach (RunLogDamage d in data.DamageBySource)
            {
                if (d.Total > worst.Total) worst = d;
            }
            if (worst.Total > 0f) text.Append("; most damage from ").Append(worst.Source).Append(" (").Append(worst.Total.ToString("0")).Append(")");
            return text.ToString();
        }

        /// <summary>The record as indented JSON.</summary>
        public static string ToJson(RunLogData data) => JsonUtility.ToJson(data, true);

        /// <summary>A record read back from <see cref="ToJson"/>.</summary>
        public static RunLogData FromJson(string json) => JsonUtility.FromJson<RunLogData>(json);

        /// <summary>A file name that sorts by time and says what was played, e.g. <c>2026-12-15_10-04-31_Graveyard_Hunter.json</c>.</summary>
        public static string FileName(DateTime startedAt, string stage, string hero) =>
            startedAt.ToString("yyyy-MM-dd_HH-mm-ss") + "_" + Safe(stage) + "_" + Safe(hero) + ".json";

        private static string Safe(string text)
        {
            if (string.IsNullOrEmpty(text)) return "Unknown";
            var safe = new StringBuilder(text.Length);
            foreach (char c in text) safe.Append(char.IsLetterOrDigit(c) ? c : '-');
            return safe.ToString();
        }
    }
}
