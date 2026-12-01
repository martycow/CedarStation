using UnityEngine;

namespace Game.Gameplay
{
    [CreateAssetMenu(menuName = "Cedar Station/System/Create Player Settings", fileName = "Settings_Player")]
    public sealed class PlayerSettings : ScriptableObject
    {
        [SerializeField] 
        private CharacterMover characterMoverPrefab;

        [Header("Movement")]
        [SerializeField]
        private float walkSpeed = 1.6f;
        
        [SerializeField]
        private float runSpeed = 4f;
        
        [SerializeField]
        private float acceleration = 12f;
        
        [SerializeField]
        private float deceleration = 16f;

        [SerializeField]
        private float turnSpeed = 720f;

        [Header("Jump")]
        [SerializeField] 
        private float jumpCooldown = 0.3f;
        
        [SerializeField]
        private float jumpHeight = 0.5f;

        public CharacterMover CharacterMoverPrefab => characterMoverPrefab;
        public float WalkSpeed => walkSpeed;
        public float RunSpeed => runSpeed;
        public float Acceleration => acceleration;
        public float Deceleration => deceleration;
        public float TurnSpeed => turnSpeed;
        public float JumpCooldown => jumpCooldown;
        public float JumpHeight => jumpHeight;
    }
}
