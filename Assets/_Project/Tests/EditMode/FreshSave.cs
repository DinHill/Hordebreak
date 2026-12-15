using System;
using System.IO;
using Hordebreak.Gameplay;

namespace Hordebreak.Tests
{
    /// <summary>
    /// Points <see cref="SaveService"/> at an empty temporary folder for a test that starts the real scene services, so
    /// the test runs on a fresh save (default hero, empty shop) and never reads or writes the developer's own save.
    /// <code>[SetUp] public void SetUp() => FreshSave.Begin();
    /// [TearDown] public void TearDown() => FreshSave.End();</code>
    /// </summary>
    internal static class FreshSave
    {
        private static string folder;

        /// <summary>Makes the empty folder and sends the save there.</summary>
        public static void Begin()
        {
            End();
            folder = Path.Combine(Path.GetTempPath(), "HordebreakTestSave_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            SaveService.FolderOverride = folder;
        }

        /// <summary>Sends the save back to its real folder and deletes the temporary one.</summary>
        public static void End()
        {
            SaveService.FolderOverride = null;
            if (folder != null && Directory.Exists(folder)) Directory.Delete(folder, true);
            folder = null;
        }
    }
}
