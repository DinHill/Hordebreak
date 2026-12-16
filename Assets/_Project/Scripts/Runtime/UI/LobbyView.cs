using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using Hordebreak.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hordebreak.UI
{
    /// <summary>
    /// The lobby's screen (UI Toolkit, Lobby.uxml): the title, a hint, and the card of the stage whose gate the hero is
    /// standing at. An open stage shows its best time, a cleared mark and a button to go in; a locked one shows a lock
    /// and what opens it, and that line flashes when the hero tries the gate. It only reads <see cref="LobbyService"/>
    /// and <see cref="SaveService"/>; going in is the lobby service's job (it checks the lock).
    /// The document is bound on the first tick, after the UIDocument has built its tree.
    /// </summary>
    public sealed partial class LobbyView : MonoBehaviour, IGameService, ITickService
    {
        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartLobbyView;
        [SerializeField] private int tickPriority = ServicePriorities.TickLobbyView;

        [Header("Scene")]
        [SerializeField] private UIDocument document;

        [Header("Feel")]
        [Tooltip("How long the locked line flashes after the hero tries a locked gate, in seconds.")]
        [SerializeField] private float lockedFlashSeconds = 0.6f;

        private GameSession session;
        private LobbyService lobby;
        private SaveService save;
        private AudioService audioService;
        private VisualElement card, accent, lockRow;
        private Label hint, number, stageName, tagline, hazard, record, lockedLine;
        private Button enter;
        private bool bound;
        private int shown = -2;
        private float flashTimer;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            lobby = services.Get<LobbyService>();
            services.TryGet(out save);
            services.TryGet(out audioService);
            menu = Menu.None;
            unpauseNext = false;
            if (document == null) document = GetComponent<UIDocument>();
            shown = -2;
            bound = false;
            lobby.OnGateLocked += OnGateLocked;
        }

        public void Tick(float deltaTime)
        {
            if (!bound && !TryBind()) return;
            TickMenus();
            if (lobby.Selected != shown) ShowCard(lobby.Selected);

            if (flashTimer > 0f)
            {
                flashTimer -= Time.unscaledDeltaTime;
                if (flashTimer <= 0f) lockedLine.RemoveFromClassList("stage-locked--flash");
            }
        }

        private bool TryBind()
        {
            VisualElement root = document != null ? document.rootVisualElement : null;
            if (root == null || root.Q("lobby-root") == null) return false;

            card = root.Q("stage-card");
            accent = root.Q("stage-accent");
            lockRow = root.Q("stage-lock-row");
            hint = root.Q<Label>("lobby-hint");
            number = root.Q<Label>("stage-number");
            stageName = root.Q<Label>("stage-name");
            tagline = root.Q<Label>("stage-tagline");
            hazard = root.Q<Label>("stage-hazard");
            record = root.Q<Label>("stage-record");
            lockedLine = root.Q<Label>("stage-locked");
            enter = root.Q<Button>("enter-button");
            enter.clicked += EnterSelected;

            int gates = lobby.Gates.Count;
            hint.text = gates > 1
                ? $"Walk up to a gate to choose where to fight, or press 1 to {Mathf.Min(gates, 9)}."
                : "Walk up to the gate to begin.";
            BindMenus(root);
            bound = true;
            return true;
        }

        private void ShowCard(int gate)
        {
            shown = gate;
            StageDefinition stage = gate >= 0 && gate < lobby.Gates.Count ? lobby.Gates[gate].Stage : null;
            card.EnableInClassList("hidden", stage == null);
            hint.EnableInClassList("hidden", stage != null); // the card takes the hint's place at the foot of the screen
            if (stage == null) return;

            bool open = lobby.IsOpen(gate);
            number.text = $"STAGE {gate + 1}";
            stageName.text = stage.DisplayName;
            tagline.text = stage.Tagline;
            bool hasHazard = !string.IsNullOrEmpty(stage.Hazard);
            hazard.text = hasHazard ? stage.Hazard : "";
            hazard.EnableInClassList("hidden", !hasHazard);
            accent.style.backgroundColor = stage.Mood.Accent;

            lockRow.EnableInClassList("hidden", open);
            enter.EnableInClassList("hidden", !open);
            card.EnableInClassList("stage-card--locked", !open);

            float best = save != null ? save.BestSeconds(stage) : 0f;
            float night = save != null ? save.LongestNight(stage) : 0f;
            bool cleared = save != null && save.IsCleared(stage);
            bool hasRecord = open && (best > 0f || cleared);
            record.EnableInClassList("hidden", !hasRecord);
            if (hasRecord)
            {
                int seconds = Mathf.FloorToInt(best);
                string time = $"Best {seconds / 60:00}:{seconds % 60:00}";
                record.text = cleared ? time + "   ·   CLEARED" : time;
                // The latest time reached in endless mode (GDD: End of run and endless mode, Record).
                if (night > 0f)
                {
                    int n = Mathf.FloorToInt(night);
                    record.text += $"\nLongest night {n / 60:00}:{n % 60:00}";
                }
            }
        }

        private void OnGateLocked(int gate)
        {
            if (!bound) return;
            if (gate != shown) ShowCard(gate);
            lockedLine.AddToClassList("stage-locked--flash");
            flashTimer = lockedFlashSeconds;
        }

        // Through the lobby service, so a locked gate stays shut whichever way the hero tries it.
        private void EnterSelected() => lobby.TryEnter(lobby.Selected);

        private void OnDestroy()
        {
            if (lobby != null) lobby.OnGateLocked -= OnGateLocked;
            if (save != null) save.OnShopChanged -= RefreshMenus;
        }
    }
}
