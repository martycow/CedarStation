using Game.Core;
using Game.General;
using Unity.Cinemachine;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Gameplay
{
    public sealed class PlayerController
    {
        private readonly IGameplayInputEvents _gameplayInputEvents;
        private readonly PlayerSettings _playerSettings;
        private readonly EventBus _eventBus;
        private readonly PlayerSpawner _playerSpawner;
        private readonly CinemachineBrain _cinemachineBrain;
        private readonly CedarLogger _logger;
        
        private CharacterMover _characterMover;
        private PlayerMovementContext _playerMovementContext;
        private CharacterEmotionContext _characterEmotionContext;
        private CharacterEmotions _characterEmotions;
        
        private CharacterVisual _playerVisual;

        public PlayerController(IGameplayInputEvents gameplayGameplayInputEvents, PlayerSettings playerSettings, EventBus eventBus, PlayerSpawner playerSpawner, CinemachineBrain cinemachineBrain, CedarLogger logger)
        {
            _gameplayInputEvents = gameplayGameplayInputEvents;
            _playerSettings = playerSettings;
            _eventBus = eventBus;
            _playerSpawner = playerSpawner;
            _cinemachineBrain = cinemachineBrain;
            _logger = logger;
        }

        public PlayerComponents SpawnPlayer(Vector3 spawnPosition, Quaternion spawnRotation)
        {
            _logger.Info(LogTag.Player, "Spawning player...");
            
            if (_playerSpawner.Player.IsSpawned)
            {
                _logger.Error(LogTag.Player, "Player already exists.");
                return PlayerComponents.Empty;
            }

            // Spawning
            var components = _playerSpawner.Spawn(spawnPosition, spawnRotation);
            _characterMover = components.Movement;
            _playerVisual = components.Visual;
            _characterEmotions = components.Emotion;
            
            // Creating movement context 
            _playerMovementContext = new PlayerMovementContext(2.4f, _playerSettings);
            
            // Input is relative to the camera that renders the game
            if (_cinemachineBrain != null)
                _playerMovementContext.ViewTransform.SetValue(_cinemachineBrain.transform);
            else
                _logger.Warn(LogTag.Player, "CinemachineBrain is missing. Movement uses world axes.");
            
            _gameplayInputEvents.OnPlayerMoveChanged += OnPlayerMoveChanged;
            _gameplayInputEvents.OnPlayerRunChanged += OnPlayerRunChanged;
            _gameplayInputEvents.Jump += _playerMovementContext.RequestJump;
            
            _characterMover.Setup(_playerMovementContext, ContextViewUpdateType.OnSetup | 
                                                          ContextViewUpdateType.EveryFrame);
            
            // Emotions
            _characterEmotionContext = new CharacterEmotionContext(_playerVisual, _logger);
            
            _characterEmotions.Setup(_characterEmotionContext, ContextViewUpdateType.OnSetup |
                                                               ContextViewUpdateType.EveryFrame);
            
            _logger.Success(LogTag.Player, "Player spawned successfully.");
            
            return new PlayerComponents(true, _playerSettings, _playerVisual, _characterMover, _characterEmotions);
        }

        public void KillPlayer()
        {
            if (!_playerSpawner.Player.IsSpawned)
                return;
            
            _gameplayInputEvents.OnPlayerMoveChanged -= OnPlayerMoveChanged;
            _gameplayInputEvents.OnPlayerRunChanged -= OnPlayerRunChanged;
            _gameplayInputEvents.Jump -= _playerMovementContext.RequestJump;
            
            _playerSpawner.Kill();
            
            _characterMover = null;
            _playerMovementContext = null;
            _characterEmotionContext = null;
            _eventBus.Publish(new PlayerKilledEvent());
        }
        
        public bool TeleportPlayer(Vector3 position, Quaternion rotation)
        {
            if (_characterMover == null)
            {
                _logger.Warn(LogTag.Player, "No player to teleport.");
                return false;
            }

            var target = _characterMover.CameraTarget;
            var previousTargetPosition = target.position;

            _characterMover.Teleport(position, rotation);
            CinemachineCore.OnTargetObjectWarped(target, target.position - previousTargetPosition);

            _logger.Info(LogTag.Player, $"Player teleported to {position}.");
            return true;
        }

        public void SetNoClip(bool isEnabled)
        {
            if (_playerMovementContext == null)
                return;

            _playerMovementContext.NoClip.SetValue(isEnabled);
            if (!isEnabled)
                _playerMovementContext.NoClipVerticalInput.SetValue(0f);
        }

        public void SetNoClipSpeed(float speed)
        {
            if (_playerMovementContext == null)
                return;

            _playerMovementContext.NoClipSpeed.SetValue(Mathf.Max(0f, speed));
        }

        public void SetNoClipVerticalInput(float input)
        {
            if (_playerMovementContext == null)
                return;

            _playerMovementContext.NoClipVerticalInput.SetValue(Mathf.Clamp(input, -1f, 1f));
        }

        private void OnPlayerMoveChanged(Vector2 moveInput)
        {
            _playerMovementContext.MoveInput.SetValue(Vector2.ClampMagnitude(moveInput, 1f));
        }

        private void OnPlayerRunChanged(bool isRunPressed)
        {
            _playerMovementContext.RunRequested.SetValue(isRunPressed);
        }
    }
}