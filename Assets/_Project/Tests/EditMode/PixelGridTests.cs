using Hordebreak.Core;
using NUnit.Framework;
using UnityEngine;

namespace Hordebreak.Tests
{
    public sealed class PixelGridTests
    {
        private const int Ppu = PixelGrid.PixelsPerUnit;
        private const float Visible = 15f;

        [Test]
        public void ZoomFor_CommonScreens_PicksTheNearestWholeZoom()
        {
            Assert.AreEqual(2, PixelGrid.ZoomFor(720, Ppu, Visible));
            Assert.AreEqual(3, PixelGrid.ZoomFor(1080, Ppu, Visible));
            Assert.AreEqual(4, PixelGrid.ZoomFor(1440, Ppu, Visible));
            Assert.AreEqual(6, PixelGrid.ZoomFor(2160, Ppu, Visible));
        }

        [Test]
        public void ZoomFor_TinyOrInvalidScreens_IsAtLeastOne()
        {
            Assert.AreEqual(1, PixelGrid.ZoomFor(100, Ppu, Visible));
            Assert.AreEqual(1, PixelGrid.ZoomFor(0, Ppu, Visible));
        }

        [Test]
        public void OrthographicSize_MakesEachArtPixelExactlyZoomScreenPixels()
        {
            const int height = 1080;
            int zoom = PixelGrid.ZoomFor(height, Ppu, Visible);
            float size = PixelGrid.OrthographicSize(height, Ppu, zoom);
            float screenPixelsPerUnit = height / (size * 2f);
            Assert.AreEqual(Ppu * zoom, screenPixelsPerUnit, 1e-3f);
        }

        [Test]
        public void Snap_LandsOnTheArtPixelGrid()
        {
            Vector2 snapped = PixelGrid.Snap(new Vector2(1.01f, -2.49f));
            Assert.AreEqual(0f, Mathf.Abs(snapped.x * Ppu - Mathf.Round(snapped.x * Ppu)), 1e-4f);
            Assert.AreEqual(0f, Mathf.Abs(snapped.y * Ppu - Mathf.Round(snapped.y * Ppu)), 1e-4f);
        }

        [Test]
        public void SortHeight_LowerOnScreenDrawsInFront_AndStaysInsideItsBand()
        {
            float near = PixelGrid.SortHeight(PixelGrid.ActorLayer, -10f);
            float far = PixelGrid.SortHeight(PixelGrid.ActorLayer, 10f);
            Assert.Greater(near, far, "Smaller z is lower on screen, so it must sit higher (closer to the camera).");

            float top = PixelGrid.SortHeight(PixelGrid.ActorLayer, -10000f);
            float bottom = PixelGrid.SortHeight(PixelGrid.ActorLayer, 10000f);
            Assert.Less(top, PixelGrid.ProjectileLayer);
            Assert.Greater(bottom, PixelGrid.ShadowLayer);
        }
    }
}
