using System.Collections.Generic;
using Game.Core;
using Game.General;
using UnityEngine;

namespace Game.Gameplay
{
    public class CharacterEmotionContext
    {
        public readonly CharacterVisual Visual;
        public readonly CedarLogger Logger;
        public readonly Dictionary<EmotionType, SkinnedMeshRenderer[]> EmotionRenderMap = new();
        public readonly Dictionary<EmotionType, int[]> EmotionBlendShapeMap = new();
        
        public EmotionType CurrentEmotion { get; private set; } = EmotionType.None;
        
        public CharacterEmotionContext(CharacterVisual visual, CedarLogger logger)
        {
            Visual = visual;
            Logger = logger;

            BuildEmotionMap();
        }

        private void BuildEmotionMap()
        {
            if (Visual == null)
            {
                Logger.Error(LogTag.Emotion, "Character Renderers is null");
                return;
            }

            // All meshes that have emotion blend shapes
            var candidates = new[]
            {
                Visual.Face,
                Visual.Brows,
                Visual.EyeLeft,
                Visual.EyeRight,
                Visual.EarLeft,
                Visual.EarRight,
                Visual.TeethTop,
                Visual.TeethBottom,
                Visual.Tongue,
                Visual.Whiskers,
                Visual.Nosering
            };

            AddEmotion(EmotionType.Happy, Const.Character.BlendShapes.Happy, candidates);
            AddEmotion(EmotionType.Sad, Const.Character.BlendShapes.Sad, candidates);
            AddEmotion(EmotionType.Mad, Const.Character.BlendShapes.Mad, candidates);
        }

        private void AddEmotion(EmotionType emotion, string blendShapeName, SkinnedMeshRenderer[] candidates)
        {
            var renderers = new List<SkinnedMeshRenderer>();
            var indices = new List<int>();

            foreach (var meshRenderer in candidates)
            {
                if (meshRenderer == null || meshRenderer.sharedMesh == null)
                    continue;

                var index = meshRenderer.sharedMesh.GetBlendShapeIndex(blendShapeName);
                if (index < 0)
                    continue;

                renderers.Add(meshRenderer);
                indices.Add(index);
            }

            if (renderers.Count == 0)
                Logger.Warn(LogTag.Emotion, $"No blend shape '{blendShapeName}' found for emotion {emotion}.");

            EmotionRenderMap[emotion] = renderers.ToArray();
            EmotionBlendShapeMap[emotion] = indices.ToArray();
        }

        public void SetEmotion(EmotionType emotion, float value)
        {
            value = Mathf.Clamp(value, 0f, 100f);
            
            if (!EmotionRenderMap.TryGetValue(emotion, out var renderers))
            {
                Logger.Error(LogTag.Emotion, $"Emotion {emotion} not found in EmotionMap");
                return;
            }

            for (var i = 0; i < renderers.Length; i++)
            {
                var indexList = EmotionBlendShapeMap[emotion];
                var blandShapeIndex = indexList[i];
                if (blandShapeIndex == -1)
                    continue;
                
                renderers[i].SetBlendShapeWeight(blandShapeIndex, value);
            }

            CurrentEmotion = value > 0f ? emotion : EmotionType.None;
        }
    }
}