using Hordebreak.Core;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>
    /// The one camera every scene shares: the lobby and all five stages frame the player the same way and fade into fog
    /// at the same depth, so a stage only changes the colours and the moon (<see cref="StageMood"/>). Read by
    /// CameraFollow, which places the camera, and StageService, which sets the fog. Design: GDD, "Camera".
    /// </summary>
    [CreateAssetMenu(menuName = "Hordebreak/Camera Config", fileName = "CameraConfig")]
    public sealed class CameraConfig : ScriptableObject
    {
        [Header("Framing")]
        [Tooltip("Degrees the camera looks down from the horizon. 30 is classic 2:1 isometric; 90 is straight down.")]
        [SerializeField, Range(20f, 89f)] private float pitch = CameraRig.DefaultPitch;
        [Tooltip("Degrees the view is turned about the vertical. 45 runs the ground's grid along the screen's diagonals.")]
        [SerializeField, Range(-180f, 180f)] private float yaw = CameraRig.DefaultYaw;
        [Tooltip("World units across the view's height (orthographic). Enemies spawn past the edge of the view.")]
        [SerializeField, Min(4f)] private float visibleHeight = CameraRig.DefaultViewHeight;
        [Tooltip("How far back along its view the camera sits from the player: sets the clip range.")]
        [SerializeField, Min(5f)] private float distance = CameraRig.DefaultDistance;
        [Tooltip("How far past the player the camera draws (fog hides the cut).")]
        [SerializeField, Min(10f)] private float drawDistance = 45f;
        [Tooltip("How quickly the camera catches up (higher is tighter).")]
        [SerializeField, Min(0.1f)] private float sharpness = 8f;

        [Header("Fog")]
        [Tooltip("Distance from the camera where the fog begins. Keep it past Distance, so the player stands in clear air.")]
        [SerializeField, Min(0f)] private float fogStart = 30f;
        [Tooltip("Distance from the camera where the fog is solid.")]
        [SerializeField, Min(1f)] private float fogEnd = 60f;

        [Header("See-through")]
        [Tooltip("Height above the player's feet kept visible through props.")]
        [SerializeField, Min(0f)] private float focusHeight = 0.8f;
        [Tooltip("Radius of the see-through hole at the player, in world units. 0 turns it off.")]
        [SerializeField, Min(0f)] private float seeThroughRadius = 1.6f;

        [Header("Shake")]
        [Tooltip("Seconds a shake takes to settle.")]
        [SerializeField, Min(0.01f)] private float shakeSeconds = 0.25f;

        public float Pitch => pitch;
        public float Yaw => yaw;
        public float VisibleHeight => visibleHeight;
        public float Distance => distance;
        public float DrawDistance => drawDistance;
        public float Sharpness => sharpness;
        public float FogStart => fogStart;
        /// <summary>Always at least a unit past <see cref="FogStart"/>.</summary>
        public float FogEnd => Mathf.Max(fogEnd, fogStart + 1f);
        public float FocusHeight => focusHeight;
        public float SeeThroughRadius => seeThroughRadius;
        public float ShakeSeconds => shakeSeconds;
    }
}
