using System;
using System.Threading.Tasks;
using Game.General;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Game.Gameplay
{
    public sealed class GameManager : IDisposable
    {
        // Running game. Null until a game is started
        public GameContext CurrentContext => _gameContext;

        private readonly PlayerController _playerController;
        private readonly IInputManager _inputManager;
        private readonly LevelManager _levelManager;
        private readonly SaveManager _saveManager;
        private readonly LevelDataStorage _levelDataStorage;
        private readonly EventBus _eventBus;
        private readonly CedarLogger _logger;
        
        private GameContext _gameContext;
        private bool _isChangingLevel;

        public GameManager(
            PlayerController playerController,
            IInputManager inputManager,
            LevelManager levelManager,
            SaveManager saveManager,
            LevelDataStorage levelDataStorage,
            EventBus eventBus,
            CedarLogger logger)
        {
            _playerController = playerController;
            _inputManager = inputManager;
            _levelManager = levelManager;
            _saveManager = saveManager;
            _levelDataStorage = levelDataStorage;
            _eventBus = eventBus;
            _logger = logger;
        }
        
        public void Dispose()
        {
            _playerController.KillPlayer();
            _gameContext = null;
        }

        public async void StartNewGame(GameDifficulty difficulty)
        {
            try
            {
                if (_gameContext != null)
                {
                    _logger.Fail(LogTag.GameManager, "Game context already exists. Cannot start a new game.");
                    return;
                }
                
                var firstLevel = _levelDataStorage.GetFirstLevel();
                if (firstLevel == null)
                    return;
            
                // Selecting random spawn point on a level
                var randomSpawnZoneIndex = Random.Range(0, firstLevel.PlayerSpawnZones.Length);
                var randomSpawnZone = firstLevel.PlayerSpawnZones[randomSpawnZoneIndex];
            
                var spawnPosition = randomSpawnZone.GetRandomPosition();
                var spawnRotation = Quaternion.identity;
            
                // Creating new save slot
                var emptySlotData = _saveManager.CreateEmptySlot(difficulty, firstLevel.ID, spawnPosition, spawnRotation);
                
                _logger.Line();
                _logger.Info(LogTag.GameManager, $"Starting new game. Difficulty: {difficulty}.");
            
                var (isSuccess, gameContext) = await StartGameWithSaveSlot(emptySlotData);
                if (!isSuccess) 
                    return;
                
                _gameContext = gameContext;
                _eventBus.Publish(new GameStartedEvent(gameContext));
            }
            catch (Exception e)
            {
                _logger.Error(LogTag.GameManager, $"Exception: {e}");
            }
        }

#if UNITY_EDITOR
        public async void StartDevGame(string scenePath, Vector3? spawnPosition)
        {
            try
            {
                if (_gameContext != null)
                {
                    _logger.Fail(LogTag.GameManager, "Game context already exists. Cannot start a dev game.");
                    return;
                }

                _logger.Line();
                _logger.Info(LogTag.GameManager, $"Starting dev game in {scenePath}.");

                var levelComponents = await _levelManager.LoadLevelFromPath(scenePath);
                if (!levelComponents.IsLoaded)
                    return;

                var position = spawnPosition ?? GetDefaultSpawnPosition(levelComponents);

                // Temporary slot: not registered in SaveManager, never written to disk
                var devSlot = new SaveSlotData(
                    Guid.NewGuid(),
                    GameDifficulty.Normal,
                    levelComponents.Data.ID,
                    position,
                    Quaternion.identity);

                var gameContext = StartGameInLevel(devSlot, levelComponents);
                _gameContext = gameContext;
                _eventBus.Publish(new GameStartedEvent(gameContext));
            }
            catch (Exception e)
            {
                _logger.Error(LogTag.GameManager, $"Exception: {e}");
            }
        }
#endif

        public async void ChangeLevel(Guid levelID, Vector3? spawnPosition)
        {
            var hasStartedChange = false;

            try
            {
                if (_gameContext == null)
                {
                    _logger.Fail(LogTag.GameManager, "No game is running. Cannot change level.");
                    return;
                }

                if (_isChangingLevel)
                {
                    _logger.Warn(LogTag.GameManager, "A level change is already in progress. The new request is ignored.");
                    return;
                }

                var currentLevel = _gameContext.Level;
                if (currentLevel.Data != null && currentLevel.Data.ID.ToGuid() == levelID)
                {
                    var position = spawnPosition ?? GetDefaultSpawnPosition(currentLevel);
                    _playerController.TeleportPlayer(position, Quaternion.identity);
                    return;
                }

                _isChangingLevel = true;
                hasStartedChange = true;

                _logger.Line();
                _logger.Info(LogTag.GameManager, $"Changing level to {levelID}...");

                // The old level gets hidden while loading, so the player must leave it first
                _playerController.KillPlayer();

                var levelComponents = await _levelManager.LoadLevel(levelID);
                if (!levelComponents.IsLoaded)
                {
                    _logger.Fail(LogTag.GameManager, $"Failed to load level {levelID}. Returning to the previous level.");
                    levelComponents = currentLevel.Data != null
                        ? await _levelManager.LoadLevel(currentLevel.Data.ID)
                        : LevelComponents.Fail();

                    if (!levelComponents.IsLoaded)
                    {
                        _logger.Error(LogTag.GameManager, "The previous level could not be restored. Restart the game.");
                        return;
                    }

                    spawnPosition = (Vector3)_gameContext.SaveSlot.SpawnPosition;
                }

                // Session state lives in the slot, it is written to disk only by SaveManager.Save
                var slot = _gameContext.SaveSlot;
                slot.LevelID = levelComponents.Data.ID;
                slot.SpawnPosition = spawnPosition ?? GetDefaultSpawnPosition(levelComponents);
                slot.SpawnRotation = Quaternion.identity;

                _gameContext = StartGameInLevel(slot, levelComponents);
                _eventBus.Publish(new LevelChangedEvent(_gameContext));
            }
            catch (Exception e)
            {
                _logger.Error(LogTag.GameManager, $"Exception: {e}");
            }
            finally
            {
                if (hasStartedChange)
                    _isChangingLevel = false;
            }
        }

        private Vector3 GetDefaultSpawnPosition(LevelComponents levelComponents)
        {
            var spawnZones = levelComponents.Data.PlayerSpawnZones;
            if (spawnZones != null && spawnZones.Length > 0)
                return spawnZones[Random.Range(0, spawnZones.Length)].GetRandomPosition();

            _logger.Warn(LogTag.GameManager, $"Level {levelComponents.Data.DisplayName} has no player spawn zones. Spawning at LevelSceneRoot position.");
            return levelComponents.SceneRoot.transform.position;
        }
        
        public async void LoadGame(Guid saveSlotID)
        {
            try
            {
                var slot = _saveManager.GetSlot(saveSlotID);
                if (slot == null)
                    return;

                // Loading over a running game replaces it
                if (_gameContext != null)
                {
                    _logger.Info(LogTag.GameManager, "Ending current game before loading the save slot.");
                    _playerController.KillPlayer();
                    _gameContext = null;
                }
                
                var (isSuccess, gameContext) = await StartGameWithSaveSlot(slot);
                if (!isSuccess)
                    return;
                
                _gameContext = gameContext;
                _eventBus.Publish(new GameStartedEvent(gameContext));
            }
            catch (Exception e)
            {
                _logger.Error(LogTag.GameManager, $"Exception: {e}");
            }
        }

        private async Task<(bool, GameContext)> StartGameWithSaveSlot(SaveSlotData saveSlotData)
        {
            try
            {
                var levelComponents = await _levelManager.LoadLevel(saveSlotData.LevelID);
                if (!levelComponents.IsLoaded) 
                    return (false, null);
                
                return (true, StartGameInLevel(saveSlotData, levelComponents));
            }
            catch (Exception e)
            {
                _logger.Error(LogTag.GameManager, $"Exception: {e}");
                return (false, null);
            }
        }

        private GameContext StartGameInLevel(SaveSlotData saveSlotData, LevelComponents levelComponents)
        {
            _logger.Success(LogTag.GameManager, $"Level {levelComponents.Data.DisplayName} loaded successfully.");

            _inputManager.SetState(InputStateType.Gameplay);
            var playerComponents = _playerController.SpawnPlayer(saveSlotData.SpawnPosition, saveSlotData.SpawnRotation);

            return new GameContext
            {
                SaveSlot = saveSlotData,
                Level = levelComponents,
                Player = playerComponents
            };
        }
    }
}