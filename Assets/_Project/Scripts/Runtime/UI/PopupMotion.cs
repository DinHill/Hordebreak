using UnityEngine.UIElements;

namespace Hordebreak.UI
{
    /// <summary>
    /// Opens and closes a popup overlay with a short fade and scale instead of an instant cut. The look lives in
    /// Hud.uss (<c>.popup--enter</c>, <c>.popup--leave</c> and the transitions on <c>.overlay</c> and <c>.popup</c>);
    /// this class only moves the overlay through the classes: shown with the enter class, which comes off a frame later
    /// so the transition runs; hidden by fading out first, then taking the <c>hidden</c> class.
    /// </summary>
    /// <example>
    /// <code>
    /// PopupMotion.Set(pausePanel, session.IsPaused); // safe to call every refresh: no change, no animation
    /// </code>
    /// </example>
    public static class PopupMotion
    {
        /// <summary>The class that takes an element out of the layout (Hud.uss <c>.hidden</c>).</summary>
        public const string Hidden = "hidden";

        /// <summary>The start state of the open animation: transparent and a little small.</summary>
        public const string Enter = "popup--enter";

        /// <summary>The end state of the close animation: transparent.</summary>
        public const string Leave = "popup--leave";

        // A little longer than the close transition in Hud.uss (0.12 s), so it ends before the overlay leaves the layout.
        private const long LeaveMs = 130;

        // Long enough for one style pass with the enter class on, so the transition has a start to run from.
        private const long EnterMs = 20;

        /// <summary>True when the overlay is open or opening (not hidden and not closing).</summary>
        public static bool IsShown(VisualElement overlay) =>
            overlay != null && !overlay.ClassListContains(Hidden) && !overlay.ClassListContains(Leave);

        /// <summary>
        /// Opens or closes <paramref name="overlay"/> with the animation. Calling it with the state the overlay is
        /// already in does nothing, and an overlay reopened while it fades out comes straight back.
        /// </summary>
        public static void Set(VisualElement overlay, bool visible)
        {
            if (overlay == null || IsShown(overlay) == visible) return;

            if (visible)
            {
                overlay.RemoveFromClassList(Leave);
                overlay.RemoveFromClassList(Hidden);
                overlay.AddToClassList(Enter);
                overlay.schedule.Execute(() => overlay.RemoveFromClassList(Enter)).ExecuteLater(EnterMs);
                return;
            }

            overlay.RemoveFromClassList(Enter);
            overlay.AddToClassList(Leave);
            overlay.schedule.Execute(() =>
            {
                // Reopened during the fade: Set(true) took the leave class off, and it stays open.
                if (!overlay.ClassListContains(Leave)) return;
                overlay.RemoveFromClassList(Leave);
                overlay.AddToClassList(Hidden);
            }).ExecuteLater(LeaveMs);
        }
    }
}
