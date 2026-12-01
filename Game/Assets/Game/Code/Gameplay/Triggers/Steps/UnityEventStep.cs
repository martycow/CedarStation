using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using Object = UnityEngine.Object;

namespace Game.Gameplay
{
    [Serializable]
    [SequenceStepMenu("Scene/Unity Event")]
    public sealed class UnityEventStep : BaseSequenceStep
    {
        [SerializeField]
        private UnityEvent onRun = new();

        public override IEnumerable<Object> Targets
        {
            get
            {
                for (var i = 0; i < onRun.GetPersistentEventCount(); i++)
                    yield return onRun.GetPersistentTarget(i);
            }
        }

        public override void Begin(SequenceContext context)
        {
            onRun.Invoke();
        }

        public override string Describe()
        {
            var count = onRun.GetPersistentEventCount();
            return $"Unity Event ({count} {(count == 1 ? "call" : "calls")})";
        }

        public override void Validate(List<string> issues)
        {
            var count = onRun.GetPersistentEventCount();
            if (count == 0)
            {
                issues.Add("Unity Event: no calls are set.");
                return;
            }

            for (var i = 0; i < count; i++)
            {
                if (onRun.GetPersistentTarget(i) == null || string.IsNullOrEmpty(onRun.GetPersistentMethodName(i)))
                    issues.Add($"Unity Event: call {i + 1} has no target or method.");
            }
        }
    }
}
