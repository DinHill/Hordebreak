namespace Hordebreak.Core
{
    /// <summary>The gamepad families whose buttons are named differently.</summary>
    public enum PadFamily
    {
        /// <summary>Xbox and XInput pads, the Steam Deck: A, B, X, Y.</summary>
        Xbox,
        /// <summary>DualShock and DualSense: Cross, Circle, Square, Triangle.</summary>
        PlayStation,
        /// <summary>Switch Pro: B, A, Y, X (the face letters sit the other way round).</summary>
        Switch
    }

    /// <summary>
    /// The names prompts show for gamepad buttons (GDD: Options and accessibility, button glyphs), so a prompt reads "A"
    /// on an Xbox pad and "Cross" on a PlayStation one. Pure, so EditMode tests cover it. Example:
    /// <c>ButtonGlyphs.Name("buttonSouth", ButtonGlyphs.FamilyOf("DualSenseGamepadHID"))</c> is <c>"Cross"</c>.
    /// </summary>
    public static class ButtonGlyphs
    {
        /// <summary>The family of a device from its Input System layout name; anything unknown reads as Xbox.</summary>
        public static PadFamily FamilyOf(string layout)
        {
            if (string.IsNullOrEmpty(layout)) return PadFamily.Xbox;
            string l = layout.ToLowerInvariant();
            if (l.Contains("dualshock") || l.Contains("dualsense") || l.Contains("playstation")) return PadFamily.PlayStation;
            if (l.Contains("switch")) return PadFamily.Switch;
            return PadFamily.Xbox;
        }

        /// <summary>
        /// The name of a gamepad control, from its path on the gamepad (<c>buttonSouth</c>, <c>dpad/up</c>,
        /// <c>&lt;Gamepad&gt;/start</c>). An unknown control keeps its own name.
        /// </summary>
        public static string Name(string control, PadFamily family)
        {
            if (string.IsNullOrEmpty(control)) return "";
            int slash = control.IndexOf('>');
            if (slash >= 0) control = control.Substring(slash + 1).TrimStart('/');

            switch (control)
            {
                case "buttonSouth": return family == PadFamily.PlayStation ? "Cross" : family == PadFamily.Switch ? "B" : "A";
                case "buttonEast": return family == PadFamily.PlayStation ? "Circle" : family == PadFamily.Switch ? "A" : "B";
                case "buttonWest": return family == PadFamily.PlayStation ? "Square" : family == PadFamily.Switch ? "Y" : "X";
                case "buttonNorth": return family == PadFamily.PlayStation ? "Triangle" : family == PadFamily.Switch ? "X" : "Y";
                case "start": return family == PadFamily.PlayStation ? "Options" : family == PadFamily.Switch ? "+" : "Menu";
                case "select": return family == PadFamily.PlayStation ? "Create" : family == PadFamily.Switch ? "-" : "View";
                case "leftShoulder": return family == PadFamily.PlayStation ? "L1" : family == PadFamily.Switch ? "L" : "LB";
                case "rightShoulder": return family == PadFamily.PlayStation ? "R1" : family == PadFamily.Switch ? "R" : "RB";
                case "leftTrigger": return family == PadFamily.PlayStation ? "L2" : family == PadFamily.Switch ? "ZL" : "LT";
                case "rightTrigger": return family == PadFamily.PlayStation ? "R2" : family == PadFamily.Switch ? "ZR" : "RT";
                case "leftStickPress": return family == PadFamily.PlayStation ? "L3" : "LS";
                case "rightStickPress": return family == PadFamily.PlayStation ? "R3" : "RS";
                case "dpad/up": return "D-pad up";
                case "dpad/down": return "D-pad down";
                case "dpad/left": return "D-pad left";
                case "dpad/right": return "D-pad right";
                default: return control;
            }
        }
    }
}
