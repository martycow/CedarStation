#if UNITY_EDITOR
using System.Collections.Generic;
using Game.Gameplay;
using UnityEditor;
using UnityEngine;

namespace Editor
{
    /// <summary>
    /// Cedar Station > Triggers Debugger.
    /// Volumes tab: every trigger in the open scenes with state and validation; click to select, Fire in Play Mode.
    /// Live tab (Play Mode): fired triggers, running steps, signals and flags as they happen; edit flags by hand.
    /// </summary>
    public sealed class TriggerDebuggerWindow : EditorWindow
    {
        private enum Tab { Volumes, Live, Flags }

        private const string MenuPath = "Cedar Station/Triggers Debugger";
        private const string DebuggerSourceName = "Debugger";

        private static readonly string[] TabNames = { "Volumes", "Live Log", "Flags" };

        private Tab _tab;
        private string _filter = string.Empty;
        private Vector2 _scroll;
        private bool _autoScroll = true;
        private bool _onlyProblems;
        private string _newFlag = string.Empty;

        private TriggerSystem _system;

        [MenuItem(MenuPath)]
        public static void Open()
        {
            var window = GetWindow<TriggerDebuggerWindow>();
            window.titleContent = new GUIContent("Triggers");
            window.minSize = new Vector2(360f, 240f);
            window.Show();
        }

        private void OnEnable()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            SetSystem(null);
        }

        private void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingPlayMode)
                SetSystem(null);
            Repaint();
        }

        private void SetSystem(TriggerSystem system)
        {
            if (_system == system)
                return;

            if (_system != null)
                _system.OnChanged -= Repaint;

            _system = system;

            if (_system != null)
                _system.OnChanged += Repaint;
        }

        private TriggerSystem FindSystem()
        {
            if (!Application.isPlaying)
                return null;

            if (_system != null)
                return _system;

            var scope = FindAnyObjectByType<GameplayScope>();
            if (scope == null || scope.Container == null)
                return null;

            try
            {
                SetSystem(scope.Container.Resolve<TriggerSystem>());
            }
            catch
            {
                // Container not ready yet
            }

            return _system;
        }

        private void OnGUI()
        {
            var system = FindSystem();

            EditorGUILayout.Space(4f);
            _tab = (Tab)GUILayout.Toolbar((int)_tab, TabNames);
            EditorGUILayout.Space(4f);
            CedarEditorUtils.DrawFilterBar(ref _filter);
            EditorGUILayout.Space(4f);

            switch (_tab)
            {
                case Tab.Volumes: DrawVolumes(system); break;
                case Tab.Live:    DrawLive(system);    break;
                case Tab.Flags:   DrawFlags(system);   break;
            }
        }

        // ---------------------------------------------------------------- Volumes

        private void DrawVolumes(TriggerSystem system)
        {
            var volumes = TriggerValidator.FindInOpenScenes();
            var writtenFlags = TriggerValidator.CollectWrittenFlags(volumes);
            var idCounts = TriggerValidator.CountIds(volumes);

            var errorCount = 0;
            var rows = new List<(TriggerVolume volume, List<TriggerValidator.Issue> issues)>();
            foreach (var volume in volumes)
            {
                var issues = TriggerValidator.Validate(volume, writtenFlags, idCounts);
                if (issues.Exists(x => x.Severity == TriggerValidator.Severity.Error))
                    errorCount++;
                rows.Add((volume, issues));
            }

            EditorGUILayout.BeginHorizontal();
            {
                GUILayout.Space(6f);
                CedarEditorUtils.DrawBadge($"Volumes  {volumes.Count}", new Color(0.65f, 0.65f, 0.65f));
                GUILayout.Space(8f);
                CedarEditorUtils.DrawBadge($"With errors  {errorCount}", errorCount > 0 ? CedarEditorUtils.ColorOffline : new Color(0.42f, 0.42f, 0.42f));
                GUILayout.FlexibleSpace();
                _onlyProblems = GUILayout.Toggle(_onlyProblems, "Only problems", EditorStyles.miniButton, GUILayout.Width(100f));
                if (system != null && GUILayout.Button("Reset all", EditorStyles.miniButton, GUILayout.Width(70f)))
                {
                    foreach (var volume in volumes)
                        volume.ResetState();
                }
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(4f);

            if (volumes.Count == 0)
            {
                EditorGUILayout.HelpBox("No Trigger Volumes in the open scenes. Add one with Add Component > Cedar Station > Triggers > Trigger Volume.", MessageType.Info);
                return;
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            foreach (var (volume, issues) in rows)
            {
                if (!PassesFilter(volume.TriggerID) && !PassesFilter(volume.name))
                    continue;
                if (_onlyProblems && issues.Count == 0)
                    continue;

                DrawVolumeRow(volume, issues, system);
                CedarEditorUtils.DrawSeparator();
                EditorGUILayout.Space(2f);
            }
            EditorGUILayout.EndScrollView();
        }

        private void DrawVolumeRow(TriggerVolume volume, List<TriggerValidator.Issue> issues, TriggerSystem system)
        {
            var state = volume.State;
            var color = TriggerVolumeGizmoDrawer.GetStateColor(state);

            var rect = EditorGUILayout.BeginVertical();
            EditorGUI.DrawRect(rect, Selection.activeGameObject == volume.gameObject
                ? new Color(0.2f, 0.25f, 0.3f)
                : CedarEditorUtils.ItemBg);

            EditorGUILayout.BeginHorizontal();
            {
                GUILayout.Space(8f);
                var strip = GUILayoutUtility.GetRect(3f, 22f, GUILayout.Width(3f));
                EditorGUI.DrawRect(strip, color);
                GUILayout.Space(8f);

                if (GUILayout.Button(volume.TriggerID, EditorStyles.boldLabel))
                {
                    Selection.activeGameObject = volume.gameObject;
                    EditorGUIUtility.PingObject(volume.gameObject);
                    SceneView.lastActiveSceneView?.FrameSelected();
                }

                CedarEditorUtils.DrawBadge(volume.Activation.ToString(), new Color(0.58f, 0.58f, 0.58f), false);
                CedarEditorUtils.DrawBadge($"{volume.Steps.Count} steps", new Color(0.58f, 0.58f, 0.58f), false);
                GUILayout.FlexibleSpace();

                if (Application.isPlaying)
                {
                    var label = volume.IsRunning ? $"● Step {volume.CurrentStepIndex + 1}/{volume.Steps.Count}" : $"● {state}";
                    CedarEditorUtils.DrawBadge(label, color);
                    CedarEditorUtils.DrawBadge($"{volume.FireCount}x", new Color(0.58f, 0.58f, 0.58f), false);

                    using (new EditorGUI.DisabledScope(system == null || !volume.IsBound))
                    {
                        if (GUILayout.Button("Fire", EditorStyles.miniButtonLeft, GUILayout.Width(40f)))
                            system.Fire(volume, DebuggerSourceName);
                        if (GUILayout.Button("Force", EditorStyles.miniButtonMid, GUILayout.Width(44f)))
                            system.Fire(volume, DebuggerSourceName, isForced: true);
                        if (GUILayout.Button("Reset", EditorStyles.miniButtonRight, GUILayout.Width(44f)))
                            volume.ResetState();
                    }
                }
                else if (issues.Count > 0)
                {
                    var worst = TriggerValidator.Worst(issues);
                    CedarEditorUtils.DrawBadge($"{issues.Count} {(issues.Count == 1 ? "issue" : "issues")}",
                        worst == TriggerValidator.Severity.Error ? CedarEditorUtils.ColorOffline
                        : worst == TriggerValidator.Severity.Warning ? CedarEditorUtils.ColorWarning
                        : new Color(0.58f, 0.58f, 0.58f));
                }
                else
                {
                    CedarEditorUtils.DrawBadge("✓", CedarEditorUtils.ColorLive);
                }

                GUILayout.Space(6f);
            }
            EditorGUILayout.EndHorizontal();

            foreach (var issue in issues)
            {
                if (issue.Severity == TriggerValidator.Severity.Info)
                    continue;

                EditorGUILayout.BeginHorizontal();
                GUILayout.Space(26f);
                EditorGUILayout.LabelField(issue.Message, CedarEditorUtils.SubtitleStyle);
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.EndVertical();
        }

        // ---------------------------------------------------------------- Live log

        private void DrawLive(TriggerSystem system)
        {
            if (!DrawPlayModeGate(system))
                return;

            EditorGUILayout.BeginHorizontal();
            {
                GUILayout.Space(6f);
                CedarEditorUtils.DrawBadge($"Entries  {system.History.Count}/{TriggerSystem.MaxHistoryCount}", new Color(0.65f, 0.65f, 0.65f));
                GUILayout.Space(8f);
                if (system.InteractZones.Count > 0)
                    CedarEditorUtils.DrawBadge($"Can interact: {system.InteractZones[system.InteractZones.Count - 1].TriggerID}", CedarEditorUtils.ColorLive);
                GUILayout.FlexibleSpace();
                _autoScroll = GUILayout.Toggle(_autoScroll, "Follow", EditorStyles.miniButton, GUILayout.Width(60f));
                if (GUILayout.Button("Clear", EditorStyles.miniButton, GUILayout.Width(50f)))
                    system.ClearHistory();
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(4f);

            if (_autoScroll)
                _scroll.y = float.MaxValue;

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            foreach (var entry in system.History)
            {
                if (!PassesFilter(entry.TriggerID) && !PassesFilter(entry.Message))
                    continue;

                EditorGUILayout.BeginHorizontal();
                {
                    GUILayout.Space(6f);
                    GUILayout.Label($"{entry.Time,7:0.00}s", CedarEditorUtils.SubtitleStyle, GUILayout.Width(58f));
                    CedarEditorUtils.DrawBadge(entry.Type.ToString(), GetTypeColor(entry.Type));
                    GUILayout.Space(4f);

                    if (GUILayout.Button(entry.TriggerID ?? "-", EditorStyles.boldLabel, GUILayout.ExpandWidth(false)))
                        SelectById(system, entry.TriggerID);

                    GUILayout.Label(entry.Message, EditorStyles.label);
                    GUILayout.FlexibleSpace();
                }
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndScrollView();
        }

        // ---------------------------------------------------------------- Flags

        private void DrawFlags(TriggerSystem system)
        {
            if (!DrawPlayModeGate(system))
                return;

            EditorGUILayout.BeginHorizontal();
            {
                GUILayout.Space(6f);
                _newFlag = EditorGUILayout.TextField(_newFlag);
                using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(_newFlag)))
                {
                    if (GUILayout.Button("Set true", EditorStyles.miniButton, GUILayout.Width(64f)))
                    {
                        system.SetFlag(_newFlag.Trim(), true, DebuggerSourceName);
                        _newFlag = string.Empty;
                        GUI.FocusControl(null);
                    }
                }
                if (GUILayout.Button("Clear all", EditorStyles.miniButton, GUILayout.Width(64f)))
                    system.ClearFlags(DebuggerSourceName);
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(4f);

            if (system.Flags.Count == 0)
            {
                EditorGUILayout.HelpBox("No flags set yet. Set Flag steps and this panel add them.", MessageType.Info);
                return;
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            var keys = new List<string>(system.Flags.Keys);
            keys.Sort(string.CompareOrdinal);

            foreach (var key in keys)
            {
                if (!PassesFilter(key))
                    continue;

                var value = system.Flags[key];
                EditorGUILayout.BeginHorizontal();
                GUILayout.Space(6f);
                var newValue = EditorGUILayout.ToggleLeft(key, value);
                EditorGUILayout.EndHorizontal();

                if (newValue != value)
                    system.SetFlag(key, newValue, DebuggerSourceName);
            }
            EditorGUILayout.EndScrollView();
        }

        // ---------------------------------------------------------------- Helpers

        private static bool DrawPlayModeGate(TriggerSystem system)
        {
            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Enter Play Mode to see fired triggers, running sequences and flags.", MessageType.Info);
                return false;
            }

            if (system == null)
            {
                EditorGUILayout.HelpBox("TriggerSystem is not resolved yet (GameplayScope missing or still starting).", MessageType.Warning);
                return false;
            }

            return true;
        }

        private bool PassesFilter(string text)
        {
            if (string.IsNullOrEmpty(_filter))
                return true;

            return !string.IsNullOrEmpty(text) && text.IndexOf(_filter, System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void SelectById(TriggerSystem system, string triggerId)
        {
            foreach (var volume in system.Volumes)
            {
                if (volume != null && volume.TriggerID == triggerId)
                {
                    Selection.activeGameObject = volume.gameObject;
                    EditorGUIUtility.PingObject(volume.gameObject);
                    return;
                }
            }
        }

        private static Color GetTypeColor(TriggerLogType kind) => kind switch
        {
            TriggerLogType.Fired    => CedarEditorUtils.ColorLive,
            TriggerLogType.Blocked  => CedarEditorUtils.ColorWarning,
            TriggerLogType.Step     => CedarEditorUtils.ColorTransient,
            TriggerLogType.Finished => new Color(0.58f, 0.58f, 0.58f),
            TriggerLogType.Signal   => CedarEditorUtils.ColorDevice,
            TriggerLogType.Flag     => CedarEditorUtils.ColorScoped,
            TriggerLogType.Error    => CedarEditorUtils.ColorOffline,
            _                              => Color.white,
        };

        private void OnInspectorUpdate()
        {
            // Volume states (Blocked/Armed) change with flags; keep the list fresh in Play Mode
            if (Application.isPlaying)
                Repaint();
        }
    }
}
#endif
