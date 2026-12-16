using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests
{
    public class ButtonGlyphsTests
    {
        [Test]
        public void FamilyOf_KnowsPlayStationAndSwitchPads()
        {
            Assert.AreEqual(PadFamily.PlayStation, ButtonGlyphs.FamilyOf("DualSenseGamepadHID"));
            Assert.AreEqual(PadFamily.PlayStation, ButtonGlyphs.FamilyOf("DualShock4GamepadHID"));
            Assert.AreEqual(PadFamily.Switch, ButtonGlyphs.FamilyOf("SwitchProControllerHID"));
        }

        [Test]
        public void FamilyOf_ReadsAnUnknownPadAsXbox()
        {
            Assert.AreEqual(PadFamily.Xbox, ButtonGlyphs.FamilyOf("XInputControllerWindows"));
            Assert.AreEqual(PadFamily.Xbox, ButtonGlyphs.FamilyOf("WebGLGamepad"));
            Assert.AreEqual(PadFamily.Xbox, ButtonGlyphs.FamilyOf(null));
        }

        [Test]
        public void Name_FollowsEachFamilysFaceButtons()
        {
            Assert.AreEqual("A", ButtonGlyphs.Name("buttonSouth", PadFamily.Xbox));
            Assert.AreEqual("Cross", ButtonGlyphs.Name("buttonSouth", PadFamily.PlayStation));
            Assert.AreEqual("B", ButtonGlyphs.Name("buttonSouth", PadFamily.Switch));
            Assert.AreEqual("Triangle", ButtonGlyphs.Name("buttonNorth", PadFamily.PlayStation));
        }

        [Test]
        public void Name_ReadsAFullBindingPath()
        {
            Assert.AreEqual("Menu", ButtonGlyphs.Name("<Gamepad>/start", PadFamily.Xbox));
            Assert.AreEqual("D-pad up", ButtonGlyphs.Name("<Gamepad>/dpad/up", PadFamily.PlayStation));
        }

        [Test]
        public void Name_KeepsAnUnknownControlsOwnName()
        {
            Assert.AreEqual("touchpadButton", ButtonGlyphs.Name("touchpadButton", PadFamily.PlayStation));
        }
    }
}
