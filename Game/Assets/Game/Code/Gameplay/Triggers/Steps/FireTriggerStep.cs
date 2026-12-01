using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Gameplay
{
    [Serializable]
    [SequenceStepMenu("Flow/Fire Trigger")]
    public sealed class FireTriggerStep : BaseSequenceStep
    {
        [SerializeField]
        private TriggerVolume target;

        [SerializeField]
        [Tooltip("Fire also when the flag conditions of the target are not met.")]
        private bool ignoreConditions;

        public override IEnumerable<Object> Targets
        {
            get { yield return target; }
        }

        public override void Begin(SequenceContext context)
        {
            if (target == null)
                return;

            context.System.Fire(target, context.Owner.TriggerID, ignoreConditions);
        }

        public override string Describe() => $"Fire trigger {TriggerNameOrNone(target)}";

        public override void Validate(List<string> issues)
        {
            if (target == null)
                issues.Add("Fire Trigger: the target is not set.");
        }
    }
}
