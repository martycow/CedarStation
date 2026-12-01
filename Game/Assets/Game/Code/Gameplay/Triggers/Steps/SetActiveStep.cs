using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Gameplay
{
    [Serializable]
    [SequenceStepMenu("Scene/Set Active")]
    public sealed class SetActiveStep : BaseSequenceStep
    {
        [SerializeField]
        private GameObject target;

        [SerializeField]
        private bool isActive = true;

        public override IEnumerable<Object> Targets
        {
            get { yield return target; }
        }

        public override void Begin(SequenceContext context)
        {
            if (target == null)
                return;

            target.SetActive(isActive);
        }

        public override string Describe() => $"{(isActive ? "Show" : "Hide")} {NameOrNone(target)}";

        public override void Validate(List<string> issues)
        {
            if (target == null)
                issues.Add("Set Active: the target is not set.");
        }
    }
}
