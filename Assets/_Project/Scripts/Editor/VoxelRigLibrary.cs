using System;
using System.Collections.Generic;
using System.IO;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEditor;
using UnityEngine;

namespace Hordebreak.EditorTools
{
    /// <summary>
    /// Turns the voxel art pipeline's rig files (Art/Voxel/&lt;name&gt;.rig.json, written by tools/voxelart/build.py next
    /// to the part models' slice strips) into <see cref="VoxelRig"/> assets in Art/Voxel/Rigs. Lengths in the files are in
    /// voxels, in Unity's axes (x right, y up, z away from the camera; a rig's front faces -z); angles in degrees. Safe to
    /// run again: assets update in place. Run after <see cref="VoxelModelLibrary.ImportAll"/>, whose models the parts use.
    /// <code>
    /// Dictionary&lt;string, VoxelRig&gt; rigs = VoxelRigLibrary.ImportAll(VoxelModelLibrary.ImportAll());
    /// </code>
    /// </summary>
    public static class VoxelRigLibrary
    {
        public const string RigFolder = VoxelModelLibrary.Folder + "/Rigs";
        private const string RigSuffix = ".rig.json";

        [Serializable]
        private sealed class MotionJson
        {
            public string channel = "Pitch";
            public float amplitude, frequency, phase;
            public string gate = "Always";
            public bool rectify;
        }

        [Serializable]
        private sealed class PartJson
        {
            public string name, model;
            public int parent = -1;
            public float[] joint = new float[3];
            public float[] offset = new float[3];
            public MotionJson[] motions = new MotionJson[0];
        }

        [Serializable]
        private sealed class RigJson
        {
            public string name, source;
            public int pixelsPerVoxel = 1;
            public float height;
            public PartJson[] parts = new PartJson[0];
        }

        /// <summary>Imports or updates every rig under Art/Voxel. Returns them by name.</summary>
        public static Dictionary<string, VoxelRig> ImportAll(IReadOnlyDictionary<string, VoxelModel> models)
        {
            var result = new Dictionary<string, VoxelRig>();
            if (!AssetDatabase.IsValidFolder(VoxelModelLibrary.Folder)) return result;
            if (!AssetDatabase.IsValidFolder(RigFolder)) AssetDatabase.CreateFolder(VoxelModelLibrary.Folder, "Rigs");
            Material flash = VoxelModelLibrary.FlashMaterial();
            Material hurt = VoxelModelLibrary.HurtMaterial();
            Material actor = VoxelModelLibrary.ActorMaterial();
            Material silhouette = VoxelModelLibrary.SilhouetteMaterial();
            foreach (string file in Directory.GetFiles(VoxelModelLibrary.Folder, "*" + RigSuffix))
            {
                var data = JsonUtility.FromJson<RigJson>(File.ReadAllText(file));
                if (string.IsNullOrEmpty(data.name)) throw new InvalidOperationException("[Hordebreak] Rig file without a name: " + file);
                if (result.ContainsKey(data.name)) throw new InvalidOperationException("[Hordebreak] Two voxel rigs are called " + data.name);
                result.Add(data.name, Import(data, models, actor, flash, hurt, silhouette));
            }
            AssetDatabase.SaveAssets();
            return result;
        }

        private static VoxelRig Import(RigJson data, IReadOnlyDictionary<string, VoxelModel> models, Material actor, Material flash, Material hurt,
            Material silhouette)
        {
            float voxel = Mathf.Max(1, data.pixelsPerVoxel) / (float)PixelGrid.PixelsPerUnit;
            string path = RigFolder + "/" + data.name + ".asset";
            var rig = AssetDatabase.LoadAssetAtPath<VoxelRig>(path);
            if (rig == null)
            {
                rig = ScriptableObject.CreateInstance<VoxelRig>();
                AssetDatabase.CreateAsset(rig, path);
            }

            var so = new SerializedObject(rig);
            SerializedProperty parts = so.FindProperty("parts");
            parts.arraySize = data.parts.Length;
            for (int i = 0; i < data.parts.Length; i++)
            {
                PartJson p = data.parts[i];
                if (!models.TryGetValue(p.model ?? "", out VoxelModel model))
                    throw new InvalidOperationException($"[Hordebreak] Rig {data.name} part {p.name}: no voxel model '{p.model}'. Run: python tools/voxelart/build.py");
                if (p.parent >= i) throw new InvalidOperationException($"[Hordebreak] Rig {data.name} part {p.name}: its parent must come before it.");
                SerializedProperty e = parts.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("name").stringValue = p.name;
                e.FindPropertyRelative("model").objectReferenceValue = model;
                e.FindPropertyRelative("parent").intValue = p.parent;
                e.FindPropertyRelative("joint").vector3Value = Vec(p.joint) * voxel;
                e.FindPropertyRelative("meshOffset").vector3Value = Vec(p.offset) * voxel;
                SerializedProperty motions = e.FindPropertyRelative("motions");
                motions.arraySize = p.motions.Length;
                for (int m = 0; m < p.motions.Length; m++)
                {
                    MotionJson j = p.motions[m];
                    var channel = (RigChannel)Enum.Parse(typeof(RigChannel), j.channel, true);
                    SerializedProperty me = motions.GetArrayElementAtIndex(m);
                    me.FindPropertyRelative("Channel").intValue = (int)channel;
                    // Lift is authored in voxels; every other channel is degrees or a share.
                    me.FindPropertyRelative("Amplitude").floatValue = channel == RigChannel.Lift ? j.amplitude * voxel : j.amplitude;
                    me.FindPropertyRelative("Frequency").floatValue = j.frequency;
                    me.FindPropertyRelative("Phase").floatValue = j.phase;
                    me.FindPropertyRelative("Gate").intValue = (int)(RigGate)Enum.Parse(typeof(RigGate), j.gate, true);
                    me.FindPropertyRelative("Rectify").boolValue = j.rectify;
                }
            }
            so.FindProperty("material").objectReferenceValue = actor;
            so.FindProperty("flashMaterial").objectReferenceValue = flash;
            so.FindProperty("hurtMaterial").objectReferenceValue = hurt;
            so.FindProperty("silhouetteMaterial").objectReferenceValue = silhouette;
            so.FindProperty("height").floatValue = data.height * voxel;
            so.FindProperty("source").stringValue = data.source ?? "";
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rig);
            Debug.Log($"[Hordebreak] Voxel rig {data.name}: {data.parts.Length} parts.");
            return rig;
        }

        private static Vector3 Vec(float[] v) => v != null && v.Length >= 3 ? new Vector3(v[0], v[1], v[2]) : Vector3.zero;
    }
}
