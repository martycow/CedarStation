using Game.General;
using UnityEngine;

namespace Game.Gameplay
{
    public sealed class TriggerFiredEvent : IGameEvent
    {
        public readonly string TriggerID;
        public readonly string ActivatorName;
        public readonly Vector3 Position;

        public TriggerFiredEvent(string triggerID, string activatorName, Vector3 position)
        {
            TriggerID = triggerID;
            ActivatorName = activatorName;
            Position = position;
        }
    }
}
