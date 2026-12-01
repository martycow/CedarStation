using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Gameplay
{
    [Serializable]
    [SequenceStepMenu("Scene/Animator Trigger")]
    public sealed class AnimatorTriggerStep : BaseSequenceStep
    {
        [SerializeField]
        private Animator animator;

        [SerializeField]
        private string triggerName;

        public override IEnumerable<Object> Targets
        {
            get { yield return animator; }
        }

        public override void Begin(SequenceContext context)
        {
            if (animator == null || string.IsNullOrEmpty(triggerName))
                return;

            animator.SetTrigger(triggerName);
        }

        public override string Describe() => $"Animator {NameOrNone(animator)} -> {TextOrEmpty(triggerName)}";

        public override void Validate(List<string> issues)
        {
            if (animator == null)
                issues.Add("Animator Trigger: the animator is not set.");

            if (string.IsNullOrWhiteSpace(triggerName))
                issues.Add("Animator Trigger: the trigger name is empty.");
        }
    }
}
