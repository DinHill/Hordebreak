using System.Collections.Generic;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>
    /// Everything one run is made of, in one asset: the player, the waves, the XP curve, the starting
    /// weapon and the upgrade pool. The GameSession holds it and every service reads it from there.
    /// A new stage or character is a new RunConfig; the lobby has one too (endless, no waves, no pause).
    /// </summary>
    [CreateAssetMenu(menuName = "Hordebreak/Run Config", fileName = "RunConfig")]
    public sealed class RunConfig : ScriptableObject
    {
        [Tooltip("Seconds to survive to win. 0 = endless.")]
        [SerializeField, Min(0f)] private float runDuration = 600f;
        [Tooltip("Half the width of the square arena the player stays inside.")]
        [SerializeField, Min(5f)] private float arenaHalfSize = 150f;
        [Tooltip("Random seed. 0 = a new seed every run.")]
        [SerializeField] private int randomSeed;
        [Tooltip("Projectiles alive at once; the pool is filled before play.")]
        [SerializeField, Min(1)] private int maxProjectiles = 500;
        [Tooltip("Damaging areas (auras, clouds) alive at once; the pool is filled before play.")]
        [SerializeField, Min(1)] private int maxZones = 64;
        [Tooltip("Esc pauses the run. Off in the lobby, where there is nothing to pause.")]
        [SerializeField] private bool allowPause = true;

        [SerializeField] private PlayerConfig player;
        [SerializeField] private WaveConfig waves;
        [SerializeField] private ProgressionConfig progression;
        [SerializeField] private PickupConfig pickups;
        [SerializeField] private VfxConfig vfx;
        [SerializeField] private MapConfig map;
        [Tooltip("The stage's hazards (water, cliffs, ash, ice). Empty: plain ground.")]
        [SerializeField] private TerrainConfig terrain;
        [Tooltip("Chests dropped by elites and bosses. Empty: no chests (the lobby).")]
        [SerializeField] private ChestConfig chests;
        [Tooltip("The game's own sounds and music hooks, shared by every stage.")]
        [SerializeField] private AudioConfig audio;
        [Tooltip("Break the horde: the Break meter, its burst and slow time. Empty: no Break meter (the lobby).")]
        [SerializeField] private BreakConfig breakConfig;
        [Tooltip("The Weather system: the run's one weather and its events. Empty: no weather (the lobby).")]
        [SerializeField] private WeatherConfig weatherConfig;
        [Tooltip("Graveyard keepers: three deals a run, each a trial. Empty: no keepers (the lobby).")]
        [SerializeField] private KeeperConfig keeperConfig;
        [Tooltip("Dawn and endless mode: the harvest, the loops and the Sexton. Empty: the run is won at its length (the lobby).")]
        [SerializeField] private EndlessConfig endless;
        [Tooltip("Breakable lanterns with floor food, gold and the Vacuum. Empty: no lanterns (the lobby).")]
        [SerializeField] private LanternConfig lanterns;
        [Tooltip("The stage's lantern (lamp post, brazier or torch): a stationary enemy with 1 health and the Prop behaviour.")]
        [SerializeField] private EnemyDefinition lanternEnemy;
        [Tooltip("The soft shadow under the player and every enemy.")]
        [SerializeField] private SpriteSheet shadow;
        [SerializeField] private WeaponDefinition startingWeapon;
        [SerializeField] private List<UpgradeDefinition> upgrades = new List<UpgradeDefinition>();

        public float RunDuration => runDuration;
        public float ArenaHalfSize => arenaHalfSize;
        public int RandomSeed => randomSeed;
        public int MaxProjectiles => maxProjectiles;
        public int MaxZones => maxZones;
        public bool AllowPause => allowPause;
        public PlayerConfig Player => player;
        public WaveConfig Waves => waves;
        public ProgressionConfig Progression => progression;
        public PickupConfig Pickups => pickups;
        public VfxConfig Vfx => vfx;
        public MapConfig Map => map;
        public TerrainConfig Terrain => terrain;
        public ChestConfig Chests => chests;
        public AudioConfig Audio => audio;
        public BreakConfig Break => breakConfig;
        public WeatherConfig Weather => weatherConfig;
        public KeeperConfig Keepers => keeperConfig;
        public EndlessConfig Endless => endless;
        public LanternConfig Lanterns => lanterns;
        public EnemyDefinition LanternEnemy => lanternEnemy;
        public SpriteSheet Shadow => shadow;
        public WeaponDefinition StartingWeapon => startingWeapon;
        public IReadOnlyList<UpgradeDefinition> Upgrades => upgrades;
    }
}
