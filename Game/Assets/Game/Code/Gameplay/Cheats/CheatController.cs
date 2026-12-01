#if UNITY_EDITOR || DEV_BUILD
using System;
using Game.General;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Game.Gameplay
{
    public sealed class CheatController : IInitializable, IDisposable
    {
        private const string MenuObjectName = "Cheat_Menu";

        private readonly GameManager _gameManager;
        private readonly PlayerController _playerController;
        private readonly LevelDataStorage _levelDataStorage;
        private readonly SaveManager _saveManager;
        private readonly CheatEventCatalog _eventCatalog;
        private readonly EventBus _eventBus;
        private readonly CedarLogger _logger;

        private CheatContext _context;
        private CheatMenu _menu;

        public CheatController(
            GameManager gameManager,
            PlayerController playerController,
            LevelDataStorage levelDataStorage,
            SaveManager saveManager,
            CheatEventCatalog eventCatalog,
            EventBus eventBus,
            CedarLogger logger)
        {
            _gameManager = gameManager;
            _playerController = playerController;
            _levelDataStorage = levelDataStorage;
            _saveManager = saveManager;
            _eventCatalog = eventCatalog;
            _eventBus = eventBus;
            _logger = logger;
        }

        public void Initialize()
        {
            _context = new CheatContext(
                _levelDataStorage.Levels,
                _levelDataStorage.LevelDataById,
                _saveManager.Slots,
                _eventCatalog.Entries);

            _context.NoClip.OnValueChanged += OnNoClipChanged;
            _context.NoClipSpeed.OnValueChanged += OnNoClipSpeedChanged;
            _context.NoClipVerticalInput.OnValueChanged += OnNoClipVerticalInputChanged;
            _context.TimeScale.OnValueChanged += OnTimeScaleChanged;
            _context.OnTeleportRequested += OnTeleportRequested;
            _context.OnEventPublishRequested += OnEventPublishRequested;
            _context.OnSaveRequested += OnSaveRequested;
            _context.OnSlotLoadRequested += OnSlotLoadRequested;
            _context.OnSlotDeleteRequested += OnSlotDeleteRequested;
            _context.OnAllSlotsDeleteRequested += OnAllSlotsDeleteRequested;

            _eventBus.Subscribe<GameStartedEvent>(OnGameStarted);
            _eventBus.Subscribe<LevelChangedEvent>(OnLevelChanged);

            SpawnMenu();
        }

        public void Dispose()
        {
            _context.NoClip.OnValueChanged -= OnNoClipChanged;
            _context.NoClipSpeed.OnValueChanged -= OnNoClipSpeedChanged;
            _context.NoClipVerticalInput.OnValueChanged -= OnNoClipVerticalInputChanged;
            _context.TimeScale.OnValueChanged -= OnTimeScaleChanged;
            _context.OnTeleportRequested -= OnTeleportRequested;
            _context.OnEventPublishRequested -= OnEventPublishRequested;
            _context.OnSaveRequested -= OnSaveRequested;
            _context.OnSlotLoadRequested -= OnSlotLoadRequested;
            _context.OnSlotDeleteRequested -= OnSlotDeleteRequested;
            _context.OnAllSlotsDeleteRequested -= OnAllSlotsDeleteRequested;

            _eventBus.Unsubscribe<GameStartedEvent>(OnGameStarted);
            _eventBus.Unsubscribe<LevelChangedEvent>(OnLevelChanged);

            // A changed time scale must not stay after the game scene is gone
            Time.timeScale = CheatContext.DefaultTimeScale;

            if (_menu != null)
                Object.Destroy(_menu.gameObject);

            _menu = null;
            _context = null;
        }

        private void SpawnMenu()
        {
            var menuObject = new GameObject(MenuObjectName);

            // The Gameplay scene can still be in loading at this point
            var gameplayScene = SceneManager.GetSceneByName(Const.Scope.GameplayScope);
            if (gameplayScene.isLoaded)
                SceneManager.MoveGameObjectToScene(menuObject, gameplayScene);

            _menu = menuObject.AddComponent<CheatMenu>();
            _menu.Setup(_context, ContextViewUpdateType.OnSetup);

            _logger.Success(LogTag.Cheats, "Cheat menu is ready. Press ` or F1 to open it.");
        }

        private void ApplyNoClip()
        {
            _playerController.SetNoClip(_context.NoClip.Value);
            _playerController.SetNoClipSpeed(_context.NoClipSpeed.Value);
        }

        private void SaveCurrentGame()
        {
            var gameContext = _gameManager.CurrentContext;
            if (gameContext == null)
            {
                _logger.Fail(LogTag.Cheats, "Cannot save. No game is running.");
                _context.Status.SetValue("Cannot save: no game is running.");
                return;
            }

            // A scene started from the Editor has temporary level data that a save cannot load
            var saveSlot = gameContext.SaveSlot;
            if (!_levelDataStorage.LevelDataById.ContainsKey(saveSlot.LevelID))
            {
                _logger.Fail(LogTag.Cheats, "Cannot save. The current level is not in the level storage.");
                _context.Status.SetValue("Cannot save: the level is not in the level storage.");
                return;
            }

            var mover = gameContext.Player.Movement;
            if (mover != null)
            {
                saveSlot.SpawnPosition = mover.Position;
                saveSlot.SpawnRotation = mover.Rotation;
            }

            _saveManager.Save(saveSlot);

            _logger.Success(LogTag.Cheats, $"Game saved to slot {saveSlot.ID}.");
            _context.Status.SetValue("Game saved.");
        }

        private void OnNoClipChanged(bool isEnabled)
        {
            _logger.Info(LogTag.Cheats, $"No-clip is {(isEnabled ? "on" : "off")}.");
            ApplyNoClip();
        }

        private void OnNoClipSpeedChanged(float speed)
        {
            _playerController.SetNoClipSpeed(speed);
        }

        private void OnNoClipVerticalInputChanged(float input)
        {
            _playerController.SetNoClipVerticalInput(input);
        }

        private void OnTimeScaleChanged(float timeScale)
        {
            Time.timeScale = Mathf.Max(0f, timeScale);
        }

        private void OnTeleportRequested(Guid levelID, Vector3? position)
        {
            _logger.Info(LogTag.Cheats, $"Teleporting to level {levelID}...");
            _gameManager.ChangeLevel(levelID, position);
        }

        private void OnEventPublishRequested(CheatEventEntry entry)
        {
            var isPublished = _eventCatalog.Publish(entry, _gameManager.CurrentContext);
            _context.Status.SetValue(isPublished ? $"{entry.Name} published." : $"{entry.Name} failed. Read the Console.");
        }

        private void OnSaveRequested()
        {
            SaveCurrentGame();
        }

        private void OnSlotLoadRequested(Guid slotID)
        {
            _logger.Info(LogTag.Cheats, $"Loading save slot {slotID}...");
            _gameManager.LoadGame(slotID);
        }

        private void OnSlotDeleteRequested(Guid slotID)
        {
            _logger.Info(LogTag.Cheats, $"Deleting save slot {slotID}.");
            _saveManager.DeleteSlot(slotID);
            _context.Status.SetValue("Save slot deleted.");
        }

        private void OnAllSlotsDeleteRequested()
        {
            _logger.Info(LogTag.Cheats, "Deleting all save slots.");
            _saveManager.DeleteAllSlots();
            _context.Status.SetValue("All save slots deleted.");
        }

        private void OnGameStarted(GameStartedEvent evt)
        {
            _context.Game.SetValue(evt.GameContext);
            ApplyNoClip();
        }

        private void OnLevelChanged(LevelChangedEvent evt)
        {
            _context.Game.SetValue(evt.GameContext);
            ApplyNoClip();
        }
    }
}
#endif
