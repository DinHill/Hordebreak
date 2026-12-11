using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>
    /// One 3D voxel prop (a tree, a grave, a ruin): its mesh, standing on y = 0 and centred, and the shared Voxel material.
    /// Made by Tools > Hordebreak > Build Survivor Content from the slice strips tools/voxelart/build.py writes into
    /// Art/Voxel (the sprite-stacking skill's format); edit the art there, not here. Drawn instanced by MapDecorService,
    /// or on a landmark's MeshRenderer.
    /// <code>
    /// batch.Add(Matrix4x4.TRS(GroundPlane.ToWorld(at, 0f), Quaternion.Euler(0f, yaw, 0f), Vector3.one)); // model.Mesh, model.Material
    /// </code>
    /// </summary>
    [CreateAssetMenu(menuName = "Hordebreak/Voxel Model", fileName = "VoxelModel")]
    public sealed class VoxelModel : ScriptableObject
    {
        [Tooltip("The meshed voxels (a sub-asset).")]
        [SerializeField] private Mesh mesh;
        [Tooltip("A Hordebreak/Voxel material: the still one, or one that sways (grass), flickers (flames) or drifts (fireflies).")]
        [SerializeField] private Material material;
        [Tooltip("Casts the moon's shadow. Off for ground cover, ground pieces and lights: too small to matter, or glowing.")]
        [SerializeField] private bool castsShadow = true;
        [Tooltip("World units from the centre to the furthest corner of the footprint.")]
        [SerializeField, Min(0f)] private float footprintRadius = 0.5f;
        [Tooltip("World units from the ground to the top.")]
        [SerializeField, Min(0f)] private float height = 1f;
        [Tooltip("Where the art came from.")]
        [SerializeField] private string source = "";

        public Mesh Mesh => mesh;
        public Material Material => material;
        public bool CastsShadow => castsShadow;
        public float FootprintRadius => footprintRadius;
        public float Height => height;
        public string Source => source;
    }
}
