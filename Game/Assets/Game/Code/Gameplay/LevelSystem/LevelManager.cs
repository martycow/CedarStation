using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game.General;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Game.Gameplay
{
    public sealed class LevelManager
    {
        private readonly LevelDataStorage _levelDataStorage;
        private readonly TriggerSystem _triggerSystem;
        private readonly CedarLogger _logger;
        private readonly Dictionary<Guid, LevelComponents> _loadedLevels = new();

        private Scene _currentScene;
        private Level _currentLevel;
        private LevelSceneRoot _currentSceneRoot;
        private LevelData _currentLevelData;

        public LevelManager(LevelDataStorage levelDataStorage, TriggerSystem triggerSystem, CedarLogger logger)
        {
            _levelDataStorage = levelDataStorage;
            _triggerSystem = triggerSystem;
            _logger = logger;
        }

        public async Task<LevelComponents> LoadLevel(Guid levelID)
        {
            if (!_levelDataStorage.LevelDataById.TryGetValue(levelID, out var levelData))
            {
                _logger.Error(LogTag.Level, $"Level with ID {levelID} not found.");
                return LevelComponents.Fail();
            }

            return await LoadLevelInternal(levelData, () => Utilities.Scenes.LoadAsync(levelData.SceneName));
        }

#if UNITY_EDITOR
        public async Task<LevelComponents> LoadLevelFromPath(string scenePath)
        {
            var sceneName = System.IO.Path.GetFileNameWithoutExtension(scenePath);

            if (!_levelDataStorage.TryGetBySceneName(sceneName, out var levelData))
            {
                _logger.Warn(LogTag.Level, $"Scene {sceneName} is not registered in level storage. Using temporary level data.");
                levelData = new LevelData(Guid.NewGuid(), sceneName, LevelType.Test)
                {
                    DisplayName = sceneName,
                    SceneName = sceneName
                };
            }

            return await LoadLevelInternal(levelData, () => LoadSceneByPathAsync(scenePath));
        }

        private static async Task<Scene> LoadSceneByPathAsync(string scenePath)
        {
            var scene = SceneManager.GetSceneByPath(scenePath);
            if (scene.isLoaded)
                return scene;

            var parameters = new LoadSceneParameters(LoadSceneMode.Additive);
            var operation = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(scenePath, parameters);

            while (operation != null && !operation.isDone)
                await Task.Yield();

            return SceneManager.GetSceneByPath(scenePath);
        }
#endif

        private async Task<LevelComponents> LoadLevelInternal(LevelData levelData, Func<Task<Scene>> loadScene)
        {
            var levelID = (Guid)levelData.ID;

            if (_currentScene.isLoaded && _currentLevelData != null && _currentLevelData.ID == levelID)
            {
                _logger.Warn(LogTag.Level, $"Level with ID {levelID} is already loaded.");
                return new LevelComponents(true, _currentScene, _currentLevel, _currentSceneRoot, _currentLevelData);
            }

            if (_currentLevelData != null)
                HideLevel(_currentLevelData.ID);

            _currentLevelData = null;
            _currentLevel = null;
            _currentSceneRoot = null;

            if (_loadedLevels.TryGetValue(levelID, out var cached))
            {
                _logger.Info(LogTag.Level, $"Restoring cached level {levelID}.");

                cached.SceneRoot.gameObject.SetActive(true);
                _currentScene = cached.Scene;
                _currentLevel = cached.Level;
                _currentSceneRoot = cached.SceneRoot;
                _currentLevelData = cached.Data;
            }
            else
            {
                _logger.Info(LogTag.Level, $"Loading scene {levelData.SceneName}...");
                var scene = await loadScene();
                if (!scene.IsValid() || !scene.isLoaded)
                {
                    _logger.Error(LogTag.Level, $"Failed to load scene {levelData.SceneName}.");
                    return LevelComponents.Fail();
                }

                _logger.Info(LogTag.Level, "Scene loaded. Searching for LevelSceneRoot...");

                LevelSceneRoot sceneRoot = null;
                foreach (var go in scene.GetRootGameObjects())
                {
                    sceneRoot = go.GetComponent<LevelSceneRoot>();
                    if (sceneRoot != null)
                        break;
                }

                if (sceneRoot == null)
                {
                    _logger.Error(LogTag.Level, $"LevelSceneRoot not found in scene {levelData.SceneName}. Add the component to a root object.");
                    return LevelComponents.Fail();
                }

                var levelGo = new GameObject("Level");
                SceneManager.MoveGameObjectToScene(levelGo, scene);
                var level = levelGo.AddComponent<Level>();
                level.Setup(levelData, ContextViewUpdateType.OnSetup | ContextViewUpdateType.EveryFrame);

                // A level scene loads after the container injects, so its trigger volumes are bound here
                _triggerSystem.BindScene(scene);

                _currentScene = scene;
                _currentLevel = level;
                _currentSceneRoot = sceneRoot;
                _currentLevelData = levelData;
                _loadedLevels[levelID] = LevelComponents.Success(scene, level, sceneRoot, levelData);
            }

            // New objects are now created on this level by default
            SceneManager.SetActiveScene(_currentScene);

            return new LevelComponents(true, _currentScene, _currentLevel, _currentSceneRoot, _currentLevelData);
        }

        private void HideLevel(Guid levelID)
        {
            if (_loadedLevels.TryGetValue(levelID, out var loaded))
            {
                _logger.Info(LogTag.Level, $"Hiding level {levelID}.");
                loaded.SceneRoot.gameObject.SetActive(false);
            }
        }

        private void Clear()
        {
            if (_currentLevel == null || _currentLevelData == null)
                return;

            Object.Destroy(_currentLevel.gameObject);
            _currentLevel = null;
            _currentSceneRoot = null;
            _currentLevelData = null;
            _loadedLevels.Clear();
        }
    }
}
