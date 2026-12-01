using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Gameplay
{
    [Serializable]
    public abstract class BaseSequenceStep
    {
        protected const string NoneLabel = "<none>";
        protected const string EmptyLabel = "<empty>";

        [SerializeField]
        [Tooltip("Optional designer note. The inspector header and the debugger show it.")]
        private string note;

        public string Note => note;
        
        public virtual IEnumerable<Object> Targets
        {
            get { yield break; }
        }
        
        public virtual IEnumerable<string> FlagsWritten
        {
            get { yield break; }
        }
        
        public virtual IEnumerable<string> FlagsRead
        {
            get { yield break; }
        }
        
        public virtual void Begin(SequenceContext context) { }
        
        public virtual bool Tick(SequenceContext context) => true;
        
        public abstract string Describe();
        
        public virtual void Validate(List<string> issues) { }

        protected static string NameOrNone(Object obj) => obj != null ? obj.name : NoneLabel;

        protected static string TextOrEmpty(string text) => string.IsNullOrWhiteSpace(text) ? EmptyLabel : text;

        protected static string TriggerNameOrNone(TriggerVolume volume) => volume != null ? volume.TriggerID : NoneLabel;
    }
}
