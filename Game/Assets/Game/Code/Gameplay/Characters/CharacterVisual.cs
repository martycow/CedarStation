using System.Collections.Generic;
using Game.General;
using UnityEngine;

namespace Game.Gameplay
{
    public sealed class CharacterVisual : ContextView<CharacterVisualContext>
    {
        [SerializeField]
        [AutoAssign("Face", true)]
        public SkinnedMeshRenderer Face;

        [SerializeField]
        [AutoAssign("Eye_Left", true)]
        public SkinnedMeshRenderer EyeLeft;

        [SerializeField]
        [AutoAssign("Eye_Right", true)]
        public SkinnedMeshRenderer EyeRight;

        [SerializeField]
        [AutoAssign("Brows", true)]
        public SkinnedMeshRenderer Brows;

        [SerializeField]
        [AutoAssign("Tongue", true)]
        public SkinnedMeshRenderer Tongue;

        [SerializeField]
        [AutoAssign("Ear_Left", true)]
        public SkinnedMeshRenderer EarLeft;

        [SerializeField]
        [AutoAssign("Ear_Right", true)]
        public SkinnedMeshRenderer EarRight;

        [SerializeField]
        [AutoAssign("Teeth_Top", true)]
        public SkinnedMeshRenderer TeethTop;

        [SerializeField]
        [AutoAssign("Teeth_Bottom", true)]
        public SkinnedMeshRenderer TeethBottom;

        [SerializeField]
        [AutoAssign("Whiskers", true)]
        public SkinnedMeshRenderer Whiskers;

        [SerializeField]
        [AutoAssign("Nosering", true)]
        public SkinnedMeshRenderer Nosering;

        [SerializeField]
        [AutoAssign("Tail", true)]
        public SkinnedMeshRenderer Tail;

        [SerializeField]
        [AutoAssign("Body_Tshirt_Pants_Boots", true)]
        public SkinnedMeshRenderer Body;

        [SerializeField]
        [AutoAssign("Field_Jacket", true)]
        public SkinnedMeshRenderer OutfitJacket;

        [SerializeField]
        [AutoAssign("Field_Shirt", true)]
        public SkinnedMeshRenderer OutfitShirt;

        [SerializeField]
        [AutoAssign("Field_Pants", true)]
        public SkinnedMeshRenderer OutfitPants;

        [SerializeField]
        [AutoAssign("Field_Boot_L", true)]
        public SkinnedMeshRenderer OutfitBootLeft;

        [SerializeField]
        [AutoAssign("Field_Boot_R", true)]
        public SkinnedMeshRenderer OutfitBootRight;

        private const string HairNamePrefix = "Hair";

        public readonly Dictionary<CharacterMeshType, List<SkinnedMeshRenderer>> Map = new();

        private int _hoodieOffIndex = -1;

        protected override void Init()
        {
            TryAdd(CharacterMeshType.Face, Face);
            TryAdd(CharacterMeshType.Face, Whiskers);
            TryAdd(CharacterMeshType.Face, Nosering);
            TryAdd(CharacterMeshType.Eyes, EyeLeft);
            TryAdd(CharacterMeshType.Eyes, EyeRight);
            TryAdd(CharacterMeshType.Brows, Brows);
            TryAdd(CharacterMeshType.Tongue, Tongue);
            TryAdd(CharacterMeshType.Ears, EarLeft);
            TryAdd(CharacterMeshType.Ears, EarRight);
            TryAdd(CharacterMeshType.Teeth, TeethTop);
            TryAdd(CharacterMeshType.Teeth, TeethBottom);
            TryAdd(CharacterMeshType.Body, Body);
            TryAdd(CharacterMeshType.Other, Tail);
            TryAdd(CharacterMeshType.Outfit, OutfitJacket);
            TryAdd(CharacterMeshType.Outfit, OutfitShirt);
            TryAdd(CharacterMeshType.Outfit, OutfitPants);
            TryAdd(CharacterMeshType.Outfit, OutfitBootLeft);
            TryAdd(CharacterMeshType.Outfit, OutfitBootRight);

            foreach (var meshRenderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (meshRenderer.name.StartsWith(HairNamePrefix))
                    TryAdd(CharacterMeshType.Hair, meshRenderer);
            }

            if (OutfitJacket != null && OutfitJacket.sharedMesh != null)
                _hoodieOffIndex = OutfitJacket.sharedMesh.GetBlendShapeIndex(Const.Character.BlendShapes.HoodieOff);
        }

        protected override void UpdateView()
        {
            if (_hoodieOffIndex < 0)
                return;

            OutfitJacket.SetBlendShapeWeight(_hoodieOffIndex, Context.HoodieOn ? 0f : 100f);
        }

        private void TryAdd(CharacterMeshType meshType, SkinnedMeshRenderer meshRenderer)
        {
            if (meshRenderer == null)
                return;

            if (Map.TryGetValue(meshType, out var rendererList))
                rendererList.Add(meshRenderer);
            else
                Map[meshType] = new List<SkinnedMeshRenderer> { meshRenderer };
        }
    }
}
