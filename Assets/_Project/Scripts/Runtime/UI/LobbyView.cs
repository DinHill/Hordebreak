using Hordebreak.Bootstrap;
using Hordebreak.Data;
using Hordebreak.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hordebreak.UI
{
    /// <summary>
    /// The lobby's screen (UI Toolkit, Lobby.uxml): the title, a hint, and the card of the stage whose gate the hero is
    /// standing at, with a button to go in. It only reads <see cref="LobbyService"/>; going in is the service's job.
    /// The document is bound on the first tick, after the UIDocument has built its tree.
    /// </summary>
    public sealed class LobbyView : MonoBehaviour, IGameService, ITickService
    {
        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartLobbyView;
        [SerializeField] private int tickPriority = ServicePriorities.TickLobbyView;

        [Header("Scene")]
        [SerializeField] private UIDocument document;

        private LobbyService lobby;
        private StageService stages;
        private VisualElement card, accent;
        private Label hint, number, stageName, tagline, hazard;
        private bool bound;
        private int shown = -2;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        public void Initialize(ServiceRegistry services)
        {
            lobby = services.Get<LobbyService>();
            stages = services.Get<StageService>();
            if (document == null) document = GetComponent<UIDocument>();
            shown = -2;
            bound = false;
        }

        public void Tick(float deltaTime)
        {
            if (!bound && !TryBind()) return;
            if (lobby.Selected != shown) ShowCard(lobby.Selected);
        }

        private bool TryBind()
        {
            VisualElement root = document != null ? document.rootVisualElement : null;
            if (root == null || root.Q("lobby-root") == null) return false;

            card = root.Q("stage-card");
            accent = root.Q("stage-accent");
            hint = root.Q<Label>("lobby-hint");
            number = root.Q<Label>("stage-number");
            stageName = root.Q<Label>("stage-name");
            tagline = root.Q<Label>("stage-tagline");
            hazard = root.Q<Label>("stage-hazard");
            root.Q<Button>("enter-button").clicked += EnterSelected;

            int gates = lobby.Gates.Count;
            hint.text = gates > 1
                ? $"Walk up to a gate to choose where to fight, or press 1 to {Mathf.Min(gates, 9)}."
                : "Walk up to the gate to begin.";
            bound = true;
            return true;
        }

        private void ShowCard(int gate)
        {
            shown = gate;
            StageDefinition stage = gate >= 0 && gate < lobby.Gates.Count ? lobby.Gates[gate].Stage : null;
            card.EnableInClassList("hidden", stage == null);
            if (stage == null) return;

            number.text = $"STAGE {gate + 1}";
            stageName.text = stage.DisplayName;
            tagline.text = stage.Tagline;
            bool hasHazard = !string.IsNullOrEmpty(stage.Hazard);
            hazard.text = hasHazard ? stage.Hazard : "";
            hazard.EnableInClassList("hidden", !hasHazard);
            accent.style.backgroundColor = stage.Mood.Accent;
        }

        private void EnterSelected()
        {
            int gate = lobby.Selected;
            if (gate >= 0 && gate < lobby.Gates.Count) stages.Enter(lobby.Gates[gate].Stage);
        }
    }
}
