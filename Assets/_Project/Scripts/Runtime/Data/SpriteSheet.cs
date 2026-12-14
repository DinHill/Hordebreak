using Hordebreak.Core;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>How a sheet's pixels are blended.</summary>
    public enum SpriteRenderMode
    {
        /// <summary>Hard alpha and depth: bodies and props, sorted by where they stand.</summary>
        Cutout,
        /// <summary>Soft alpha drawn over everything solid: glow, smoke, light and shadows.</summary>
        Blend
    }

    /// <summary>
    /// One pixel art animation: a sheet of frames in a grid (top-left first), the quad it is drawn on and the material
    /// that plays it. Made by Tools > Hordebreak > Build Survivor Content from the .sheet.json files that
    /// tools/pixelart/build.mjs writes; edit the art there, not here.
    /// <code>
    /// int frame = sheet.FrameAt(age);
    /// batch.Add(position, PixelGrid.ActorLayer, frame, flipX: false, flash: false);
    /// </code>
    /// </summary>
    [CreateAssetMenu(menuName = "Hordebreak/Sprite Sheet", fileName = "SpriteSheet")]
    public sealed class SpriteSheet : ScriptableObject
    {
        [SerializeField] private Texture2D texture;
        [Tooltip("PixelSprite material for this sheet (a sub-asset).")]
        [SerializeField] private Material material;
        [Tooltip("A quad on the ground plane, one art pixel per 1/PixelsPerUnit units, with the pivot at the origin (a sub-asset).")]
        [SerializeField] private Mesh mesh;
        [SerializeField, Min(1)] private int frameWidth = 16;
        [SerializeField, Min(1)] private int frameHeight = 16;
        [SerializeField, Min(1)] private int columns = 1;
        [SerializeField, Min(1)] private int rows = 1;
        [SerializeField, Min(1)] private int frameCount = 1;
        [SerializeField, Min(0f)] private float fps = 12f;
        [SerializeField] private bool loop = true;
        [Tooltip("Pixels from the frame's bottom-left to the point that stands on the ground position.")]
        [SerializeField] private Vector2 pivot;
        [SerializeField] private SpriteRenderMode renderMode = SpriteRenderMode.Cutout;
        [Tooltip("Plays by itself from the clock (map props). Otherwise the game picks each frame.")]
        [SerializeField] private bool animateByTime;
        [Tooltip("Flat sheets only: the art already draws the ground in perspective (a circle as an ellipse), so it lies on " +
                 "the ground turned to the screen and stretched along the view, to look exactly as drawn.")]
        [SerializeField] private bool drawnInPerspective;
        [Tooltip("Standing effects only: a flat sheet that plays on the ground under this one, on the same clock. The floor " +
                 "of an effect drawn side-on would stand up as a card facing the camera, so it is cut off and drawn lying flat.")]
        [SerializeField] private SpriteSheet groundSheet;
        [Tooltip("Where the art came from, e.g. pixelfx:critters/slime.")]
        [SerializeField] private string source = "";

        public Texture2D Texture => texture;
        public Material Material => material;
        public Mesh Mesh => mesh;
        public int FrameWidth => frameWidth;
        public int FrameHeight => frameHeight;
        public int Columns => columns;
        public int Rows => rows;
        public int FrameCount => frameCount;
        public float Fps => fps;
        public bool Loop => loop;
        public Vector2 Pivot => pivot;
        public SpriteRenderMode RenderMode => renderMode;
        public bool AnimateByTime => animateByTime;
        public bool DrawnInPerspective => drawnInPerspective;
        public string Source => source;
        /// <summary>The flat sheet drawn on the ground under this standing one, or null.</summary>
        public SpriteSheet GroundSheet => groundSheet;

        /// <summary>Seconds to play once.</summary>
        public float Duration => SpriteFrames.Duration(fps, frameCount);

        /// <summary>Frame width in world units.</summary>
        public float WorldWidth => frameWidth / (float)PixelGrid.PixelsPerUnit;

        /// <summary>The frame shown <paramref name="time"/> seconds into the animation.</summary>
        public int FrameAt(float time) => SpriteFrames.FrameAt(time, fps, frameCount, loop);

        /// <summary>True once a one-shot has played through. Loops never finish.</summary>
        public bool IsFinished(float time) => !loop && SpriteFrames.IsFinished(time, fps, frameCount);
    }
}
