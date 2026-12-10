using System;
using System.Collections.Generic;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>One gate in the lobby: the stage it leads to and the gate in the scene.</summary>
    [Serializable]
    public sealed class LobbyGate
    {
        [SerializeField] private StageDefinition stage;
        [Tooltip("The gate: its doorstep is in front of it, toward the camera.")]
        [SerializeField] private Transform anchor;

        public LobbyGate() { }

        public LobbyGate(StageDefinition stage, Transform anchor)
        {
            this.stage = stage;
            this.anchor = anchor;
        }

        public StageDefinition Stage => stage;
        public Transform Anchor => anchor;
    }

    /// <summary>
    /// The lobby: the hero walks among the stage gates; standing on a gate's doorstep picks its stage, and Confirm goes
    /// in. Number keys 1 to 9 go straight through gate 1 to 9. It only reads the player; LobbyView shows the card.
    /// Design: GDD, "Lobby".
    /// <code>
    /// lobby.OnSelectionChanged += gate => card.Show(gate &gt;= 0 ? lobby.Gates[gate].Stage : null);
    /// </code>
    /// </summary>
    public sealed class LobbyService : MonoBehaviour, IGameService, ITickService
    {
        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartLobby;
        [SerializeField] private int tickPriority = ServicePriorities.TickLobby;

        [Header("Gates")]
        [SerializeField] private List<LobbyGate> gates = new List<LobbyGate>();
        [Tooltip("How far in front of a gate its doorstep is, in world units.")]
        [SerializeField, Min(0f)] private float doorstepOffset = 1.3f;
        [Tooltip("How close to a doorstep the hero must stand to pick that gate.")]
        [SerializeField, Min(0.1f)] private float reach = 1.7f;

        private readonly List<Vector2> doorsteps = new List<Vector2>(8);
        private GameSession session;
        private SaveService save;
        private PlayerService player;
        private StageService stages;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        public IReadOnlyList<LobbyGate> Gates => gates;

        /// <summary>The gate the hero stands at, or -1.</summary>
        public int Selected { get; private set; } = -1;

        /// <summary>Raised with the new gate index (or -1) when the hero steps up to a gate or away.</summary>
        public event Action<int> OnSelectionChanged;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            player = services.Get<PlayerService>();
            stages = services.Get<StageService>();
            services.TryGet(out save);
            Selected = -1;
            doorsteps.Clear();
            foreach (LobbyGate gate in gates)
            {
                Vector2 at = gate.Anchor != null ? GroundPlane.FromWorld(gate.Anchor.position) : new Vector2(float.MaxValue, float.MaxValue);
                // A voxel model's front faces the camera (-z) at yaw 0: the opposite of its transform's forward.
                Vector2 front = gate.Anchor != null ? -GroundPlane.FromWorld(gate.Anchor.forward).normalized : Vector2.down;
                if (front.sqrMagnitude < 0.5f) front = Vector2.down;
                doorsteps.Add(at + front * doorstepOffset);
            }
        }

        public void Tick(float deltaTime)
        {
            if (!session.IsRunning) return;

            int picked = GatePicker.Nearest(player.Position, doorsteps, reach);
            if (picked != Selected)
            {
                Selected = picked;
                OnSelectionChanged?.Invoke(picked);
            }

            for (int i = 0; i < gates.Count && i < 9; i++)
            {
                if (GameInput.ChoicePressed(i, includeGamepad: false))
                {
                    TryEnter(i);
                    return;
                }
            }
            if (Selected >= 0 && GameInput.ConfirmPressed) TryEnter(Selected);
        }

        /// <summary>True if gate <paramref name="index"/>'s stage is open (its previous stage cleared, per the save file).</summary>
        public bool IsOpen(int index) =>
            index >= 0 && index < gates.Count && (save == null || save.IsUnlocked(gates[index].Stage));

        /// <summary>Raised when the hero tries a locked gate, with its index.</summary>
        public event Action<int> OnGateLocked;

        /// <summary>Goes through gate <paramref name="index"/> if its stage is open; otherwise raises <see cref="OnGateLocked"/>.</summary>
        public void TryEnter(int index)
        {
            if (index < 0 || index >= gates.Count) return;
            if (IsOpen(index)) stages.Enter(gates[index].Stage);
            else OnGateLocked?.Invoke(index);
        }
    }
}
