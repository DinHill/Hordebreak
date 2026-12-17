using Hordebreak.Core;
using NUnit.Framework;
using UnityEngine;

namespace Hordebreak.Tests
{
    public sealed class PixelGridTests
    {
        private const int Ppu = PixelGrid.PixelsPerUnit;

        [Test]
        public void Snap_LandsOnTheArtPixelGrid()
        {
            Vector2 snapped = PixelGrid.Snap(new Vector2(1.01f, -2.49f));
            Assert.AreEqual(0f, Mathf.Abs(snapped.x * Ppu - Mathf.Round(snapped.x * Ppu)), 1e-4f);
            Assert.AreEqual(0f, Mathf.Abs(snapped.y * Ppu - Mathf.Round(snapped.y * Ppu)), 1e-4f);
        }

        [Test]
        public void FlatLayers_StackBottomToTop_AndUprightThingsStandOnTheGround()
        {
            Assert.Less(PixelGrid.GroundLayer, PixelGrid.TerrainLayer);
            Assert.Less(PixelGrid.TerrainLayer, PixelGrid.DecalLayer);
            Assert.Less(PixelGrid.DecalLayer, PixelGrid.LightLayer);
            Assert.Less(PixelGrid.LightLayer, PixelGrid.ShadowLayer);
            Assert.AreEqual(0f, PixelGrid.ActorLayer, "Bodies stand with their feet on the ground; the depth buffer sorts them.");
            Assert.Greater(PixelGrid.ProjectileLayer, PixelGrid.ActorLayer, "Projectiles fly above the ground.");
        }
    }
}
