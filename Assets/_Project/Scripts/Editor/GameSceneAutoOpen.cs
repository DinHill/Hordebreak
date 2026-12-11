using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hordebreak.EditorTools
{
    /// <summary>
    /// Makes the game easy to reach: Play always starts in the lobby (whatever scene is open), and
    /// the editor opens the lobby when it starts on an empty, unsaved scene. Until the content builder
    /// has made Lobby.unity, Game.unity stands in. Turn it off with Tools > Hordebreak > Always Play From Lobby.
    /// </summary>
    [InitializeOnLoad]
    internal static class GameSceneAutoOpen
    {
        private const string ScenePath = "Assets/_Project/Scenes/Lobby.unity";
        private const string FallbackPath = "Assets/_Project/Scenes/Game.unity";
        private const string MenuPath = "Tools/Hordebreak/Always Play From Lobby";
        private const string PrefKey = "Hordebreak.AlwaysPlayGameScene";
        private const string OpenedKey = "Hordebreak.GameSceneAutoOpened";

        static GameSceneAutoOpen()
        {
            // Wait until the editor has finished loading before touching scenes.
            EditorApplication.delayCall += Apply;
        }

        private static bool Enabled
        {
            get => EditorPrefs.GetBool(PrefKey, true);
            set => EditorPrefs.SetBool(PrefKey, value);
        }

        [MenuItem(MenuPath)]
        private static void Toggle()
        {
            Enabled = !Enabled;
            Apply();
        }

        [MenuItem(MenuPath, true)]
        private static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return true;
        }

        /// <summary>Points Play at the lobby (or Game.unity until it exists). The content builder calls it after making scenes.</summary>
        internal static void Apply()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;

            string path = ScenePath;
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            if (scene == null)
            {
                path = FallbackPath;
                scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            }
            if (scene == null) return;

            EditorSceneManager.playModeStartScene = Enabled ? scene : null;
            if (!Enabled) return;

            // Once per editor session, so a new scene you make on purpose is left alone after recompiles.
            if (SessionState.GetBool(OpenedKey, false)) return;
            SessionState.SetBool(OpenedKey, true);

            // Only replace an "Untitled" scene that was never saved. If Unity thinks it has changes,
            // Unity's own Save / Don't Save dialog asks first; Cancel keeps it open.
            Scene active = SceneManager.GetActiveScene();
            if (SceneManager.sceneCount != 1 || !string.IsNullOrEmpty(active.path)) return;
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(path);
            }
        }
    }
}
