using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hordebreak.EditorTools
{
    /// <summary>
    /// Makes the game easy to reach: Play always starts Game.unity (whatever scene is open), and
    /// the editor opens Game.unity when it starts on an empty, unsaved scene.
    /// Turn it off with Tools > Hordebreak > Always Play Game Scene.
    /// </summary>
    [InitializeOnLoad]
    internal static class GameSceneAutoOpen
    {
        private const string ScenePath = "Assets/_Project/Scenes/Game.unity";
        private const string MenuPath = "Tools/Hordebreak/Always Play Game Scene";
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

        private static void Apply()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;

            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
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
                EditorSceneManager.OpenScene(ScenePath);
            }
        }
    }
}
