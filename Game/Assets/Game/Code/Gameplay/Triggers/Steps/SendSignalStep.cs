using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay
{
    [Serializable]
    [SequenceStepMenu("Game State/Send Signal (EventBus)")]
    public sealed class SendSignalStep : BaseSequenceStep
    {
        [SerializeField]
        private string signal;

        public override void Begin(SequenceContext context)
        {
            context.System.SendSignal(signal, context.Owner.TriggerID);
        }

        public override string Describe() => $"Signal '{TextOrEmpty(signal)}'";

        public override void Validate(List<string> issues)
        {
            if (string.IsNullOrWhiteSpace(signal))
                issues.Add("Send Signal: the signal name is empty.");
        }
    }
}
