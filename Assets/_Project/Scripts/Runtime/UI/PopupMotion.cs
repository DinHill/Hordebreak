using Hordebreak.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hordebreak.UI
{
    /// <summary>
    /// Opens and closes a popup overlay with a short fade and scale instead of an instant cut, and keeps each popup
    /// whole on any screen. The fade, slide and timing live in Hud.uss (<c>.popup--enter</c>, <c>.popup--leave</c> and
    /// the transitions on <c>.overlay</c> and <c>.popup</c>); this class moves the overlay through the classes: shown
    /// with the enter class, which comes off a frame later so the transition runs; hidden by fading out first, then
    /// taking the <c>hidden</c> class. The scale is set here, not in Hud.uss: a popup taller or wider than the screen
    /// (an ultrawide, text and menus at 115%) is drawn smaller as a whole (<see cref="PopupFit"/>) instead of having its
    /// contents squeezed into each other, and the open and close scales multiply that fit.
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

        /// <summary>The popup window class (Hud.uss <c>.popup</c>): a direct child of its overlay.</summary>
        public const string Popup = "popup";

        // Marks a popup whose fit already follows its own and its overlay's size.
        private const string Fitted = "popup--fitted";

        // The window's scale at the start of the open animation and at the end of the close one, times its fit.
        private const float EnterScale = 0.9f, LeaveScale = 0.95f;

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
                FitPopups(overlay);
                overlay.schedule.Execute(() =>
                {
                    overlay.RemoveFromClassList(Enter);
                    FitPopups(overlay);
                }).ExecuteLater(EnterMs);
                return;
            }

            overlay.RemoveFromClassList(Enter);
            overlay.AddToClassList(Leave);
            FitPopups(overlay);
            overlay.schedule.Execute(() =>
            {
                // Reopened during the fade: Set(true) took the leave class off, and it stays open.
                if (!overlay.ClassListContains(Leave)) return;
                overlay.RemoveFromClassList(Leave);
                overlay.AddToClassList(Hidden);
            }).ExecuteLater(LeaveMs);
        }

        // Sets the scale of each popup window in the overlay, and the first time, makes it follow the window's and the
        // screen's size from then on (a level-up with longer cards, a resized browser, a new text size).
        private static void FitPopups(VisualElement overlay)
        {
            foreach (VisualElement child in overlay.Children())
            {
                if (!child.ClassListContains(Popup)) continue;
                if (!child.ClassListContains(Fitted))
                {
                    child.AddToClassList(Fitted);
                    VisualElement popup = child;
                    popup.RegisterCallback<GeometryChangedEvent>(_ => Fit(popup));
                    overlay.RegisterCallback<GeometryChangedEvent>(_ => Fit(popup));
                }
                Fit(child);
            }
        }

        private static void Fit(VisualElement popup)
        {
            VisualElement overlay = popup.parent;
            if (overlay == null) return;
            Rect area = overlay.contentRect, size = popup.layout;
            float scale = PopupFit.Scale(area.width, area.height, size.width, size.height);
            if (overlay.ClassListContains(Enter)) scale *= EnterScale;
            else if (overlay.ClassListContains(Leave)) scale *= LeaveScale;
            popup.style.scale = new Scale(new Vector2(scale, scale));
        }
    }
}
