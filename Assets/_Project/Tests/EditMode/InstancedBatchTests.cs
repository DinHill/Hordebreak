using Hordebreak.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Hordebreak.Tests
{
    /// <summary>
    /// Regression: the scene smoke test ticks a minute of play inside one editor frame. When every tick sent its batch
    /// to the GPU, the 15 000 map decor copies queued gigabytes of draws and the GPU device was lost (Editor crash).
    /// A batch must send its draws once per rendered frame however often it is ticked.
    /// </summary>
    public sealed class InstancedBatchTests
    {
        private const int Copies = 1500; // Over one GPU chunk (1023), so one frame sends two draws.

        private Mesh mesh;
        private Material material;

        [SetUp]
        public void SetUp()
        {
            mesh = new Mesh { vertices = new Vector3[3], triangles = new[] { 0, 1, 2 } };
            material = new Material(Shader.Find("Hordebreak/PixelSprite")) { enableInstancing = true };
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(material);
        }

        [Test]
        public void Draw_ManyTimesInOneFrame_SubmitsOnce()
        {
            // Arrange
            var batch = new InstancedBatch(mesh, material, Copies);
            for (int i = 0; i < Copies; i++) batch.Add(Matrix4x4.identity);

            // Act: Time.frameCount does not move inside one EditMode test.
            for (int tick = 0; tick < 10; tick++) batch.Draw();

            // Assert
            Assert.AreEqual(2, batch.Submissions, "1500 copies is two chunks, sent once.");
        }
    }
}
