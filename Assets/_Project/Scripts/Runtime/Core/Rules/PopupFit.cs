namespace Hordebreak.Core
{
    /// <summary>
    /// How much to shrink a popup so all of it shows (0.1 UI). A popup lays out at its own size, at the 1280 x 720
    /// reference, and is never squeezed: squeezing pushed its text, cards and buttons into each other on a short screen
    /// (an ultrawide, or text and menus at 115%). When it is taller or wider than the screen allows, the whole window
    /// is drawn smaller instead, so what is inside keeps its layout.
    /// <code>
    /// float s = PopupFit.Scale(1113f, 626f, 1024f, 676f); // 0.89: 676 tall in a 626 * 0.96 = 601 tall space
    /// </code>
    /// </summary>
    public static class PopupFit
    {
        /// <summary>The share of the screen a popup may fill, leaving the backdrop round it.</summary>
        public const float Margin = 0.96f;

        /// <summary>
        /// The scale (at most 1) that fits a <paramref name="width"/> x <paramref name="height"/> popup inside
        /// <paramref name="margin"/> of a <paramref name="areaWidth"/> x <paramref name="areaHeight"/> screen.
        /// A size not laid out yet (zero, negative or NaN) gives 1: nothing to fit.
        /// </summary>
        public static float Scale(float areaWidth, float areaHeight, float width, float height, float margin = Margin)
        {
            float scale = 1f;
            if (width > 0f && areaWidth > 0f) scale = System.Math.Min(scale, areaWidth * margin / width);
            if (height > 0f && areaHeight > 0f) scale = System.Math.Min(scale, areaHeight * margin / height);
            return scale > 0f ? scale : 1f;
        }
    }
}
