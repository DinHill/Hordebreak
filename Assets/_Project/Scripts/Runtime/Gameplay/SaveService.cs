using System;
using System.Collections.Generic;
using System.IO;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// The save file: loads <see cref="SaveData"/> when the scene starts and writes it when a run ends or an option
    /// changes. On desktop the file lives in <see cref="Application.persistentDataPath"/>; each write goes to a temporary
    /// file first and the previous save is kept as a backup, which is read if the main file is missing or damaged. In a
    /// web build the same JSON text and its backup are kept in PlayerPrefs, which the browser stores in IndexedDB: the
    /// browser's file system is in memory and would be lost on reload. Records each
    /// finished run on its stage (gold banked, best time, cleared), and says which stages are open. Design: GDD "Save and meta".
    /// <code>
    /// var save = services.Get&lt;SaveService&gt;();
    /// if (!save.IsUnlocked(stage)) return;            // a locked lobby gate
    /// save.Settings.sfxVolume = 0.5f; save.SaveSettings();
    /// </code>
    /// </summary>
    public sealed class SaveService : MonoBehaviour, IGameService
    {
        public const string FileName = "hordebreak_save.json";
        private const string BackupSuffix = ".bak";
        private const string TempSuffix = ".tmp";
        private const string PrefsKey = "hordebreak_save";

        /// <summary>True in a web build: the save goes to PlayerPrefs (the browser's IndexedDB) instead of a file.</summary>
        private static bool InBrowser => Application.platform == RuntimePlatform.WebGLPlayer;

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartSave;

        private GameSession session;
        private StageService stages;
        private string path;
        private bool recorded;
        private readonly List<string> order = new List<string>(8);

        public int StartPriority => startPriority;

        /// <summary>Everything saved. Change it, then call <see cref="Save"/> (or <see cref="SaveSettings"/>).</summary>
        public SaveData Data { get; private set; } = new SaveData();

        public GameSettings Settings => Data.settings;

        /// <summary>True when this run beat its stage's best time (set when the run ends).</summary>
        public bool NewBest { get; private set; }

        /// <summary>Raised after the options change, so audio and the camera pick them up.</summary>
        public event Action<GameSettings> OnSettingsChanged;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            services.TryGet(out stages);
            path = Path.Combine(Application.persistentDataPath, FileName);
            recorded = false;
            NewBest = false;
            Data = Load(path);

            order.Clear();
            if (stages != null && stages.Catalog != null)
            {
                foreach (StageDefinition stage in stages.Catalog.Stages) order.Add(stage != null ? stage.name : "");
            }
            session.OnPhaseChanged += OnPhaseChanged;
        }

        /// <summary>True if <paramref name="stage"/> is open: the first stage, or one whose previous stage is cleared. Unknown stages are open.</summary>
        public bool IsUnlocked(StageDefinition stage)
        {
            if (stage == null) return false;
            int index = order.IndexOf(stage.name);
            return index < 0 || Data.IsUnlocked(order, index);
        }

        /// <summary>The best time on <paramref name="stage"/>, in seconds (0: never played).</summary>
        public float BestSeconds(StageDefinition stage) => stage != null ? Data.BestSeconds(stage.name) : 0f;

        public bool IsCleared(StageDefinition stage) => stage != null && Data.IsCleared(stage.name);

        /// <summary>
        /// Tells listeners the options changed without writing the file: for live sliders. Call <see cref="SaveSettings"/>
        /// once when the player is done.
        /// </summary>
        public void PreviewSettings()
        {
            Settings.Clamp();
            OnSettingsChanged?.Invoke(Settings);
        }

        /// <summary>Writes the options and tells listeners they changed.</summary>
        public void SaveSettings()
        {
            Settings.Clamp();
            Save();
            OnSettingsChanged?.Invoke(Settings);
        }

        private void OnPhaseChanged(RunPhase phase)
        {
            if (recorded || !RunPhaseRules.IsOver(phase)) return;
            if (stages != null && stages.IsLobby) return;
            recorded = true;
            string id = stages != null && stages.Stage != null ? stages.Stage.name : "";
            NewBest = Data.RecordRun(id, session.Elapsed, phase == RunPhase.Won, session.Gold, session.Kills);
            Save();
        }

        /// <summary>Writes the save file: to a temporary file, then over the old one, which becomes the backup.</summary>
        public void Save()
        {
            if (string.IsNullOrEmpty(path)) return;
            if (InBrowser)
            {
                string previous = PlayerPrefs.GetString(PrefsKey, "");
                if (previous.Length > 0) PlayerPrefs.SetString(PrefsKey + BackupSuffix, previous);
                PlayerPrefs.SetString(PrefsKey, Data.ToJson());
                PlayerPrefs.Save();
                return;
            }
            try
            {
                string temp = path + TempSuffix;
                File.WriteAllText(temp, Data.ToJson());
                if (File.Exists(path)) File.Replace(temp, path, path + BackupSuffix);
                else File.Move(temp, path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"[Hordebreak] Could not write the save file at {path}: {e.Message}", this);
            }
        }

        // The main file, else the backup, else a new save. A damaged file is reported, never thrown.
        private SaveData Load(string file)
        {
            if (InBrowser)
            {
                SaveData stored = SaveData.FromJson(PlayerPrefs.GetString(PrefsKey, ""))
                                  ?? SaveData.FromJson(PlayerPrefs.GetString(PrefsKey + BackupSuffix, ""));
                return stored ?? new SaveData();
            }
            SaveData data = Read(file) ?? Read(file + BackupSuffix);
            if (data != null) return data;
            if (File.Exists(file)) Debug.LogWarning($"[Hordebreak] The save file at {file} could not be read; starting a new one.", this);
            return new SaveData();
        }

        private static SaveData Read(string file)
        {
            try
            {
                return File.Exists(file) ? SaveData.FromJson(File.ReadAllText(file)) : null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return null;
            }
        }
    }
}
