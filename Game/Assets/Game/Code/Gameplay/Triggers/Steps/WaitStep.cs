using System;
using UnityEngine;

namespace Game.Gameplay
{
    [Serializable]
    [SequenceStepMenu("Flow/Wait")]
    public sealed class WaitStep : BaseSequenceStep
    {
        [SerializeField]
        [Min(0f)]
        private float seconds = 1f;

        public override bool Tick(SequenceContext context) => context.StepTime >= seconds;

        public override string Describe() => $"Wait {seconds:0.##}s";
    }
}
