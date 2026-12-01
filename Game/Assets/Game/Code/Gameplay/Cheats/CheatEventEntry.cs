#if UNITY_EDITOR || DEV_BUILD
using System;
using System.Reflection;

namespace Game.Gameplay
{
    public sealed class CheatEventEntry
    {
        public readonly Type EventType;
        public readonly ConstructorInfo Constructor;
        public readonly bool NeedsGameContext;
        public readonly string UnsupportedReason;

        public string Name => EventType.Name;
        public bool IsSupported => UnsupportedReason == null;

        public CheatEventEntry(Type eventType, ConstructorInfo constructor, bool needsGameContext, string unsupportedReason)
        {
            EventType = eventType;
            Constructor = constructor;
            NeedsGameContext = needsGameContext;
            UnsupportedReason = unsupportedReason;
        }
    }
}
#endif
