using System;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>
    /// A stage's music: one loop in three stems of the same length that play together and sum to the full arrangement
    /// (tools/audio/build_music.py). The calm stem plays from the start; the drums and the full layer fade in as the
    /// night goes on (<see cref="AudioConfig.DrumsFrom"/>, <see cref="AudioConfig.FullFrom"/>). Design: GDD "Audio".
    /// </summary>
    [Serializable]
    public sealed class MusicTrack
    {
        [SerializeField] private AudioClip calm;
        [SerializeField] private AudioClip drums;
        [SerializeField] private AudioClip full;

        public MusicTrack() { }

        public MusicTrack(AudioClip calm, AudioClip drums, AudioClip full)
        {
            this.calm = calm;
            this.drums = drums;
            this.full = full;
        }

        public AudioClip Calm => calm;
        public AudioClip Drums => drums;
        public AudioClip Full => full;

        /// <summary>True when the stage has no layers (it plays the shared stage music, if any).</summary>
        public bool IsEmpty => calm == null && drums == null && full == null;

        /// <summary>The stem for layer 0 (calm), 1 (drums) or 2 (full); null for any other.</summary>
        public AudioClip Layer(int index) => index == 0 ? calm : index == 1 ? drums : index == 2 ? full : null;
    }
}
