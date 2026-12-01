using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay
{
    [Serializable]
    [SequenceStepMenu("Game State/Set Flag")]
    public sealed class SetFlagStep : BaseSequenceStep
    {
        [SerializeField]
        private string flag;

        [SerializeField]
        private bool value = true;

        public override IEnumerable<string> FlagsWritten
        {
            get { yield return flag; }
        }

        public override void Begin(SequenceContext context)
        {
            context.System.SetFlag(flag, value, context.Owner.TriggerID);
        }

        public override string Describe() => $"Set flag '{TextOrEmpty(flag)}' = {value}";

        public override void Validate(List<string> issues)
        {
            if (string.IsNullOrWhiteSpace(flag))
                issues.Add("Set Flag: the flag name is empty.");
        }
    }
}
