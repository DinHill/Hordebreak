using System;
using System.Collections.Generic;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// The player's weapons: each fires on its own cooldown by its <see cref="WeaponPattern"/> (projectiles, strikes,
    /// sweeps, auras, clouds), with its level's boost (<see cref="WeaponLevels"/>) and the player's stat multipliers
    /// applied when it fires. Starts with the run's starting weapon; level-ups add more, level them, and evolve them
    /// (<see cref="Evolve"/>). An evolved weapon may fire again in quick repeats, turned each time. The build itself
    /// (which weapons, what level) is <see cref="RunBuild"/>'s, through <see cref="ProgressionService"/>.
    /// Design: GDD "Weapons", "Weapon levels and evolutions".
    /// </summary>
    public sealed class WeaponService : MonoBehaviour, IGameService, ITickService
    {
        private const float RadialSpinDegreesPerSecond = 45f;

        private sealed class OwnedWeapon
        {
            public WeaponDefinition Definition;
            public int Level = 1;
            public WeaponBoost Boost = WeaponBoost.None;
            public float Cooldown;
            /// <summary>Repeat volleys still to fire after the main one, and the seconds until the next.</summary>
            public int RepeatsLeft;
            public float RepeatTimer;
        }

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartWeapons;
        [SerializeField] private int tickPriority = ServicePriorities.TickWeapons;

        private GameSession session;
        private PlayerService player;
        private EnemyService enemies;
        private ProjectileService projectiles;
        private ZoneService zones;
        private WeatherService weather;
        private readonly List<Enemy> candidates = new List<Enemy>(128);
        private readonly List<Enemy> picked = new List<Enemy>(16);
        private readonly List<OwnedWeapon> owned = new List<OwnedWeapon>(8);
        private readonly List<WeaponDefinition> ownedDefinitions = new List<WeaponDefinition>(8);
        private float radialSpin;
        private readonly List<int> levelScratch = new List<int>(8);

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        public IReadOnlyList<WeaponDefinition> Owned => ownedDefinitions;

        /// <summary>The weapon a keeper's curse has silenced (GDD: Graveyard keepers, Silenced); null when none is.</summary>
        public WeaponDefinition Silenced { get; private set; }

        /// <summary>
        /// Silences the highest-level weapon (the first slot on a tie) until <see cref="Unsilence"/>: it stops firing and its
        /// aura goes out. Nothing happens with fewer than two weapons. Returns the weapon silenced, or null.
        /// </summary>
        public WeaponDefinition SilenceStrongest()
        {
            levelScratch.Clear();
            for (int i = 0; i < owned.Count; i++) levelScratch.Add(owned[i].Level);
            int target = KeeperRules.SilenceTarget(levelScratch);
            if (target < 0) return null;
            Silenced = owned[target].Definition;
            zones.RemoveAll(Silenced);
            return Silenced;
        }

        /// <summary>Lifts the silence: the weapon fires again from its next cooldown.</summary>
        public void Unsilence() => Silenced = null;

        /// <summary>Raised when a weapon is added.</summary>
        public event Action<WeaponDefinition> OnWeaponAdded;

        /// <summary>Raised when a weapon evolves: the old weapon, then what it became.</summary>
        public event Action<WeaponDefinition, WeaponDefinition> OnWeaponEvolved;

        /// <summary>Raised each time a weapon fires, with where from and the volley's centre angle (degrees).</summary>
        public event Action<WeaponDefinition, Vector2, float> OnFired;

        /// <summary>Raised where a strike lands (strike pattern), after its damage.</summary>
        public event Action<WeaponDefinition, Vector2> OnStrike;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            player = services.Get<PlayerService>();
            enemies = services.Get<EnemyService>();
            projectiles = services.Get<ProjectileService>();
            zones = services.Get<ZoneService>();
            services.TryGet(out weather);

            // Make every weapon's projectile batch now (evolutions too), so equipping one mid-run allocates no buffers.
            foreach (WeaponDefinition weapon in RunEnemies.Weapons(session.Config)) projectiles.Register(weapon);
            // The hero's own weapon, else the run's (GDD, "Characters").
            WeaponDefinition start = player.Hero != null && player.Hero.StartingWeapon != null ? player.Hero.StartingWeapon : session.Config.StartingWeapon;
            if (start != null) projectiles.Register(start);
            AddWeapon(start);
        }

        public bool Has(WeaponDefinition weapon) => weapon != null && ownedDefinitions.Contains(weapon);

        /// <summary>The level of an owned weapon (1 = base), or 0 if not owned.</summary>
        public int LevelOf(WeaponDefinition weapon)
        {
            OwnedWeapon w = Find(weapon);
            return w?.Level ?? 0;
        }

        /// <summary>Sets an owned weapon's level, so its next shot uses that level's boost. False if it is not owned.</summary>
        public bool SetLevel(WeaponDefinition weapon, int level)
        {
            OwnedWeapon w = Find(weapon);
            if (w == null) return false;
            w.Level = Mathf.Clamp(level, 1, WeaponLevels.MaxLevel(weapon.Levels));
            w.Boost = WeaponLevels.Evaluate(weapon.Levels, w.Level);
            return true;
        }

        /// <summary>
        /// Replaces an owned weapon with its evolution in the same slot, ready to fire at once. Its zones go with it;
        /// the evolution's pickup radius bonus applies now. False if <paramref name="from"/> is not owned.
        /// </summary>
        public bool Evolve(WeaponDefinition from, WeaponDefinition to)
        {
            OwnedWeapon w = Find(from);
            if (w == null || to == null || Has(to)) return false;
            projectiles.Register(to);
            zones.RemoveAll(from);
            w.Definition = to;
            w.Level = 1;
            w.Boost = WeaponBoost.None;
            w.Cooldown = 0f;
            w.RepeatsLeft = 0;
            ownedDefinitions[ownedDefinitions.IndexOf(from)] = to;
            if (Silenced == from) Silenced = to; // the silence moves to the evolution (GDD: Graveyard keepers, edge cases)
            if (to.PickupRadiusBonus > 0f) player.Stats.Apply(UpgradeKind.PickupRadius, to.PickupRadiusBonus);
            OnWeaponEvolved?.Invoke(from, to);
            return true;
        }

        /// <summary>
        /// Testing (the cheat panel): unequips an owned weapon. Its zones, aura and orbiting projectiles go at once, an
        /// evolution's pickup radius bonus is taken back, and a silence on it lifts. False if it is not owned.
        /// </summary>
        public bool RemoveWeapon(WeaponDefinition weapon)
        {
            OwnedWeapon w = Find(weapon);
            if (w == null) return false;
            zones.RemoveAll(weapon);
            projectiles.RemoveAll(weapon);
            owned.Remove(w);
            ownedDefinitions.Remove(weapon);
            if (Silenced == weapon) Silenced = null;
            if (weapon.PickupRadiusBonus > 0f) player.Stats.Remove(UpgradeKind.PickupRadius, weapon.PickupRadiusBonus);
            return true;
        }

        private OwnedWeapon Find(WeaponDefinition weapon)
        {
            if (weapon == null) return null;
            for (int i = 0; i < owned.Count; i++)
            {
                if (owned[i].Definition == weapon) return owned[i];
            }
            return null;
        }

        /// <summary>Equips a weapon. Returns false if it is null or already owned.</summary>
        public bool AddWeapon(WeaponDefinition weapon)
        {
            if (weapon == null || Has(weapon)) return false;
            projectiles.Register(weapon);
            owned.Add(new OwnedWeapon { Definition = weapon, Cooldown = weapon.Cooldown * 0.5f });
            ownedDefinitions.Add(weapon);
            OnWeaponAdded?.Invoke(weapon);
            return true;
        }

        public void Tick(float deltaTime)
        {
            if (!session.IsRunning) return;

            radialSpin = (radialSpin + deltaTime * RadialSpinDegreesPerSecond) % 360f;
            for (int i = 0; i < owned.Count; i++)
            {
                OwnedWeapon weapon = owned[i];
                WeaponDefinition def = weapon.Definition;
                if (def == Silenced) continue;
                if (weapon.RepeatsLeft > 0)
                {
                    weapon.RepeatTimer -= deltaTime;
                    if (weapon.RepeatTimer <= 0f)
                    {
                        int repeat = def.Repeats - weapon.RepeatsLeft + 1;
                        weapon.RepeatsLeft--;
                        weapon.RepeatTimer += def.RepeatInterval;
                        Fire(weapon, repeat * def.RepeatTurn);
                    }
                }
                weapon.Cooldown -= deltaTime;
                if (weapon.Cooldown > 0f) continue;
                if (!Fire(weapon, 0f))
                {
                    weapon.Cooldown = 0f; // No target: try again next frame.
                    continue;
                }
                weapon.Cooldown = def.Cooldown * weapon.Boost.Cooldown * player.Stats.CooldownMultiplier;
                // Rain: Lightning weapons fire more often (GDD: Weather system, Rain).
                if (weather != null && def.Element == WeaponElement.Lightning) weapon.Cooldown /= Mathf.Max(0.1f, weather.LightningRate);
                weapon.RepeatsLeft = def.Repeats;
                weapon.RepeatTimer = def.RepeatInterval;
            }
        }

        private bool Fire(OwnedWeapon owner, float turn)
        {
            WeaponDefinition weapon = owner.Definition;
            WeaponBoost boost = owner.Boost;
            PlayerStats stats = player.Stats;
            int count = Mathf.Max(1, weapon.Projectiles + boost.Projectiles + stats.ExtraProjectiles);
            float damage = weapon.Damage * boost.Damage * stats.DamageMultiplier;
            // Rain: Fire weapons hit softer (GDD: Weather system, Rain).
            if (weather != null && weapon.Element == WeaponElement.Fire) damage *= weather.FireDamage;
            float speed = weapon.ProjectileSpeed * stats.ProjectileSpeedMultiplier;
            int pierce = weapon.Pierce + boost.Pierce + stats.ExtraPierce;
            // Area (the Ashwitch, Breadth) grows only what has an area: weapons with no radius stay at 0 (GDD, "Characters").
            float areaBoost = boost.Area * stats.AreaMultiplier;
            float area = weapon.AreaRadius * areaBoost;
            float lifetime = weapon.ProjectileLifetime * boost.Duration;
            Vector2 origin = player.Position;
            float baseAngle;

            switch (weapon.Pattern)
            {
                case WeaponPattern.AimedAtNearest:
                    Enemy target = enemies.FindNearest(origin, weapon.TargetRange);
                    if (target == null) return false;
                    baseAngle = GroundPlane.Angle(target.Position - origin) + turn;
                    Volley(weapon, origin, baseAngle, weapon.SpreadDegrees, count, speed, damage, pierce, area, lifetime);
                    break;
                case WeaponPattern.Facing:
                    baseAngle = GroundPlane.Angle(player.Facing) + turn;
                    Volley(weapon, origin, baseAngle, weapon.SpreadDegrees, count, speed, damage, pierce, area, lifetime);
                    break;
                case WeaponPattern.Radial:
                    baseAngle = radialSpin + turn;
                    Volley(weapon, origin, baseAngle, 360f - 360f / count, count, speed, damage, pierce, area, lifetime);
                    break;
                case WeaponPattern.Orbit:
                    baseAngle = radialSpin + turn;
                    for (int i = 0; i < count; i++)
                    {
                        if (!projectiles.LaunchOrbit(weapon, baseAngle + 360f * i / count, speed, damage, pierce, lifetime)) break;
                    }
                    break;
                case WeaponPattern.Strike:
                    if (!PickTargets(origin, weapon.TargetRange, count)) return false;
                    baseAngle = 0f;
                    for (int i = 0; i < picked.Count; i++)
                    {
                        Vector2 at = picked[i].Position;
                        int hit = enemies.DamageInRadius(at, area, damage, weapon.SlowTo, weapon.SlowSeconds);
                        if (hit > 0 && weapon.HealPerHit > 0f) player.Heal(hit * weapon.HealPerHit);
                        OnStrike?.Invoke(weapon, at);
                    }
                    break;
                case WeaponPattern.Sweep:
                    baseAngle = GroundPlane.Angle(player.Facing) + turn;
                    // Extra projectiles add sweeps evenly round the player: a second one swings behind.
                    for (int i = 0; i < count; i++) Sweep(baseAngle + 360f * i / count, weapon, origin, damage, areaBoost);
                    break;
                case WeaponPattern.Aura:
                    baseAngle = 0f;
                    float interval = weapon.Cooldown * boost.Cooldown * stats.CooldownMultiplier;
                    if (!zones.Refresh(weapon, damage, interval, area))
                        zones.Spawn(weapon, origin, true, damage, interval, float.PositiveInfinity, area);
                    break;
                default: // Cloud
                    if (!PickTargets(origin, weapon.TargetRange, count)) return false;
                    baseAngle = 0f;
                    float duration = weapon.ZoneDuration * boost.Duration;
                    for (int i = 0; i < picked.Count; i++)
                    {
                        if (!zones.Spawn(weapon, picked[i].Position, false, damage, weapon.ZoneTickInterval, duration, area)) break;
                    }
                    break;
            }
            OnFired?.Invoke(weapon, origin, baseAngle);
            return true;
        }

        private void Volley(WeaponDefinition weapon, Vector2 origin, float baseAngle, float spread, int count, float speed,
            float damage, int pierce, float area, float lifetime)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 direction = GroundPlane.Direction(baseAngle + WeaponMath.FanOffset(i, count, spread));
                if (!projectiles.Launch(weapon, origin, direction * speed, damage, pierce, area, lifetime)) break;
            }
        }

        // A swing's reach grows with the weapon's area boost.
        private void Sweep(float facing, WeaponDefinition weapon, Vector2 origin, float damage, float areaBoost)
        {
            float range = weapon.TargetRange * areaBoost;
            enemies.QueryNear(origin, range + enemies.MaxRadius, candidates);
            int hit = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                Enemy e = candidates[i];
                if (!e.Alive) continue;
                if (!WeaponMath.InArc(origin, facing, weapon.SpreadDegrees, range, e.Position, e.Radius)) continue;
                if (weapon.Slows) enemies.Slow(e, weapon.SlowTo, weapon.SlowSeconds);
                enemies.Damage(e, damage, origin);
                hit++;
            }
            if (hit > 0 && weapon.HealPerHit > 0f) player.Heal(hit * weapon.HealPerHit);
        }

        /// <summary>Fills <see cref="picked"/> with up to <paramref name="count"/> different random living enemies within range. False if none.</summary>
        private bool PickTargets(Vector2 origin, float range, int count)
        {
            picked.Clear();
            enemies.QueryNear(origin, range, candidates);
            float rangeSq = range * range;
            for (int i = candidates.Count - 1; i >= 0; i--)
            {
                Enemy e = candidates[i];
                if (!e.Alive || (e.Position - origin).sqrMagnitude > rangeSq) candidates.RemoveAt(i);
            }
            // A partial shuffle: the first picks are a fair random draw, from the run's seeded random.
            for (int i = 0; i < count && i < candidates.Count; i++)
            {
                int j = i + session.Random.Next(candidates.Count - i);
                (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
                picked.Add(candidates[i]);
            }
            return picked.Count > 0;
        }
    }
}
