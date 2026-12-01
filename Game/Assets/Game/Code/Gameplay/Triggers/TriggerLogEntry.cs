namespace Game.Gameplay
{
    public readonly struct TriggerLogEntry
    {
        public readonly float Time;
        public readonly int Frame;
        public readonly TriggerLogType Type;
        public readonly string TriggerID;
        public readonly string Message;

        public TriggerLogEntry(TriggerLogType type, string triggerID, string message)
        {
            Time = UnityEngine.Time.time;
            Frame = UnityEngine.Time.frameCount;
            Type = type;
            TriggerID = triggerID;
            Message = message;
        }
    }
}
