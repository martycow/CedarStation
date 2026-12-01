using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay
{
    [Serializable]
    [SequenceStepMenu("Flow/Wait For Flag")]
    public sealed class WaitForFlagStep : BaseSequenceStep
    {
        [SerializeField]
        private string flag;

        [SerializeField]
        private bool value = true;

        public override IEnumerable<string> FlagsRead
        {
            get { yield return flag; }
        }

        public override bool Tick(SequenceContext context) => context.System.GetFlag(flag) == value;

        public override string Describe() => $"Wait until '{TextOrEmpty(flag)}' is {value}";

        public override void Validate(List<string> issues)
        {
            if (string.IsNullOrWhiteSpace(flag))
                issues.Add("Wait For Flag: the flag name is empty.");
        }
    }
}
