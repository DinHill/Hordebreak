using Hordebreak.Bootstrap;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>A fixed-angle top-down camera that follows the player smoothly, after everything has moved.</summary>
    public sealed class CameraFollow : MonoBehaviour, IGameService, ILateTickService
    {
        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartCamera;
        [SerializeField] private int lateTickPriority = ServicePriorities.LateTickCamera;

        [Header("Framing")]
        [Tooltip("Camera position relative to the player.")]
        [SerializeField] private Vector3 offset = new Vector3(0f, 18f, -10f);
        [Tooltip("How quickly the camera catches up (higher is tighter).")]
        [SerializeField, Min(0.1f)] private float sharpness = 8f;

        private PlayerService player;

        public int StartPriority => startPriority;
        public int LateTickPriority => lateTickPriority;

        public void Initialize(ServiceRegistry services)
        {
            player = services.Get<PlayerService>();
            transform.SetPositionAndRotation(Target(), Quaternion.LookRotation(-offset));
        }

        public void LateTick(float deltaTime)
        {
            float t = 1f - Mathf.Exp(-sharpness * Time.unscaledDeltaTime);
            transform.position = Vector3.Lerp(transform.position, Target(), t);
        }

        private Vector3 Target() => GroundPlane.ToWorld(player.Position, 0f) + offset;
    }
}
