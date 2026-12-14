using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests.EditMode
{
    public class WeatherEffectsTests
    {
        // The GDD's starting numbers: water 0.7 (Run_Globals), rain 0.8, blizzard 0.7, speed floor 0.5 (Weather tab).
        private const float Water = 0.7f, Rain = 0.8f, Blizzard = 0.7f, Floor = 0.5f;

        [Test]
        public void Scaled_EasesTheMultiplierInByIntensity()
        {
            Assert.AreEqual(1f, WeatherEffects.Scaled(Rain, 0f), 1e-5f);
            Assert.AreEqual(0.9f, WeatherEffects.Scaled(Rain, 0.5f), 1e-5f);
            Assert.AreEqual(0.8f, WeatherEffects.Scaled(Rain, 1f), 1e-5f);
            Assert.AreEqual(0.8f, WeatherEffects.Scaled(Rain, 2f), 1e-5f); // clamped
        }

        [Test]
        public void Scaled_RateAboveOne_EasesUpward()
        {
            Assert.AreEqual(1.25f, WeatherEffects.Scaled(1.5f, 0.5f), 1e-5f); // rain's lightning rate at half strength
        }

        [Test]
        public void ScaledAmount_GoesFromClearToFull()
        {
            Assert.AreEqual(2.1f, WeatherEffects.Scaled(0f, 3f, 0.7f), 1e-5f);
            Assert.AreEqual(12f, WeatherEffects.SightRadius(40f, 12f, 1f), 1e-5f);
            Assert.AreEqual(26f, WeatherEffects.SightRadius(40f, 12f, 0.5f), 1e-5f);
        }

        [Test]
        public void StackSpeed_RainOnWater_Multiplies()
        {
            Assert.AreEqual(0.56f, WeatherEffects.StackSpeed(Water, Rain, Floor), 1e-5f);
        }

        [Test]
        public void StackSpeed_BlizzardOnWater_ClampsToTheFloor()
        {
            Assert.AreEqual(0.5f, WeatherEffects.StackSpeed(Water, Blizzard, Floor), 1e-5f);
        }

        [Test]
        public void StackSpeed_NeverBelowTheFloor()
        {
            for (float hazard = 0.5f; hazard <= 1f; hazard += 0.05f)
            for (float weather = 0.3f; weather <= 1f; weather += 0.05f)
                Assert.GreaterOrEqual(WeatherEffects.StackSpeed(hazard, weather, Floor), Floor - 1e-5f);
        }

        [Test]
        public void StackSpeed_GroundSlowerThanTheFloor_KeepsItsOwnSpeed()
        {
            Assert.AreEqual(0.4f, WeatherEffects.StackSpeed(0.4f, Rain, Floor), 1e-5f);
        }

        [Test]
        public void StackSpeed_ClearWeather_IsTheGround()
        {
            Assert.AreEqual(Water, WeatherEffects.StackSpeed(Water, 1f, Floor), 1e-5f);
            Assert.AreEqual(1f, WeatherEffects.StackSpeed(1f, 1f, Floor), 1e-5f);
        }

        [Test]
        public void EmbersDue_ThreePerSecond_LandsThreeEachSecond()
        {
            float carry = 0f;
            int total = 0;
            for (int frame = 0; frame < 600; frame++) total += WeatherEffects.EmbersDue(ref carry, 3f, 1f, 1f / 60f);

            Assert.AreEqual(30, total, 1); // ten seconds; float rounding may hold the last one back a frame
        }

        [Test]
        public void EmbersDue_ScalesWithIntensity_AndStopsWhenClear()
        {
            float carry = 0f;
            int total = 0;
            for (int frame = 0; frame < 600; frame++) total += WeatherEffects.EmbersDue(ref carry, 3f, 0.5f, 1f / 60f);
            Assert.AreEqual(15, total, 1);

            Assert.AreEqual(0, WeatherEffects.EmbersDue(ref carry, 3f, 0f, 1f));
            Assert.AreEqual(0f, carry);
        }

        [Test]
        public void EmberOffset_StaysInsideTheSpread()
        {
            for (int i = 0; i <= 10; i++)
            for (int j = 0; j <= 10; j++)
            {
                WeatherEffects.EmberOffset(i / 10f, j / 10f, 12f, out float x, out float y);
                Assert.LessOrEqual(x * x + y * y, 144f + 1e-3f);
            }
        }

        [Test]
        public void WindDirection_IsAUnitVector()
        {
            WeatherEffects.WindDirection(0.25f, out float x, out float y);

            Assert.AreEqual(0f, x, 1e-5f);
            Assert.AreEqual(1f, y, 1e-5f);
        }

        [Test]
        public void Settle_RisesOverTheSettleTimeAndClearsOverTheClearTime()
        {
            Assert.AreEqual(0.25f, WeatherEffects.Settle(0f, 1f, 20f, 10f, 5f), 1e-5f);
            Assert.AreEqual(0.5f, WeatherEffects.Settle(1f, 0f, 20f, 10f, 5f), 1e-5f);
            Assert.AreEqual(0.6f, WeatherEffects.Settle(0.5f, 0.6f, 20f, 10f, 5f), 1e-5f); // never overshoots
            Assert.AreEqual(0.6f, WeatherEffects.Settle(0f, 0.6f, 0f, 10f, 0.01f), 1e-5f);  // no settle time: at once
        }

        [Test]
        public void FlashGap_PicksInsideTheRangeAndWeakerStormsFlashLess()
        {
            Assert.AreEqual(12f, WeatherEffects.FlashGap(0.5f, 8f, 16f, 1f), 1e-4f);
            Assert.AreEqual(24f, WeatherEffects.FlashGap(0.5f, 8f, 16f, 0.5f), 1e-4f);
            Assert.AreEqual(32f, WeatherEffects.FlashGap(0f, 8f, 16f, 0f), 1e-4f); // intensity floored at 0.25
        }

        [Test]
        public void FlashCurve_StrikesTwiceThenGoesDark()
        {
            Assert.AreEqual(1f, WeatherEffects.FlashCurve(0f), 1e-5f);
            Assert.AreEqual(0.3f, WeatherEffects.FlashCurve(0.09f), 1e-5f);
            Assert.AreEqual(0.8f, WeatherEffects.FlashCurve(0.15f), 1e-5f);
            Assert.Less(WeatherEffects.FlashCurve(0.4f), 0.8f);
            Assert.AreEqual(0f, WeatherEffects.FlashCurve(WeatherEffects.FlashLength), 1e-5f);
            Assert.AreEqual(0f, WeatherEffects.FlashCurve(-0.1f), 1e-5f);
        }

        [Test]
        public void EmberFall_HiddenUntilItsWindowAndGoneOnLanding()
        {
            Assert.IsFalse(WeatherEffects.EmberFall(0.8f, 0.55f, out _));  // still up in the smoke
            Assert.IsFalse(WeatherEffects.EmberFall(-0.01f, 0.55f, out _)); // landed
            Assert.IsFalse(WeatherEffects.EmberFall(0.2f, 0f, out _));      // no fall time: nothing to show
        }

        [Test]
        public void EmberFall_RunsFromTheTopToTheMark()
        {
            Assert.IsTrue(WeatherEffects.EmberFall(0.55f, 0.55f, out float top));
            Assert.AreEqual(1f, top, 1e-5f);
            Assert.IsTrue(WeatherEffects.EmberFall(0f, 0.55f, out float ground));
            Assert.AreEqual(0f, ground, 1e-5f);
        }

        [Test]
        public void EmberFall_SpeedsUpAsItFalls()
        {
            // Halfway through its time it has covered less than half its path: 0.5 x (3 - 0.5) / 2 = 0.625 still to fall.
            WeatherEffects.EmberFall(0.25f, 0.5f, out float half);
            Assert.AreEqual(0.625f, half, 1e-5f);
            WeatherEffects.EmberFall(0.45f, 0.5f, out float early);
            WeatherEffects.EmberFall(0.05f, 0.5f, out float late);
            Assert.Greater(late, 1f - early); // the last tenth of its time covers more ground than the first
        }
    }
}
