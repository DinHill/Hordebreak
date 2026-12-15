using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>
    /// The game's own sounds (those no weapon, monster or chest carries), the voice budget, the XP gem's rising pitch,
    /// the lobby and boss music and when a stage's music layers come in (a slot left empty plays nothing). Shared by every
    /// stage's RunConfig.
    /// Design: GDD, "Audio".
    /// </summary>
    [CreateAssetMenu(menuName = "Hordebreak/Audio Config", fileName = "AudioConfig")]
    public sealed class AudioConfig : ScriptableObject
    {
        [Tooltip("Sound effects playing at once; the pool is made before play. Past it, the oldest is cut.")]
        [SerializeField, Min(4)] private int voices = 32;

        [Header("Hero")]
        [SerializeField] private SfxCue playerHurt = new SfxCue();
        [SerializeField] private SfxCue playerDeath = new SfxCue();
        [SerializeField] private SfxCue levelUp = new SfxCue();
        [SerializeField] private SfxCue cardPick = new SfxCue();

        [Header("Pickups")]
        [SerializeField] private SfxCue gemPickup = new SfxCue();
        [Tooltip("A gem worth this much XP or more plays the big gem sound.")]
        [SerializeField, Min(1)] private int bigGemValue = 10;
        [SerializeField] private SfxCue gemBig = new SfxCue();
        [Tooltip("Each gem picked up soon after the last plays this much higher (in semitones), up to the cap.")]
        [SerializeField, Min(0f)] private float gemStreakStep = 0.5f;
        [SerializeField, Min(0f)] private float gemStreakMax = 12f;
        [Tooltip("Seconds without a gem before the pitch drops back.")]
        [SerializeField, Min(0.05f)] private float gemStreakReset = 0.6f;
        [SerializeField] private SfxCue goldPickup = new SfxCue();
        [SerializeField] private SfxCue healPickup = new SfxCue();

        [Header("Bosses")]
        [SerializeField] private SfxCue bossWarning = new SfxCue();
        [SerializeField] private SfxCue bossDeath = new SfxCue();

        [Header("Run")]
        [SerializeField] private SfxCue runWin = new SfxCue();
        [SerializeField] private SfxCue runLose = new SfxCue();
        [SerializeField] private SfxCue gateEnter = new SfxCue();

        [Header("Interface")]
        [SerializeField] private SfxCue uiHover = new SfxCue();
        [SerializeField] private SfxCue uiClick = new SfxCue();
        [SerializeField] private SfxCue uiConfirm = new SfxCue();
        [SerializeField] private SfxCue uiBack = new SfxCue();
        [SerializeField] private SfxCue uiPause = new SfxCue();

        [Header("Music (hooks: empty plays nothing)")]
        [SerializeField] private AudioClip lobbyMusic;
        [SerializeField] private AudioClip stageMusic;
        [SerializeField] private AudioClip bossMusic;
        [Tooltip("Seconds to cross-fade between tracks.")]
        [SerializeField, Min(0f)] private float musicFade = 1.5f;
        [Tooltip("A stage's drum stem fades in from this point in the run, in seconds (each stage's StageDefinition holds its stems).")]
        [SerializeField, Min(0f)] private float drumsFrom = 180f;
        [Tooltip("A stage's full stem fades in from this point in the run, in seconds.")]
        [SerializeField, Min(0f)] private float fullFrom = 480f;
        [Tooltip("Seconds a stage's later layer takes to rise to full volume.")]
        [SerializeField, Min(0f)] private float layerFade = 8f;

        public int Voices => voices;
        public SfxCue PlayerHurt => playerHurt;
        public SfxCue PlayerDeath => playerDeath;
        public SfxCue LevelUp => levelUp;
        public SfxCue CardPick => cardPick;
        public SfxCue GemPickup => gemPickup;
        public int BigGemValue => bigGemValue;
        public SfxCue GemBig => gemBig;
        public float GemStreakStep => gemStreakStep;
        public float GemStreakMax => gemStreakMax;
        public float GemStreakReset => gemStreakReset;
        public SfxCue GoldPickup => goldPickup;
        public SfxCue HealPickup => healPickup;
        public SfxCue BossWarning => bossWarning;
        public SfxCue BossDeath => bossDeath;
        public SfxCue RunWin => runWin;
        public SfxCue RunLose => runLose;
        public SfxCue GateEnter => gateEnter;
        public SfxCue UiHover => uiHover;
        public SfxCue UiClick => uiClick;
        public SfxCue UiConfirm => uiConfirm;
        public SfxCue UiBack => uiBack;
        public SfxCue UiPause => uiPause;
        public AudioClip LobbyMusic => lobbyMusic;
        public AudioClip StageMusic => stageMusic;
        public AudioClip BossMusic => bossMusic;
        public float MusicFade => musicFade;
        public float DrumsFrom => drumsFrom;
        public float FullFrom => fullFrom;
        public float LayerFade => layerFade;
    }
}
