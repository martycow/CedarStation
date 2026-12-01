using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    [AddComponentMenu("Cedar Station/Triggers/Trigger Volume")]
    public sealed class TriggerVolume : MonoBehaviour
    {
        private const int NoStepIndex = -1;
        private const float NeverFiredTime = -1f;
        
        private const int MaxStepsPerFrame = 64;

        [SerializeField]
        private string triggerID;

        [SerializeField]
        private TriggerActivationType activation = TriggerActivationType.OnEnter;

        [SerializeField]
        private TriggerActivatorType activator = TriggerActivatorType.Player;

        [SerializeField]
        private bool isFireOnce = true;

        [SerializeField]
        [Min(0f)]
        private float cooldown;

        [SerializeField]
        private string[] requiredFlags = Array.Empty<string>();

        [SerializeField]
        private string[] blockingFlags = Array.Empty<string>();

        [SerializeReference]
        private List<BaseSequenceStep> steps = new();

        public string TriggerID => string.IsNullOrWhiteSpace(triggerID) ? name : triggerID;
        public TriggerActivationType Activation => activation;
        public TriggerActivatorType Activator => activator;
        public bool IsFireOnce => isFireOnce;
        public IReadOnlyList<string> RequiredFlags => requiredFlags;
        public IReadOnlyList<string> BlockingFlags => blockingFlags;
        public IReadOnlyList<BaseSequenceStep> Steps => steps;

        public TriggerSystem BoundSystem => _system;
        public bool IsBound => _system != null;
        public bool IsRunning => _stepIndex != NoStepIndex;
        public bool HasFired => _lastFireTime >= 0f;
        public int CurrentStepIndex => _stepIndex;
        public int FireCount => _fireCount;
        public float LastFireTime => _lastFireTime;

        public TriggerStateType State
        {
            get
            {
                if (_system == null)
                    return TriggerStateType.Unbound;

                if (IsRunning)
                    return TriggerStateType.Running;

                if (!_isArmed)
                    return TriggerStateType.Disabled;

                if (_isSpent)
                    return TriggerStateType.Spent;

                return _system.AreConditionsMet(this) ? TriggerStateType.Armed : TriggerStateType.Blocked;
            }
        }

        private TriggerSystem _system;
        private SequenceContext _context;
        private int _stepIndex = NoStepIndex;
        private bool _isArmed = true;
        private bool _isSpent;
        private float _cooldownEndTime;
        private float _lastFireTime = NeverFiredTime;
        private int _fireCount;

        public void Bind(TriggerSystem system)
        {
            _system = system;
            _context = new SequenceContext(system, this);
        }

        public void Unbind()
        {
            StopSequence();
            _system = null;
            _context = null;
        }

        public void SetArmed(bool isArmed)
        {
            _isArmed = isArmed;
        }

        public void ResetState()
        {
            StopSequence();
            _isSpent = false;
            _isArmed = true;
            _cooldownEndTime = 0f;
        }

        public bool CanStart(bool isForced)
        {
            if (IsRunning)
                return false;

            if (isForced)
                return true;

            return _isArmed && !_isSpent && Time.time >= _cooldownEndTime;
        }

        public void StartSequence()
        {
            _fireCount++;
            _lastFireTime = Time.time;

            if (isFireOnce)
                _isSpent = true;

            if (steps.Count == 0)
            {
                FinishSequence();
                return;
            }

            _stepIndex = 0;
            BeginStep();
        }

        public void StopSequence()
        {
            _stepIndex = NoStepIndex;
        }

        private void Reset()
        {
            triggerID = name;

            var volumeCollider = GetComponent<Collider>();
            if (volumeCollider != null)
                volumeCollider.isTrigger = true;
        }

        private void Update()
        {
            if (!IsRunning || _context == null)
                return;

            _context.StepTime += Time.deltaTime;

            for (var i = 0; i < MaxStepsPerFrame && IsRunning; i++)
            {
                if (!TickStep())
                    return;

                _stepIndex++;
                if (_stepIndex >= steps.Count)
                {
                    FinishSequence();
                    return;
                }

                BeginStep();
            }
        }

        private void OnDisable()
        {
            _system?.ExitInteractZone(this);
        }

        private void OnDestroy()
        {
            _system?.Forget(this);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_system == null || !IsActivator(other))
                return;

            if (activation == TriggerActivationType.OnEnter)
                _system.Fire(this, GetActivatorName(other));
            else if (activation == TriggerActivationType.OnInteract)
                _system.EnterInteractZone(this);
        }

        private void OnTriggerExit(Collider other)
        {
            if (_system == null || !IsActivator(other))
                return;

            if (activation == TriggerActivationType.OnExit)
                _system.Fire(this, GetActivatorName(other));
            else if (activation == TriggerActivationType.OnInteract)
                _system.ExitInteractZone(this);
        }

        private void BeginStep()
        {
            _context.StepTime = 0f;

            var step = steps[_stepIndex];
            if (step != null)
            {
                try
                {
                    step.Begin(_context);
                }
                catch (Exception e)
                {
                    // A broken step must not stop the sequence or the game
                    _system?.ReportStepError(this, _stepIndex, e);
                }
            }

            _system?.ReportStep(this, _stepIndex);
        }

        private bool TickStep()
        {
            var step = steps[_stepIndex];
            if (step == null)
                return true;

            try
            {
                return step.Tick(_context);
            }
            catch (Exception e)
            {
                _system?.ReportStepError(this, _stepIndex, e);
                return true;
            }
        }

        private void FinishSequence()
        {
            _stepIndex = NoStepIndex;
            _cooldownEndTime = Time.time + cooldown;
            _system?.ReportFinished(this);
        }

        private bool IsActivator(Collider other)
        {
            var body = other.attachedRigidbody;
            if (body == null)
                return false;

            return activator switch
            {
                TriggerActivatorType.Player => body.GetComponent<CharacterMover>() != null,
                TriggerActivatorType.AnyRigidbody => true,
                _ => false
            };
        }

        private static string GetActivatorName(Collider other)
        {
            var body = other.attachedRigidbody;
            return body != null ? body.name : other.name;
        }
    }
}
