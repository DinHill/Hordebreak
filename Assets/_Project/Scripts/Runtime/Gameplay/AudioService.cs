using System.Collections.Generic;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// Every sound: a pool of audio sources made before play, fed by the other services' events (weapons firing and
    /// hitting, monsters dying, gems, level-ups, chests, bosses, the run's end). Each <see cref="SfxCue"/> keeps a crowd
    /// from turning into noise: a minimum interval between plays and a cap on copies at once; past the pool's size the
    /// oldest sound is cut. XP gems picked up in quick succession rise in pitch. Volumes come from the player's options
    /// (<see cref="SaveService"/>). Music: the lobby and boss tracks cross-fade with the stage's, which plays as three
    /// stems started together and kept running, the later ones fading in as the run goes on (<see cref="MusicLayers"/>);
    /// under a boss the stems fall silent but keep their place. A stage with no stems plays the shared stage track.
    /// Design: GDD "Audio".
    /// <code>
    /// services.Get&lt;AudioService&gt;().Play(audioConfig.UiClick);
    /// </code>
    /// </summary>
    public sealed class AudioService : MonoBehaviour, IGameService, ITickService
    {
        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartAudio;
        [SerializeField] private int tickPriority = ServicePriorities.TickAudio;

        private GameSession session;
        private SaveService save;
        private AudioConfig config;
        private AudioSource[] sources = new AudioSource[0];
        private SfxCue[] playing = new SfxCue[0];
        private float[] startedAt = new float[0];
        private readonly Dictionary<SfxCue, float> lastPlayed = new Dictionary<SfxCue, float>(256);
        private AudioSource musicA, musicB;
        private readonly AudioSource[] layers = new AudioSource[LayerCount];
        private MusicTrack stageTrack;
        private bool layersWanted;
        private const int LayerCount = 3;
        private AudioSource ambience;
        private AudioClip musicWanted;
        private float gemStreak, lastGemAt = float.NegativeInfinity;
        private bool lobby;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        /// <summary>The shared sounds (interface clicks, pickups): null on a scene whose RunConfig has none.</summary>
        public AudioConfig Config => config;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            services.TryGet(out save);
            config = session.Config.Audio;
            lastPlayed.Clear();
            gemStreak = 0f;
            lastGemAt = float.NegativeInfinity;
            MakeSources(config != null ? config.Voices : 16);

            stageTrack = null;
            if (services.TryGet(out StageService stages))
            {
                lobby = stages.IsLobby;
                if (!lobby && stages.Stage != null && !stages.Stage.Music.IsEmpty) stageTrack = stages.Stage.Music;
            }
            if (services.TryGet(out WeaponService weapons))
            {
                weapons.OnFired += (w, at, angle) => Play(w.FireSfx);
                weapons.OnStrike += (w, at) => Play(w.HitSfx);
            }
            if (services.TryGet(out ProjectileService projectiles)) projectiles.OnHit += (p, e) => Play(p.Weapon.HitSfx);
            if (services.TryGet(out EnemyService enemies))
            {
                enemies.OnEnemyKilled += OnEnemyKilled;
                enemies.OnEnemySpawned += OnEnemySpawned;
            }
            EndlessConfig endless = session.Config.Endless;
            if (endless != null)
            {
                // Dawn's bell as the horde turns to ash; a bell at each new loop of the night.
                session.OnDawn += () => Play(endless.DawnSfx);
                session.OnLoopStarted += loop => Play(endless.LoopSfx);
            }
            if (services.TryGet(out HostileShotService hostile)) hostile.OnFired += (shot, at) => Play(shot.FireSfx);
            if (services.TryGet(out TelegraphService telegraphs)) telegraphs.OnLanded += (cue, at) => Play(cue);
            if (services.TryGet(out BossService bosses))
            {
                bosses.OnBossWarning += def => Play(config?.BossWarning);
                bosses.OnBossArrived += boss => Music(config?.BossMusic);
                bosses.OnBossDefeated += boss =>
                {
                    if (session.BossesAlive <= 0) HomeMusic();
                };
                bosses.OnAttackWindup += (attack, at) => Play(attack.WindupSfx);
                // Slams and rains land through the telegraphs, which play their own sound.
                bosses.OnAttackLanded += (attack, at) =>
                {
                    if (attack.Kind != BossAttackKind.Slam && attack.Kind != BossAttackKind.Rain) Play(attack.LandSfx);
                };
            }
            if (services.TryGet(out ChestService chests))
            {
                ChestConfig c = session.Config.Chests;
                chests.OnChestDropped += (kind, at) => Play(c?.DropSfx);
                chests.OnChestOpened += kind =>
                {
                    Play(c?.OpenSfx);
                    Play(c?.ItemSfx);
                    for (int i = 0; i < chests.RevealItems.Count; i++)
                    {
                        if (chests.RevealItems[i].Kind == OfferKind.Evolution) Play(c?.EvolveSfx);
                    }
                };
            }
            if (services.TryGet(out ProgressionService progression))
            {
                progression.OnChoicesOffered += choices => Play(config?.LevelUp);
                progression.OnUpgradeChosen += offer =>
                {
                    Play(config?.CardPick);
                    if (offer.Kind == OfferKind.Evolution) Play(session.Config.Chests?.EvolveSfx);
                };
            }
            if (services.TryGet(out PickupService pickups)) pickups.OnCollected += OnGem;
            if (services.TryGet(out PlayerService player)) player.OnDamaged += amount => Play(config?.PlayerHurt);
            session.OnGoldChanged += gold => Play(config?.GoldPickup);
            session.OnPhaseChanged += OnPhaseChanged;
            session.OnPauseChanged += paused => Play(config?.UiPause);

            HomeMusic();
        }

        /// <summary>
        /// Plays <paramref name="cue"/>, <paramref name="semitones"/> higher than its own random pitch. False when it is
        /// empty, played too recently, or at its copy cap.
        /// </summary>
        public bool Play(SfxCue cue, float semitones = 0f)
        {
            if (cue == null || cue.IsEmpty || sources.Length == 0) return false;
            float now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(cue, out float last) && now - last < cue.MinInterval) return false;

            int copies = 0, free = -1, oldest = 0;
            for (int i = 0; i < sources.Length; i++)
            {
                bool busy = sources[i].isPlaying;
                if (busy && playing[i] == cue) copies++;
                if (!busy && free < 0) free = i;
                if (startedAt[i] < startedAt[oldest]) oldest = i;
            }
            if (copies >= cue.MaxVoices) return false;
            int slot = free >= 0 ? free : oldest;

            AudioClip clip = Pick(cue.Clips);
            if (clip == null) return false;
            AudioSource source = sources[slot];
            source.Stop();
            source.clip = clip;
            source.pitch = Random.Range(cue.PitchMin, cue.PitchMax) * Mathf.Pow(2f, semitones / 12f);
            source.volume = cue.Volume * SfxVolume;
            source.Play();
            playing[slot] = cue;
            startedAt[slot] = now;
            lastPlayed[cue] = now;
            return true;
        }

        public void Tick(float deltaTime)
        {
            FadeMusic(Time.unscaledDeltaTime);
        }

        /// <summary>
        /// The weather's loop (GDD: "Weather system", Audio): plays <paramref name="clip"/> on its own looping player at
        /// <paramref name="level"/> (0 to 1, times the sound volume). A null clip or a level of 0 stops it.
        /// <code>audioService.Ambience(settings.Loop, settings.LoopVolume * intensity);</code>
        /// </summary>
        public void Ambience(AudioClip clip, float level)
        {
            if (ambience == null) return;
            if (clip == null || level <= 0f)
            {
                ambience.volume = 0f;
                if (ambience.isPlaying) ambience.Stop();
                return;
            }
            if (ambience.clip != clip) ambience.clip = clip;
            if (!ambience.isPlaying) ambience.Play();
            ambience.volume = Mathf.Clamp01(level) * SfxVolume;
        }

        private float SfxVolume => save != null ? save.Settings.masterVolume * save.Settings.sfxVolume : 0.8f;
        private float MusicVolume => save != null ? save.Settings.masterVolume * save.Settings.musicVolume : 0.5f;

        private void OnEnemyKilled(Enemy enemy)
        {
            EnemyDefinition def = enemy.Definition;
            WaveConfig waves = session.Config.Waves;
            if (def.IsBoss) Play(config?.BossDeath);
            else if (enemy.Elite && waves != null) Play(waves.EliteDeathSfx);
            Play(def.DeathSfx);
        }

        private void OnEnemySpawned(Enemy enemy)
        {
            if (enemy.Definition.IsBoss) Play(enemy.Definition.ArriveSfx);
            else if (enemy.Elite && session.Config.Waves != null) Play(session.Config.Waves.EliteSpawnSfx);
        }

        private void OnGem(Vector2 at, int value)
        {
            if (config == null) return;
            float now = Time.unscaledTime;
            gemStreak = now - lastGemAt <= config.GemStreakReset ? Mathf.Min(gemStreak + config.GemStreakStep, config.GemStreakMax) : 0f;
            lastGemAt = now;
            Play(value >= config.BigGemValue ? config.GemBig : config.GemPickup, gemStreak);
        }

        private void OnPhaseChanged(RunPhase phase)
        {
            if (phase == RunPhase.Won) Play(config?.RunWin);
            else if (phase == RunPhase.Lost)
            {
                Play(config?.PlayerDeath);
                Play(config?.RunLose);
            }
            if (RunPhaseRules.IsOver(phase)) Music(null);
        }

        private static AudioClip Pick(AudioClip[] clips)
        {
            int n = clips.Length;
            int start = Random.Range(0, n);
            for (int k = 0; k < n; k++)
            {
                AudioClip clip = clips[(start + k) % n];
                if (clip != null) return clip;
            }
            return null;
        }

        // The pool and the two music players, made once before play as children of this object.
        private void MakeSources(int voices)
        {
            if (sources.Length != voices)
            {
                foreach (AudioSource old in sources)
                {
                    if (old != null) Destroy(old.gameObject);
                }
                sources = new AudioSource[voices];
                for (int i = 0; i < voices; i++) sources[i] = MakeSource("Sfx " + i, false);
            }
            playing = new SfxCue[voices];
            startedAt = new float[voices];
            if (musicA == null) musicA = MakeSource("Music A", true);
            if (musicB == null) musicB = MakeSource("Music B", true);
            musicA.volume = musicB.volume = 0f;
            musicWanted = null;
            for (int i = 0; i < LayerCount; i++)
            {
                if (layers[i] == null) layers[i] = MakeSource("Music layer " + i, true);
                layers[i].volume = 0f;
                layers[i].Stop();
            }
            layersWanted = false;
            if (ambience == null)
            {
                ambience = MakeSource("Ambience", true);
                ambience.ignoreListenerPause = false; // the weather falls quiet with the world while paused
            }
            ambience.volume = 0f;
            ambience.Stop();
        }

        private AudioSource MakeSource(string label, bool loop)
        {
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            AudioSource source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true; // the interface still sounds while the run is paused
            return source;
        }

        // The scene's own music: the lobby's track, or the stage's layers (the shared stage track when it has none).
        private void HomeMusic()
        {
            if (lobby || stageTrack == null)
            {
                Music(lobby ? config?.LobbyMusic : config?.StageMusic);
                return;
            }
            Music(null);
            layersWanted = true;
            // All three start on the same frame and loop together; they keep running under a boss to stay in step.
            if (layers[0].isPlaying || layers[1].isPlaying || layers[2].isPlaying) return;
            for (int i = 0; i < LayerCount; i++)
            {
                layers[i].clip = stageTrack.Layer(i);
                layers[i].volume = 0f;
                if (layers[i].clip != null) layers[i].Play();
            }
        }

        // A hook: the wanted track fades in on whichever player is free while the other fades out. Null fades all out,
        // the stage's layers included.
        private void Music(AudioClip clip)
        {
            layersWanted = false;
            if (clip == musicWanted) return;
            musicWanted = clip;
            if (clip == null) return;
            AudioSource next = musicA.clip == clip ? musicA : musicB.clip == clip ? musicB : (musicA.volume <= musicB.volume ? musicA : musicB);
            if (next.clip != clip)
            {
                next.clip = clip;
                next.volume = 0f;
                next.Play();
            }
        }

        private void FadeMusic(float deltaTime)
        {
            if (musicA == null) return;
            float step = config != null && config.MusicFade > 0f ? deltaTime / config.MusicFade : 1f;
            float target = MusicVolume;
            Fade(musicA, step, target);
            Fade(musicB, step, target);
            FadeLayers(step, target);
        }

        // Each stem towards its share of the music volume for this point in the run; silent (still playing) when not wanted.
        private void FadeLayers(float step, float target)
        {
            if (stageTrack == null || config == null) return;
            float seconds = session.Elapsed;
            for (int i = 0; i < LayerCount; i++)
            {
                AudioSource layer = layers[i];
                if (layer == null || layer.clip == null) continue;
                float from = i == 0 ? 0f : i == 1 ? config.DrumsFrom : config.FullFrom;
                float want = layersWanted ? target * MusicLayers.Gain(seconds, from, config.LayerFade) : 0f;
                layer.volume = Mathf.MoveTowards(layer.volume, want, step * Mathf.Max(target, 0.01f));
            }
        }

        private void Fade(AudioSource source, float step, float target)
        {
            bool wanted = musicWanted != null && source.clip == musicWanted;
            source.volume = Mathf.MoveTowards(source.volume, wanted ? target : 0f, step * Mathf.Max(target, 0.01f));
            if (!wanted && source.volume <= 0f && source.isPlaying) source.Stop();
        }
    }
}
