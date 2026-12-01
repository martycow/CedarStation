using System;
using System.Collections.Generic;
using Game.General;
using UnityEngine.SceneManagement;

namespace Game.Gameplay
{
    public sealed class TriggerSystem : IInitializable, IDisposable
    {
        public const int MaxHistoryCount = 256;

        private const string CodeSourceName = "Code";
        private const string InteractActivatorName = "Player (Interact)";
        
        public event Action OnChanged;

        public IReadOnlyList<TriggerVolume> Volumes => _volumes;
        public IReadOnlyList<TriggerVolume> InteractZones => _interactZones;
        public IReadOnlyDictionary<string, bool> Flags => _flags;
        public IReadOnlyList<TriggerLogEntry> History => _history;

        private readonly List<TriggerVolume> _volumes = new();
        private readonly List<TriggerVolume> _interactZones = new();
        private readonly Dictionary<string, bool> _flags = new();
        private readonly List<TriggerLogEntry> _history = new();
        private readonly HashSet<string> _boundIDs = new();
        private readonly List<TriggerVolume> _sceneVolumes = new();
        private readonly IGameplayInputEvents _gameplayInputEvents;
        private readonly EventBus _eventBus;
        private readonly CedarLogger _logger;

        public TriggerSystem(IGameplayInputEvents gameplayInputEvents, EventBus eventBus, CedarLogger logger)
        {
            _gameplayInputEvents = gameplayInputEvents;
            _eventBus = eventBus;
            _logger = logger;
        }

        public void Initialize()
        {
            _gameplayInputEvents.Interact += OnInteract;
        }

        public void Dispose()
        {
            _gameplayInputEvents.Interact -= OnInteract;

            foreach (var volume in _volumes)
            {
                if (volume != null)
                    volume.Unbind();
            }

            _volumes.Clear();
            _interactZones.Clear();
            _boundIDs.Clear();
        }
        
        public void BindScene(Scene scene)
        {
            var boundCount = 0;

            foreach (var root in scene.GetRootGameObjects())
            {
                root.GetComponentsInChildren(true, _sceneVolumes);

                foreach (var volume in _sceneVolumes)
                {
                    if (volume.IsBound)
                        continue;

                    if (!_boundIDs.Add(volume.TriggerID))
                        _logger.Warn(LogTag.Trigger, $"Trigger ID {volume.TriggerID} is used more than one time in scene {scene.name}. Fire by ID uses the first one.");

                    volume.Bind(this);
                    _volumes.Add(volume);
                    boundCount++;
                }
            }

            _sceneVolumes.Clear();
            _logger.Info(LogTag.Trigger, $"Bound {boundCount} trigger volumes in scene {scene.name}.");
            OnChanged?.Invoke();
        }
        
        public bool Fire(string triggerID, string activatorName = CodeSourceName, bool isForced = false)
        {
            foreach (var volume in _volumes)
            {
                if (volume != null && volume.TriggerID == triggerID)
                    return Fire(volume, activatorName, isForced);
            }

            _logger.Warn(LogTag.Trigger, $"Trigger {triggerID} not found. Nothing fired.");
            return false;
        }

        public bool Fire(TriggerVolume volume, string activatorName, bool isForced = false)
        {
            if (volume == null)
                return false;

            if (!volume.CanStart(isForced))
                return false;

            if (!isForced && !AreConditionsMet(volume))
            {
                AddHistory(TriggerLogType.Blocked, volume.TriggerID, $"Blocked by flags (activator: {activatorName})");
                return false;
            }

            AddHistory(TriggerLogType.Fired, volume.TriggerID, $"Fired by {activatorName}{(isForced ? " (forced)" : string.Empty)}");
            _logger.Info(LogTag.Trigger, $"Trigger {volume.TriggerID} fired by {activatorName}.");

            if (volume.Activation == TriggerActivationType.OnInteract)
                _interactZones.Remove(volume);

            volume.StartSequence();
            _eventBus.Publish(new TriggerFiredEvent(volume.TriggerID, activatorName, volume.transform.position));
            return true;
        }

        public bool AreConditionsMet(TriggerVolume volume)
        {
            var requiredFlags = volume.RequiredFlags;
            for (var i = 0; i < requiredFlags.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(requiredFlags[i]) && !GetFlag(requiredFlags[i]))
                    return false;
            }

            var blockingFlags = volume.BlockingFlags;
            for (var i = 0; i < blockingFlags.Count; i++)
            {
                if (GetFlag(blockingFlags[i]))
                    return false;
            }

            return true;
        }

        public bool GetFlag(string flag)
        {
            return !string.IsNullOrEmpty(flag) && _flags.TryGetValue(flag, out var value) && value;
        }

        public void SetFlag(string flag, bool value, string sourceName = CodeSourceName)
        {
            if (string.IsNullOrWhiteSpace(flag))
                return;

            if (_flags.TryGetValue(flag, out var oldValue) && oldValue == value)
                return;

            _flags[flag] = value;
            AddHistory(TriggerLogType.Flag, sourceName, $"{flag} = {value}");
        }

        public void ClearFlags(string sourceName = CodeSourceName)
        {
            _flags.Clear();
            AddHistory(TriggerLogType.Flag, sourceName, "All flags cleared");
        }

        public void SendSignal(string signal, string sourceTriggerID)
        {
            if (string.IsNullOrWhiteSpace(signal))
                return;

            AddHistory(TriggerLogType.Signal, sourceTriggerID, signal);
            _eventBus.Publish(new SequenceSignalSentEvent(signal, sourceTriggerID));
        }

        public void ClearHistory()
        {
            _history.Clear();
            OnChanged?.Invoke();
        }

        public void EnterInteractZone(TriggerVolume volume)
        {
            if (_interactZones.Contains(volume))
                return;

            _interactZones.Add(volume);
            OnChanged?.Invoke();
        }

        public void ExitInteractZone(TriggerVolume volume)
        {
            if (_interactZones.Remove(volume))
                OnChanged?.Invoke();
        }

        public void Forget(TriggerVolume volume)
        {
            _volumes.Remove(volume);
            _interactZones.Remove(volume);
            _boundIDs.Remove(volume.TriggerID);
        }

        public void ReportStep(TriggerVolume volume, int stepIndex)
        {
            var step = volume.Steps[stepIndex];
            var description = step != null ? step.Describe() : "<empty step>";
            AddHistory(TriggerLogType.Step, volume.TriggerID, $"#{stepIndex + 1} {description}");
        }

        public void ReportFinished(TriggerVolume volume)
        {
            AddHistory(TriggerLogType.Finished, volume.TriggerID, "Sequence finished");
        }

        public void ReportStepError(TriggerVolume volume, int stepIndex, Exception exception)
        {
            AddHistory(TriggerLogType.Error, volume.TriggerID, $"Step #{stepIndex + 1} threw: {exception.Message}");
            _logger.Error(LogTag.Trigger, $"Step #{stepIndex + 1} of trigger {volume.TriggerID} threw an exception. The sequence continues. {exception}");
        }

        private void AddHistory(TriggerLogType type, string triggerID, string message)
        {
            if (_history.Count >= MaxHistoryCount)
                _history.RemoveAt(0);

            _history.Add(new TriggerLogEntry(type, triggerID, message));
            OnChanged?.Invoke();
        }

        private void OnInteract()
        {
            // The zone that the player entered last wins
            for (var i = _interactZones.Count - 1; i >= 0; i--)
            {
                var volume = _interactZones[i];
                if (volume == null || !volume.isActiveAndEnabled)
                {
                    _interactZones.RemoveAt(i);
                    continue;
                }

                if (Fire(volume, InteractActivatorName))
                    return;
            }
        }
    }
}
