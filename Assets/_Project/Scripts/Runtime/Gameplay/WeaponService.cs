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
    /// sweeps, auras, clouds), with the player's stat multipliers applied when it fires. Starts with the run's
    /// starting weapon; level-ups add more. Design: design/game-brief.md, "Weapons".
    /// </summary>
    public sealed class WeaponService : MonoBehaviour, IGameService, ITickService
    {
        private const float RadialSpinDegreesPerSecond = 45f;

        private sealed class OwnedWeapon
        {
            public WeaponDefinition Definition;
            public float Cooldown;
        }

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartWeapons;
        [SerializeField] private int tickPriority = ServicePriorities.TickWeapons;

        private GameSession session;
        private PlayerService player;
        private EnemyService enemies;
        private ProjectileService projectiles;
        private ZoneService zones;
        private readonly List<Enemy> candidates = new List<Enemy>(128);
        private readonly List<Enemy> picked = new List<Enemy>(16);
        private readonly List<OwnedWeapon> owned = new List<OwnedWeapon>(8);
        private readonly List<WeaponDefinition> ownedDefinitions = new List<WeaponDefinition>(8);
        private float radialSpin;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        public IReadOnlyList<WeaponDefinition> Owned => ownedDefinitions;

        /// <summary>Raised when a weapon is added.</summary>
        public event Action<WeaponDefinition> OnWeaponAdded;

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

            // Make every weapon's projectile batch now, so equipping one mid-run allocates no buffers.
            foreach (UpgradeDefinition upgrade in session.Config.Upgrades)
            {
                if (upgrade != null && upgrade.Kind == UpgradeKind.NewWeapon) projectiles.Register(upgrade.Weapon);
            }
            AddWeapon(session.Config.StartingWeapon);
        }

        public bool Has(WeaponDefinition weapon) => weapon != null && ownedDefinitions.Contains(weapon);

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
                weapon.Cooldown -= deltaTime;
                if (weapon.Cooldown > 0f) continue;
                weapon.Cooldown = Fire(weapon.Definition)
                    ? weapon.Definition.Cooldown * player.Stats.CooldownMultiplier
                    : 0f; // No target: try again next frame.
            }
        }

        private bool Fire(WeaponDefinition weapon)
        {
            PlayerStats stats = player.Stats;
            int count = Mathf.Max(1, weapon.Projectiles + stats.ExtraProjectiles);
            float damage = weapon.Damage * stats.DamageMultiplier;
            float speed = weapon.ProjectileSpeed * stats.ProjectileSpeedMultiplier;
            int pierce = weapon.Pierce + stats.ExtraPierce;
            Vector2 origin = player.Position;
            float baseAngle;

            switch (weapon.Pattern)
            {
                case WeaponPattern.AimedAtNearest:
                    Enemy target = enemies.FindNearest(origin, weapon.TargetRange);
                    if (target == null) return false;
                    baseAngle = GroundPlane.Angle(target.Position - origin);
                    Volley(weapon, origin, baseAngle, weapon.SpreadDegrees, count, speed, damage, pierce);
                    break;
                case WeaponPattern.Facing:
                    baseAngle = GroundPlane.Angle(player.Facing);
                    Volley(weapon, origin, baseAngle, weapon.SpreadDegrees, count, speed, damage, pierce);
                    break;
                case WeaponPattern.Radial:
                    baseAngle = radialSpin;
                    Volley(weapon, origin, baseAngle, 360f - 360f / count, count, speed, damage, pierce);
                    break;
                case WeaponPattern.Orbit:
                    baseAngle = radialSpin;
                    for (int i = 0; i < count; i++)
                    {
                        if (!projectiles.LaunchOrbit(weapon, baseAngle + 360f * i / count, speed, damage, pierce)) break;
                    }
                    break;
                case WeaponPattern.Strike:
                    if (!PickTargets(origin, weapon.TargetRange, count)) return false;
                    baseAngle = 0f;
                    for (int i = 0; i < picked.Count; i++)
                    {
                        Vector2 at = picked[i].Position;
                        enemies.DamageInRadius(at, weapon.AreaRadius, damage);
                        OnStrike?.Invoke(weapon, at);
                    }
                    break;
                case WeaponPattern.Sweep:
                    baseAngle = GroundPlane.Angle(player.Facing);
                    // Extra projectiles add sweeps evenly round the player: a second one swings behind.
                    for (int i = 0; i < count; i++) Sweep(baseAngle + 360f * i / count, weapon, origin, damage);
                    break;
                case WeaponPattern.Aura:
                    baseAngle = 0f;
                    float interval = weapon.Cooldown * stats.CooldownMultiplier;
                    if (!zones.Refresh(weapon, damage, interval))
                        zones.Spawn(weapon, origin, true, damage, interval, float.PositiveInfinity);
                    break;
                default: // Cloud
                    if (!PickTargets(origin, weapon.TargetRange, count)) return false;
                    baseAngle = 0f;
                    for (int i = 0; i < picked.Count; i++)
                    {
                        if (!zones.Spawn(weapon, picked[i].Position, false, damage, weapon.ZoneTickInterval, weapon.ZoneDuration)) break;
                    }
                    break;
            }
            OnFired?.Invoke(weapon, origin, baseAngle);
            return true;
        }

        private void Volley(WeaponDefinition weapon, Vector2 origin, float baseAngle, float spread, int count, float speed, float damage, int pierce)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 direction = GroundPlane.Direction(baseAngle + WeaponMath.FanOffset(i, count, spread));
                if (!projectiles.Launch(weapon, origin, direction * speed, damage, pierce)) break;
            }
        }

        private void Sweep(float facing, WeaponDefinition weapon, Vector2 origin, float damage)
        {
            enemies.QueryNear(origin, weapon.TargetRange + enemies.MaxRadius, candidates);
            for (int i = 0; i < candidates.Count; i++)
            {
                Enemy e = candidates[i];
                if (!e.Alive) continue;
                if (WeaponMath.InArc(origin, facing, weapon.SpreadDegrees, weapon.TargetRange, e.Position, e.Definition.Radius))
                    enemies.Damage(e, damage);
            }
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
