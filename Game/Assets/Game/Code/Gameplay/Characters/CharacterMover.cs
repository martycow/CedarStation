using Game.General;
using UnityEngine;

namespace Game.Gameplay
{
    public sealed class CharacterMover : ContextView<PlayerMovementContext>
    {
        private const float MinMoveSpeed = 0.05f;
        private const float RunAnimationThreshold = 1.1f;
        private const float InputRelockAngle = 45f;
        private const float NoClipRunMultiplier = 3f;

        [SerializeField, AutoAssign]
        private Rigidbody rigidBody;

        [SerializeField, AutoAssign]
        private SphereCollider groundCollider;

        [SerializeField, AutoAssign]
        private BoxCollider hitCollider;

        [SerializeField, AutoAssign]
        private Animator animator;

        [SerializeField]
        private Transform cameraTarget;

        private readonly Collider[] _overlappingGroundColliders = new Collider[4];

        private float _lastJumpTime = float.NegativeInfinity;
        private bool _jumpRequested;
        private bool _isGrounded;
        private bool _jumpAnimationPending;
        private bool _isNoClipApplied;

        private bool _hasLockedView;
        private Vector2 _lockedInput;
        private Vector3 _lockedForward;

        public Transform CameraTarget => cameraTarget != null ? cameraTarget : transform;

        public Vector3 HorizontalVelocity
        {
            get
            {
                var velocity = rigidBody.linearVelocity;
                velocity.y = 0f;
                return velocity;
            }
        }

        protected override void Init()
        {
            if (Context == null)
                return;

            InitColliders();
            
            animator.applyRootMotion = false;

            Context.OnJumpRequested += OnJumpRequested;
        }

        protected override void OnDestroy()
        {
            if (Context == null)
                return;

            Context.OnJumpRequested -= OnJumpRequested;
        }
        
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
            rigidBody.position = position;
            rigidBody.rotation = rotation;

            if (!rigidBody.isKinematic)
                rigidBody.linearVelocity = Vector3.zero;

            _hasLockedView = false;
            _jumpRequested = false;
        }

        protected override void UpdateTick()
        {
            if (_jumpAnimationPending)
            {
                animator.SetTrigger(Const.Character.AnimationParameters.Jump);
                _jumpAnimationPending = false;
            }

            var horizontalSpeed = HorizontalVelocity.magnitude;
            var isRunning = horizontalSpeed > Context.WalkSpeed.Value * RunAnimationThreshold;

            animator.SetFloat(Const.Character.AnimationParameters.MoveSpeed, horizontalSpeed);
            animator.SetBool(Const.Character.AnimationParameters.IsRunning, isRunning);
            animator.SetFloat(Const.Character.AnimationParameters.VerticalVelocity, rigidBody.linearVelocity.y);
            animator.SetBool(Const.Character.AnimationParameters.IsGrounded, _isGrounded);
        }

        protected override void FixedUpdate()
        {
            if (Context == null)
                return;

            ApplyNoClip(Context.NoClip.Value);
            if (_isNoClipApplied)
            {
                UpdateNoClipMovement(Time.fixedDeltaTime);
                return;
            }

            _isGrounded = CheckIsGrounded();

            UpdateMovement(Time.fixedDeltaTime);
            UpdateJump();
        }

        protected override void OnDisable()
        {
            _jumpAnimationPending = false;
            _jumpRequested = false;
        }

        private void UpdateMovement(float deltaTime)
        {
            var moveDirection = GetWorldMoveDirection();
            var inputStrength = Mathf.Clamp01(moveDirection.magnitude);

            var maxSpeed = Context.RunRequested.Value ? Context.RunSpeed.Value : Context.WalkSpeed.Value;
            var targetVelocity = moveDirection.normalized * (maxSpeed * inputStrength);

            var currentVelocity = HorizontalVelocity;
            var isSpeedingUp = targetVelocity.sqrMagnitude >= currentVelocity.sqrMagnitude;
            var rate = isSpeedingUp ? Context.Acceleration.Value : Context.Deceleration.Value;
            var newVelocity = Vector3.MoveTowards(currentVelocity, targetVelocity, rate * deltaTime);

            rigidBody.linearVelocity = new Vector3(newVelocity.x, rigidBody.linearVelocity.y, newVelocity.z);

            // Turn the character to the direction of movement
            if (inputStrength > MinMoveSpeed)
            {
                var targetRotation = Quaternion.LookRotation(moveDirection, Vector3.up);
                var rotation = Quaternion.RotateTowards(rigidBody.rotation, targetRotation, Context.TurnSpeed.Value * deltaTime);
                rigidBody.MoveRotation(rotation);
                DebugTools.DrawArrow(rigidBody.position, rigidBody.position + targetVelocity, Color.cyan);
            }
        }

        private void ApplyNoClip(bool isEnabled)
        {
            if (_isNoClipApplied == isEnabled)
                return;

            _isNoClipApplied = isEnabled;
            _jumpRequested = false;

            if (isEnabled)
            {
                rigidBody.linearVelocity = Vector3.zero;
                rigidBody.isKinematic = true;
                rigidBody.detectCollisions = false;
                
                _isGrounded = true;
                return;
            }

            rigidBody.isKinematic = false;
            rigidBody.detectCollisions = true;
            rigidBody.linearVelocity = Vector3.zero;
        }

        private void UpdateNoClipMovement(float deltaTime)
        {
            _jumpRequested = false;

            var horizontal = GetWorldMoveDirection();
            var direction = Vector3.ClampMagnitude(horizontal + Vector3.up * Context.NoClipVerticalInput.Value, 1f);

            var speed = Context.NoClipSpeed.Value;
            if (Context.RunRequested.Value)
                speed *= NoClipRunMultiplier;

            rigidBody.MovePosition(rigidBody.position + direction * (speed * deltaTime));

            if (horizontal.sqrMagnitude > MinMoveSpeed * MinMoveSpeed)
            {
                var targetRotation = Quaternion.LookRotation(horizontal, Vector3.up);
                var rotation = Quaternion.RotateTowards(rigidBody.rotation, targetRotation, Context.TurnSpeed.Value * deltaTime);
                rigidBody.MoveRotation(rotation);
            }
        }

        private Vector3 GetWorldMoveDirection()
        {
            var input = Context.MoveInput.Value;
            if (input.sqrMagnitude < MinMoveSpeed * MinMoveSpeed)
            {
                _hasLockedView = false;
                return Vector3.zero;
            }

            var view = Context.ViewTransform.Value;
            if (view == null)
                return input.ToVector3();

            if (!_hasLockedView || Vector2.Angle(input, _lockedInput) > InputRelockAngle)
            {
                _lockedForward = GetViewForward(view);
                _lockedInput = input;
                _hasLockedView = true;
            }

            var right = Vector3.Cross(Vector3.up, _lockedForward);
            return _lockedForward * input.y + right * input.x;
        }

        private static Vector3 GetViewForward(Transform view)
        {
            var forward = Vector3.ProjectOnPlane(view.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.0001f)
                forward = Vector3.ProjectOnPlane(view.up, Vector3.up);

            return forward.normalized;
        }

        private void UpdateJump()
        {
            if (!_jumpRequested)
                return;

            _jumpRequested = false;
            if (!_isGrounded || _lastJumpTime + Context.JumpCooldown.Value > Time.fixedTime)
                return;

            _lastJumpTime = Time.fixedTime;
            
            var jumpSpeed = Mathf.Sqrt(2f * Mathf.Abs(Physics.gravity.y) * Mathf.Max(0f, Context.JumpHeight.Value));
            var velocity = rigidBody.linearVelocity;
            velocity.y = jumpSpeed;
            rigidBody.linearVelocity = velocity;
            _isGrounded = false;
            _jumpAnimationPending = true;
        }

        private void InitColliders()
        {
            // Hit
            hitCollider.center = new Vector3(0f, Context.Height.Value / 2f, 0.15f);
            hitCollider.size = new Vector3(0.4f, Context.Height.Value, 0.4f);
            hitCollider.isTrigger = true;

            // Ground check
            groundCollider.center = new Vector3(0f, 0.35f, 0.2f);
            groundCollider.radius = 0.4f;
            groundCollider.isTrigger = false;
        }

        private bool CheckIsGrounded()
        {
            var origin = groundCollider.transform.TransformPoint(groundCollider.center);
            var scale = groundCollider.transform.lossyScale;
            var radius = groundCollider.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));

            var overlapCount = Physics.OverlapSphereNonAlloc(origin, radius, _overlappingGroundColliders, Const.Physics.GroundMask, QueryTriggerInteraction.Ignore);
            if (overlapCount == 0)
                return false;

            var foundGround = false;
            for (var i = 0; i < overlapCount; i++)
            {
                var other = _overlappingGroundColliders[i];
                if (other == null || other.attachedRigidbody == rigidBody)
                    continue;

                foundGround = true;
                
                Debug.DrawLine(origin, other.bounds.ClosestPoint(origin), Color.gold, 0.1f);
                DebugTools.DrawCircle(origin, radius, Color.gold, 16, 0.1f);
            }

            return foundGround;
        }

        private void OnJumpRequested()
        {
            if (isActiveAndEnabled)
                _jumpRequested = true;
        }
    }
}
