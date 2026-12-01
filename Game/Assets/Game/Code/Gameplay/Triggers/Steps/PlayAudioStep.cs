using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Gameplay
{
    [Serializable]
    [SequenceStepMenu("Scene/Play Audio Source")]
    public sealed class PlayAudioStep : BaseSequenceStep
    {
        // AudioSource.isPlaying can be false on the first frame after Play
        private const float StartGraceSeconds = 0.1f;

        [SerializeField]
        private AudioSource source;

        [SerializeField]
        [Tooltip("Hold the sequence until the clip ends.")]
        private bool waitUntilFinished;

        public override IEnumerable<Object> Targets
        {
            get { yield return source; }
        }

        public override void Begin(SequenceContext context)
        {
            if (source == null)
                return;

            source.Play();
        }

        public override bool Tick(SequenceContext context)
        {
            if (!waitUntilFinished || source == null)
                return true;

            return context.StepTime > StartGraceSeconds && !source.isPlaying;
        }

        public override string Describe() => $"Play {NameOrNone(source)}{(waitUntilFinished ? " and wait" : string.Empty)}";

        public override void Validate(List<string> issues)
        {
            if (source == null)
                issues.Add("Play Audio Source: the source is not set.");
            else if (source.clip == null)
                issues.Add($"Play Audio Source: {source.name} has no clip.");
        }
    }
}
