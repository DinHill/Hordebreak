using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// Draws many copies of one <see cref="SpriteSheet"/>, each on its own frame, with GPU instancing and no GameObjects.
    /// Each copy's frame and hit flash ride in its matrix (see <see cref="SpriteFrames.Pack"/>), so one draw call shows a
    /// whole horde mid-animation. Positions snap to the art pixel grid. Whether a copy stands up facing the camera or lies
    /// flat on the ground is the sheet's (its material's) call; the depth buffer sorts the standing ones. Allocates only in
    /// the constructor. Single-thread only.
    /// <code>
    /// batch.Clear();
    /// foreach (Enemy e in enemies) batch.Add(e.Position, PixelGrid.ActorLayer, frame, flipX, flash);
    /// batch.Draw();
    /// </code>
    /// </summary>
    public sealed class SpriteBatch
    {
        private static readonly int BillboardProperty = Shader.PropertyToID("_Billboard");

        private readonly InstancedBatch batch;

        public SpriteSheet Sheet { get; }
        public int Count => batch.Count;

        /// <summary>
        /// Whether the sheet's material stands its copies up facing the camera (bodies, effects) rather than laying them
        /// flat on the ground: an upright copy's angle is a roll on screen, a flat one's a turn on the ground.
        /// </summary>
        public bool Upright { get; }

        public SpriteBatch(SpriteSheet sheet, int capacity)
        {
            Sheet = sheet;
            batch = new InstancedBatch(sheet != null ? sheet.Mesh : null, sheet != null ? sheet.Material : null, capacity);
            Upright = sheet != null && sheet.Material != null && sheet.Material.HasFloat(BillboardProperty)
                && sheet.Material.GetFloat(BillboardProperty) > 0.5f;
            if (sheet != null && (sheet.Mesh == null || sheet.Material == null))
                Debug.LogWarning($"[Hordebreak] Sprite sheet {sheet.name} has no mesh or material. Run Tools > Hordebreak > Build Survivor Content.", sheet);
        }

        /// <summary>Draws these sprites as an effect, faded by the effect opacity option (see <see cref="InstancedBatch.MarkAsEffect"/>).</summary>
        public void MarkAsEffect() => batch.MarkAsEffect();

        /// <summary>Draws this batch as a threat (see <see cref="InstancedBatch.MarkAsThreat"/>).</summary>
        public void MarkAsThreat() => batch.MarkAsThreat();

        public void Clear() => batch.Clear();

        /// <summary>
        /// Adds one copy standing at <paramref name="ground"/> (x, z) at draw height <paramref name="height"/>.
        /// <paramref name="angleDegrees"/> turns it counter-clockwise seen from above (0 = facing +x).
        /// <paramref name="scale"/> multiplies the art pixel size; whole numbers keep pixels square. <paramref name="stretch"/>
        /// lengthens a flat copy along its up (art drawn in perspective; see <see cref="Hordebreak.Core.CameraRig.ViewStretch"/>).
        /// </summary>
        public void Add(Vector2 ground, float height, int frame, bool flipX = false, bool flash = false, float angleDegrees = 0f,
            float scale = 1f, float stretch = 1f)
        {
            batch.Add(Matrix(ground, height, frame, flipX, flash, angleDegrees, scale, stretch));
        }

        /// <summary>
        /// The instance matrix <see cref="Add"/> draws with: for callers that keep their own copies (static decor).
        /// <code>set.Add(chunk, SpriteBatch.Matrix(at, PixelGrid.ActorLayer, 0, flipX: true));</code>
        /// </summary>
        public static Matrix4x4 Matrix(Vector2 ground, float height, int frame, bool flipX = false, bool flash = false, float angleDegrees = 0f,
            float scale = 1f, float stretch = 1f)
        {
            Vector2 p = PixelGrid.Snap(ground);
            Quaternion rotation = angleDegrees == 0f ? Quaternion.identity : Quaternion.Euler(0f, -angleDegrees, 0f);
            var size = new Vector3(flipX ? -scale : scale, SpriteFrames.Pack(frame, flash), scale * stretch);
            return Matrix4x4.TRS(new Vector3(p.x, height, p.y), rotation, size);
        }

        public void Draw() => batch.Draw();
    }
}
