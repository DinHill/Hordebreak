using System;
using System.Collections.Generic;
using Hordebreak.Core;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>The voxel tiles one kind of terrain is drawn with: one tile per cell, picked and turned by the cell.</summary>
    [Serializable]
    public sealed class TerrainLook
    {
        [SerializeField] private TerrainKind kind;
        [Tooltip("Tiles one cell across (tools/voxelart Terrain_*). Each cell picks one and turns it a quarter turn at a time.")]
        [SerializeField] private List<VoxelModel> tiles = new List<VoxelModel>();
        [Tooltip("Edge strips (tools/voxelart Terrain_*Rim), laid along every side of a cell that borders other ground: the " +
                 "ash's glowing rim, the ice's frost, the water's foam. Each strip lies along one edge of its canvas (tools/voxelart rim_strip). Empty: no rim.")]
        [SerializeField] private List<VoxelModel> rims = new List<VoxelModel>();

        public TerrainLook() { }

        public TerrainLook(TerrainKind kind, IEnumerable<VoxelModel> tiles, IEnumerable<VoxelModel> rims = null)
        {
            this.kind = kind;
            this.tiles = new List<VoxelModel>(tiles);
            this.rims = rims != null ? new List<VoxelModel>(rims) : new List<VoxelModel>();
        }

        public TerrainKind Kind => kind;
        public IReadOnlyList<VoxelModel> Tiles => tiles;
        public IReadOnlyList<VoxelModel> Rims => rims;
    }

    /// <summary>
    /// A stage's hazards (GDD, "Stages"): which patches its ground is laid with (<see cref="TerrainLayout"/>), what each
    /// does to the player and the horde, and how each is drawn. A run with no TerrainConfig has plain ground.
    /// Design: the stage recipes' hazard lines; balance sheet, "Stages".
    /// </summary>
    [CreateAssetMenu(menuName = "Hordebreak/Terrain Config", fileName = "TerrainConfig")]
    public sealed class TerrainConfig : ScriptableObject
    {
        [Tooltip("Side of one terrain cell in world units: the grain of every hazard's edge.")]
        [SerializeField, Min(0.25f)] private float cellSize = 1f;
        [SerializeField] private List<TerrainRule> rules = new List<TerrainRule>();

        [Header("Water")]
        [Tooltip("Move speed is multiplied by this in water, for the player and the horde.")]
        [SerializeField, Range(0.1f, 1f)] private float waterSpeedFactor = 0.7f;

        [Header("Ash")]
        [Tooltip("Damage per hit to the player standing in ash; the player's invulnerability after a hit spaces the hits.")]
        [SerializeField, Min(0f)] private float ashPlayerDamage = 5f;
        [Tooltip("Damage per second to every monster standing in ash.")]
        [SerializeField, Min(0f)] private float ashEnemyDamagePerSecond = 8f;

        [Header("Ice")]
        [Tooltip("How fast a body on ice changes its velocity, in units per second per second: low slides more.")]
        [SerializeField, Min(0.1f)] private float iceGrip = 6f;

        [Header("Cliffs")]
        [Tooltip("Cells along one side of the window the horde's path-finding covers round the player.")]
        [SerializeField, Min(16)] private int flowWindowCells = 96;

        [Header("Falling hazard (Ossuary Hills: falling bones)")]
        [Tooltip("Things that fall from above on marked spots round the hero (a Rain attack): bones in the Ossuary Hills.")]
        [SerializeField] private bool fallingHazard;
        [Tooltip("Rain: every cooldown, count spots within range of the hero are marked for the windup, then struck.")]
        [SerializeField] private BossAttack boneFall = new BossAttack(BossAttackKind.Rain, 7f, 1.2f, 1.1f, 8f, 4, range: 7f);
        [Tooltip("Run time (seconds) before the first fall.")]
        [SerializeField, Min(0f)] private float fallingHazardStart = 45f;

        [Header("Look")]
        [SerializeField] private List<TerrainLook> looks = new List<TerrainLook>();

        [Header("Ground life (Version_0.1): effects TerrainFxService plays on the patches")]
        [Tooltip("A ripple ring where a body wades through water.")]
        [SerializeField] private VfxCue wadeVfx;
        [Tooltip("Rain drops ringing on water round the hero while it rains.")]
        [SerializeField] private VfxCue rainRingVfx;
        [Tooltip("Ice chips spraying back from a body sliding on ice (aligned to its slide).")]
        [SerializeField] private VfxCue iceSlideVfx;
        [Tooltip("Flames licking at the feet of whoever stands in ash.")]
        [SerializeField] private VfxCue ashBurnVfx;
        [Tooltip("Embers rising off the ash fields round the hero.")]
        [SerializeField] private VfxCue ashEmberVfx;
        [Tooltip("Seconds between the hero's own wade, slide and burn effects.")]
        [SerializeField, Min(0.05f)] private float stepInterval = 0.28f;
        [Tooltip("Seconds between tries at an ember or a rain ring round the hero; a try lands only on the right ground.")]
        [SerializeField, Min(0.02f)] private float ambientInterval = 0.06f;
        [Tooltip("How far from the hero embers rise and rain rings land, in world units.")]
        [SerializeField, Min(1f)] private float ambientRadius = 10f;

        public float CellSize => cellSize;
        public IReadOnlyList<TerrainRule> Rules => rules;
        public float WaterSpeedFactor => waterSpeedFactor;
        public float AshPlayerDamage => ashPlayerDamage;
        public float AshEnemyDamagePerSecond => ashEnemyDamagePerSecond;
        public float IceGrip => iceGrip;
        public int FlowWindowCells => flowWindowCells;
        public IReadOnlyList<TerrainLook> Looks => looks;
        public bool FallingHazard => fallingHazard && boneFall != null;
        public BossAttack BoneFall => boneFall;
        public float FallingHazardStart => fallingHazardStart;
        public VfxCue WadeVfx => wadeVfx;
        public VfxCue RainRingVfx => rainRingVfx;
        public VfxCue IceSlideVfx => iceSlideVfx;
        public VfxCue AshBurnVfx => ashBurnVfx;
        public VfxCue AshEmberVfx => ashEmberVfx;
        public float StepInterval => stepInterval;
        public float AmbientInterval => ambientInterval;
        public float AmbientRadius => ambientRadius;
    }
}
