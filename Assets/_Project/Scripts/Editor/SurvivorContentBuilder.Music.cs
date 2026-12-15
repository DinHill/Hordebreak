using Hordebreak.Data;
using UnityEditor;
using UnityEngine;

namespace Hordebreak.EditorTools
{
    /// <summary>
    /// The music (GDD: Audio): the lobby and boss tracks on the shared AudioConfig and each stage's three stems on its
    /// StageDefinition, from Assets/_Project/Audio/Music (python tools/audio/build_music.py). Imports every track as
    /// compressed Vorbis, loaded in the background. A missing file warns and leaves the slot empty: the hook plays nothing.
    /// </summary>
    public static partial class SurvivorContentBuilder
    {
        private const string MusicDir = Root + "/Audio/Music";
        private const float MusicQuality = 0.55f;
        private static readonly string[] StageMusicIds = { "GraveyardForest", "DrownedChapel", "OssuaryHills", "AshenAbbey", "FrostfellBarrows" };

        private static void BuildMusic(AudioConfig audio)
        {
            Set(audio, ("drumsFrom", 180f), ("fullFrom", 480f), ("layerFade", 8f));
            Put(audio, "lobbyMusic", MusicClip("Music_Lobby_Calm"));
            Put(audio, "bossMusic", MusicClip("Music_Boss_Full"));
            EditorUtility.SetDirty(audio);

            foreach (string id in StageMusicIds)
            {
                var stage = AssetDatabase.LoadAssetAtPath<StageDefinition>($"{DataDir}/Stages/{id}.asset");
                if (stage == null)
                {
                    Debug.LogWarning($"[Hordebreak] No stage '{id}' for its music.");
                    continue;
                }
                string name = "Music_" + id;
                Put(stage, "music", new MusicTrack(MusicClip(name + "_Calm"), MusicClip(name + "_Drums"), MusicClip(name + "_Full")));
                EditorUtility.SetDirty(stage);
            }
        }

        private static AudioClip MusicClip(string name)
        {
            string path = $"{MusicDir}/{name}.wav";
            if (AssetImporter.GetAtPath(path) is AudioImporter importer)
            {
                AudioImporterSampleSettings s = importer.defaultSampleSettings;
                if (s.loadType != AudioClipLoadType.CompressedInMemory || s.compressionFormat != AudioCompressionFormat.Vorbis ||
                    !Mathf.Approximately(s.quality, MusicQuality) || !importer.loadInBackground)
                {
                    s.loadType = AudioClipLoadType.CompressedInMemory;
                    s.compressionFormat = AudioCompressionFormat.Vorbis;
                    s.quality = MusicQuality;
                    importer.defaultSampleSettings = s;
                    importer.loadInBackground = true;
                    importer.SaveAndReimport();
                }
            }
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) Debug.LogWarning($"[Hordebreak] No music '{name}'. Run: python tools/audio/build_music.py");
            return clip;
        }
    }
}
