using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>
    /// How a lobby gate's veil and doorstep glow (0.1): its stage's accent colour while the stage is open, brighter while
    /// the hero stands at it, and a dim grey while it is locked, whatever else. Pure, so EditMode tests cover it.
    /// Design: GDD, "Lobby".
    /// <code>
    /// Color tint = GateGlow.Tint(stage.Mood.Accent, lobby.IsOpen(i), i == lobby.Selected, lockedGlow, 1.5f);
    /// </code>
    /// </summary>
    public static class GateGlow
    {
        /// <summary>
        /// The tint: <paramref name="locked"/> when the gate is shut; else <paramref name="accent"/>, its colour times
        /// <paramref name="selectedBoost"/> (alpha kept) when <paramref name="selected"/>.
        /// </summary>
        public static Color Tint(Color accent, bool open, bool selected, Color locked, float selectedBoost)
        {
            if (!open) return locked;
            if (!selected) return accent;
            float k = Mathf.Max(1f, selectedBoost);
            return new Color(accent.r * k, accent.g * k, accent.b * k, accent.a);
        }
    }
}
