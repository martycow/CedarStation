using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Gameplay
{
    [Serializable]
    [SequenceStepMenu("Flow/Arm Or Disarm Trigger")]
    public sealed class SetTriggerArmedStep : BaseSequenceStep
    {
        [SerializeField]
        private TriggerVolume target;

        [SerializeField]
        private bool isArmed = true;

        public override IEnumerable<Object> Targets
        {
            get { yield return target; }
        }

        public override void Begin(SequenceContext context)
        {
            if (target == null)
                return;

            target.SetArmed(isArmed);
        }

        public override string Describe() => $"{(isArmed ? "Arm" : "Disarm")} trigger {TriggerNameOrNone(target)}";

        public override void Validate(List<string> issues)
        {
            if (target == null)
                issues.Add("Arm Or Disarm Trigger: the target is not set.");
        }
    }
}
