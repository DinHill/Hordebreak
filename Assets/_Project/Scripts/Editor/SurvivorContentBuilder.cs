using System;
using System.Collections.Generic;
using System.IO;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using Hordebreak.Gameplay;
using Hordebreak.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Hordebreak.EditorTools
{
    /// <summary>
    /// Builds the survivor-like starter content and wires Game.unity: materials, the tuning assets
    /// (player, enemies, weapons, upgrades, waves, XP curve, run), the player, the ground, the camera,
    /// the HUD and every gameplay service. Safe to run again: it updates what exists and adds what is
    /// missing. Tuning assets that already exist keep their values unless you pick "Reset Tuning".
    /// Menu: Tools > Hordebreak. Headless: <c>-executeMethod Hordebreak.EditorTools.SurvivorContentBuilder.BuildBatch</c>.
    /// </summary>
    public static class SurvivorContentBuilder
    {
        private const string Root = "Assets/_Project";
        private const string MaterialsDir = Root + "/Art/Materials";
        private const string TexturesDir = Root + "/Art/Textures";
        private const string DataDir = Root + "/ScriptableObjects";
        private const string ScenePath = Root + "/Scenes/Game.unity";
        private const string HudUxmlPath = Root + "/UI/Hud.uxml";
        private const string PanelSettingsPath = Root + "/UI/PanelSettings.asset";
        private const string LitShader = "Universal Render Pipeline/Lit";

        private static bool overwriteTuning;

        [MenuItem("Tools/Hordebreak/Build Survivor Content")]
        public static void Build() => BuildAll(false);

        [MenuItem("Tools/Hordebreak/Build Survivor Content (Reset Tuning)")]
        private static void BuildResetTuning()
        {
            if (EditorUtility.DisplayDialog("Reset tuning?", "Overwrite every Hordebreak tuning asset with the starter values?", "Reset", "Cancel"))
                BuildAll(true);
        }

        /// <summary>Entry point for -executeMethod. Exits with code 1 on failure.</summary>
        public static void BuildBatch()
        {
            try
            {
                BuildAll(false);
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        private static void BuildAll(bool resetTuning)
        {
            overwriteTuning = resetTuning;
            EnsureFolder(MaterialsDir);
            EnsureFolder(TexturesDir);
            foreach (string sub in new[] { "Run", "Enemies", "Weapons", "Upgrades" }) EnsureFolder(DataDir + "/" + sub);

            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            Mesh sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            Mesh capsule = Resources.GetBuiltinResource<Mesh>("Capsule.fbx");

            // ---- Materials ----
            Material playerMat = LitMaterial("Player", new Color(0.25f, 0.55f, 1f), Color.black);
            Material shamblerMat = LitMaterial("Enemy_Shambler", new Color(0.75f, 0.2f, 0.2f), Color.black);
            Material runnerMat = LitMaterial("Enemy_Runner", new Color(1f, 0.55f, 0.15f), Color.black);
            Material bruteMat = LitMaterial("Enemy_Brute", new Color(0.45f, 0.2f, 0.6f), Color.black);
            Material wardenMat = LitMaterial("Enemy_Warden", new Color(0.15f, 0.15f, 0.18f), new Color(1f, 0.1f, 0.1f) * 1.5f);
            Material boltMat = LitMaterial("Projectile_Bolt", new Color(0.6f, 0.9f, 1f), new Color(0.4f, 0.8f, 1f) * 3f);
            Material novaMat = LitMaterial("Projectile_Nova", new Color(1f, 0.85f, 0.4f), new Color(1f, 0.7f, 0.2f) * 3f);
            Material gemMat = LitMaterial("Gem_Xp", new Color(0.3f, 1f, 0.5f), new Color(0.2f, 1f, 0.4f) * 2f);
            Material groundMat = LitMaterial("Ground", Color.white, Color.black);
            groundMat.SetTexture("_BaseMap", CheckerTexture());
            groundMat.SetTextureScale("_BaseMap", new Vector2(20f, 20f));
            EditorUtility.SetDirty(groundMat);

            // ---- Enemies ----
            EnemyDefinition shambler = Asset<EnemyDefinition>("Enemies/Shambler", a => Set(a,
                ("displayName", "Shambler"), ("maxHealth", 12f), ("moveSpeed", 2.2f), ("contactDamage", 6f),
                ("radius", 0.45f), ("xpDrop", 1), ("mesh", cube), ("material", shamblerMat), ("scale", new Vector3(0.8f, 1f, 0.8f))));
            EnemyDefinition runner = Asset<EnemyDefinition>("Enemies/Runner", a => Set(a,
                ("displayName", "Runner"), ("maxHealth", 7f), ("moveSpeed", 4.2f), ("contactDamage", 4f),
                ("radius", 0.35f), ("xpDrop", 1), ("mesh", cube), ("material", runnerMat), ("scale", new Vector3(0.55f, 0.7f, 0.55f))));
            EnemyDefinition brute = Asset<EnemyDefinition>("Enemies/Brute", a => Set(a,
                ("displayName", "Brute"), ("maxHealth", 80f), ("moveSpeed", 1.6f), ("contactDamage", 15f),
                ("radius", 0.8f), ("xpDrop", 6), ("mesh", cube), ("material", bruteMat), ("scale", new Vector3(1.5f, 1.8f, 1.5f))));
            EnemyDefinition warden = Asset<EnemyDefinition>("Enemies/Warden", a => Set(a,
                ("displayName", "Warden"), ("maxHealth", 1500f), ("moveSpeed", 1.9f), ("contactDamage", 30f),
                ("radius", 1.4f), ("xpDrop", 60), ("mesh", cube), ("material", wardenMat), ("scale", new Vector3(2.6f, 3.2f, 2.6f))));

            // ---- Weapons ----
            WeaponDefinition bolt = Asset<WeaponDefinition>("Weapons/ArcBolt", a => Set(a,
                ("displayName", "Arc Bolt"), ("description", "Fires at the nearest enemy."),
                ("pattern", WeaponPattern.AimedAtNearest), ("damage", 10f), ("cooldown", 0.8f), ("projectiles", 1),
                ("spreadDegrees", 12f), ("pierce", 0), ("targetRange", 14f), ("projectileSpeed", 18f),
                ("projectileLifetime", 1.2f), ("projectileRadius", 0.3f), ("mesh", sphere), ("material", boltMat),
                ("scale", new Vector3(0.35f, 0.35f, 0.6f))));
            WeaponDefinition nova = Asset<WeaponDefinition>("Weapons/NovaRing", a => Set(a,
                ("displayName", "Nova Ring"), ("description", "Bursts in a ring around you."),
                ("pattern", WeaponPattern.Radial), ("damage", 8f), ("cooldown", 2.4f), ("projectiles", 10),
                ("spreadDegrees", 360f), ("pierce", 2), ("targetRange", 0f), ("projectileSpeed", 10f),
                ("projectileLifetime", 0.8f), ("projectileRadius", 0.4f), ("mesh", sphere), ("material", novaMat),
                ("scale", new Vector3(0.5f, 0.5f, 0.5f))));
            WeaponDefinition fan = Asset<WeaponDefinition>("Weapons/ShardFan", a => Set(a,
                ("displayName", "Shard Fan"), ("description", "Sprays shards the way you are moving."),
                ("pattern", WeaponPattern.Facing), ("damage", 6f), ("cooldown", 1.1f), ("projectiles", 5),
                ("spreadDegrees", 50f), ("pierce", 1), ("targetRange", 0f), ("projectileSpeed", 16f),
                ("projectileLifetime", 0.6f), ("projectileRadius", 0.25f), ("mesh", cube), ("material", boltMat),
                ("scale", new Vector3(0.2f, 0.2f, 0.5f))));

            // ---- Upgrades ----
            var upgrades = new List<Object>
            {
                Upgrade("Vitality", "Vitality", "+20 max health.", UpgradeKind.MaxHealth, 20f, 5, 1f),
                Upgrade("Mend", "Mend", "Heal 40 health.", UpgradeKind.Heal, 40f, 99, 0.4f),
                Upgrade("Swiftness", "Swiftness", "+10% move speed.", UpgradeKind.MoveSpeed, 10f, 5, 1f),
                Upgrade("Magnet", "Magnet", "+30% pickup radius.", UpgradeKind.PickupRadius, 30f, 4, 0.8f),
                Upgrade("Power", "Power", "+15% damage.", UpgradeKind.Damage, 15f, 8, 1.2f),
                Upgrade("Haste", "Haste", "Weapons fire 8% faster.", UpgradeKind.Cooldown, 8f, 6, 1.2f),
                Upgrade("Multishot", "Multishot", "+1 projectile for every weapon.", UpgradeKind.ExtraProjectile, 1f, 4, 0.7f),
                Upgrade("Piercing", "Piercing", "Projectiles pass through 1 more enemy.", UpgradeKind.Pierce, 1f, 3, 0.7f),
                Upgrade("Velocity", "Velocity", "+15% projectile speed.", UpgradeKind.ProjectileSpeed, 15f, 4, 0.6f),
                Upgrade("Wisdom", "Wisdom", "+10% XP from gems.", UpgradeKind.XpGain, 10f, 5, 0.6f),
                Upgrade("Regeneration", "Regeneration", "Regenerate 0.5 health per second.", UpgradeKind.Regeneration, 0.5f, 4, 0.6f),
                Upgrade("Unlock_NovaRing", "Nova Ring", "New weapon: a burst of bolts all around you.", UpgradeKind.NewWeapon, 0f, 1, 1.5f, nova),
                Upgrade("Unlock_ShardFan", "Shard Fan", "New weapon: shards fanned where you move.", UpgradeKind.NewWeapon, 0f, 1, 1.5f, fan),
            };

            // ---- Run tuning ----
            PlayerConfig player = Asset<PlayerConfig>("Run/PlayerConfig", a => Set(a,
                ("maxHealth", 100f), ("moveSpeed", 5.5f), ("pickupRadius", 2.5f), ("regeneration", 0f),
                ("invulnerabilitySeconds", 0.4f), ("radius", 0.5f)));
            ProgressionConfig progression = Asset<ProgressionConfig>("Run/ProgressionConfig", a => Set(a,
                ("baseXp", 5), ("linearGrowth", 6), ("exponentialGrowth", 1.03f), ("choicesPerLevel", 3)));
            PickupConfig pickups = Asset<PickupConfig>("Run/PickupConfig", a => Set(a,
                ("maxGems", 400), ("magnetSpeed", 14f), ("collectRadius", 0.6f), ("mesh", cube), ("material", gemMat),
                ("scale", new Vector3(0.28f, 0.28f, 0.28f))));
            WaveConfig waves = Asset<WaveConfig>("Run/WaveConfig", a =>
            {
                Set(a, ("maxAliveEnemies", 600), ("spawnDistanceMin", 18f), ("spawnDistanceMax", 22f),
                    ("despawnDistance", 40f), ("separation", 4f), ("gridCellSize", 2f));
                SetWaves(a, new[]
                {
                    new SpawnWave(shambler, 0f, 600f, 0.8f, 5f, 3),
                    new SpawnWave(runner, 45f, 600f, 0.3f, 3.5f),
                    new SpawnWave(brute, 120f, 600f, 0.05f, 0.7f),
                    new SpawnWave(runner, 240f, 250f, 0f, 0f, 30),
                    new SpawnWave(warden, 300f, 0f, 0f, 0f, 1),
                    new SpawnWave(warden, 540f, 0f, 0f, 0f, 2),
                });
            });
            RunConfig run = Asset<RunConfig>("Run/RunConfig", a =>
            {
                Set(a, ("runDuration", 600f), ("arenaHalfSize", 150f), ("randomSeed", 0), ("maxProjectiles", 500),
                    ("player", player), ("waves", waves), ("progression", progression), ("pickups", pickups),
                    ("startingWeapon", bolt));
                SetObjectList(a, "upgrades", upgrades);
            });

            AssetDatabase.SaveAssets();
            string runPath = AssetDatabase.GetAssetPath(run);
            string playerMatPath = AssetDatabase.GetAssetPath(playerMat);
            string groundMatPath = AssetDatabase.GetAssetPath(groundMat);
            WireScene(runPath, playerMatPath, groundMatPath, capsule, cube);
            AssetDatabase.SaveAssets();
            Debug.Log("[Hordebreak] Survivor content built and Game.unity wired. Press Play.");
        }

        // ---------------- Scene ----------------

        private static void WireScene(string runPath, string playerMatPath, string groundMatPath, Mesh capsule, Mesh cube)
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // Opening a scene in Single mode unloads unreferenced assets, so objects made earlier in
            // this call can be gone: load them again by path.
            var run = AssetDatabase.LoadAssetAtPath<RunConfig>(runPath);
            var playerMat = AssetDatabase.LoadAssetAtPath<Material>(playerMatPath);
            var groundMat = AssetDatabase.LoadAssetAtPath<Material>(groundMatPath);
            if (run == null || playerMat == null || groundMat == null)
                throw new InvalidOperationException("[Hordebreak] Content assets did not reload after opening the scene.");

            GameObject systems = FindOrCreateRoot(scene, "Systems");
            GameObject game = FindOrCreateChild(systems.transform, "Game");
            Set(GetOrAdd<GameSession>(game), ("config", run));
            GetOrAdd<EnemyService>(game);
            GetOrAdd<EnemySpawner>(game);
            GetOrAdd<ProjectileService>(game);
            GetOrAdd<WeaponService>(game);
            GetOrAdd<PickupService>(game);
            GetOrAdd<ProgressionService>(game);

            // Player: the root moves; the model sits on the ground; a nose shows which way it faces.
            GameObject playerRoot = FindOrCreateRoot(scene, "Player");
            playerRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Set(GetOrAdd<PlayerService>(playerRoot), ("body", playerRoot.transform));
            GameObject model = FindOrCreateChild(playerRoot.transform, "Model");
            model.transform.SetLocalPositionAndRotation(new Vector3(0f, 1f, 0f), Quaternion.identity);
            model.transform.localScale = new Vector3(0.9f, 1f, 0.9f);
            MeshVisual(model, capsule, playerMat);
            GameObject nose = FindOrCreateChild(playerRoot.transform, "Nose");
            nose.transform.SetLocalPositionAndRotation(new Vector3(0f, 1.3f, 0.45f), Quaternion.identity);
            nose.transform.localScale = new Vector3(0.3f, 0.2f, 0.4f);
            MeshVisual(nose, cube, playerMat);

            // Ground: a plane the size of the arena (the built-in plane is 10 x 10 units).
            GameObject environment = FindOrCreateRoot(scene, "Environment");
            GameObject ground = FindOrCreateChild(environment.transform, "Ground");
            ground.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            float size = run.ArenaHalfSize * 2f / 10f;
            ground.transform.localScale = new Vector3(size, 1f, size);
            MeshVisual(ground, Resources.GetBuiltinResource<Mesh>("Plane.fbx"), groundMat);
            groundMat.SetTextureScale("_BaseMap", new Vector2(run.ArenaHalfSize / 8f, run.ArenaHalfSize / 8f));

            // Camera.
            Camera camera = Object.FindAnyObjectByType<Camera>();
            if (camera == null)
            {
                var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
                SceneManager.MoveGameObjectToScene(cameraObject, scene);
                camera = cameraObject.AddComponent<Camera>();
                cameraObject.AddComponent<AudioListener>();
            }
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.05f, 0.06f, 0.1f);
            camera.fieldOfView = 50f;
            camera.farClipPlane = 300f;
            camera.transform.SetPositionAndRotation(new Vector3(0f, 18f, -10f), Quaternion.LookRotation(new Vector3(0f, -18f, 10f)));
            GetOrAdd<CameraFollow>(camera.gameObject);

            // HUD.
            GameObject ui = FindOrCreateRoot(scene, "UI");
            GameObject hud = FindOrCreateChild(ui.transform, "Hud");
            UIDocument document = GetOrAdd<UIDocument>(hud);
            document.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(HudUxmlPath);
            if (document.visualTreeAsset == null) Debug.LogError("[Hordebreak] " + HudUxmlPath + " did not import.");
            EditorUtility.SetDirty(document);
            Set(GetOrAdd<HudView>(hud), ("document", document));

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + ScenePath);
        }

        private static GameObject FindOrCreateRoot(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == name) return root;
            }
            var created = new GameObject(name);
            SceneManager.MoveGameObjectToScene(created, scene);
            return created;
        }

        private static GameObject FindOrCreateChild(Transform parent, string name)
        {
            Transform found = parent.Find(name);
            if (found != null) return found.gameObject;
            var created = new GameObject(name);
            created.transform.SetParent(parent, false);
            return created;
        }

        private static T GetOrAdd<T>(GameObject host) where T : Component
        {
            T existing = host.GetComponent<T>();
            return existing != null ? existing : host.AddComponent<T>();
        }

        private static void MeshVisual(GameObject host, Mesh mesh, Material material)
        {
            GetOrAdd<MeshFilter>(host).sharedMesh = mesh;
            MeshRenderer renderer = GetOrAdd<MeshRenderer>(host);
            renderer.sharedMaterial = material;
        }

        // ---------------- Assets ----------------

        private static T Asset<T>(string relativePath, Action<T> fill) where T : ScriptableObject
        {
            string path = DataDir + "/" + relativePath + ".asset";
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            bool created = asset == null;
            if (created)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            if (created || overwriteTuning)
            {
                fill(asset);
                EditorUtility.SetDirty(asset);
            }
            return asset;
        }

        private static UpgradeDefinition Upgrade(string file, string title, string description, UpgradeKind kind,
            float amount, int maxStacks, float weight, WeaponDefinition weapon = null)
        {
            return Asset<UpgradeDefinition>("Upgrades/" + file, a => Set(a,
                ("title", title), ("description", description), ("kind", kind), ("amount", amount),
                ("maxStacks", maxStacks), ("weight", weight), ("weapon", weapon)));
        }

        private static Material LitMaterial(string name, Color color, Color emission)
        {
            string path = MaterialsDir + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find(LitShader);
                if (shader == null) throw new InvalidOperationException("Shader not found: " + LitShader + ". Is URP set up?");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.enableInstancing = true;
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.25f);
            if (emission.maxColorComponent > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                material.DisableKeyword("_EMISSION");
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Texture2D CheckerTexture()
        {
            string path = TexturesDir + "/GroundChecker.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            const int size = 64;
            const int cell = 8;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "GroundChecker",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Repeat
            };
            var dark = new Color(0.11f, 0.13f, 0.12f);
            var light = new Color(0.14f, 0.17f, 0.15f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool odd = ((x / cell) + (y / cell)) % 2 == 1;
                    bool line = x % (cell * 4) == 0 || y % (cell * 4) == 0;
                    texture.SetPixel(x, y, line ? new Color(0.2f, 0.24f, 0.22f) : odd ? light : dark);
                }
            }
            texture.Apply(true);
            AssetDatabase.CreateAsset(texture, path);
            return texture;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        // ---------------- Serialized fields (the data classes keep them private) ----------------

        private static void Set(Object target, params (string name, object value)[] values)
        {
            var so = new SerializedObject(target);
            foreach ((string name, object value) in values)
            {
                SerializedProperty property = so.FindProperty(name);
                if (property == null) throw new InvalidOperationException($"{target.GetType().Name} has no serialized field '{name}'.");
                Assign(property, value);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Assign(SerializedProperty property, object value)
        {
            switch (value)
            {
                case null: property.objectReferenceValue = null; break;
                case float f: property.floatValue = f; break;
                case int i: property.intValue = i; break;
                case bool b: property.boolValue = b; break;
                case string s: property.stringValue = s; break;
                case Vector3 v: property.vector3Value = v; break;
                case Enum e: property.intValue = Convert.ToInt32(e); break;
                case Object o: property.objectReferenceValue = o; break;
                default: throw new InvalidOperationException("Unsupported value type " + value.GetType().Name);
            }
        }

        private static void SetObjectList(Object target, string name, IList<Object> items)
        {
            var so = new SerializedObject(target);
            SerializedProperty list = so.FindProperty(name);
            list.arraySize = items.Count;
            for (int i = 0; i < items.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetWaves(WaveConfig target, IList<SpawnWave> waves)
        {
            var so = new SerializedObject(target);
            SerializedProperty list = so.FindProperty("waves");
            list.arraySize = waves.Count;
            for (int i = 0; i < waves.Count; i++)
            {
                SerializedProperty element = list.GetArrayElementAtIndex(i);
                SpawnWave wave = waves[i];
                element.FindPropertyRelative("enemy").objectReferenceValue = wave.Enemy;
                element.FindPropertyRelative("startTime").floatValue = wave.StartTime;
                element.FindPropertyRelative("endTime").floatValue = wave.EndTime;
                element.FindPropertyRelative("rateAtStart").floatValue = wave.RateAtStart;
                element.FindPropertyRelative("rateAtEnd").floatValue = wave.RateAtEnd;
                element.FindPropertyRelative("burstCount").intValue = wave.BurstCount;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
