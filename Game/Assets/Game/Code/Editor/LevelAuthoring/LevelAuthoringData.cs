using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Game.General;
using Game.Gameplay;
using UnityEditor;
using UnityEngine;

namespace Editor.LevelAuthoring
{
    /// <summary>Which LevelData array a volume lives in.</summary>
    public enum LevelVolumeKind
    {
        PlayerSpawn = 0,
        Teleport = 1,
        OtherSpawn = 2,
    }

    /// <summary>
    /// Shared helpers for the level authoring window, scene handles and validator.
    /// Reads LevelDataStorage's private array by reflection, so runtime code stays untouched.
    /// </summary>
    internal static class LevelAuthoringData
    {
        internal static readonly LevelVolumeKind[] AllKinds =
            { LevelVolumeKind.PlayerSpawn, LevelVolumeKind.Teleport, LevelVolumeKind.OtherSpawn };

        internal static readonly Color PlayerSpawnColor = new(0.35f, 1f, 0.45f);
        internal static readonly Color TeleportColor    = new(0.75f, 0.5f, 1f);
        internal static readonly Color OtherSpawnColor  = new(0.35f, 0.80f, 1f);

        private const string StorageArrayField = "levelDataArray";

        private static readonly FieldInfo LevelArrayField = typeof(LevelDataStorage)
            .GetField(StorageArrayField, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static string _sceneRootScriptGuid;

        // ---------- Storage ----------

        internal static LevelData[] GetLevels(LevelDataStorage storage)
        {
            if (storage == null)
                return Array.Empty<LevelData>();

            EnsureField();
            return (LevelData[])LevelArrayField.GetValue(storage) ?? Array.Empty<LevelData>();
        }

        internal static void SetLevels(LevelDataStorage storage, LevelData[] levels)
        {
            EnsureField();
            LevelArrayField.SetValue(storage, levels);
        }

        internal static List<LevelDataStorage> FindAllStorages()
        {
            var result = new List<LevelDataStorage>();
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(LevelDataStorage)))
            {
                var asset = AssetDatabase.LoadAssetAtPath<LevelDataStorage>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null)
                    result.Add(asset);
            }

            return result;
        }

        private static void EnsureField()
        {
            if (LevelArrayField == null)
                throw new MissingFieldException(nameof(LevelDataStorage), StorageArrayField);
        }

        // ---------- Volumes ----------

        internal static int Count(LevelData level, LevelVolumeKind kind)
        {
            if (level == null)
                return 0;

            return kind switch
            {
                LevelVolumeKind.PlayerSpawn => level.PlayerSpawnZones?.Length ?? 0,
                LevelVolumeKind.Teleport    => level.Teleports?.Length ?? 0,
                _                           => level.OtherSpawnZones?.Length ?? 0,
            };
        }

        internal static VolumeData GetVolume(LevelData level, LevelVolumeKind kind, int index)
        {
            if (index < 0 || index >= Count(level, kind))
                return null;

            return kind switch
            {
                LevelVolumeKind.PlayerSpawn => level.PlayerSpawnZones[index],
                LevelVolumeKind.Teleport    => level.Teleports[index]?.TeleportZone,
                _                           => level.OtherSpawnZones[index],
            };
        }

        internal static Color GetColor(LevelVolumeKind kind) => kind switch
        {
            LevelVolumeKind.PlayerSpawn => PlayerSpawnColor,
            LevelVolumeKind.Teleport    => TeleportColor,
            _                           => OtherSpawnColor,
        };

        internal static string GetTitle(LevelVolumeKind kind) => kind switch
        {
            LevelVolumeKind.PlayerSpawn => "Player Spawn Zones",
            LevelVolumeKind.Teleport    => "Teleports",
            _                           => "Other Spawn Zones",
        };

        internal static string GetPrefix(LevelVolumeKind kind) => kind switch
        {
            LevelVolumeKind.PlayerSpawn => "spawn",
            LevelVolumeKind.Teleport    => "teleport",
            _                           => "zone",
        };

        /// <summary>
        /// Same radius formula as the runtime VolumeSphere: |Size| / 2.
        /// </summary>
        internal static float GetSphereRadius(VolumeData volume) => volume.Size.ToVector3().magnitude / 2f;

        /// <summary>Uniform Size whose |Size| / 2 equals the given radius.</summary>
        internal static Vector3 SizeFromSphereRadius(float radius)
        {
            var component = 2f * Mathf.Max(0.01f, radius) / Mathf.Sqrt(3f);
            return new Vector3(component, component, component);
        }

        internal static Bounds GetBounds(VolumeData volume)
        {
            if (volume.SubType == VolumeShape.Sphere)
                return new Bounds(volume.Center, Vector3.one * GetSphereRadius(volume) * 2f);

            return new Bounds(volume.Center, volume.Size);
        }

        // ---------- Lookups ----------

        internal static string Label(LevelData level)
        {
            if (level == null)
                return "(null)";

            var display = string.IsNullOrEmpty(level.DisplayName) ? level.TechName : level.DisplayName;
            return string.IsNullOrEmpty(level.SceneName) ? display : $"{display}  [{level.SceneName}]";
        }

        /// <summary>All scene assets under Assets/ whose file name equals sceneName.</summary>
        internal static List<string> FindScenePaths(string sceneName)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(sceneName))
                return result;

            foreach (var guid in AssetDatabase.FindAssets($"t:Scene {sceneName}", new[] { "Assets" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == sceneName)
                    result.Add(path);
            }

            return result;
        }

        /// <summary>Asset GUID of LevelSceneRoot.cs, used to look for the component in unopened scene files.</summary>
        internal static string GetSceneRootScriptGuid()
        {
            if (!string.IsNullOrEmpty(_sceneRootScriptGuid))
                return _sceneRootScriptGuid;

            foreach (var guid in AssetDatabase.FindAssets($"t:MonoScript {nameof(LevelSceneRoot)}"))
            {
                var script = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(guid));
                if (script != null && script.GetClass() == typeof(LevelSceneRoot))
                {
                    _sceneRootScriptGuid = guid;
                    break;
                }
            }

            return _sceneRootScriptGuid;
        }

        internal static void MarkDirty(LevelDataStorage storage)
        {
            EditorUtility.SetDirty(storage);
            SceneView.RepaintAll();
        }
    }
}
