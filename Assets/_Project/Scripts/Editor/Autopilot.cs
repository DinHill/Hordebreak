using System.Collections.Generic;
using Hordebreak.Core;
using Hordebreak.Gameplay;
using UnityEditor;
using UnityEngine;

namespace Hordebreak.EditorTools
{
    /// <summary>
    /// Tools > Hordebreak > Autopilot: plays a run in Play Mode so balance runs need no hands (0.1 Tune). Editor only;
    /// nothing of it reaches a build. It kites the horde with <see cref="AutopilotSteer"/>, collects gems, food, the Vacuum
    /// and chests, takes level-up cards by a simple preference (evolution, new weapon, weapon level, new passive, passive),
    /// fires the Break when a crowd is close or health is low, takes each keeper's light deal and holds its ring, and
    /// leaves at dawn (or stays the night with <see cref="StayTheNight"/>). Each run writes a run log (RunLogService).
    /// Turn it on before or during Play Mode: <c>Autopilot.Enabled = true;</c>
    /// </summary>
    [InitializeOnLoad]
    public static class Autopilot
    {
        private const string MenuPath = "Tools/Hordebreak/Autopilot";
        private const string EnabledKey = "Hordebreak.Autopilot.Enabled";
        private const string StayKey = "Hordebreak.Autopilot.Stay";

        /// <summary>The map's middle is the anchor: past this many units the autopilot turns back.</summary>
        private const float HomeRadius = 22f;
        /// <summary>Gems and gold farther than this are left for later.</summary>
        private const float GemReach = 12f;
        /// <summary>Food (when hurt), the Vacuum and chests are fetched from this far.</summary>
        private const float FetchReach = 25f;
        /// <summary>Below this share of health the autopilot goes for food and fires a ready Break.</summary>
        private const float LowHealth = 0.4f;
        /// <summary>Enemies this close count toward a Break worth firing.</summary>
        private const float CrowdRadius = 6f;
        /// <summary>Enemies within <see cref="CrowdRadius"/> that make a Break worth firing.</summary>
        private const int CrowdForBreak = 30;
        /// <summary>A ready Break is fired after this many seconds of run clock whatever the crowd.</summary>
        private const float BreakPatience = 15f;
        /// <summary>The share of a keeper's ring the autopilot keeps inside.</summary>
        private const float RingShare = 0.6f;

        private static readonly List<Enemy> near = new List<Enemy>(1024);
        private static readonly List<Vector2> threats = new List<Vector2>(1024);
        private static readonly List<Vector3> hazards = new List<Vector3>(512);
        /// <summary>A boss counts as a hazard circle this much wider than its body.</summary>
        private const float BossBerth = 1.5f;
        /// <summary>Spacing of the hazard circles laid along a charge line, in units.</summary>
        private const float LineStep = 1f;
        private static readonly System.Func<Vector2, float> groundCost = GroundCost;
        private static AutopilotSettings settings = AutopilotSettings.Default;

        private static GameSession session;
        private static PlayerService player;
        private static EnemyService enemies;
        private static ProgressionService progression;
        private static BreakService breaker;
        private static ChestService chests;
        private static KeeperService keepers;
        private static PickupService pickups;
        private static LanternService lanterns;
        private static TerrainService terrain;
        private static TelegraphService telegraphs;
        private static HostileShotService shots;
        private static float readySince = -1f;

        /// <summary>On: the autopilot plays every stage run while in Play Mode. Kept for the Editor session.</summary>
        public static bool Enabled
        {
            get => SessionState.GetBool(EnabledKey, false);
            set
            {
                SessionState.SetBool(EnabledKey, value);
                if (!value && player != null) player.SteerOverride = null;
            }
        }

        /// <summary>On: at dawn the autopilot stays the night (endless mode) instead of leaving.</summary>
        public static bool StayTheNight
        {
            get => SessionState.GetBool(StayKey, false);
            set => SessionState.SetBool(StayKey, value);
        }

        static Autopilot()
        {
            EditorApplication.update += Update;
        }

        [MenuItem(MenuPath)]
        private static void Toggle() => Enabled = !Enabled;

        [MenuItem(MenuPath, true)]
        private static bool ToggleCheck()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return true;
        }

        private static void Update()
        {
            if (!Enabled || !EditorApplication.isPlaying || EditorApplication.isPaused) return;
            if (!Resolve()) return;

            switch (session.Phase)
            {
                case RunPhase.LevelUp:
                    if (progression.Choices.Count > 0) progression.Choose(PickCard(progression.Choices));
                    break;
                case RunPhase.Chest:
                    if (chests != null && chests.CanCollect) chests.Collect();
                    break;
                case RunPhase.Deal:
                    if (keepers != null && keepers.CanChoose) keepers.Take(0);
                    break;
                case RunPhase.Dawn:
                    if (StayTheNight) session.Stay();
                    else session.Leave();
                    break;
                case RunPhase.Playing:
                    if (!session.IsPaused) Play();
                    break;
            }
        }

        // Finds the scene's services again after a scene load; false in a scene with no run (the lobby).
        private static bool Resolve()
        {
            if (player != null && session != null && enemies != null) return true;
            session = Object.FindAnyObjectByType<GameSession>();
            player = Object.FindAnyObjectByType<PlayerService>();
            enemies = Object.FindAnyObjectByType<EnemyService>();
            progression = Object.FindAnyObjectByType<ProgressionService>();
            breaker = Object.FindAnyObjectByType<BreakService>();
            chests = Object.FindAnyObjectByType<ChestService>();
            keepers = Object.FindAnyObjectByType<KeeperService>();
            pickups = Object.FindAnyObjectByType<PickupService>();
            lanterns = Object.FindAnyObjectByType<LanternService>();
            terrain = Object.FindAnyObjectByType<TerrainService>();
            telegraphs = Object.FindAnyObjectByType<TelegraphService>();
            shots = Object.FindAnyObjectByType<HostileShotService>();
            readySince = -1f;
            return player != null && session != null && enemies != null && progression != null;
        }

        private static void Play()
        {
            Vector2 hero = player.Position;
            enemies.QueryNear(hero, settings.SenseRadius + settings.Lookahead, near);
            threats.Clear();
            hazards.Clear();
            int crowd = 0;
            foreach (Enemy e in near)
            {
                if (!e.Alive || e.Definition.IsProp) continue;
                threats.Add(e.Position);
                if (e.Definition.IsBoss) hazards.Add(new Vector3(e.Position.x, e.Position.y, e.Radius + BossBerth));
                if ((e.Position - hero).sqrMagnitude <= CrowdRadius * CrowdRadius) crowd++;
            }
            near.Clear();
            CollectHazards();

            float health = player.Health.Current / Mathf.Max(1f, player.Health.Max);
            FireBreak(crowd, health);

            Vector2 anchor = Vector2.zero;
            float anchorRadius = HomeRadius;
            bool hasGoal = PickGoal(hero, health, out Vector2 goal);
            if (hasGoal) anchorRadius = Mathf.Max(HomeRadius, goal.magnitude + 2f); // the anchor never holds the hero off a goal
            if (keepers != null && session.Config != null && session.Config.Keepers != null)
            {
                if (keepers.State == KeeperState.Trial)
                {
                    anchor = keepers.Altar;
                    anchorRadius = session.Config.Keepers.RingRadius * RingShare;
                }
                else if (keepers.IsCalling)
                {
                    goal = keepers.Altar;
                    hasGoal = true;
                }
            }
            player.SteerOverride = AutopilotSteer.Choose(hero, threats, threats.Count, hazards, hazards.Count, goal, hasGoal, anchor,
                anchorRadius, groundCost, settings);
        }

        // Warning marks, charge lines (as a row of circles) and the horde's shots: what a player watches and steps out of.
        private static void CollectHazards()
        {
            if (telegraphs != null)
            {
                for (int i = 0; i < telegraphs.StrikeCount; i++) hazards.Add(telegraphs.StrikeAt(i));
                for (int i = 0; i < telegraphs.LineCount; i++)
                {
                    telegraphs.LineAt(i, out Vector2 from, out Vector2 dir, out float length, out float halfWidth);
                    for (float s = 0f; s <= length; s += LineStep)
                    {
                        Vector2 p = from + dir * s;
                        hazards.Add(new Vector3(p.x, p.y, halfWidth));
                    }
                }
            }
            if (shots != null)
            {
                for (int i = 0; i < shots.ShotCount; i++) hazards.Add(shots.ShotAt(i));
            }
        }

        private static void FireBreak(int crowd, float health)
        {
            if (breaker == null || !breaker.IsReady)
            {
                readySince = -1f;
                return;
            }
            if (readySince < 0f) readySince = session.Elapsed;
            bool worth = crowd >= CrowdForBreak || health < LowHealth || session.Elapsed - readySince >= BreakPatience;
            if (worth && breaker.Fire()) readySince = -1f;
        }

        // The nearest of: a gem or gold in reach, food when hurt, the Vacuum or an unopened chest within fetching range.
        // Food, the Vacuum and chests count as half as far, so they win over a gem at the same distance.
        private static bool PickGoal(Vector2 hero, float health, out Vector2 goal)
        {
            goal = hero;
            float best = float.MaxValue;
            if (lanterns != null)
            {
                for (int i = 0; i < lanterns.DropCount; i++)
                {
                    LanternDrop kind = lanterns.DropKind(i);
                    if (kind == LanternDrop.Food && health >= LowHealth) continue;
                    float d = Vector2.Distance(lanterns.DropPosition(i), hero);
                    float reach = kind == LanternDrop.Gold ? GemReach : FetchReach;
                    if (d > reach) continue;
                    if (kind != LanternDrop.Gold) d *= 0.5f;
                    if (d < best) { best = d; goal = lanterns.DropPosition(i); }
                }
            }
            if (pickups != null)
            {
                for (int i = 0; i < pickups.GemCount; i++)
                {
                    float d = Vector2.Distance(pickups.GemPosition(i), hero);
                    if (d <= GemReach && d < best) { best = d; goal = pickups.GemPosition(i); }
                }
            }
            if (chests != null)
            {
                for (int i = 0; i < chests.Count; i++)
                {
                    Chest c = chests.ChestAt(i);
                    if (c.Opened) continue;
                    float d = Vector2.Distance(c.Position, hero);
                    if (d > FetchReach) continue;
                    d *= 0.5f;
                    if (d < best) { best = d; goal = c.Position; }
                }
            }
            return best < float.MaxValue;
        }

        private static float GroundCost(Vector2 point)
        {
            if (terrain == null || terrain.Map == null) return 0f;
            TerrainKind kind = terrain.KindAt(point);
            return kind == TerrainKind.Ash || kind == TerrainKind.Cliff ? 1f : 0f;
        }

        // Evolution, then a new weapon, a weapon level, a new passive, a passive stack, a fallback.
        private static int PickCard(IReadOnlyList<UpgradeOffer> choices)
        {
            int best = 0, bestRank = int.MaxValue;
            for (int i = 0; i < choices.Count; i++)
            {
                int rank = Rank(choices[i].Kind);
                if (rank < bestRank) { bestRank = rank; best = i; }
            }
            return best;
        }

        private static int Rank(OfferKind kind)
        {
            switch (kind)
            {
                case OfferKind.Evolution: return 0;
                case OfferKind.NewWeapon: return 1;
                case OfferKind.WeaponLevel: return 2;
                case OfferKind.NewPassive: return 3;
                case OfferKind.PassiveLevel: return 4;
                default: return 5;
            }
        }
    }
}
