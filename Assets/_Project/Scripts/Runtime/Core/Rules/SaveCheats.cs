using System;
using System.Collections.Generic;

namespace Hordebreak.Core
{
    /// <summary>
    /// Save-file changes for the cheat panel (Editor and development builds only): gold, open stages, met hero goals, a
    /// full shop, and a fresh start that keeps the options. Pure, so tests cover them; <c>SaveService</c> saves the result.
    /// <code>
    /// SaveCheats.AddGold(save, 1000);
    /// SaveCheats.UnlockStages(save, stageIds);
    /// SaveCheats.MeetGoal(save, HeroGoal.DefeatBosses, 1, stageIds[0]);
    /// </code>
    /// </summary>
    public static class SaveCheats
    {
        /// <summary>Adds <paramref name="amount"/> banked gold (negative takes it away), kept between 0 and int.MaxValue.</summary>
        public static void AddGold(SaveData save, int amount)
        {
            if (save == null) return;
            long gold = (long)save.gold + amount;
            save.gold = (int)Math.Max(0L, Math.Min(int.MaxValue, gold));
        }

        /// <summary>
        /// Opens every stage in <paramref name="order"/> by marking each one but the last as cleared (a stage opens once the
        /// one before it is cleared). Best times and run counts stay as they were.
        /// </summary>
        public static void UnlockStages(SaveData save, IReadOnlyList<string> order)
        {
            if (save == null || order == null) return;
            for (int i = 0; i < order.Count - 1; i++)
            {
                StageRecord record = RecordFor(save, order[i]);
                if (record != null) record.cleared = true;
            }
        }

        /// <summary>
        /// Raises the save's counter for <paramref name="goal"/> to at least <paramref name="amount"/>, so a hero with that
        /// goal unlocks. A time goal is written as the best time on <paramref name="timeStage"/>; with no stage it is left.
        /// </summary>
        public static void MeetGoal(SaveData save, HeroGoal goal, int amount, string timeStage)
        {
            if (save == null) return;
            amount = Math.Max(1, amount);
            switch (goal)
            {
                case HeroGoal.DefeatBosses: save.bossKills = Math.Max(save.bossKills, amount); break;
                case HeroGoal.TotalKills: save.totalKills = Math.Max(save.totalKills, amount); break;
                case HeroGoal.SurviveSeconds:
                    StageRecord record = RecordFor(save, timeStage);
                    if (record != null) record.bestSeconds = Math.Max(record.bestSeconds, amount);
                    break;
            }
        }

        /// <summary>
        /// Sets upgrade <paramref name="id"/> to its top level for free. The level is recorded as paid in full, so Refund all
        /// pays out its whole cost afterwards.
        /// </summary>
        public static void MaxUpgrade(SaveData save, string id, int firstPrice, int levels)
        {
            if (save == null || string.IsNullOrEmpty(id) || levels <= 0) return;
            ShopLevel record = save.FindShop(id);
            if (record == null)
            {
                record = new ShopLevel { id = id };
                save.shop.Add(record);
            }
            record.level = levels;
            record.spent = MetaShop.FullCost(firstPrice, levels);
        }

        /// <summary>Clears all progress (gold, totals, boss kills, stages, shop and hero) and keeps the options and keys.</summary>
        public static void ResetProgress(SaveData save)
        {
            if (save == null) return;
            save.gold = 0;
            save.totalKills = 0;
            save.totalRuns = 0;
            save.bossKills = 0;
            save.hero = "";
            save.stages.Clear();
            save.shop.Clear();
        }

        private static StageRecord RecordFor(SaveData save, string stage)
        {
            if (string.IsNullOrEmpty(stage)) return null;
            StageRecord record = save.Find(stage);
            if (record != null) return record;
            record = new StageRecord { stage = stage };
            save.stages.Add(record);
            return record;
        }
    }
}
