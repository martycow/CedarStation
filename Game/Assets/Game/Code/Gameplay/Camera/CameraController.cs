using System;
using Game.General;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;

namespace Game.Gameplay
{
    public sealed class CameraController : IInitializable, IDisposable
    {
        private const string CameraSplineNameHint = "Camera";

        private readonly CinemachineBrain _cinemachineBrain;
        private readonly EventBus _eventBus;
        private readonly CedarLogger _logger;

        private CinemachineCamera _activeCamera;

        public CameraController(CinemachineBrain cinemachineBrain, EventBus eventBus, CedarLogger logger)
        {
            _cinemachineBrain = cinemachineBrain;
            _eventBus = eventBus;
            _logger = logger;
        }

        public void Initialize()
        {
            _eventBus.Subscribe<GameStartedEvent>(OnGameStarted);
            _eventBus.Subscribe<LevelChangedEvent>(OnLevelChanged);
            _eventBus.Subscribe<PlayerKilledEvent>(OnPlayerKilled);
        }

        public void Dispose()
        {
            _eventBus.Unsubscribe<GameStartedEvent>(OnGameStarted);
            _eventBus.Unsubscribe<LevelChangedEvent>(OnLevelChanged);
            _eventBus.Unsubscribe<PlayerKilledEvent>(OnPlayerKilled);
        }

        private void OnGameStarted(GameStartedEvent evt)
        {
            SetupCamera(evt.GameContext);
        }

        private void OnLevelChanged(LevelChangedEvent evt)
        {
            SetupCamera(evt.GameContext);
        }

        private void SetupCamera(GameContext gameContext)
        {
            var level = gameContext.Level;

            _activeCamera = FindCamera(level);
            if (_activeCamera == null)
            {
                _logger.Error(LogTag.Camera, $"No CinemachineCamera found in level {level.Data?.DisplayName}.");
                return;
            }

            var target = gameContext.Player.Movement.CameraTarget;
            _activeCamera.Follow = target;
            _activeCamera.LookAt = target;

            var spline = FindCameraSpline(level, _activeCamera);
            if (spline != null)
            {
                SetupSplineDolly(_activeCamera, spline);
                _logger.Success(LogTag.Camera, $"Camera {_activeCamera.name} follows the player on spline {spline.name}.");
            }
            else
            {
                _logger.Warn(LogTag.Camera, "No camera spline found in the level. The camera only looks at the player.");
            }

            EnsureAim(_activeCamera);

            _activeCamera.PreviousStateIsValid = false;
        }

        private void OnPlayerKilled(PlayerKilledEvent evt)
        {
            if (_activeCamera == null)
                return;

            _activeCamera.Follow = null;
            _activeCamera.LookAt = null;
        }

        private static CinemachineCamera FindCamera(LevelComponents level)
        {
            if (level.SceneRoot != null && level.SceneRoot.CinemachineCamera != null)
                return level.SceneRoot.CinemachineCamera;

            return FindInScene<CinemachineCamera>(level.Scene, null);
        }

        private SplineContainer FindCameraSpline(LevelComponents level, CinemachineCamera camera)
        {
            if (level.SceneRoot != null && level.SceneRoot.CameraSpline != null)
                return level.SceneRoot.CameraSpline;

            if (camera.TryGetComponent<CinemachineSplineDolly>(out var dolly) && dolly.Spline != null)
                return dolly.Spline;

            var named = FindInScene<SplineContainer>(level.Scene, CameraSplineNameHint);
            if (named != null)
                return named;

            return FindInScene<SplineContainer>(level.Scene, null);
        }

        private static void SetupSplineDolly(CinemachineCamera camera, SplineContainer spline)
        {
            var isNew = !camera.TryGetComponent<CinemachineSplineDolly>(out var dolly);
            if (isNew)
                dolly = camera.gameObject.AddComponent<CinemachineSplineDolly>();

            dolly.Spline = spline;
            dolly.AutomaticDolly.Enabled = true;
            if (dolly.AutomaticDolly.Method is not SplineAutoDolly.NearestPointToTarget)
                dolly.AutomaticDolly.Method = new SplineAutoDolly.NearestPointToTarget();

            if (isNew)
            {
                dolly.Damping.Enabled = true;
                dolly.Damping.Position = new Vector3(0.3f, 0.3f, 0.3f);
            }
        }

        private static void EnsureAim(CinemachineCamera camera)
        {
            if (camera.GetCinemachineComponent(CinemachineCore.Stage.Aim) != null)
                return;

            var composer = camera.gameObject.AddComponent<CinemachineRotationComposer>();
            composer.Damping = new Vector2(0.5f, 0.5f);
        }

        private static T FindInScene<T>(Scene scene, string nameHint) where T : Component
        {
            if (!scene.IsValid() || !scene.isLoaded)
                return null;

            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var component in root.GetComponentsInChildren<T>(true))
                {
                    if (string.IsNullOrEmpty(nameHint) || component.name.IndexOf(nameHint, StringComparison.OrdinalIgnoreCase) >= 0)
                        return component;
                }
            }

            return null;
        }
    }
}
