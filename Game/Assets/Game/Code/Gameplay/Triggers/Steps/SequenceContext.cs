namespace Game.Gameplay
{
    public sealed class SequenceContext
    {
        public readonly TriggerSystem System;
        public readonly TriggerVolume Owner;

        public float StepTime;

        public SequenceContext(TriggerSystem system, TriggerVolume owner)
        {
            System = system;
            Owner = owner;
        }
    }
}
