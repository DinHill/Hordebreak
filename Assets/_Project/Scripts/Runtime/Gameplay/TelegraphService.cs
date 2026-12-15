using System;
using System.Collections.Generic;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// Attacks shown on the ground before they land: a circle that strikes when its delay runs out (a boss slam, a death
    /// burst, a falling bone, optionally with a voxel model dropping onto it; an ash storm's ember, which streaks in
    /// from the smoke trailing cinders), and a line that only warns (a boss charge).
    /// A hero who walks out of a circle in time takes nothing (GDD: every boss attack is telegraphed for at least 0.8 s,
    /// and a player who moves away takes no damage). Fixed pools, filled before play.
    /// <code>telegraphs.Strike(boss.Position, attack.Radius, attack.Windup, attack.Damage, attack.LandVfx, attack.LandSfx);</code>
    /// </summary>
    public sealed class TelegraphService : MonoBehaviour, IGameService, ITickService
    {
        private const int MaxStrikes = 96;
        private const int MaxLines = 16;
        /// <summary>A falling model starts this high and drops in the last part of the delay.</summary>
        private const float FallHeight = 7f;
        private const float FallSeconds = 0.45f;

        /// <summary>The run log's names for a landed mark: an ash storm ember or a boss attack.</summary>
        private const string EmberSource = "Falling ember", BossSource = "Boss attack";

        private struct Mark
        {
            public Vector2 Position;
            public float Radius, Delay, Age, Damage, EnemyDamage;
            public bool HurtsEnemies, Ember;
            public string Source;
            public VfxCue Land;
            public SfxCue Sound;
            public VoxelModel Fall;
        }

        private struct Line
        {
            public Vector2 From, Direction;
            public float Length, HalfWidth, Seconds, Age;
        }

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartTelegraphs;
        [SerializeField] private int tickPriority = ServicePriorities.TickTelegraphs;

        private GameSession session;
        private PlayerService player;
        private EnemyService enemies;
        private VfxService vfx;
        private CameraFollow cameraFollow;
        private WeatherConfig weather;
        private InstancedBatch emberFalls, emberTrail;
        private readonly Mark[] strikes = new Mark[MaxStrikes];
        private readonly Line[] lines = new Line[MaxLines];
        private int strikeCount, lineCount;
        private SpriteBatch circles, bars, embers;
        private readonly Dictionary<VoxelModel, InstancedBatch> falls = new Dictionary<VoxelModel, InstancedBatch>();
        private readonly List<InstancedBatch> fallList = new List<InstancedBatch>();
        private float clock;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;
        public int ActiveCount => strikeCount + lineCount;

        /// <summary>Testing only (the Editor autopilot): how many ground marks are waiting to land.</summary>
        public int StrikeCount => strikeCount;

        /// <summary>Testing only: mark <paramref name="index"/>'s centre (x, y) and radius (z). Example: <c>Vector3 m = telegraphs.StrikeAt(0);</c></summary>
        public Vector3 StrikeAt(int index) => new Vector3(strikes[index].Position.x, strikes[index].Position.y, strikes[index].Radius);

        /// <summary>Testing only: how many charge lines are showing.</summary>
        public int LineCount => lineCount;

        /// <summary>Testing only: charge line <paramref name="index"/>, from its start along its unit direction.</summary>
        public void LineAt(int index, out Vector2 from, out Vector2 direction, out float length, out float halfWidth)
        {
            from = lines[index].From;
            direction = lines[index].Direction;
            length = lines[index].Length;
            halfWidth = lines[index].HalfWidth;
        }

        /// <summary>Raised when a strike lands, with its sound (may be empty) and where.</summary>
        public event Action<SfxCue, Vector2> OnLanded;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            player = services.Get<PlayerService>();
            services.TryGet(out enemies);
            services.TryGet(out vfx);
            services.TryGet(out cameraFollow);
            strikeCount = lineCount = 0;
            clock = 0f;
            VfxConfig config = session.Config.Vfx;
            circles = config != null && config.Telegraph != null ? new SpriteBatch(config.Telegraph, MaxStrikes) : null;
            bars = config != null && config.TelegraphLine != null ? new SpriteBatch(config.TelegraphLine, MaxLines) : null;
            weather = session.Config.Weather;
            embers = weather != null && weather.EmberMark != null ? new SpriteBatch(weather.EmberMark, MaxStrikes) : null;
            circles?.MarkAsThreat();
            bars?.MarkAsThreat();
            embers?.MarkAsThreat();
            VoxelModel fall = weather != null ? weather.EmberFallModel : null;
            emberFalls = fall != null ? new InstancedBatch(fall.Mesh, fall.Material, MaxStrikes) : null;
            VoxelModel cinder = weather != null ? weather.EmberTrailModel : null;
            emberTrail = cinder != null && weather.EmberTrailPieces > 0
                ? new InstancedBatch(cinder.Mesh, cinder.Material, MaxStrikes * weather.EmberTrailPieces)
                : null;
            foreach (EnemyDefinition enemy in RunEnemies.All(session.Config))
                foreach (BossAttack attack in enemy.Attacks) RegisterFall(attack?.FallModel);
            if (session.Config.Terrain != null) RegisterFall(session.Config.Terrain.BoneFall?.FallModel);
        }

        /// <summary>
        /// Marks a circle of <paramref name="radius"/> at <paramref name="at"/>; after <paramref name="delay"/> seconds it
        /// hurts the hero if inside (and the horde too when <paramref name="hurtsEnemies"/>), plays <paramref name="land"/>
        /// and raises <see cref="OnLanded"/>. <paramref name="fall"/> drops onto it as it lands. <paramref name="source"/> names
        /// what hurt the hero, for the run log ("Boss attack" when null). False when the pool is full.
        /// </summary>
        public bool Strike(Vector2 at, float radius, float delay, float damage, VfxCue land, SfxCue sound, VoxelModel fall = null,
            bool hurtsEnemies = false, string source = null)
        {
            if (strikeCount >= MaxStrikes || radius <= 0f) return false;
            strikes[strikeCount++] = new Mark
            {
                Position = at, Radius = radius, Delay = Mathf.Max(0.05f, delay), Age = 0f, Damage = damage, EnemyDamage = damage,
                HurtsEnemies = hurtsEnemies, Land = land, Sound = sound, Fall = fall, Source = source,
            };
            return true;
        }

        /// <summary>
        /// An ash storm's ember (GDD: "Weather system", Ash storm): a gold mark, unlike a boss's warning, at
        /// <paramref name="at"/>; for the last part of its <paramref name="delay"/> the burning coal streaks down onto it
        /// out of the smoke, then burns the hero for <paramref name="heroDamage"/> and every enemy inside for
        /// <paramref name="enemyDamage"/>. False when the pool is full.
        /// <code>telegraphs.Ember(spot, ash.EmberRadius, ash.EmberWarning, ash.EmberHeroDamage, ash.EmberEnemyDamage, land, sound);</code>
        /// </summary>
        public bool Ember(Vector2 at, float radius, float delay, float heroDamage, float enemyDamage, VfxCue land, SfxCue sound)
        {
            if (!Strike(at, radius, delay, heroDamage, land, sound, null, enemyDamage > 0f)) return false;
            ref Mark mark = ref strikes[strikeCount - 1];
            mark.EnemyDamage = enemyDamage;
            mark.Ember = true;
            return true;
        }

        /// <summary>
        /// A Rain attack: marks <see cref="BossAttack.Count"/> spots, the first under the hero and the rest at random within
        /// its range of <paramref name="around"/>, each struck after its windup with its fall model dropping onto it.
        /// </summary>
        public void Rain(BossAttack attack, Vector2 around, System.Random random, string source = null)
        {
            if (attack == null || random == null) return;
            for (int i = 0; i < attack.Count; i++)
            {
                Vector2 at = around;
                if (i > 0)
                {
                    float angle = (float)(random.NextDouble() * 360.0);
                    float distance = attack.Range * Mathf.Sqrt((float)random.NextDouble());
                    at += GroundPlane.Direction(angle) * distance;
                }
                // A short stagger, so a rain lands as a patter instead of one thud.
                Strike(at, attack.Radius, attack.Windup + i * 0.12f, attack.Damage, attack.LandVfx, attack.LandSfx, attack.FallModel,
                    false, source);
            }
        }

        /// <summary>Shows a warning line from <paramref name="from"/> along <paramref name="direction"/> for <paramref name="seconds"/>.</summary>
        public bool Warn(Vector2 from, Vector2 direction, float length, float halfWidth, float seconds)
        {
            if (lineCount >= MaxLines || direction.sqrMagnitude < 1e-8f) return false;
            lines[lineCount++] = new Line { From = from, Direction = direction.normalized, Length = length, HalfWidth = halfWidth, Seconds = seconds };
            return true;
        }

        /// <summary>Drops every mark (the run ends, a boss dies mid-windup).</summary>
        public void Clear() => strikeCount = lineCount = 0;

        public void Tick(float deltaTime)
        {
            if (session.IsRunning) Simulate(deltaTime);
            Render();
        }

        private void Simulate(float deltaTime)
        {
            clock += deltaTime;
            for (int i = strikeCount - 1; i >= 0; i--)
            {
                ref Mark s = ref strikes[i];
                s.Age += deltaTime;
                if (s.Age < s.Delay) continue;
                float reach = s.Radius + player.Radius;
                if ((player.Position - s.Position).sqrMagnitude <= reach * reach) player.TakeDamage(s.Damage, s.Ember ? EmberSource : s.Source ?? BossSource);
                if (s.HurtsEnemies && enemies != null) enemies.DamageInRadius(s.Position, s.Radius, s.EnemyDamage);
                vfx?.Play(s.Land, s.Position, 0f);
                OnLanded?.Invoke(s.Sound, s.Position);
                strikes[i] = strikes[--strikeCount];
            }
            for (int i = lineCount - 1; i >= 0; i--)
            {
                lines[i].Age += deltaTime;
                if (lines[i].Age >= lines[i].Seconds) lines[i] = lines[--lineCount];
            }
        }

        private void Render()
        {
            circles?.Clear();
            bars?.Clear();
            embers?.Clear();
            emberFalls?.Clear();
            emberTrail?.Clear();
            Vector2 slant = EmberSlant();
            for (int i = 0; i < fallList.Count; i++) fallList[i].Clear();

            for (int i = 0; i < strikeCount; i++)
            {
                ref Mark s = ref strikes[i];
                SpriteBatch marks = s.Ember && embers != null ? embers : circles;
                if (marks != null)
                {
                    float scale = WeaponMath.ScaleToRadius(s.Radius, marks.Sheet.WorldWidth);
                    marks.Add(s.Position, PixelGrid.LightLayer, marks.Sheet.FrameAt(clock), false, false, 0f, scale);
                }
                if (s.Ember) AddEmberFall(in s, i, slant);
                if (s.Fall != null && falls.TryGetValue(s.Fall, out InstancedBatch fall))
                {
                    float left = s.Delay - s.Age;
                    if (left <= FallSeconds)
                    {
                        float t = 1f - left / FallSeconds;
                        float height = FallHeight * (1f - t * t);
                        fall.Add(Matrix4x4.TRS(GroundPlane.ToWorld(s.Position, height), Quaternion.Euler(t * 90f, i * 37f, 0f), Vector3.one));
                    }
                }
            }

            if (bars != null)
            {
                float width = bars.Sheet.WorldWidth;
                float height = bars.Sheet.FrameHeight / (float)PixelGrid.PixelsPerUnit;
                for (int i = 0; i < lineCount; i++)
                {
                    ref Line l = ref lines[i];
                    float scale = l.Length / Mathf.Max(0.01f, width);
                    float stretch = l.HalfWidth * 2f / Mathf.Max(0.01f, height) / scale;
                    bars.Add(l.From, PixelGrid.LightLayer, bars.Sheet.FrameAt(clock), false, false, GroundPlane.Angle(l.Direction), scale, stretch);
                }
            }

            circles?.Draw();
            embers?.Draw();
            bars?.Draw();
            emberFalls?.Draw();
            emberTrail?.Draw();
            for (int i = 0; i < fallList.Count; i++) fallList[i].Draw();
        }

        // The ground offset an ember starts at, per unit of its path still to fall: it comes in from the screen's left, so
        // it streaks across the view instead of hiding behind its own tail.
        private Vector2 EmberSlant()
        {
            if (weather == null) return Vector2.zero;
            Vector2 right = Vector2.right;
            if (cameraFollow != null && cameraFollow.View != null)
            {
                Vector3 r = cameraFollow.View.transform.right;
                var flat = new Vector2(r.x, r.z);
                if (flat.sqrMagnitude > 1e-6f) right = flat.normalized;
            }
            return -right * weather.EmberFallSlant;
        }

        // The falling ember over its mark (WeatherEffects.EmberFall places it on its path), nose down its fall and
        // tumbling, and its cinders at the points it passed a moment ago, smaller the older they are.
        private void AddEmberFall(in Mark s, int index, Vector2 slant)
        {
            if (emberFalls == null) return;
            float fallSeconds = weather.EmberFallSeconds, height = weather.EmberFallHeight, left = s.Delay - s.Age;
            if (!WeatherEffects.EmberFall(left, fallSeconds, out float along)) return;
            Vector3 start = GroundPlane.ToWorld(s.Position + slant, height);
            Vector3 end = GroundPlane.ToWorld(s.Position, 0f);
            Vector3 heading = end - start;
            if (heading.sqrMagnitude < 1e-6f) heading = Vector3.down;
            Quaternion roll = Quaternion.AngleAxis(s.Age * weather.EmberFallSpin + index * 47f, Vector3.forward);
            Quaternion turn = Quaternion.LookRotation(heading.normalized) * roll;
            emberFalls.Add(Matrix4x4.TRS(Vector3.Lerp(end, start, along), turn, Vector3.one * weather.EmberFallScale));

            if (emberTrail == null) return;
            int pieces = weather.EmberTrailPieces;
            for (int k = 1; k <= pieces; k++)
            {
                if (!WeatherEffects.EmberFall(left + k * weather.EmberTrailGap, fallSeconds, out float behind)) break;
                float size = weather.EmberFallScale * (1f - k / (pieces + 1f));
                Quaternion spin = Quaternion.Euler(k * 61f + s.Age * 300f, k * 97f, 0f);
                emberTrail.Add(Matrix4x4.TRS(Vector3.Lerp(end, start, behind), spin, Vector3.one * size));
            }
        }

        private void RegisterFall(VoxelModel model)
        {
            if (model == null || falls.ContainsKey(model)) return;
            var batch = new InstancedBatch(model.Mesh, model.Material, MaxStrikes, model.CastsShadow);
            falls.Add(model, batch);
            fallList.Add(batch);
        }
    }
}
