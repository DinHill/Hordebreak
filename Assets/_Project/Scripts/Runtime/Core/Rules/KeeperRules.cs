using System;
using System.Collections.Generic;

namespace Hordebreak.Core
{
    /// <summary>A keeper's deal: the light one or the heavy one (GDD: "Graveyard keepers", Deals).</summary>
    public enum DealTier
    {
        Light,
        Heavy
    }

    /// <summary>What a trial costs while it runs (GDD: "Graveyard keepers", curses table).</summary>
    public enum KeeperCurse
    {
        None,
        /// <summary>Light: enemies move faster.</summary>
        QuickenedDead,
        /// <summary>Light: enemies have more health.</summary>
        HardenedDead,
        /// <summary>Light: the hero takes more damage.</summary>
        FrailFlesh,
        /// <summary>Light: the hero cannot heal.</summary>
        Bloodless,
        /// <summary>Light: a smaller pickup radius.</summary>
        DimLantern,
        /// <summary>Heavy: enemies move much faster.</summary>
        Hunted,
        /// <summary>Heavy: enemies have much more health.</summary>
        IronDead,
        /// <summary>Heavy: enemies spawn faster.</summary>
        Swarm,
        /// <summary>Heavy: an elite pack spawns at the ring's edge.</summary>
        Hounds,
        /// <summary>Heavy: the Break meter fills but cannot fire.</summary>
        SealedBreak,
        /// <summary>Heavy: the highest-level weapon stops firing.</summary>
        Silenced
    }

    /// <summary>What a passed trial pays (GDD: "Graveyard keepers", rewards table).</summary>
    public enum KeeperReward
    {
        None,
        /// <summary>Light: one level of an owned weapon.</summary>
        WeaponLevel,
        /// <summary>Light: one stack of an owned passive.</summary>
        PassiveStack,
        /// <summary>Light: the keeper's gold, growing with the clock.</summary>
        Gold,
        /// <summary>Light: one Reroll, Skip or Banish charge.</summary>
        Charge,
        /// <summary>Heavy: a ready weapon evolves.</summary>
        EarlyEvolution,
        /// <summary>Heavy: a boss chest opens.</summary>
        BossChest,
        /// <summary>Heavy: level-up card screens in a row.</summary>
        FreePicks,
        /// <summary>Heavy: a full Break meter and one of each charge.</summary>
        FullBreak
    }

    /// <summary>One row of the curses table: its deal, strength and odds (Keepers tab of the balance sheet).</summary>
    [Serializable]
    public struct KeeperCurseEntry
    {
        public KeeperCurse Curse;
        public DealTier Tier;
        /// <summary>
        /// The curse's strength: the share added to enemy speed or health (0.15 = +15%), the damage-taken, healing or
        /// pickup-radius multiplier, the spawn-rate multiplier, or the hounds' followers. Unused by the seal and silence.
        /// </summary>
        public float Value;
        public float Weight;

        public KeeperCurseEntry(KeeperCurse curse, DealTier tier, float value, float weight = 1f)
        {
            Curse = curse;
            Tier = tier;
            Value = value;
            Weight = weight;
        }
    }

    /// <summary>One row of the rewards table: its deal, amount and odds (Keepers tab of the balance sheet).</summary>
    [Serializable]
    public struct KeeperRewardEntry
    {
        public KeeperReward Reward;
        public DealTier Tier;
        /// <summary>The free picks' count; unused by the other rewards (gold follows <see cref="KeeperRules.Gold"/>).</summary>
        public int Amount;
        public float Weight;

        public KeeperRewardEntry(KeeperReward reward, DealTier tier, int amount = 0, float weight = 1f)
        {
            Reward = reward;
            Tier = tier;
            Amount = amount;
            Weight = weight;
        }
    }

    /// <summary>One deal on the keeper's panel: a curse and the reward it buys.</summary>
    public struct KeeperDeal
    {
        public DealTier Tier;
        public KeeperCurseEntry Curse;
        public KeeperRewardEntry Reward;

        /// <summary>False when the draw found no curse or no reward for this tier (the card is left off the panel).</summary>
        public bool IsValid => Curse.Curse != KeeperCurse.None && Reward.Reward != KeeperReward.None;
    }

    /// <summary>What the run can take or pay right now, so a deal is never offered that cannot apply.</summary>
    public struct KeeperContext
    {
        /// <summary>Weapons owned: Silenced needs two.</summary>
        public int WeaponCount;
        /// <summary>An owned weapon is below its top level.</summary>
        public bool CanLevelWeapon;
        /// <summary>An owned passive is below its cap.</summary>
        public bool CanStackPassive;
        /// <summary>A weapon is ready to evolve.</summary>
        public bool CanEvolve;
        /// <summary>The run has a Break meter (the seal and Full Break).</summary>
        public bool HasBreak;
        /// <summary>The run has chests (the boss chest).</summary>
        public bool HasChests;
    }

    /// <summary>The curse's numbers on the world while a trial runs; <see cref="Neutral"/> outside one.</summary>
    public struct KeeperCurseEffects
    {
        /// <summary>Enemy speed is multiplied by this, after the weather's floor: 1 + c.</summary>
        public float EnemySpeed;
        /// <summary>Damage to enemies is divided by this: 1 + h, so a wounded enemy keeps its share of health.</summary>
        public float EnemyToughness;
        /// <summary>Damage the hero takes is multiplied by this, before Armour.</summary>
        public float DamageTaken;
        /// <summary>Every heal the hero gets is multiplied by this (0 under Bloodless).</summary>
        public float Healing;
        /// <summary>The pickup radius is multiplied by this.</summary>
        public float PickupRadius;
        /// <summary>Wave spawn rates are multiplied by this (bursts are not).</summary>
        public float SpawnRate;
        /// <summary>The Break meter cannot fire.</summary>
        public bool BreakSealed;
        /// <summary>The highest-level weapon stops firing.</summary>
        public bool Silence;

        /// <summary>No curse: every number at 1.</summary>
        public static KeeperCurseEffects Neutral => new KeeperCurseEffects
        {
            EnemySpeed = 1f, EnemyToughness = 1f, DamageTaken = 1f, Healing = 1f, PickupRadius = 1f, SpawnRate = 1f
        };
    }

    /// <summary>The numbers a <see cref="KeeperSchedule"/> and a <see cref="KeeperTrial"/> use (Keepers tab).</summary>
    public struct KeeperTimings
    {
        /// <summary>Run seconds where each keeper's window opens; one keeper per window.</summary>
        public float[] WindowStarts;
        /// <summary>Seconds each window stays open. Missing entries take the last one.</summary>
        public float[] WindowLengths;
        /// <summary>Seconds a keeper takes to rise (its wait starts when it starts rising).</summary>
        public float RiseTime;
        /// <summary>Seconds a keeper waits for the hero before it sinks.</summary>
        public float WaitTime;
        /// <summary>Radius of the ring the hero must hold.</summary>
        public float RingRadius;
        /// <summary>Seconds the hero may spend outside the ring before the trial breaks.</summary>
        public float GraceTime;
        /// <summary>Trial lengths, in seconds.</summary>
        public float LightTrialTime, HeavyTrialTime;
        /// <summary>Endless mode: seconds into each loop where that loop's keeper window opens (GDD 1.19).</summary>
        public float EndlessWindowStart;
        /// <summary>Endless mode: seconds the loop's window stays open.</summary>
        public float EndlessWindowLength;

        /// <summary>The GDD's starting numbers.</summary>
        public static KeeperTimings Default => new KeeperTimings
        {
            WindowStarts = new[] { 60f, 240f, 420f }, WindowLengths = new[] { 120f, 120f, 60f },
            RiseTime = 1.5f, WaitTime = 45f, RingRadius = 6f, GraceTime = 1.5f, LightTrialTime = 45f, HeavyTrialTime = 60f,
            EndlessWindowStart = 60f, EndlessWindowLength = 120f
        };

        /// <summary>The trial length of <paramref name="tier"/>.</summary>
        public float TrialTime(DealTier tier) => tier == DealTier.Heavy ? HeavyTrialTime : LightTrialTime;

        /// <summary>The latest a keeper of window <paramref name="k"/> can rise, before any wait for an earlier trial.</summary>
        public float WindowEnd(int k) => WindowStarts[k] + LengthOf(k);

        /// <summary>Window <paramref name="k"/>'s length.</summary>
        public float LengthOf(int k)
        {
            if (WindowLengths == null || WindowLengths.Length == 0) return 0f;
            return Math.Max(0f, WindowLengths[Math.Min(k, WindowLengths.Length - 1)]);
        }
    }

    /// <summary>
    /// When the run's keepers rise (GDD: "Graveyard keepers", Schedule and Formulas): keeper k rises at
    /// t(k) = W(k) + u × L(k), inside its window, from the run seed; if an earlier keeper is still up (waiting or in its
    /// trial) when t(k) comes, keeper k rises the moment that one is gone (<see cref="RiseTime"/>).
    /// <code>
    /// var schedule = KeeperSchedule.Roll(session.Random, KeeperTimings.Default);
    /// if (!keeperUp &amp;&amp; next &lt; schedule.Count &amp;&amp; session.Elapsed &gt;= schedule.TimeOf(next)) Rise(next++);
    /// </code>
    /// </summary>
    public sealed class KeeperSchedule
    {
        private readonly float[] times;

        /// <summary>A schedule with the rise times given, in order (tests).</summary>
        public KeeperSchedule(params float[] riseTimes)
        {
            times = riseTimes ?? Array.Empty<float>();
        }

        /// <summary>How many keepers rise this run.</summary>
        public int Count => times.Length;

        /// <summary>Keeper <paramref name="k"/>'s rolled rise time, in run seconds.</summary>
        public float TimeOf(int k) => times[k];

        /// <summary>Rolls one rise time per window from <paramref name="random"/>: the same seed gives the same times.</summary>
        public static KeeperSchedule Roll(Random random, KeeperTimings timings) => Roll(random, timings, 0, default);

        /// <summary>
        /// Rolls the main run's keepers, then one keeper for each endless loop before the Sexton (GDD 1.19: one per loop,
        /// from <see cref="KeeperTimings.EndlessWindowStart"/> into the loop). Every time is rolled up front, so a seeded
        /// run meets the same keepers however it is played; the main run's times come first and match
        /// <see cref="Roll(Random, KeeperTimings)"/> for the same seed. A run that leaves at dawn never reaches the rest.
        /// <code>
        /// var schedule = KeeperSchedule.Roll(session.Random, timings, endless);
        /// </code>
        /// </summary>
        public static KeeperSchedule Roll(Random random, KeeperTimings timings, in EndlessTimings endless) =>
            Roll(random, timings, EndlessLoop.LoopsBeforeSexton(endless), endless);

        private static KeeperSchedule Roll(Random random, KeeperTimings timings, int loops, in EndlessTimings endless)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            float[] windows = timings.WindowStarts ?? Array.Empty<float>();
            var rolled = new float[windows.Length + loops];
            for (int k = 0; k < windows.Length; k++) rolled[k] = windows[k] + (float)random.NextDouble() * timings.LengthOf(k);
            for (int n = 1; n <= loops; n++)
            {
                float opens = EndlessLoop.StartOf(n, endless) + Math.Max(0f, timings.EndlessWindowStart);
                rolled[windows.Length + n - 1] = opens + (float)random.NextDouble() * Math.Max(0f, timings.EndlessWindowLength);
            }
            return new KeeperSchedule(rolled);
        }

        /// <summary>
        /// When keeper <paramref name="k"/> actually rises: its rolled time, or the moment the previous keeper was gone
        /// (<paramref name="previousGone"/>, run seconds) if that is later.
        /// </summary>
        public float RiseTime(int k, float previousGone) => Math.Max(times[k], previousGone);
    }

    /// <summary>Where a trial stands after a tick.</summary>
    public enum TrialState
    {
        Running,
        Passed,
        Broken
    }

    /// <summary>
    /// One trial (GDD: "Graveyard keepers", Trial, Hold the ground, Bonus): it runs for its length of world time; outside
    /// the ring a grace counts up and resets inside it; past the grace the trial breaks. A weather event or a boss at any
    /// moment of it marks the bonus. Pure: the service gives it the hero's distance to the altar each tick.
    /// <code>
    /// var trial = new KeeperTrial(deal, timings.TrialTime(deal.Tier), timings.RingRadius, timings.GraceTime);
    /// TrialState state = trial.Tick(deltaTime, Vector2.Distance(player.Position, altar), weatherActive || bossAlive);
    /// </code>
    /// </summary>
    public sealed class KeeperTrial
    {
        private readonly float ringRadius, grace;

        public KeeperTrial(KeeperDeal deal, float duration, float ringRadius, float grace)
        {
            Deal = deal;
            Duration = Math.Max(0f, duration);
            Remaining = Duration;
            this.ringRadius = Math.Max(0f, ringRadius);
            this.grace = Math.Max(0f, grace);
            State = TrialState.Running;
        }

        /// <summary>The deal taken: its curse runs, its reward is paid on a pass.</summary>
        public KeeperDeal Deal { get; }

        public float Duration { get; }

        /// <summary>Seconds left; 0 once over.</summary>
        public float Remaining { get; private set; }

        /// <summary>How far through, 0 to 1.</summary>
        public float Progress => Duration > 0f ? 1f - Remaining / Duration : 1f;

        /// <summary>Seconds the hero has been outside the ring this time; 0 inside it.</summary>
        public float Outside { get; private set; }

        /// <summary>The hero is outside the ring now.</summary>
        public bool IsOutside => Outside > 0f;

        /// <summary>How much of the grace is used, 0 to 1.</summary>
        public float GraceUsed => grace > 0f ? Math.Min(1f, Outside / grace) : (Outside > 0f ? 1f : 0f);

        /// <summary>A weather event or a boss overlapped the trial: a pass pays the bonus item.</summary>
        public bool Bonus { get; private set; }

        public TrialState State { get; private set; }

        /// <summary>True while the hero, <paramref name="distance"/> from the altar, stands inside the ring.</summary>
        public bool InRing(float distance) => distance <= ringRadius;

        /// <summary>
        /// Advances the trial by <paramref name="deltaTime"/> world seconds with the hero <paramref name="distance"/> from
        /// the altar; <paramref name="overlap"/> is true while a weather event blows or a boss lives. Over once it passes
        /// or breaks: later ticks change nothing.
        /// </summary>
        public TrialState Tick(float deltaTime, float distance, bool overlap)
        {
            if (State != TrialState.Running) return State;
            float dt = Math.Max(0f, deltaTime);
            if (overlap) Bonus = true;

            if (InRing(distance)) Outside = 0f;
            else
            {
                Outside += dt;
                if (Outside > grace)
                {
                    State = TrialState.Broken;
                    return State;
                }
            }

            Remaining = Math.Max(0f, Remaining - dt);
            // The timer ends with the hero standing in the ring, or still inside the grace: both hold the ground.
            if (Remaining <= 0f) State = TrialState.Passed;
            return State;
        }

        /// <summary>Ends the trial broken now (the run ended, or the cheat panel).</summary>
        public void Break()
        {
            if (State == TrialState.Running) State = TrialState.Broken;
        }

        /// <summary>Testing only (the cheat panel): ends the trial passed now.</summary>
        public void Pass()
        {
            if (State != TrialState.Running) return;
            Remaining = 0f;
            State = TrialState.Passed;
        }
    }

    /// <summary>
    /// The keepers' deals and pay (GDD: "Graveyard keepers", Deals, Pay, Formulas): drawing a deal by weight with only
    /// curses and rewards that can apply, a curse taken this run not drawn again while another can be; each curse's
    /// numbers; the keeper's gold; and the items a reward or the bonus pays, applied to the build.
    /// <code>
    /// KeeperDeal light = KeeperRules.Draw(DealTier.Light, curses, rewards, context, takenCurses, session.Random);
    /// KeeperCurseEffects now = KeeperRules.Effects(trial.Deal.Curse);
    /// int gold = KeeperRules.Gold(20, 10, session.Elapsed);
    /// </code>
    /// </summary>
    public static class KeeperRules
    {
        private const float SecondsPerMinute = 60f;

        /// <summary>The heavy curses' default tier for tables that leave it out.</summary>
        public static DealTier TierOf(KeeperCurse curse) => curse >= KeeperCurse.Hunted ? DealTier.Heavy : DealTier.Light;

        /// <summary>The rewards' default tier.</summary>
        public static DealTier TierOf(KeeperReward reward) => reward >= KeeperReward.EarlyEvolution ? DealTier.Heavy : DealTier.Light;

        /// <summary>The GDD's curses table.</summary>
        public static KeeperCurseEntry[] DefaultCurses => new[]
        {
            new KeeperCurseEntry(KeeperCurse.QuickenedDead, DealTier.Light, 0.15f),
            new KeeperCurseEntry(KeeperCurse.HardenedDead, DealTier.Light, 0.3f),
            new KeeperCurseEntry(KeeperCurse.FrailFlesh, DealTier.Light, 1.25f),
            new KeeperCurseEntry(KeeperCurse.Bloodless, DealTier.Light, 0f),
            new KeeperCurseEntry(KeeperCurse.DimLantern, DealTier.Light, 0.7f),
            new KeeperCurseEntry(KeeperCurse.Hunted, DealTier.Heavy, 0.3f),
            new KeeperCurseEntry(KeeperCurse.IronDead, DealTier.Heavy, 0.6f),
            new KeeperCurseEntry(KeeperCurse.Swarm, DealTier.Heavy, 2f),
            new KeeperCurseEntry(KeeperCurse.Hounds, DealTier.Heavy, 8f),
            new KeeperCurseEntry(KeeperCurse.SealedBreak, DealTier.Heavy, 0f),
            new KeeperCurseEntry(KeeperCurse.Silenced, DealTier.Heavy, 0f)
        };

        /// <summary>The GDD's rewards table.</summary>
        public static KeeperRewardEntry[] DefaultRewards => new[]
        {
            new KeeperRewardEntry(KeeperReward.WeaponLevel, DealTier.Light),
            new KeeperRewardEntry(KeeperReward.PassiveStack, DealTier.Light),
            new KeeperRewardEntry(KeeperReward.Gold, DealTier.Light),
            new KeeperRewardEntry(KeeperReward.Charge, DealTier.Light),
            new KeeperRewardEntry(KeeperReward.EarlyEvolution, DealTier.Heavy, 0, 2f),
            new KeeperRewardEntry(KeeperReward.BossChest, DealTier.Heavy),
            new KeeperRewardEntry(KeeperReward.FreePicks, DealTier.Heavy, 2),
            new KeeperRewardEntry(KeeperReward.FullBreak, DealTier.Heavy)
        };

        /// <summary>True when <paramref name="curse"/> can be put on this run now.</summary>
        public static bool CanCurse(KeeperCurse curse, in KeeperContext context)
        {
            switch (curse)
            {
                case KeeperCurse.None: return false;
                case KeeperCurse.Silenced: return context.WeaponCount >= 2;
                case KeeperCurse.SealedBreak: return context.HasBreak;
                default: return true;
            }
        }

        /// <summary>True when <paramref name="reward"/> can be paid to this run now.</summary>
        public static bool CanPay(KeeperReward reward, in KeeperContext context)
        {
            switch (reward)
            {
                case KeeperReward.None: return false;
                case KeeperReward.WeaponLevel: return context.CanLevelWeapon;
                case KeeperReward.PassiveStack: return context.CanStackPassive;
                case KeeperReward.EarlyEvolution: return context.CanEvolve;
                case KeeperReward.BossChest: return context.HasChests;
                case KeeperReward.FullBreak: return context.HasBreak;
                default: return true;
            }
        }

        /// <summary>
        /// Draws the <paramref name="tier"/> deal: one curse and one reward of that tier, each by weight among those that
        /// can apply. A curse in <paramref name="takenCurses"/> (a bit per <see cref="KeeperCurse"/>, see
        /// <see cref="Mark"/>) is drawn only when no other one can be. The deal is not valid when either draw finds none.
        /// </summary>
        public static KeeperDeal Draw(DealTier tier, IReadOnlyList<KeeperCurseEntry> curses, IReadOnlyList<KeeperRewardEntry> rewards,
            in KeeperContext context, int takenCurses, Random random)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            var deal = new KeeperDeal { Tier = tier };
            deal.Curse = DrawCurse(tier, curses, context, takenCurses, true, random);
            if (deal.Curse.Curse == KeeperCurse.None) deal.Curse = DrawCurse(tier, curses, context, takenCurses, false, random);
            deal.Reward = DrawReward(tier, rewards, context, random);
            return deal;
        }

        /// <summary><paramref name="taken"/> with <paramref name="curse"/> marked as taken this run.</summary>
        public static int Mark(int taken, KeeperCurse curse) => taken | (1 << (int)curse);

        /// <summary>True when <paramref name="curse"/> is marked in <paramref name="taken"/>.</summary>
        public static bool IsMarked(int taken, KeeperCurse curse) => (taken & (1 << (int)curse)) != 0;

        private static KeeperCurseEntry DrawCurse(DealTier tier, IReadOnlyList<KeeperCurseEntry> curses, in KeeperContext context,
            int taken, bool fresh, Random random)
        {
            float total = 0f;
            if (curses != null)
            {
                for (int i = 0; i < curses.Count; i++)
                    if (CurseFits(curses[i], tier, context, taken, fresh)) total += curses[i].Weight;
            }
            if (total <= 0f) return default;
            double roll = random.NextDouble() * total;
            KeeperCurseEntry last = default;
            for (int i = 0; i < curses.Count; i++)
            {
                if (!CurseFits(curses[i], tier, context, taken, fresh)) continue;
                last = curses[i];
                roll -= curses[i].Weight;
                if (roll < 0) return curses[i];
            }
            return last;
        }

        private static bool CurseFits(in KeeperCurseEntry e, DealTier tier, in KeeperContext context, int taken, bool fresh) =>
            e.Tier == tier && e.Weight > 0f && CanCurse(e.Curse, context) && (!fresh || !IsMarked(taken, e.Curse));

        private static KeeperRewardEntry DrawReward(DealTier tier, IReadOnlyList<KeeperRewardEntry> rewards, in KeeperContext context,
            Random random)
        {
            float total = 0f;
            if (rewards != null)
            {
                for (int i = 0; i < rewards.Count; i++)
                    if (RewardFits(rewards[i], tier, context)) total += rewards[i].Weight;
            }
            if (total <= 0f) return default;
            double roll = random.NextDouble() * total;
            KeeperRewardEntry last = default;
            for (int i = 0; i < rewards.Count; i++)
            {
                if (!RewardFits(rewards[i], tier, context)) continue;
                last = rewards[i];
                roll -= rewards[i].Weight;
                if (roll < 0) return rewards[i];
            }
            return last;
        }

        private static bool RewardFits(in KeeperRewardEntry e, DealTier tier, in KeeperContext context) =>
            e.Tier == tier && e.Weight > 0f && CanPay(e.Reward, context);

        /// <summary>The world's numbers under <paramref name="curse"/> (see <see cref="KeeperCurseEffects"/>).</summary>
        public static KeeperCurseEffects Effects(in KeeperCurseEntry curse)
        {
            KeeperCurseEffects e = KeeperCurseEffects.Neutral;
            float v = curse.Value;
            switch (curse.Curse)
            {
                case KeeperCurse.QuickenedDead:
                case KeeperCurse.Hunted: e.EnemySpeed = 1f + Math.Max(0f, v); break;
                case KeeperCurse.HardenedDead:
                case KeeperCurse.IronDead: e.EnemyToughness = 1f + Math.Max(0f, v); break;
                case KeeperCurse.FrailFlesh: e.DamageTaken = Math.Max(1f, v); break;
                case KeeperCurse.Bloodless: e.Healing = Clamp01(v); break;
                case KeeperCurse.DimLantern: e.PickupRadius = Clamp01(v); break;
                case KeeperCurse.Swarm: e.SpawnRate = Math.Max(1f, v); break;
                case KeeperCurse.SealedBreak: e.BreakSealed = true; break;
                case KeeperCurse.Silenced: e.Silence = true; break;
            }
            return e;
        }

        /// <summary>The hounds' followers under <paramref name="curse"/> (its value, whole); 0 for any other curse.</summary>
        public static int Followers(in KeeperCurseEntry curse) =>
            curse.Curse == KeeperCurse.Hounds ? Math.Max(0, (int)Math.Round(curse.Value)) : 0;

        /// <summary>A hit on the hero under a damage-taken multiplier, then Armour: max(1, damage × m − Armour) when hit.</summary>
        public static float CursedHit(float damage, float multiplier, float armour)
        {
            if (damage <= 0f) return 0f;
            float hit = damage * Math.Max(0f, multiplier);
            if (armour <= 0f) return hit;
            return Math.Max(Math.Min(1f, hit), hit - armour);
        }

        /// <summary>The keeper's gold: <paramref name="goldBase"/> + <paramref name="perMinute"/> × whole minutes on the clock.</summary>
        public static int Gold(int goldBase, int perMinute, float elapsed) =>
            Math.Max(0, goldBase + perMinute * (int)Math.Floor(Math.Max(0f, elapsed) / SecondsPerMinute));

        /// <summary>True for the rewards that pay items into the build (shown in the chest panel).</summary>
        public static bool PaysItems(KeeperReward reward) =>
            reward == KeeperReward.WeaponLevel || reward == KeeperReward.PassiveStack || reward == KeeperReward.EarlyEvolution;

        /// <summary>
        /// Pays an item reward into <paramref name="build"/> and adds it to <paramref name="items"/>: a weapon level or a
        /// passive stack drawn by weight as for a chest item, or a ready evolution at random. False when nothing fits any
        /// more (the caller pays the unpayable gold and heal instead), or for a reward that pays no items.
        /// <paramref name="scratch"/> is working space.
        /// </summary>
        public static bool PayItem(RunBuild build, KeeperReward reward, Random random, List<UpgradeOffer> scratch, List<UpgradeOffer> items)
        {
            if (build == null) throw new ArgumentNullException(nameof(build));
            if (random == null) throw new ArgumentNullException(nameof(random));
            switch (reward)
            {
                case KeeperReward.WeaponLevel:
                    build.Upgradables(scratch);
                    Keep(scratch, true);
                    break;
                case KeeperReward.PassiveStack:
                    build.Upgradables(scratch);
                    Keep(scratch, false);
                    break;
                case KeeperReward.EarlyEvolution:
                    build.ReadyEvolutions(scratch);
                    break;
                default:
                    return false;
            }
            return ApplyPick(build, scratch, random, items);
        }

        /// <summary>
        /// Pays the bonus item (a weapon level or a passive stack, as for a chest item) into <paramref name="build"/> and
        /// <paramref name="items"/>. False when nothing owned can be upgraded: the caller pays the bonus gold instead.
        /// </summary>
        public static bool PayBonus(RunBuild build, Random random, List<UpgradeOffer> scratch, List<UpgradeOffer> items)
        {
            if (build == null) throw new ArgumentNullException(nameof(build));
            if (random == null) throw new ArgumentNullException(nameof(random));
            build.Upgradables(scratch);
            return ApplyPick(build, scratch, random, items);
        }

        /// <summary>What the run can take or pay now, read from its build and systems.</summary>
        public static KeeperContext ContextOf(RunBuild build, bool hasBreak, bool hasChests, List<UpgradeOffer> scratch)
        {
            var context = new KeeperContext { HasBreak = hasBreak, HasChests = hasChests };
            if (build == null) return context;
            context.WeaponCount = build.Weapons.Count;
            build.Upgradables(scratch);
            for (int i = 0; i < scratch.Count; i++)
            {
                if (scratch[i].IsWeapon) context.CanLevelWeapon = true;
                else context.CanStackPassive = true;
            }
            build.ReadyEvolutions(scratch);
            context.CanEvolve = scratch.Count > 0;
            scratch.Clear();
            return context;
        }

        /// <summary>
        /// The weapon a silence falls on: the highest level among <paramref name="levels"/> (one per slot, in slot order),
        /// the first slot on a tie; -1 when fewer than two weapons are owned.
        /// </summary>
        public static int SilenceTarget(IReadOnlyList<int> levels)
        {
            if (levels == null || levels.Count < 2) return -1;
            int best = 0;
            for (int i = 1; i < levels.Count; i++)
                if (levels[i] > levels[best]) best = i;
            return best;
        }

        /// <summary>The curse as the deal card and the HUD say it, from its value: "Enemies move 15% faster".</summary>
        public static string Describe(in KeeperCurseEntry curse)
        {
            switch (curse.Curse)
            {
                case KeeperCurse.QuickenedDead:
                case KeeperCurse.Hunted: return $"Enemies move {Percent(curse.Value)}% faster";
                case KeeperCurse.HardenedDead:
                case KeeperCurse.IronDead: return $"Enemies have {Percent(curse.Value)}% more health";
                case KeeperCurse.FrailFlesh: return $"You take {Percent(curse.Value - 1f)}% more damage";
                case KeeperCurse.Bloodless: return curse.Value <= 0f ? "You cannot heal" : $"Healing {Percent(1f - curse.Value)}% weaker";
                case KeeperCurse.DimLantern: return $"Pickup radius {Percent(1f - curse.Value)}% smaller";
                case KeeperCurse.Swarm: return $"Enemies spawn {curse.Value:0.#}× as fast";
                case KeeperCurse.Hounds: return $"An elite pack of {Followers(curse) + 1} hunts you";
                case KeeperCurse.SealedBreak: return "Break cannot be fired";
                case KeeperCurse.Silenced: return "Your strongest weapon falls silent";
                default: return "";
            }
        }

        /// <summary>The curse's name on the card.</summary>
        public static string NameOf(KeeperCurse curse)
        {
            switch (curse)
            {
                case KeeperCurse.QuickenedDead: return "Quickened dead";
                case KeeperCurse.HardenedDead: return "Hardened dead";
                case KeeperCurse.FrailFlesh: return "Frail flesh";
                case KeeperCurse.Bloodless: return "Bloodless";
                case KeeperCurse.DimLantern: return "Dim lantern";
                case KeeperCurse.Hunted: return "Hunted";
                case KeeperCurse.IronDead: return "Iron dead";
                case KeeperCurse.Swarm: return "Swarm";
                case KeeperCurse.Hounds: return "The keeper's hounds";
                case KeeperCurse.SealedBreak: return "Sealed Break";
                case KeeperCurse.Silenced: return "Silenced";
                default: return "";
            }
        }

        /// <summary>The reward's name on the card.</summary>
        public static string NameOf(KeeperReward reward)
        {
            switch (reward)
            {
                case KeeperReward.WeaponLevel: return "Weapon level";
                case KeeperReward.PassiveStack: return "Passive stack";
                case KeeperReward.Gold: return "Keeper's gold";
                case KeeperReward.Charge: return "A charge";
                case KeeperReward.EarlyEvolution: return "Early evolution";
                case KeeperReward.BossChest: return "Boss chest";
                case KeeperReward.FreePicks: return "Free picks";
                case KeeperReward.FullBreak: return "Full Break";
                default: return "";
            }
        }

        /// <summary>The reward as the deal card says it; <paramref name="gold"/> is the keeper's gold now.</summary>
        public static string Describe(in KeeperRewardEntry reward, int gold)
        {
            switch (reward.Reward)
            {
                case KeeperReward.WeaponLevel: return "A weapon gains a level";
                case KeeperReward.PassiveStack: return "A passive gains a stack";
                case KeeperReward.Gold: return $"{gold} gold";
                case KeeperReward.Charge: return "A Reroll, Skip or Banish";
                case KeeperReward.EarlyEvolution: return "A ready weapon evolves now";
                case KeeperReward.BossChest: return "A boss chest";
                case KeeperReward.FreePicks: return $"{Math.Max(1, reward.Amount)} free level-up picks";
                case KeeperReward.FullBreak: return "Full Break, and one of each charge";
                default: return "";
            }
        }

        private static int Percent(float share) => (int)Math.Round(Math.Max(0f, share) * 100f);

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        private static void Keep(List<UpgradeOffer> offers, bool weapons)
        {
            for (int i = offers.Count - 1; i >= 0; i--)
                if (offers[i].IsWeapon != weapons) offers.RemoveAt(i);
        }

        private static bool ApplyPick(RunBuild build, List<UpgradeOffer> offers, Random random, List<UpgradeOffer> items)
        {
            UpgradeOffer? pick = ChestRoll.PickWeighted(offers, random);
            offers.Clear();
            if (pick == null || !build.Apply(pick.Value)) return false;
            items.Add(pick.Value);
            return true;
        }
    }
}
