#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using Game.Gameplay;
using UnityEditor;
using UnityEngine;

namespace Editor
{
    /// <summary>
    /// Sequence authoring inspector: add / reorder / duplicate / remove steps,
    /// inline validation, and Fire / Reset buttons in Play Mode.
    /// </summary>
    [CustomEditor(typeof(TriggerVolume))]
    public sealed class TriggerVolumeEditor : UnityEditor.Editor
    {
        private SerializedProperty _triggerID;
        private SerializedProperty _activation;
        private SerializedProperty _activator;
        private SerializedProperty _fireOnce;
        private SerializedProperty _cooldown;
        private SerializedProperty _requiredFlags;
        private SerializedProperty _blockingFlags;
        private SerializedProperty _steps;

        private readonly HashSet<int> _collapsed = new();

        private static GUIStyle _stepHeaderStyle;
        private static GUIStyle StepHeaderStyle => _stepHeaderStyle ??= new GUIStyle(EditorStyles.boldLabel)
        {
            fontSize = 11,
            alignment = TextAnchor.MiddleLeft,
        };

        private void OnEnable()
        {
            _triggerID     = serializedObject.FindProperty("triggerID");
            _activation    = serializedObject.FindProperty("activation");
            _activator     = serializedObject.FindProperty("activator");
            _fireOnce      = serializedObject.FindProperty("isFireOnce");
            _cooldown      = serializedObject.FindProperty("cooldown");
            _requiredFlags = serializedObject.FindProperty("requiredFlags");
            _blockingFlags = serializedObject.FindProperty("blockingFlags");
            _steps         = serializedObject.FindProperty("steps");
        }

        public override void OnInspectorGUI()
        {
            var volume = (TriggerVolume)target;
            serializedObject.Update();

            DrawStatusRow(volume);
            EditorGUILayout.Space(4f);

            EditorGUILayout.PropertyField(_triggerID, new GUIContent("Trigger ID"));
            EditorGUILayout.PropertyField(_activation);
            using (new EditorGUI.DisabledScope(_activation.enumValueIndex == (int)TriggerActivationType.Manual))
                EditorGUILayout.PropertyField(_activator);
            EditorGUILayout.PropertyField(_fireOnce);
            using (new EditorGUI.DisabledScope(_fireOnce.boolValue))
                EditorGUILayout.PropertyField(_cooldown);

            EditorGUILayout.Space(6f);
            EditorGUILayout.PropertyField(_requiredFlags, true);
            EditorGUILayout.PropertyField(_blockingFlags, true);

            EditorGUILayout.Space(10f);
            CedarEditorUtils.DrawSectionHeader($"Sequence  ·  {_steps.arraySize} steps", true, CedarEditorUtils.ColorDevice);
            EditorGUILayout.Space(4f);

            DrawSteps(volume);
            DrawAddStepButton();

            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.Space(8f);
            DrawValidation(volume);

            if (Application.isPlaying)
            {
                EditorGUILayout.Space(6f);
                DrawPlayModeControls(volume);
                Repaint();
            }
        }

        private static void DrawStatusRow(TriggerVolume volume)
        {
            EditorGUILayout.BeginHorizontal();
            {
                var state = volume.State;
                CedarEditorUtils.DrawBadge(Application.isPlaying ? $"● {state}" : "Edit mode", TriggerVolumeGizmoDrawer.GetStateColor(state));
                GUILayout.Space(8f);
                if (Application.isPlaying)
                    CedarEditorUtils.DrawBadge($"Fired {volume.FireCount}x", new Color(0.65f, 0.65f, 0.65f), false);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Open Debugger", EditorStyles.miniButton, GUILayout.Width(100f)))
                    TriggerDebuggerWindow.Open();
            }
            EditorGUILayout.EndHorizontal();
        }

        private void DrawSteps(TriggerVolume volume)
        {
            var removeIndex = -1;
            var moveFrom = -1;
            var moveTo = -1;
            var duplicateIndex = -1;

            for (var i = 0; i < _steps.arraySize; i++)
            {
                var element = _steps.GetArrayElementAtIndex(i);
                var step = element.managedReferenceValue as BaseSequenceStep;
                var isCurrent = Application.isPlaying && volume.IsRunning && volume.CurrentStepIndex == i;

                var boxRect = EditorGUILayout.BeginVertical();
                EditorGUI.DrawRect(boxRect, isCurrent ? new Color(0.17f, 0.27f, 0.33f) : CedarEditorUtils.ItemBg);

                EditorGUILayout.BeginHorizontal();
                {
                    GUILayout.Space(6f);
                    var stripRect = GUILayoutUtility.GetRect(3f, 22f, GUILayout.Width(3f));
                    EditorGUI.DrawRect(stripRect, step == null ? CedarEditorUtils.ColorOffline : StepColor(step));
                    GUILayout.Space(6f);

                    var expanded = !_collapsed.Contains(i);
                    var title = step == null
                        ? $"#{i + 1}  <missing step type>"
                        : $"#{i + 1}  {step.Describe()}";
                    if (step != null && !string.IsNullOrWhiteSpace(step.Note))
                        title += $"   — {step.Note}";

                    if (GUILayout.Button($"{(expanded ? "▼" : "▶")} {title}", StepHeaderStyle, GUILayout.ExpandWidth(true)))
                    {
                        if (expanded) _collapsed.Add(i);
                        else _collapsed.Remove(i);
                    }

                    using (new EditorGUI.DisabledScope(i == 0))
                        if (GUILayout.Button("▲", EditorStyles.miniButtonLeft, GUILayout.Width(22f))) { moveFrom = i; moveTo = i - 1; }
                    using (new EditorGUI.DisabledScope(i == _steps.arraySize - 1))
                        if (GUILayout.Button("▼", EditorStyles.miniButtonMid, GUILayout.Width(22f))) { moveFrom = i; moveTo = i + 1; }
                    using (new EditorGUI.DisabledScope(step == null))
                        if (GUILayout.Button("⧉", EditorStyles.miniButtonMid, GUILayout.Width(22f))) duplicateIndex = i;
                    if (GUILayout.Button("✕", EditorStyles.miniButtonRight, GUILayout.Width(22f))) removeIndex = i;
                    GUILayout.Space(4f);
                }
                EditorGUILayout.EndHorizontal();

                if (!_collapsed.Contains(i) && step != null)
                {
                    EditorGUI.indentLevel++;
                    DrawChildren(element);
                    EditorGUI.indentLevel--;
                    EditorGUILayout.Space(4f);
                }

                EditorGUILayout.EndVertical();
                EditorGUILayout.Space(2f);
            }

            if (moveFrom >= 0)
            {
                _steps.MoveArrayElement(moveFrom, moveTo);
                SwapCollapsed(moveFrom, moveTo);
            }
            else if (duplicateIndex >= 0)
            {
                var source = _steps.GetArrayElementAtIndex(duplicateIndex).managedReferenceValue as BaseSequenceStep;
                var copy = CloneStep(source);
                _steps.InsertArrayElementAtIndex(duplicateIndex + 1);
                _steps.GetArrayElementAtIndex(duplicateIndex + 1).managedReferenceValue = copy;
            }
            else if (removeIndex >= 0)
            {
                // Managed references are removed in one call (no "set to null first" like object refs)
                _steps.DeleteArrayElementAtIndex(removeIndex);
                _collapsed.Clear();
            }
        }

        private static void DrawChildren(SerializedProperty element)
        {
            var it = element.Copy();
            var end = element.GetEndProperty();
            var enterChildren = true;

            while (it.NextVisible(enterChildren) && !SerializedProperty.EqualContents(it, end))
            {
                EditorGUILayout.PropertyField(it, true);
                enterChildren = false;
            }
        }

        private void DrawAddStepButton()
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("+ Add Step", GUILayout.Width(140f), GUILayout.Height(22f)))
                BuildAddStepMenu().ShowAsContext();
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }

        private GenericMenu BuildAddStepMenu()
        {
            var menu = new GenericMenu();
            var entries = new List<(string path, Type type)>();

            foreach (var type in TypeCache.GetTypesDerivedFrom<BaseSequenceStep>())
            {
                if (type.IsAbstract || type.IsGenericType || type.GetConstructor(Type.EmptyTypes) == null)
                    continue;

                var attr = type.GetCustomAttribute<SequenceStepMenuAttribute>();
                entries.Add((attr != null ? attr.Path : $"Other/{ObjectNames.NicifyVariableName(type.Name)}", type));
            }

            entries.Sort((a, b) => string.CompareOrdinal(a.path, b.path));

            foreach (var (path, type) in entries)
            {
                var captured = type;
                menu.AddItem(new GUIContent(path), false, () => AddStep(captured));
            }

            return menu;
        }

        private void AddStep(Type type)
        {
            serializedObject.Update();
            var index = _steps.arraySize;
            _steps.InsertArrayElementAtIndex(index);
            _steps.GetArrayElementAtIndex(index).managedReferenceValue = Activator.CreateInstance(type);
            serializedObject.ApplyModifiedProperties();
        }

        private static BaseSequenceStep CloneStep(BaseSequenceStep source)
        {
            if (source == null)
                return null;

            // EditorJsonUtility keeps scene object references
            var copy = (BaseSequenceStep)Activator.CreateInstance(source.GetType());
            EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(source), copy);
            return copy;
        }

        private void SwapCollapsed(int a, int b)
        {
            var aCollapsed = _collapsed.Contains(a);
            var bCollapsed = _collapsed.Contains(b);
            _collapsed.Remove(a);
            _collapsed.Remove(b);
            if (aCollapsed) _collapsed.Add(b);
            if (bCollapsed) _collapsed.Add(a);
        }

        private static void DrawValidation(TriggerVolume volume)
        {
            var all = TriggerValidator.FindInOpenScenes();
            var issues = TriggerValidator.Validate(
                volume,
                TriggerValidator.CollectWrittenFlags(all),
                TriggerValidator.CountIds(all));

            if (issues.Count == 0)
            {
                CedarEditorUtils.DrawBadge("✓ No problems found", CedarEditorUtils.ColorLive);
                return;
            }

            foreach (var issue in issues)
            {
                var type = issue.Severity switch
                {
                    TriggerValidator.Severity.Error   => MessageType.Error,
                    TriggerValidator.Severity.Warning => MessageType.Warning,
                    _                                 => MessageType.Info,
                };
                EditorGUILayout.HelpBox(issue.Message, type);
            }
        }

        private static void DrawPlayModeControls(TriggerVolume volume)
        {
            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(!volume.IsBound))
            {
                if (GUILayout.Button("Fire"))
                    volume.BoundSystem.Fire(volume, "Inspector");
                if (GUILayout.Button("Force Fire"))
                    volume.BoundSystem.Fire(volume, "Inspector", isForced: true);
                if (GUILayout.Button("Reset"))
                    volume.ResetState();
            }
            EditorGUILayout.EndHorizontal();

            if (!volume.IsBound)
                EditorGUILayout.HelpBox("Not bound to TriggerSystem. Level scenes are bound when LevelManager loads them.", MessageType.Info);
        }

        internal static Color StepColor(BaseSequenceStep step)
        {
            var attr = step.GetType().GetCustomAttribute<SequenceStepMenuAttribute>();
            var group = attr?.Path.Split('/')[0];
            return group switch
            {
                "Flow"       => CedarEditorUtils.ColorTransient,
                "Game State" => CedarEditorUtils.ColorWarning,
                "Scene"      => CedarEditorUtils.ColorSingleton,
                _            => new Color(0.6f, 0.6f, 0.6f),
            };
        }
    }
}
#endif
