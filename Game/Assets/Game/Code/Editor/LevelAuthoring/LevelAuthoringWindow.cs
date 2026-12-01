using System;
using System.Collections.Generic;
using System.Linq;
using Game.General;
using Game.Gameplay;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Editor.LevelAuthoring
{
    /// <summary>
    /// Edit LevelData volumes (player spawns, teleports, other zones) of a LevelDataStorage
    /// and move / resize them with Scene View handles while this window is open.
    /// Menu: Cedar Station/Level Authoring.
    /// </summary>
    public sealed class LevelAuthoringWindow : EditorWindow
    {
        private const int TabEdit = 0;
        private const int TabValidate = 1;
        private static readonly string[] Tabs = { "Edit", "Validate" };

        [SerializeField] private LevelDataStorage storage;
        [SerializeField] private int levelIndex = -1;
        [SerializeField] private LevelVolumeKind selectedKind;
        [SerializeField] private int selectedIndex = -1;
        [SerializeField] private int tab;
        [SerializeField] private bool showAllLabels = true;

        private readonly Dictionary<LevelVolumeKind, bool> _foldouts = new()
        {
            { LevelVolumeKind.PlayerSpawn, true },
            { LevelVolumeKind.Teleport, true },
            { LevelVolumeKind.OtherSpawn, true },
        };

        private readonly BoxBoundsHandle _boxHandle = new();
        private readonly SphereBoundsHandle _sphereHandle = new();

        private Vector2 _scroll;
        private List<LevelDataStorage> _allStorages = new();
        private List<LevelValidationIssue> _issues;
        private GUIStyle _labelStyle;

        // ---------- Open ----------

        [MenuItem("Cedar Station/Level Authoring", priority = 100)]
        public static void Open()
        {
            var window = GetWindow<LevelAuthoringWindow>();
            window.titleContent = new GUIContent("Level Authoring");
            window.Show();
        }

        internal static void OpenValidation(List<LevelValidationIssue> issues)
        {
            Open();
            var window = GetWindow<LevelAuthoringWindow>();
            window._issues = issues;
            window.tab = TabValidate;
            window.Repaint();
        }

        private void OnEnable()
        {
            SceneView.duringSceneGui += OnSceneGUI;
            EditorSceneManager.activeSceneChangedInEditMode += OnActiveSceneChanged;
            Undo.undoRedoPerformed += OnUndoRedo;

            RefreshStorages();
            if (storage == null)
                storage = _allStorages.FirstOrDefault();

            if (levelIndex < 0)
                SelectLevelForOpenScene();
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
            EditorSceneManager.activeSceneChangedInEditMode -= OnActiveSceneChanged;
            Undo.undoRedoPerformed -= OnUndoRedo;
            SceneView.RepaintAll();
        }

        private void OnProjectChange() => RefreshStorages();

        private void RefreshStorages() => _allStorages = LevelAuthoringData.FindAllStorages();

        private void OnUndoRedo()
        {
            Repaint();
            SceneView.RepaintAll();
        }

        private void OnActiveSceneChanged(Scene previous, Scene next)
        {
            SelectLevelForOpenScene();
            Repaint();
        }

        // ---------- State ----------

        private LevelData[] Levels => LevelAuthoringData.GetLevels(storage);

        private LevelData CurrentLevel
        {
            get
            {
                var levels = Levels;
                return levelIndex >= 0 && levelIndex < levels.Length ? levels[levelIndex] : null;
            }
        }

        private VolumeData SelectedVolume => LevelAuthoringData.GetVolume(CurrentLevel, selectedKind, selectedIndex);

        private void SelectLevelForOpenScene()
        {
            var levels = Levels;
            var active = SceneManager.GetActiveScene().name;

            for (var i = 0; i < levels.Length; i++)
            {
                if (levels[i] != null && levels[i].SceneName == active)
                {
                    SetLevel(i);
                    return;
                }
            }

            // Any other loaded scene
            for (var s = 0; s < SceneManager.sceneCount; s++)
            {
                var name = SceneManager.GetSceneAt(s).name;
                for (var i = 0; i < levels.Length; i++)
                {
                    if (levels[i] != null && levels[i].SceneName == name)
                    {
                        SetLevel(i);
                        return;
                    }
                }
            }

            if (levelIndex >= levels.Length)
                SetLevel(levels.Length > 0 ? 0 : -1);
        }

        private void SetLevel(int index)
        {
            if (levelIndex != index)
                ClearSelection();

            levelIndex = index;
            SceneView.RepaintAll();
        }

        private void Select(LevelVolumeKind kind, int index)
        {
            selectedKind = kind;
            selectedIndex = index;
            Repaint();
            SceneView.RepaintAll();
        }

        private void ClearSelection() => selectedIndex = -1;

        private void Record(string undoName) => Undo.RecordObject(storage, undoName);

        // ---------- Window GUI ----------

        private void OnGUI()
        {
            EditorGUILayout.Space(4f);

            EditorGUI.BeginChangeCheck();
            var newStorage = (LevelDataStorage)EditorGUILayout.ObjectField("Storage", storage, typeof(LevelDataStorage), false);
            if (EditorGUI.EndChangeCheck())
            {
                storage = newStorage;
                levelIndex = -1;
                ClearSelection();
                SelectLevelForOpenScene();
            }

            tab = GUILayout.Toolbar(tab, Tabs);
            EditorGUILayout.Space(4f);

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            if (tab == TabEdit)
                DrawEditTab();
            else
                DrawValidateTab();
            EditorGUILayout.EndScrollView();
        }

        private void DrawEditTab()
        {
            if (storage == null)
            {
                EditorGUILayout.HelpBox(
                    "Pick a LevelDataStorage asset (Create > Cedar Station > Storage > Create Level Data Storage).",
                    MessageType.Info);
                return;
            }

            DrawLevelPicker();

            var level = CurrentLevel;
            if (level == null)
                return;

            EditorGUILayout.Space(6f);
            DrawLevelFields(level);
            DrawSceneStatus(level);

            foreach (var kind in LevelAuthoringData.AllKinds)
            {
                EditorGUILayout.Space(6f);
                DrawVolumeList(level, kind);
            }

            EditorGUILayout.Space(8f);
            DrawSelectedVolume(level);

            EditorGUILayout.Space(8f);
            showAllLabels = EditorGUILayout.ToggleLeft("Show labels for all volumes in Scene View", showAllLabels);
        }

        private void DrawLevelPicker()
        {
            var levels = Levels;
            var labels = levels.Select((l, i) => $"{i}: {LevelAuthoringData.Label(l)}").ToArray();

            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginChangeCheck();
            var index = EditorGUILayout.Popup("Level", levelIndex, labels);
            if (EditorGUI.EndChangeCheck())
                SetLevel(index);

            if (GUILayout.Button(new GUIContent("+", "Add level"), GUILayout.Width(24f)))
                AddLevel();

            EditorGUI.BeginDisabledGroup(CurrentLevel == null);
            if (GUILayout.Button(new GUIContent("-", "Remove level"), GUILayout.Width(24f)))
                RemoveLevel();
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();

            if (levels.Length == 0)
                EditorGUILayout.HelpBox("This storage has no levels. Press + to add one.", MessageType.Info);
        }

        private void AddLevel()
        {
            var sceneName = SceneManager.GetActiveScene().name;
            var levels = Levels.ToList();
            var level = new LevelData(Guid.NewGuid(), sceneName, LevelType.SimpleLevel)
            {
                DisplayName = sceneName,
                SceneName = sceneName,
            };

            Record("Add Level");
            levels.Add(level);
            LevelAuthoringData.SetLevels(storage, levels.ToArray());
            LevelAuthoringData.MarkDirty(storage);
            SetLevel(levels.Count - 1);
        }

        private void RemoveLevel()
        {
            var level = CurrentLevel;
            if (!EditorUtility.DisplayDialog("Remove Level",
                    $"Remove '{LevelAuthoringData.Label(level)}' from {storage.name}?", "Remove", "Cancel"))
                return;

            var levels = Levels.ToList();
            Record("Remove Level");
            levels.RemoveAt(levelIndex);
            LevelAuthoringData.SetLevels(storage, levels.ToArray());
            LevelAuthoringData.MarkDirty(storage);
            SetLevel(Mathf.Min(levelIndex, levels.Count - 1));
        }

        private void DrawLevelFields(LevelData level)
        {
            EditorGUILayout.LabelField("ID", ((Guid)level.ID).ToString(), EditorStyles.miniLabel);

            EditorGUI.BeginChangeCheck();
            var techName = EditorGUILayout.TextField("Tech Name", level.TechName);
            var displayName = EditorGUILayout.TextField("Display Name", level.DisplayName);
            var subType = (LevelType)EditorGUILayout.EnumPopup("Type", level.SubType);

            var scenePaths = LevelAuthoringData.FindScenePaths(level.SceneName);
            var sceneAsset = scenePaths.Count > 0 ? AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePaths[0]) : null;
            var newSceneAsset = (SceneAsset)EditorGUILayout.ObjectField("Scene", sceneAsset, typeof(SceneAsset), false);
            var sceneName = newSceneAsset != null ? newSceneAsset.name : level.SceneName;

            if (EditorGUI.EndChangeCheck())
            {
                Record("Edit Level");
                level.TechName = techName;
                level.DisplayName = displayName;
                level.SubType = subType;
                level.SceneName = sceneName;
                LevelAuthoringData.MarkDirty(storage);
            }

            if (sceneAsset == null && !string.IsNullOrEmpty(level.SceneName))
                EditorGUILayout.HelpBox($"Scene '{level.SceneName}' not found in Assets.", MessageType.Error);
        }

        private void DrawSceneStatus(LevelData level)
        {
            var paths = LevelAuthoringData.FindScenePaths(level.SceneName);
            if (paths.Count == 0)
                return;

            var scene = SceneManager.GetSceneByPath(paths[0]);
            var loaded = scene.IsValid() && scene.isLoaded;

            EditorGUILayout.BeginHorizontal();
            CedarEditorUtils.DrawBadge(
                loaded ? "● Scene open" : "○ Scene not open: volumes still draw, but you can't see the level",
                loaded ? CedarEditorUtils.ColorLive : CedarEditorUtils.ColorWarning);
            GUILayout.FlexibleSpace();

            if (!loaded && GUILayout.Button("Open Scene", GUILayout.Width(90f)))
            {
                if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    EditorSceneManager.OpenScene(paths[0], OpenSceneMode.Single);
            }

            EditorGUILayout.EndHorizontal();
        }

        private void DrawVolumeList(LevelData level, LevelVolumeKind kind)
        {
            var color = LevelAuthoringData.GetColor(kind);
            var count = LevelAuthoringData.Count(level, kind);

            _foldouts[kind] = CedarEditorUtils.DrawSectionHeader(
                $"{LevelAuthoringData.GetTitle(kind)}  ({count})", _foldouts[kind], color);

            if (!_foldouts[kind])
                return;

            var removeIndex = -1;
            for (var i = 0; i < count; i++)
            {
                var volume = LevelAuthoringData.GetVolume(level, kind, i);
                var isSelected = selectedKind == kind && selectedIndex == i;

                var rowRect = EditorGUILayout.BeginHorizontal();
                if (isSelected)
                    EditorGUI.DrawRect(rowRect, new Color(color.r, color.g, color.b, 0.15f));

                GUILayout.Space(8f);
                var name = volume == null
                    ? "(null)"
                    : $"{(string.IsNullOrEmpty(volume.TechName) ? $"#{i}" : volume.TechName)}   {volume.SubType}";

                if (kind == LevelVolumeKind.Teleport && level.Teleports[i] != null &&
                    Guid.Empty == (Guid)level.Teleports[i].DestinationID)
                    name += "   ⚠ no destination";

                if (GUILayout.Button(name, isSelected ? EditorStyles.boldLabel : EditorStyles.label))
                    Select(kind, i);

                GUILayout.FlexibleSpace();

                EditorGUI.BeginDisabledGroup(volume == null);
                if (GUILayout.Button(new GUIContent("Frame", "Frame in Scene View"), EditorStyles.miniButton, GUILayout.Width(50f)))
                {
                    Select(kind, i);
                    FrameVolume(volume);
                }
                EditorGUI.EndDisabledGroup();

                if (GUILayout.Button(new GUIContent("x", "Remove"), EditorStyles.miniButton, GUILayout.Width(22f)))
                    removeIndex = i;

                EditorGUILayout.EndHorizontal();
            }

            if (removeIndex >= 0)
                RemoveVolume(level, kind, removeIndex);

            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("+ Box", EditorStyles.miniButtonLeft, GUILayout.Width(60f)))
                AddVolume(level, kind, VolumeShape.Box);
            if (GUILayout.Button("+ Sphere", EditorStyles.miniButtonRight, GUILayout.Width(60f)))
                AddVolume(level, kind, VolumeShape.Sphere);
            EditorGUILayout.EndHorizontal();
        }

        private void AddVolume(LevelData level, LevelVolumeKind kind, VolumeShape shape)
        {
            var count = LevelAuthoringData.Count(level, kind);
            var techName = $"{LevelAuthoringData.GetPrefix(kind)}_{count}";
            var center = GetSpawnPoint();

            Record("Add Volume");
            switch (kind)
            {
                case LevelVolumeKind.Teleport:
                {
                    var teleport = new LevelTeleportData(Guid.NewGuid(), techName, TeleportType.Simple);
                    teleport.TeleportZone.SubType = shape;
                    teleport.TeleportZone.Center = center;
                    teleport.TeleportZone.Size = DefaultSize(shape);
                    teleport.TeleportZone.IsTrigger = true;
                    var array = level.Teleports ?? Array.Empty<LevelTeleportData>();
                    ArrayUtility.Add(ref array, teleport);
                    level.Teleports = array;
                    break;
                }
                default:
                {
                    var volume = new VolumeData(Guid.NewGuid(), techName, shape)
                    {
                        Center = center,
                        Size = DefaultSize(shape),
                    };

                    if (kind == LevelVolumeKind.PlayerSpawn)
                    {
                        var array = level.PlayerSpawnZones ?? Array.Empty<VolumeData>();
                        ArrayUtility.Add(ref array, volume);
                        level.PlayerSpawnZones = array;
                    }
                    else
                    {
                        var array = level.OtherSpawnZones ?? Array.Empty<VolumeData>();
                        ArrayUtility.Add(ref array, volume);
                        level.OtherSpawnZones = array;
                    }

                    break;
                }
            }

            LevelAuthoringData.MarkDirty(storage);
            Select(kind, count);
        }

        private void RemoveVolume(LevelData level, LevelVolumeKind kind, int index)
        {
            Record("Remove Volume");
            switch (kind)
            {
                case LevelVolumeKind.PlayerSpawn:
                {
                    var array = level.PlayerSpawnZones;
                    ArrayUtility.RemoveAt(ref array, index);
                    level.PlayerSpawnZones = array;
                    break;
                }
                case LevelVolumeKind.Teleport:
                {
                    var array = level.Teleports;
                    ArrayUtility.RemoveAt(ref array, index);
                    level.Teleports = array;
                    break;
                }
                default:
                {
                    var array = level.OtherSpawnZones;
                    ArrayUtility.RemoveAt(ref array, index);
                    level.OtherSpawnZones = array;
                    break;
                }
            }

            if (selectedKind == kind && selectedIndex >= index)
                selectedIndex = selectedIndex == index ? -1 : selectedIndex - 1;

            LevelAuthoringData.MarkDirty(storage);
        }

        private static Vector3 DefaultSize(VolumeShape shape) =>
            shape == VolumeShape.Sphere ? LevelAuthoringData.SizeFromSphereRadius(1f) : new Vector3(2f, 2f, 2f);

        private static Vector3 GetSpawnPoint()
        {
            var view = SceneView.lastActiveSceneView;
            return view != null ? view.pivot : Vector3.zero;
        }

        private static void FrameVolume(VolumeData volume)
        {
            var view = SceneView.lastActiveSceneView;
            if (view == null || volume == null)
                return;

            var bounds = LevelAuthoringData.GetBounds(volume);
            bounds.Expand(2f);
            view.Frame(bounds, false);
        }

        private void DrawSelectedVolume(LevelData level)
        {
            var volume = SelectedVolume;
            if (volume == null)
            {
                EditorGUILayout.HelpBox("Select a volume here or click its dot in the Scene View.", MessageType.None);
                return;
            }

            CedarEditorUtils.DrawSectionHeader($"Selected: {volume.TechName}", true, LevelAuthoringData.GetColor(selectedKind));
            EditorGUILayout.LabelField("ID", ((Guid)volume.ID).ToString(), EditorStyles.miniLabel);

            EditorGUI.BeginChangeCheck();
            var techName = EditorGUILayout.TextField("Tech Name", volume.TechName);
            var shape = (VolumeShape)EditorGUILayout.EnumPopup("Shape", volume.SubType);
            var center = EditorGUILayout.Vector3Field("Center (world)", volume.Center);

            Vector3 size = volume.Size;
            if (volume.SubType == VolumeShape.Sphere)
            {
                var radius = EditorGUILayout.FloatField("Radius", LevelAuthoringData.GetSphereRadius(volume));
                if (!Mathf.Approximately(radius, LevelAuthoringData.GetSphereRadius(volume)))
                    size = LevelAuthoringData.SizeFromSphereRadius(radius);
            }
            else
            {
                size = EditorGUILayout.Vector3Field("Size", size);
            }

            var isTrigger = EditorGUILayout.Toggle("Is Trigger", volume.IsTrigger);

            if (EditorGUI.EndChangeCheck())
            {
                Record("Edit Volume");
                volume.TechName = techName;
                volume.SubType = shape;
                volume.Center = center;
                volume.Size = size;
                volume.IsTrigger = isTrigger;
                LevelAuthoringData.MarkDirty(storage);
            }

            if (selectedKind == LevelVolumeKind.Teleport)
                DrawTeleportFields(level.Teleports[selectedIndex]);
        }

        private void DrawTeleportFields(LevelTeleportData teleport)
        {
            EditorGUILayout.Space(4f);

            EditorGUI.BeginChangeCheck();
            var teleportName = EditorGUILayout.TextField("Teleport Tech Name", teleport.TechName);
            var teleportType = (TeleportType)EditorGUILayout.EnumPopup("Teleport Type", teleport.SubType);

            var (ids, labels) = BuildDestinationOptions(teleport);
            Guid current = teleport.DestinationID;
            var currentIndex = Math.Max(0, ids.IndexOf(current));
            var newIndex = EditorGUILayout.Popup("Destination", currentIndex, labels);

            if (EditorGUI.EndChangeCheck())
            {
                Record("Edit Teleport");
                teleport.TechName = teleportName;
                teleport.SubType = teleportType;
                teleport.DestinationID = ids[newIndex];
                LevelAuthoringData.MarkDirty(storage);
            }

            EditorGUILayout.LabelField("Destination ID", current.ToString(), EditorStyles.miniLabel);
        }

        /// <summary>
        /// Destination can be a level or another teleport (runtime doesn't use the ID yet, so both are offered).
        /// </summary>
        private (List<Guid> ids, string[] labels) BuildDestinationOptions(LevelTeleportData self)
        {
            var ids = new List<Guid> { Guid.Empty };
            var labels = new List<string> { "(none)" };

            foreach (var other in _allStorages)
            {
                foreach (var level in LevelAuthoringData.GetLevels(other))
                {
                    if (level == null)
                        continue;

                    var levelLabel = LevelAuthoringData.Label(level).Replace("/", "∕");
                    ids.Add(level.ID);
                    labels.Add($"Level/{levelLabel}");

                    foreach (var teleport in level.Teleports ?? Array.Empty<LevelTeleportData>())
                    {
                        if (teleport == null || teleport == self)
                            continue;

                        ids.Add(teleport.ID);
                        labels.Add($"Teleport/{levelLabel}/{(teleport.TechName ?? "?").Replace("/", "∕")}");
                    }
                }
            }

            Guid current = self.DestinationID;
            if (current != Guid.Empty && !ids.Contains(current))
            {
                ids.Add(current);
                labels.Add($"⚠ Missing {current}");
            }

            return (ids, labels.ToArray());
        }

        // ---------- Validate tab ----------

        private void DrawValidateTab()
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Validate", GUILayout.Height(24f)))
                _issues = LevelValidator.ValidateAll();

            if (_issues != null && GUILayout.Button("Log to Console", GUILayout.Width(110f), GUILayout.Height(24f)))
                LevelValidator.LogToConsole(_issues);
            EditorGUILayout.EndHorizontal();

            if (_issues == null)
            {
                EditorGUILayout.HelpBox(
                    "Checks: LevelSceneRoot in each level scene, teleport Destination IDs, " +
                    "scenes in Build Settings, duplicate IDs and scene names, empty spawn lists.",
                    MessageType.Info);
                return;
            }

            var errors = _issues.Count(i => i.Severity == LevelIssueSeverity.Error);
            var warnings = _issues.Count(i => i.Severity == LevelIssueSeverity.Warning);

            EditorGUILayout.Space(4f);
            EditorGUILayout.BeginHorizontal();
            CedarEditorUtils.DrawBadge($"Errors  {errors}", errors > 0 ? CedarEditorUtils.ColorOffline : CedarEditorUtils.ColorLive);
            GUILayout.Space(8f);
            CedarEditorUtils.DrawBadge($"Warnings  {warnings}", warnings > 0 ? CedarEditorUtils.ColorWarning : CedarEditorUtils.ColorLive);
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(4f);

            if (_issues.Count == 0)
            {
                EditorGUILayout.HelpBox("All levels look good.", MessageType.Info);
                return;
            }

            LevelValidationIssue fixedIssue = null;
            foreach (var issue in _issues)
            {
                var color = issue.Severity switch
                {
                    LevelIssueSeverity.Error   => CedarEditorUtils.ColorOffline,
                    LevelIssueSeverity.Warning => CedarEditorUtils.ColorWarning,
                    _                          => CedarEditorUtils.ColorDevice,
                };

                var rect = EditorGUILayout.BeginHorizontal();
                EditorGUI.DrawRect(rect, CedarEditorUtils.ItemBg);
                EditorGUI.DrawRect(new Rect(rect.x, rect.y, 3f, rect.height), color);
                GUILayout.Space(10f);
                EditorGUILayout.LabelField(issue.Message, EditorStyles.wordWrappedLabel);

                if (issue.Storage != null && issue.LevelIndex >= 0 &&
                    GUILayout.Button("Show", EditorStyles.miniButton, GUILayout.Width(44f)))
                {
                    ShowIssue(issue);
                }

                if (issue.Fix != null &&
                    GUILayout.Button(issue.FixLabel ?? "Fix", EditorStyles.miniButton, GUILayout.Width(84f)))
                {
                    issue.Fix();
                    fixedIssue = issue;
                }

                EditorGUILayout.EndHorizontal();
                CedarEditorUtils.DrawSeparator();
            }

            if (fixedIssue != null)
            {
                _issues = LevelValidator.ValidateAll();
                GUIUtility.ExitGUI();
            }
        }

        private void ShowIssue(LevelValidationIssue issue)
        {
            storage = issue.Storage;
            SetLevel(issue.LevelIndex);
            tab = TabEdit;

            if (issue.VolumeIndex >= 0)
            {
                Select(issue.VolumeKind, issue.VolumeIndex);
                FrameVolume(SelectedVolume);
            }
        }

        // ---------- Scene View ----------

        private void OnSceneGUI(SceneView sceneView)
        {
            var level = CurrentLevel;
            if (storage == null || level == null)
                return;

            _labelStyle ??= new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = Color.white } };

            // Teleport links first so volumes draw on top
            DrawTeleportLinks(level);

            foreach (var kind in LevelAuthoringData.AllKinds)
            {
                var count = LevelAuthoringData.Count(level, kind);
                for (var i = 0; i < count; i++)
                {
                    var volume = LevelAuthoringData.GetVolume(level, kind, i);
                    if (volume == null)
                        continue;

                    var isSelected = selectedKind == kind && selectedIndex == i;
                    DrawVolume(volume, kind, i, isSelected);
                }
            }
        }

        private void DrawVolume(VolumeData volume, LevelVolumeKind kind, int index, bool isSelected)
        {
            var color = LevelAuthoringData.GetColor(kind);
            Vector3 center = volume.Center;
            var bounds = LevelAuthoringData.GetBounds(volume);

            using (new Handles.DrawingScope(isSelected ? color : new Color(color.r, color.g, color.b, 0.6f)))
            {
                if (isSelected)
                {
                    DrawEditableVolume(volume);
                }
                else if (volume.SubType == VolumeShape.Sphere)
                {
                    var radius = LevelAuthoringData.GetSphereRadius(volume);
                    Handles.DrawWireDisc(center, Vector3.up, radius);
                    Handles.DrawWireDisc(center, Vector3.right, radius);
                    Handles.DrawWireDisc(center, Vector3.forward, radius);
                }
                else
                {
                    Handles.DrawWireCube(center, volume.Size);
                }

                // Click target to select
                var dotSize = HandleUtility.GetHandleSize(center) * 0.08f;
                if (!isSelected && Handles.Button(center, Quaternion.identity, dotSize, dotSize * 1.5f, Handles.DotHandleCap))
                {
                    Select(kind, index);
                    Focus();
                }
            }

            if (showAllLabels || isSelected)
            {
                _labelStyle.normal.textColor = color;
                var labelPos = center + Vector3.up * (bounds.extents.y + 0.25f);
                Handles.Label(labelPos, $"{LevelAuthoringData.GetPrefix(kind)}: {volume.TechName}", _labelStyle);
            }
        }

        private void DrawEditableVolume(VolumeData volume)
        {
            Vector3 center = volume.Center;

            // Move
            EditorGUI.BeginChangeCheck();
            var newCenter = Handles.PositionHandle(center, Quaternion.identity);
            if (EditorGUI.EndChangeCheck())
            {
                Record("Move Volume");
                volume.Center = newCenter;
                LevelAuthoringData.MarkDirty(storage);
                Repaint();
                return;
            }

            // Resize
            if (volume.SubType == VolumeShape.Sphere)
            {
                _sphereHandle.center = center;
                _sphereHandle.radius = LevelAuthoringData.GetSphereRadius(volume);

                EditorGUI.BeginChangeCheck();
                _sphereHandle.DrawHandle();
                if (EditorGUI.EndChangeCheck())
                {
                    Record("Resize Volume");
                    volume.Center = _sphereHandle.center;
                    volume.Size = LevelAuthoringData.SizeFromSphereRadius(_sphereHandle.radius);
                    LevelAuthoringData.MarkDirty(storage);
                    Repaint();
                }
            }
            else
            {
                _boxHandle.center = center;
                _boxHandle.size = volume.Size;

                EditorGUI.BeginChangeCheck();
                _boxHandle.DrawHandle();
                if (EditorGUI.EndChangeCheck())
                {
                    Record("Resize Volume");
                    volume.Center = _boxHandle.center;
                    volume.Size = _boxHandle.size;
                    LevelAuthoringData.MarkDirty(storage);
                    Repaint();
                }
            }
        }

        /// <summary>Dotted line from a teleport to its destination when that is another teleport.</summary>
        private void DrawTeleportLinks(LevelData level)
        {
            if (level.Teleports == null)
                return;

            var byId = new Dictionary<Guid, Vector3>();
            foreach (var other in _allStorages)
            foreach (var l in LevelAuthoringData.GetLevels(other))
            foreach (var t in l?.Teleports ?? Array.Empty<LevelTeleportData>())
                if (t?.TeleportZone != null)
                    byId[t.ID] = t.TeleportZone.Center;

            using (new Handles.DrawingScope(LevelAuthoringData.TeleportColor))
            {
                foreach (var teleport in level.Teleports)
                {
                    if (teleport?.TeleportZone == null)
                        continue;

                    if (byId.TryGetValue(teleport.DestinationID, out var target))
                        Handles.DrawDottedLine(teleport.TeleportZone.Center, target, 4f);
                }
            }
        }
    }
}
