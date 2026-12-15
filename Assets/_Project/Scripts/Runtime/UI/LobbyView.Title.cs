using UnityEngine;
using UnityEngine.UIElements;

namespace Hordebreak.UI
{
    /// <summary>
    /// The title screen (GDD: Lobby, 0.1): the game opens on the logo with Start, Options and Quit over the lobby, once
    /// per launch; coming back from a run, or reloading the lobby for a new hero, goes straight to the lobby. Start closes
    /// it, Options opens the shared options and comes back here, Quit leaves the game (no Quit button on the web, where a
    /// page cannot close itself). The lobby stays paused behind it. Mouse, keyboard and gamepad work as in the other menus.
    /// </summary>
    public sealed partial class LobbyView
    {
        // Once per launch. Reset on load, since Play Mode may skip the domain reload that would clear it.
        private static bool titleShown;

        private VisualElement titlePanel;
        private readonly NavList titleNav = new NavList();
        private bool optionsFromTitle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetTitle() => titleShown = false;

        private static bool CanQuit => Application.platform != RuntimePlatform.WebGLPlayer;

        private void BindTitle(VisualElement root)
        {
            titlePanel = root.Q("title-panel");
            if (titlePanel == null) return;
            titleNav.Buttons.Clear();
            titleNav.Actions.Clear();
            AddNav(titleNav, root.Q<Button>("title-start"), Close);
            AddNav(titleNav, root.Q<Button>("title-options"), OptionsFromTitle);
            Button quit = root.Q<Button>("title-quit");
            quit.EnableInClassList("hidden", !CanQuit);
            if (CanQuit) AddNav(titleNav, quit, Quit);
            Label version = root.Q<Label>("title-version");
            if (version != null) version.text = $"v{Application.version}";
        }

        // The first lobby of a launch opens on the title.
        private bool TryShowTitle()
        {
            if (titleShown || titlePanel == null || !session.IsRunning) return false;
            titleShown = true;
            Open(Menu.Title);
            return true;
        }

        private void OptionsFromTitle()
        {
            optionsFromTitle = true;
            Show(Menu.Options);
        }

        private static void Quit()
        {
            Debug.Log("[Hordebreak] Quit from the title screen.");
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }
    }
}
