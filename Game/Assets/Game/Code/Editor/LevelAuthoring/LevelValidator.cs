using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.General;
using Game.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Editor.LevelAuthoring
{
    public enum LevelIssueSeverity
    {
        Info = 0,
        Warning = 1,
        Error = 2,
    }

    public sealed class LevelValidationIssue
    {
        public LevelIssueSeverity Severity;
        public string Message;
        public LevelDataStorage Storage;

        // -1 when the issue is not about one level
        public int LevelIndex = -1;
        public LevelVolumeKind VolumeKind;
        public int VolumeIndex = -1;

        public string FixLabel;
        public Action Fix;

        public override string ToString() => $"[{Severity}] {Message}";
    }

    /// <summary>
    /// Checks LevelDataStorage assets, their level scenes and Build Settings.
    /// Menu: Cedar Station/Validate Levels. Also runs before every player build.
    /// </summary>
    public static class LevelValidator
    {
        [MenuItem("Cedar Station/Validate Levels", priority = 101)]
        private static void ValidateFromMenu()
        {
            var issues = ValidateAll();
            LogToConsole(issues);
            LevelAuthoringWindow.OpenValidation(issues);
        }

        public static List<LevelValidationIssue> ValidateAll()
        {
            var issues = new List<LevelValidationIssue>();
            var storages = LevelAuthoringData.FindAllStorages();

            if (storages.Count == 0)
            {
                Add(issues, LevelIssueSeverity.Error, null, -1,
                    $"No {nameof(LevelDataStorage)} asset found in the project.");
            }
            else if (storages.Count > 1)
            {
                Add(issues, LevelIssueSeverity.Info, null, -1,
                    $"{storages.Count} {nameof(LevelDataStorage)} assets found. Teleport IDs are checked across all of them.");
            }

            var knownLevelIds = new HashSet<Guid>();
            var knownTeleportIds = new HashSet<Guid>();
            foreach (var storage in storages)
            {
                foreach (var level in LevelAuthoringData.GetLevels(storage))
                {
                    if (level == null)
                        continue;

                    knownLevelIds.Add(level.ID);
                    foreach (var teleport in level.Teleports ?? Array.Empty<LevelTeleportData>())
                        if (teleport != null)
                            knownTeleportIds.Add(teleport.ID);
                }
            }

            foreach (var storage in storages)
                ValidateStorage(storage, knownLevelIds, knownTeleportIds, issues);

            ValidateBuildSettings(issues);

            return issues
                .OrderByDescending(i => i.Severity)
                .ToList();
        }

        // ---------- Storage ----------

        private static void ValidateStorage(
            LevelDataStorage storage,
            HashSet<Guid> knownLevelIds,
            HashSet<Guid> knownTeleportIds,
            List<LevelValidationIssue> issues)
        {
            var levels = LevelAuthoringData.GetLevels(storage);
            if (levels.Length == 0)
            {
                Add(issues, LevelIssueSeverity.Error, storage, -1,
                    $"'{storage.name}' has no levels. New Game takes the first level from this list.");
                return;
            }

            var idOwners = new Dictionary<Guid, string>();
            var sceneOwners = new Dictionary<string, int>();

            for (var i = 0; i < levels.Length; i++)
            {
                var level = levels[i];
                if (level == null)
                {
                    Add(issues, LevelIssueSeverity.Error, storage, i, $"Level #{i} is null.");
                    continue;
                }

                var label = LevelAuthoringData.Label(level);

                CheckId(issues, storage, i, level.ID, $"Level '{label}'", idOwners,
                    () => level.ID = Guid.NewGuid());

                if (string.IsNullOrWhiteSpace(level.TechName))
                    Add(issues, LevelIssueSeverity.Warning, storage, i, $"Level '{label}' has no Tech Name.");

                ValidateScene(storage, i, level, label, sceneOwners, levels, issues);
                ValidateVolumes(storage, i, level, label, idOwners, issues);
                ValidateTeleports(storage, i, level, label, knownLevelIds, knownTeleportIds, issues);

                var hasSpawns = level.PlayerSpawnZones != null && level.PlayerSpawnZones.Length > 0;
                if (!hasSpawns)
                {
                    // GameManager.StartNewGame indexes PlayerSpawnZones of the first level without a length check
                    var severity = i == 0 ? LevelIssueSeverity.Error : LevelIssueSeverity.Warning;
                    var why = i == 0
                        ? "It is the first level, so New Game will throw."
                        : "Dev launch falls back to the LevelSceneRoot position.";
                    Add(issues, severity, storage, i, $"Level '{label}' has no player spawn zones. {why}");
                }
            }
        }

        private static void ValidateScene(
            LevelDataStorage storage,
            int levelIndex,
            LevelData level,
            string label,
            Dictionary<string, int> sceneOwners,
            LevelData[] levels,
            List<LevelValidationIssue> issues)
        {
            if (string.IsNullOrWhiteSpace(level.SceneName))
            {
                Add(issues, LevelIssueSeverity.Error, storage, levelIndex, $"Level '{label}' has no Scene Name.");
                return;
            }

            if (sceneOwners.TryGetValue(level.SceneName, out var otherIndex))
            {
                Add(issues, LevelIssueSeverity.Error, storage, levelIndex,
                    $"Levels '{LevelAuthoringData.Label(levels[otherIndex])}' and '{label}' use the same scene " +
                    $"'{level.SceneName}'. TryGetBySceneName always returns the first one.");
            }
            else
            {
                sceneOwners[level.SceneName] = levelIndex;
            }

            var paths = LevelAuthoringData.FindScenePaths(level.SceneName);
            if (paths.Count == 0)
            {
                Add(issues, LevelIssueSeverity.Error, storage, levelIndex,
                    $"Level '{label}': scene '{level.SceneName}' not found in Assets.");
                return;
            }

            if (paths.Count > 1)
            {
                Add(issues, LevelIssueSeverity.Warning, storage, levelIndex,
                    $"Level '{label}': {paths.Count} scenes are named '{level.SceneName}' ({string.Join(", ", paths)}). " +
                    "Loading by name is ambiguous.");
            }

            var scenePath = paths[0];
            CheckSceneInBuild(issues, storage, levelIndex, scenePath, $"Level '{label}'");
            CheckSceneRoot(issues, storage, levelIndex, scenePath, label);
        }

        private static void CheckSceneRoot(
            List<LevelValidationIssue> issues,
            LevelDataStorage storage,
            int levelIndex,
            string scenePath,
            string label)
        {
            var scene = SceneManager.GetSceneByPath(scenePath);

            if (scene.IsValid() && scene.isLoaded)
            {
                // Precise check on the opened scene: LevelManager only looks at root objects
                var roots = new List<LevelSceneRoot>();
                foreach (var go in scene.GetRootGameObjects())
                {
                    var root = go.GetComponent<LevelSceneRoot>();
                    if (root != null)
                        roots.Add(root);
                }

                if (roots.Count == 0)
                {
                    var nested = scene.GetRootGameObjects()
                        .Select(go => go.GetComponentInChildren<LevelSceneRoot>(true))
                        .FirstOrDefault(r => r != null);

                    if (nested != null)
                    {
                        var issue = Add(issues, LevelIssueSeverity.Error, storage, levelIndex,
                            $"Level '{label}': LevelSceneRoot is on '{nested.name}', which is not a root object. " +
                            "LevelManager only searches root objects.");
                        issue.FixLabel = "Unparent";
                        issue.Fix = () =>
                        {
                            Undo.SetTransformParent(nested.transform, null, "Unparent LevelSceneRoot");
                            EditorSceneManager.MarkSceneDirty(nested.gameObject.scene);
                        };
                    }
                    else
                    {
                        var issue = Add(issues, LevelIssueSeverity.Error, storage, levelIndex,
                            $"Level '{label}': scene '{scene.name}' has no LevelSceneRoot on a root object.");
                        issue.FixLabel = "Add root";
                        issue.Fix = () => CreateSceneRoot(scene);
                    }

                    return;
                }

                if (roots.Count > 1)
                {
                    Add(issues, LevelIssueSeverity.Warning, storage, levelIndex,
                        $"Level '{label}': {roots.Count} LevelSceneRoot objects in '{scene.name}'. Only the first one is used.");
                }

                var camera = new SerializedObject(roots[0]).FindProperty("cinemachineCamera");
                if (camera != null && camera.objectReferenceValue == null)
                {
                    Add(issues, LevelIssueSeverity.Warning, storage, levelIndex,
                        $"Level '{label}': LevelSceneRoot has no Cinemachine Camera assigned.");
                }

                return;
            }

            // Scene not opened: look for the script GUID in the scene file (text serialization)
            var scriptGuid = LevelAuthoringData.GetSceneRootScriptGuid();
            if (string.IsNullOrEmpty(scriptGuid) || !File.Exists(scenePath))
                return;

            string text;
            try
            {
                text = File.ReadAllText(scenePath);
            }
            catch (IOException)
            {
                return;
            }

            if (!text.StartsWith("%YAML", StringComparison.Ordinal))
                return; // Binary or LFS pointer: open the scene for a full check

            if (!text.Contains($"guid: {scriptGuid}"))
            {
                var issue = Add(issues, LevelIssueSeverity.Error, storage, levelIndex,
                    $"Level '{label}': scene '{Path.GetFileNameWithoutExtension(scenePath)}' has no LevelSceneRoot.");
                issue.FixLabel = "Open scene";
                issue.Fix = () => EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            }
        }

        private static void CreateSceneRoot(Scene scene)
        {
            var go = new GameObject(nameof(LevelSceneRoot));
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<LevelSceneRoot>();
            Undo.RegisterCreatedObjectUndo(go, "Add LevelSceneRoot");
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = go;
        }

        private static void ValidateVolumes(
            LevelDataStorage storage,
            int levelIndex,
            LevelData level,
            string label,
            Dictionary<Guid, string> idOwners,
            List<LevelValidationIssue> issues)
        {
            foreach (var kind in LevelAuthoringData.AllKinds)
            {
                var count = LevelAuthoringData.Count(level, kind);
                for (var v = 0; v < count; v++)
                {
                    var volume = LevelAuthoringData.GetVolume(level, kind, v);
                    var name = $"{label} / {LevelAuthoringData.GetPrefix(kind)} #{v}";

                    if (volume == null)
                    {
                        AddVolume(issues, LevelIssueSeverity.Error, storage, levelIndex, kind, v, $"{name}: volume is null.");
                        continue;
                    }

                    if (!string.IsNullOrEmpty(volume.TechName))
                        name = $"{label} / {volume.TechName}";

                    var captured = volume;
                    var idIssue = CheckId(issues, storage, levelIndex, volume.ID, $"Volume '{name}'", idOwners,
                        () => captured.ID = Guid.NewGuid());
                    if (idIssue != null)
                    {
                        idIssue.VolumeKind = kind;
                        idIssue.VolumeIndex = v;
                    }

                    var size = volume.Size.ToVector3();
                    var badSize = volume.SubType == VolumeShape.Sphere
                        ? size.magnitude <= 0f
                        : size.x <= 0f || size.y <= 0f || size.z <= 0f;

                    if (volume.SubType == VolumeShape.Sphere)
                    {
                        // Level.cs spawns VolumeBox for every volume, and VolumeBox only adds a collider for Box
                        AddVolume(issues, LevelIssueSeverity.Warning, storage, levelIndex, kind, v,
                            $"Volume '{name}' is a Sphere. Level.cs spawns VolumeBox only, so it gets no collider at runtime.");
                    }

                    if (badSize)
                    {
                        AddVolume(issues, LevelIssueSeverity.Warning, storage, levelIndex, kind, v,
                            $"Volume '{name}' has a zero or negative size {volume.Size}.");
                    }
                }
            }
        }

        private static void ValidateTeleports(
            LevelDataStorage storage,
            int levelIndex,
            LevelData level,
            string label,
            HashSet<Guid> knownLevelIds,
            HashSet<Guid> knownTeleportIds,
            List<LevelValidationIssue> issues)
        {
            var teleports = level.Teleports ?? Array.Empty<LevelTeleportData>();
            for (var t = 0; t < teleports.Length; t++)
            {
                var teleport = teleports[t];
                if (teleport == null)
                    continue;

                var name = $"{label} / {(string.IsNullOrEmpty(teleport.TechName) ? $"teleport #{t}" : teleport.TechName)}";
                Guid destination = teleport.DestinationID;

                if (destination == Guid.Empty)
                {
                    AddVolume(issues, LevelIssueSeverity.Error, storage, levelIndex, LevelVolumeKind.Teleport, t,
                        $"Teleport '{name}' has no Destination ID.");
                    continue;
                }

                if (destination == (Guid)teleport.ID)
                {
                    AddVolume(issues, LevelIssueSeverity.Error, storage, levelIndex, LevelVolumeKind.Teleport, t,
                        $"Teleport '{name}' points to itself.");
                    continue;
                }

                if (!knownLevelIds.Contains(destination) && !knownTeleportIds.Contains(destination))
                {
                    AddVolume(issues, LevelIssueSeverity.Error, storage, levelIndex, LevelVolumeKind.Teleport, t,
                        $"Teleport '{name}': Destination ID {destination} matches no level and no teleport.");
                }
            }
        }

        private static LevelValidationIssue CheckId(
            List<LevelValidationIssue> issues,
            LevelDataStorage storage,
            int levelIndex,
            Guid id,
            string owner,
            Dictionary<Guid, string> idOwners,
            Action regenerate)
        {
            LevelValidationIssue issue = null;

            if (id == Guid.Empty)
            {
                issue = Add(issues, LevelIssueSeverity.Error, storage, levelIndex, $"{owner} has an empty ID.");
            }
            else if (idOwners.TryGetValue(id, out var other))
            {
                issue = Add(issues, LevelIssueSeverity.Error, storage, levelIndex,
                    $"{owner} has the same ID as {other} ({id}).");
            }
            else
            {
                idOwners[id] = owner;
            }

            if (issue != null)
            {
                issue.FixLabel = "New ID";
                issue.Fix = () =>
                {
                    Undo.RecordObject(storage, "Regenerate ID");
                    regenerate();
                    LevelAuthoringData.MarkDirty(storage);
                };
            }

            return issue;
        }

        // ---------- Build Settings ----------

        private static void ValidateBuildSettings(List<LevelValidationIssue> issues)
        {
            var scenes = EditorBuildSettings.scenes;

            foreach (var entry in scenes)
            {
                if (string.IsNullOrEmpty(entry.path) || File.Exists(entry.path))
                    continue;

                var path = entry.path;
                var issue = Add(issues, LevelIssueSeverity.Error, null, -1,
                    $"Build Settings lists '{path}', which does not exist.");
                issue.FixLabel = "Remove";
                issue.Fix = () => EditorBuildSettings.scenes =
                    EditorBuildSettings.scenes.Where(s => s.path != path).ToArray();
            }

            // DevLaunch and the boot flow load the Application scene by name
            var appPaths = LevelAuthoringData.FindScenePaths(Const.Scope.ApplicationScope);
            if (appPaths.Count == 0)
            {
                Add(issues, LevelIssueSeverity.Error, null, -1,
                    $"Scene '{Const.Scope.ApplicationScope}' not found in Assets.");
            }
            else
            {
                CheckSceneInBuild(issues, null, -1, appPaths[0], "Boot scene");

                var firstEnabled = scenes.FirstOrDefault(s => s.enabled);
                if (firstEnabled != null && firstEnabled.path != appPaths[0])
                {
                    Add(issues, LevelIssueSeverity.Warning, null, -1,
                        $"First enabled scene in Build Settings is '{firstEnabled.path}', not '{appPaths[0]}'.");
                }
            }
        }

        private static void CheckSceneInBuild(
            List<LevelValidationIssue> issues,
            LevelDataStorage storage,
            int levelIndex,
            string scenePath,
            string owner)
        {
            var entry = EditorBuildSettings.scenes.FirstOrDefault(s => s.path == scenePath);

            if (entry == null)
            {
                var issue = Add(issues, LevelIssueSeverity.Error, storage, levelIndex,
                    $"{owner}: '{scenePath}' is missing from Build Settings.");
                issue.FixLabel = "Add to build";
                issue.Fix = () =>
                {
                    var list = EditorBuildSettings.scenes.ToList();
                    list.Add(new EditorBuildSettingsScene(scenePath, true));
                    EditorBuildSettings.scenes = list.ToArray();
                };
            }
            else if (!entry.enabled)
            {
                var issue = Add(issues, LevelIssueSeverity.Error, storage, levelIndex,
                    $"{owner}: '{scenePath}' is disabled in Build Settings.");
                issue.FixLabel = "Enable";
                issue.Fix = () => EditorBuildSettings.scenes = EditorBuildSettings.scenes
                    .Select(s => s.path == scenePath ? new EditorBuildSettingsScene(s.path, true) : s)
                    .ToArray();
            }
        }

        // ---------- Helpers ----------

        private static LevelValidationIssue Add(
            List<LevelValidationIssue> issues,
            LevelIssueSeverity severity,
            LevelDataStorage storage,
            int levelIndex,
            string message)
        {
            var issue = new LevelValidationIssue
            {
                Severity = severity,
                Storage = storage,
                LevelIndex = levelIndex,
                Message = message,
            };
            issues.Add(issue);
            return issue;
        }

        private static void AddVolume(
            List<LevelValidationIssue> issues,
            LevelIssueSeverity severity,
            LevelDataStorage storage,
            int levelIndex,
            LevelVolumeKind kind,
            int volumeIndex,
            string message)
        {
            var issue = Add(issues, severity, storage, levelIndex, message);
            issue.VolumeKind = kind;
            issue.VolumeIndex = volumeIndex;
        }

        public static void LogToConsole(List<LevelValidationIssue> issues)
        {
            var errors = issues.Count(i => i.Severity == LevelIssueSeverity.Error);
            var warnings = issues.Count(i => i.Severity == LevelIssueSeverity.Warning);

            foreach (var issue in issues)
            {
                var message = $"[Level Validator] {issue.Message}";
                switch (issue.Severity)
                {
                    case LevelIssueSeverity.Error:   Debug.LogError(message, issue.Storage); break;
                    case LevelIssueSeverity.Warning: Debug.LogWarning(message, issue.Storage); break;
                    default:                         Debug.Log(message, issue.Storage); break;
                }
            }

            Debug.Log($"[Level Validator] Done: {errors} error(s), {warnings} warning(s).");
        }
    }
}
