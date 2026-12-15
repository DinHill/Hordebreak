using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>
    /// Break the horde's tuning (GDD: "Break the horde"; numbers: balance sheet, Break tab): how kills fill the Break
    /// meter, how it drains, what the burst does and how long and how slow the slow time is, plus its effect and sounds.
    /// A run without one (the lobby) has no Break meter.
    /// </summary>
    [CreateAssetMenu(menuName = "Hordebreak/Break Config", fileName = "BreakConfig")]
    public sealed class BreakConfig : ScriptableObject
    {
        [Header("Meter")]
        [Tooltip("Points needed to fill the meter at 0:00.")]
        [SerializeField, Min(1f)] private float basePoints = 30f;
        [Tooltip("Points added to that for each minute of the run clock, so a Break takes about as long at any minute.")]
        [SerializeField, Min(0f)] private float pointsPerMinute = 35f;
        [Tooltip("Points for an ordinary kill.")]
        [SerializeField, Min(0f)] private float killPoints = 1f;
        [Tooltip("Points for an elite kill. A boss kill fills the meter.")]
        [SerializeField, Min(0f)] private float elitePoints = 10f;
        [Tooltip("Seconds without a kill before the meter drains.")]
        [SerializeField, Min(0f)] private float drainDelay = 3f;
        [Tooltip("Share of a full meter lost each second while draining. A full meter never drains.")]
        [SerializeField, Range(0f, 1f)] private float drainPerSecond = 0.06f;

        [Header("Burst")]
        [Tooltip("Ordinary enemies within this many units of the hero die.")]
        [SerializeField, Min(1f)] private float burstRadius = 20f;
        [Tooltip("Share of their max health elites and bosses in range lose.")]
        [SerializeField, Range(0f, 1f)] private float bossDamageShare = 0.15f;
        [Tooltip("Units elites and bosses in range are pushed away from the hero.")]
        [SerializeField, Min(0f)] private float knockback = 4f;
        [Tooltip("Seconds the shockwave takes to run out to the burst radius at full game speed; enemies fall as its front reaches them (0.1).")]
        [SerializeField, Min(0f)] private float waveSeconds = 0.5f;

        [Header("Slow time")]
        [Tooltip("Real seconds of play the world runs slow after a burst; the hero takes no damage meanwhile.")]
        [SerializeField, Min(0f)] private float slowDuration = 1.5f;
        [Tooltip("World speed during slow time. The hero moves at full speed.")]
        [SerializeField, Range(0.05f, 1f)] private float slowSpeed = 0.3f;

        [Header("Feedback")]
        [Tooltip("The shockwave at the hero (plays on real time, so slow time does not slow it).")]
        [SerializeField] private VfxCue burstVfx = new VfxCue();
        [Tooltip("Art pixels (1/24 unit) the camera jolts on a burst; the Screen shake option scales it.")]
        [SerializeField, Min(0f)] private float burstShake = 8f;
        [SerializeField] private SfxCue burstSfx = new SfxCue();
        [Tooltip("The shockwave's ring, flat on the ground, scaled to the front each frame (BreakWave art).")]
        [SerializeField] private SpriteSheet waveSheet;
        [Tooltip("Real seconds the HUD's impact frame (speed lines and a white flash) shows; the Hit flashes option scales its flash.")]
        [SerializeField, Min(0f)] private float impactSeconds = 0.35f;
        [Tooltip("The impact frame's white flash at its peak, 0 to 1.")]
        [SerializeField, Range(0f, 1f)] private float impactFlash = 0.35f;
        [Tooltip("Plays once when the meter fills.")]
        [SerializeField] private SfxCue readySfx = new SfxCue();
        [Tooltip("Plays when the Break key is pressed and the meter is not full.")]
        [SerializeField] private SfxCue notReadySfx = new SfxCue();

        public float BasePoints => basePoints;
        public float PointsPerMinute => pointsPerMinute;
        public float KillPoints => killPoints;
        public float ElitePoints => elitePoints;
        public float DrainDelay => drainDelay;
        public float DrainPerSecond => drainPerSecond;
        public float BurstRadius => burstRadius;
        public float BossDamageShare => bossDamageShare;
        public float Knockback => knockback;
        public float WaveSeconds => waveSeconds;
        public SpriteSheet WaveSheet => waveSheet;
        public float ImpactSeconds => impactSeconds;
        public float ImpactFlash => impactFlash;
        public float SlowDuration => slowDuration;
        public float SlowSpeed => slowSpeed;
        public VfxCue BurstVfx => burstVfx;
        public float BurstShake => burstShake;
        public SfxCue BurstSfx => burstSfx;
        public SfxCue ReadySfx => readySfx;
        public SfxCue NotReadySfx => notReadySfx;
    }
}
