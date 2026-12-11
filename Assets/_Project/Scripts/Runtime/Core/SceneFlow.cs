using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hordebreak.Core
{
    /// <summary>
    /// Moves between places: the lobby and the stages are one scene each, and going somewhere loads its scene.
    /// Stateless: the scene that loads starts its own services from scratch.
    /// <code>
    /// SceneFlow.Load(stage.SceneName);
    /// </code>
    /// </summary>
    public static class SceneFlow
    {
        /// <summary>Loads <paramref name="sceneName"/> with time running again. Logs and stays put if the scene is not in the build.</summary>
        public static bool Load(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName) || !Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError($"[Hordebreak] Scene '{sceneName}' is not in the build's scene list. Run Tools > Hordebreak > Build Survivor Content.");
                return false;
            }
            Time.timeScale = 1f;
            SceneManager.LoadScene(sceneName);
            return true;
        }
    }
}
