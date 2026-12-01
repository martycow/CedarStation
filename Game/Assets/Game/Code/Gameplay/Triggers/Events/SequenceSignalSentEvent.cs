using Game.General;

namespace Game.Gameplay
{
    public sealed class SequenceSignalSentEvent : IGameEvent
    {
        public readonly string Signal;
        public readonly string SourceTriggerID;

        public SequenceSignalSentEvent(string signal, string sourceTriggerID)
        {
            Signal = signal;
            SourceTriggerID = sourceTriggerID;
        }
    }
}
