#if UNITY_EDITOR || DEV_BUILD
using System;
using System.Collections.Generic;
using Game.General;
using UnityEngine;

namespace Game.Gameplay
{
    public sealed class CheatContext
    {
        public const float DefaultTimeScale = 1f;

        public event Action<Guid, Vector3?> OnTeleportRequested;
        public event Action<CheatEventEntry> OnEventPublishRequested;
        public event Action OnSaveRequested;
        public event Action<Guid> OnSlotLoadRequested;
        public event Action<Guid> OnSlotDeleteRequested;
        public event Action OnAllSlotsDeleteRequested;

        public readonly Param<bool> IsVisible;
        public readonly Param<bool> NoClip;
        public readonly Param<float> NoClipSpeed;
        public readonly Param<float> NoClipVerticalInput;
        public readonly Param<float> TimeScale;
        public readonly Param<string> Status;

        // Running game. Null until a game is started
        public readonly Param<GameContext> Game;

        public readonly IReadOnlyList<LevelData> Levels;
        public readonly IReadOnlyDictionary<Guid, LevelData> LevelsByID;
        public readonly IReadOnlyCollection<SaveSlotData> SaveSlots;
        public readonly IReadOnlyList<CheatEventEntry> Events;

        public CheatContext(
            IReadOnlyList<LevelData> levels,
            IReadOnlyDictionary<Guid, LevelData> levelsByID,
            IReadOnlyCollection<SaveSlotData> saveSlots,
            IReadOnlyList<CheatEventEntry> events)
        {
            IsVisible = new Param<bool>();
            NoClip = new Param<bool>();
            NoClipSpeed = new Param<float>(PlayerMovementContext.DefaultNoClipSpeed);
            NoClipVerticalInput = new Param<float>();
            TimeScale = new Param<float>(DefaultTimeScale);
            Status = new Param<string>(string.Empty);
            Game = new Param<GameContext>();

            Levels = levels;
            LevelsByID = levelsByID;
            SaveSlots = saveSlots;
            Events = events;
        }

        public void RequestTeleport(Guid levelID, Vector3? position)
        {
            OnTeleportRequested?.Invoke(levelID, position);
        }

        public void RequestEventPublish(CheatEventEntry entry)
        {
            OnEventPublishRequested?.Invoke(entry);
        }

        public void RequestSave()
        {
            OnSaveRequested?.Invoke();
        }

        public void RequestSlotLoad(Guid slotID)
        {
            OnSlotLoadRequested?.Invoke(slotID);
        }

        public void RequestSlotDelete(Guid slotID)
        {
            OnSlotDeleteRequested?.Invoke(slotID);
        }

        public void RequestAllSlotsDelete()
        {
            OnAllSlotsDeleteRequested?.Invoke();
        }
    }
}
#endif
