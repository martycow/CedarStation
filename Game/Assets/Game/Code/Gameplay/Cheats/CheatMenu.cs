#if UNITY_EDITOR || DEV_BUILD
using System;
using Game.General;
using UnityEngine;

namespace Game.Gameplay
{
    public sealed class CheatMenu : ContextView<CheatContext>
    {
        private const KeyCode ToggleKey = KeyCode.BackQuote;
        private const KeyCode AlternativeToggleKey = KeyCode.F1;
        private const KeyCode NoClipUpKey = KeyCode.Space;
        private const KeyCode NoClipDownKey = KeyCode.Q;

        private const string WindowTitle = "Cedar Station Cheats  [` / F1]";
        private const string CurrentMark = "  <- current";
        private const string NoValue = "-";
        private const string PositionFormat = "F1";

        private const int WindowID = 0xCEDA;
        private const int SlotIDLength = 8;
        private const float ReferenceScreenHeight = 1080f;
        private const float SectionSpace = 8f;
        private const float SmallButtonWidth = 80f;
        private const float DestinationButtonWidth = 180f;
        private const float MinNoClipSpeed = 1f;
        private const float MaxNoClipSpeed = 30f;
        private const float MaxTimeScale = 4f;

        private static readonly string[] TabNames = Enum.GetNames(typeof(CheatTabType));
        private static readonly float[] TimeScalePresets = { 0f, 0.1f, 0.25f, 0.5f, 1f, 2f, 4f };

        private Rect _windowRect = new(20f, 20f, 480f, 640f);
        private Vector2 _scrollPosition;
        private CheatTabType _tab;
        private bool _isToggleKeyHeld;
        private bool _isNoClipUpKeyHeld;
        private bool _isNoClipDownKeyHeld;
        private bool _isDeleteAllArmed;

        protected override void UpdateTick() { }

        private void OnGUI()
        {
            if (Context == null)
                return;

            HandleKeys(Event.current);

            if (!Context.IsVisible.Value)
                return;

            var scale = Mathf.Max(1f, Screen.height / ReferenceScreenHeight);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            _windowRect = GUI.Window(WindowID, _windowRect, DrawWindow, WindowTitle);
        }

        private void HandleKeys(Event guiEvent)
        {
            if (guiEvent.type != EventType.KeyDown && guiEvent.type != EventType.KeyUp)
                return;

            var isDown = guiEvent.type == EventType.KeyDown;
            switch (guiEvent.keyCode)
            {
                case ToggleKey:
                case AlternativeToggleKey:
                    // A held key repeats the KeyDown event
                    if (isDown && !_isToggleKeyHeld)
                        ToggleVisibility();

                    _isToggleKeyHeld = isDown;
                    break;
                case NoClipUpKey:
                    _isNoClipUpKeyHeld = isDown;
                    break;
                case NoClipDownKey:
                    _isNoClipDownKeyHeld = isDown;
                    break;
                default:
                    return;
            }

            var verticalInput = 0f;
            if (Context.NoClip.Value)
            {
                if (_isNoClipUpKeyHeld)
                    verticalInput += 1f;

                if (_isNoClipDownKeyHeld)
                    verticalInput -= 1f;
            }

            Context.NoClipVerticalInput.SetValue(verticalInput);
        }

        private void ToggleVisibility()
        {
            Context.IsVisible.SetValue(!Context.IsVisible.Value);
            _isDeleteAllArmed = false;
        }

        private void DrawWindow(int windowID)
        {
            _tab = (CheatTabType)GUILayout.Toolbar((int)_tab, TabNames);

            var status = Context.Status.Value;
            if (!string.IsNullOrEmpty(status))
                GUILayout.Label(status);

            _scrollPosition = GUILayout.BeginScrollView(_scrollPosition);
            switch (_tab)
            {
                case CheatTabType.Teleport:
                    DrawTeleportTab();
                    break;
                case CheatTabType.Player:
                    DrawPlayerTab();
                    break;
                case CheatTabType.Time:
                    DrawTimeTab();
                    break;
                case CheatTabType.Events:
                    DrawEventsTab();
                    break;
                case CheatTabType.Saves:
                    DrawSavesTab();
                    break;
            }

            GUILayout.EndScrollView();
            GUI.DragWindow();
        }

        private void DrawTeleportTab()
        {
            var game = Context.Game.Value;
            if (game == null)
            {
                GUILayout.Label("No game is running.");
                return;
            }

            var currentLevel = game.Level.Data;
            GUILayout.Label($"Level: {(currentLevel != null ? currentLevel.DisplayName : NoValue)}");
            GUILayout.Label($"Player: {GetPlayerPositionText(game)}");
            GUILayout.Space(SectionSpace);

            foreach (var level in Context.Levels)
                DrawLevel(level, currentLevel);

            // A scene started from the Editor is not in the level storage
            if (currentLevel != null && !Context.LevelsByID.ContainsKey(currentLevel.ID))
                DrawLevel(currentLevel, currentLevel);
        }

        private void DrawLevel(LevelData level, LevelData currentLevel)
        {
            if (level == null)
                return;

            var levelID = level.ID.ToGuid();
            var isCurrent = currentLevel != null && currentLevel.ID.ToGuid() == levelID;

            GUILayout.BeginVertical(GUI.skin.box);

            GUILayout.BeginHorizontal();
            GUILayout.Label($"{level.DisplayName} ({level.TechName}){(isCurrent ? CurrentMark : string.Empty)}");
            if (GUILayout.Button("Go", GUILayout.Width(SmallButtonWidth)))
                Context.RequestTeleport(levelID, null);

            GUILayout.EndHorizontal();

            var spawnZones = level.PlayerSpawnZones;
            for (var i = 0; spawnZones != null && i < spawnZones.Length; i++)
            {
                var zone = spawnZones[i];
                if (GUILayout.Button($"Spawn zone: {GetName(zone.TechName, i)}"))
                    Context.RequestTeleport(levelID, (Vector3)zone.Center);
            }

            var teleports = level.Teleports;
            for (var i = 0; teleports != null && i < teleports.Length; i++)
                DrawTeleport(levelID, teleports[i], i);

            GUILayout.EndVertical();
        }

        private void DrawTeleport(Guid levelID, LevelTeleportData teleport, int index)
        {
            GUILayout.BeginHorizontal();

            var zone = teleport.TeleportZone;
            if (zone != null && GUILayout.Button($"Teleport zone: {GetName(teleport.TechName, index)}"))
                Context.RequestTeleport(levelID, (Vector3)zone.Center);

            var destinationID = teleport.DestinationID.ToGuid();
            if (Context.LevelsByID.TryGetValue(destinationID, out var destination)
                && GUILayout.Button($"-> {destination.DisplayName}", GUILayout.Width(DestinationButtonWidth)))
            {
                Context.RequestTeleport(destinationID, null);
            }

            GUILayout.EndHorizontal();
        }

        private void DrawPlayerTab()
        {
            GUILayout.Label($"Position: {GetPlayerPositionText(Context.Game.Value)}");
            GUILayout.Space(SectionSpace);

            Context.NoClip.SetValue(GUILayout.Toggle(Context.NoClip.Value, " No-clip"));

            GUILayout.Label($"No-clip speed: {Context.NoClipSpeed.Value:0.0}");
            Context.NoClipSpeed.SetValue(GUILayout.HorizontalSlider(Context.NoClipSpeed.Value, MinNoClipSpeed, MaxNoClipSpeed));

            GUILayout.Space(SectionSpace);
            GUILayout.Label($"Move: normal controls. Up: {NoClipUpKey}. Down: {NoClipDownKey}. Hold Run to move faster.");
        }

        private void DrawTimeTab()
        {
            GUILayout.Label($"Time scale: {Context.TimeScale.Value:0.00}");
            Context.TimeScale.SetValue(GUILayout.HorizontalSlider(Context.TimeScale.Value, 0f, MaxTimeScale));

            GUILayout.BeginHorizontal();
            foreach (var preset in TimeScalePresets)
            {
                if (GUILayout.Button(preset > 0f ? $"{preset:0.##}x" : "Pause"))
                    Context.TimeScale.SetValue(preset);
            }

            GUILayout.EndHorizontal();
        }

        private void DrawEventsTab()
        {
            GUILayout.Label("This only publishes the event. The code that normally publishes it does not run.");
            GUILayout.Space(SectionSpace);

            var hasGame = Context.Game.Value != null;
            foreach (var entry in Context.Events)
            {
                GUILayout.BeginHorizontal(GUI.skin.box);
                GUILayout.Label(entry.IsSupported ? entry.Name : $"{entry.Name}\n{entry.UnsupportedReason}");

                var wasEnabled = GUI.enabled;
                GUI.enabled = entry.IsSupported && (hasGame || !entry.NeedsGameContext);
                if (GUILayout.Button("Publish", GUILayout.Width(SmallButtonWidth)))
                    Context.RequestEventPublish(entry);

                GUI.enabled = wasEnabled;
                GUILayout.EndHorizontal();
            }
        }

        private void DrawSavesTab()
        {
            var game = Context.Game.Value;

            var wasEnabled = GUI.enabled;
            GUI.enabled = game != null;
            if (GUILayout.Button("Save current game here"))
                Context.RequestSave();

            GUI.enabled = wasEnabled;
            GUILayout.Space(SectionSpace);

            GUILayout.Label($"Save slots: {Context.SaveSlots.Count}");

            foreach (var slot in Context.SaveSlots)
            {
                if (!DrawSlot(slot, game))
                    break;
            }

            GUILayout.Space(SectionSpace);
            DrawDeleteAll();
        }

        private bool DrawSlot(SaveSlotData slot, GameContext game)
        {
            var levelName = Context.LevelsByID.TryGetValue(slot.LevelID, out var level) ? level.DisplayName : "unknown level";
            var isCurrent = game != null && game.SaveSlot == slot;
            var slotID = slot.ID.ToGuid();
            var canContinue = true;

            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label($"{slot.SubType} | {levelName}{(isCurrent ? CurrentMark : string.Empty)}");
            GUILayout.Label($"{slotID.ToString().Substring(0, SlotIDLength)} | {((Vector3)slot.SpawnPosition).ToString(PositionFormat)}");

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Load"))
            {
                Context.RequestSlotLoad(slotID);
                canContinue = false;
            }

            if (GUILayout.Button("Delete"))
            {
                Context.RequestSlotDelete(slotID);
                canContinue = false;
            }

            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            return canContinue;
        }

        private void DrawDeleteAll()
        {
            if (!_isDeleteAllArmed)
            {
                if (GUILayout.Button("Delete all save slots"))
                    _isDeleteAllArmed = true;

                return;
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Confirm: delete all"))
            {
                Context.RequestAllSlotsDelete();
                _isDeleteAllArmed = false;
            }

            if (GUILayout.Button("Cancel"))
                _isDeleteAllArmed = false;

            GUILayout.EndHorizontal();
        }

        private static string GetPlayerPositionText(GameContext game)
        {
            if (game == null)
                return NoValue;

            var mover = game.Player.Movement;
            if (mover == null)
                return NoValue;

            return mover.Position.ToString(PositionFormat);
        }

        private static string GetName(string techName, int index)
        {
            return string.IsNullOrEmpty(techName) ? index.ToString() : techName;
        }
    }
}
#endif
