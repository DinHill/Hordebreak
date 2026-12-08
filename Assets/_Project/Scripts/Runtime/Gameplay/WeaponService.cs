using System;
using System.Collections.Generic;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// The player's weapons: each fires on its own cooldown, aimed by its <see cref="WeaponPattern"/>,
    /// with the player's stat multipliers applied when it fires. Starts with the run's starting
    /// weapon; level-ups add more. Design: design/game-brief.md, "Weapons".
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

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            player = services.Get<PlayerService>();
            enemies = services.Get<EnemyService>();
            projectiles = services.Get<ProjectileService>();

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
            float spread;
            switch (weapon.Pattern)
            {
                case WeaponPattern.AimedAtNearest:
                    Enemy target = enemies.FindNearest(origin, weapon.TargetRange);
                    if (target == null) return false;
                    baseAngle = GroundPlane.Angle(target.Position - origin);
                    spread = weapon.SpreadDegrees;
                    break;
                case WeaponPattern.Facing:
                    baseAngle = GroundPlane.Angle(player.Facing);
                    spread = weapon.SpreadDegrees;
                    break;
                default: // Radial: evenly around the full circle.
                    baseAngle = radialSpin;
                    spread = 360f - 360f / count;
                    break;
            }

            for (int i = 0; i < count; i++)
            {
                float offset = count == 1 ? 0f : -spread * 0.5f + spread * i / (count - 1);
                Vector2 direction = GroundPlane.Direction(baseAngle + offset);
                if (!projectiles.Launch(weapon, origin, direction * speed, damage, pierce)) break;
            }
            OnFired?.Invoke(weapon, origin, baseAngle);
            return true;
        }
    }
}
