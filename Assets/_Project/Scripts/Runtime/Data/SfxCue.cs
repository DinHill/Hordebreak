using System;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>
    /// One sound effect: a clip (one of several, picked at random), its volume and pitch range, and limits that keep a
    /// crowd from stacking it into noise: a minimum interval between plays and a cap on copies playing at once. Played by
    /// AudioService. Design: GDD, "Audio" (mixing for crowds).
    /// <code>audio.Play(weapon.FireSfx);</code>
    /// </summary>
    [Serializable]
    public sealed class SfxCue
    {
        [SerializeField] private AudioClip[] clips = new AudioClip[0];
        [SerializeField, Range(0f, 1f)] private float volume = 0.8f;
        [Tooltip("Each play picks a pitch between these (1 = as recorded).")]
        [SerializeField, Range(0.25f, 3f)] private float pitchMin = 0.95f;
        [SerializeField, Range(0.25f, 3f)] private float pitchMax = 1.05f;
        [Tooltip("Seconds before it can play again; plays in between are dropped.")]
        [SerializeField, Min(0f)] private float minInterval = 0.04f;
        [Tooltip("Copies playing at once; past it, new plays are dropped.")]
        [SerializeField, Min(1)] private int maxVoices = 4;

        public SfxCue() { }

        /// <summary>For the content builder and tests.</summary>
        public SfxCue(AudioClip[] clips, float volume = 0.8f, float pitchMin = 0.95f, float pitchMax = 1.05f, float minInterval = 0.04f, int maxVoices = 4)
        {
            this.clips = clips ?? new AudioClip[0];
            this.volume = volume;
            this.pitchMin = pitchMin;
            this.pitchMax = pitchMax;
            this.minInterval = minInterval;
            this.maxVoices = maxVoices;
        }

        public AudioClip[] Clips => clips;
        public float Volume => volume;
        public float PitchMin => pitchMin;
        public float PitchMax => Mathf.Max(pitchMin, pitchMax);
        public float MinInterval => minInterval;
        public int MaxVoices => maxVoices;

        /// <summary>True when there is nothing to play.</summary>
        public bool IsEmpty
        {
            get
            {
                if (clips == null) return true;
                for (int i = 0; i < clips.Length; i++) if (clips[i] != null) return false;
                return true;
            }
        }
    }
}
