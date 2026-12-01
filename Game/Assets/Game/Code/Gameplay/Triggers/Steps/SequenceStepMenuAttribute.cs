using System;

namespace Game.Gameplay
{
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class SequenceStepMenuAttribute : Attribute
    {
        public readonly string Path;

        public SequenceStepMenuAttribute(string path)
        {
            Path = path;
        }
    }
}
