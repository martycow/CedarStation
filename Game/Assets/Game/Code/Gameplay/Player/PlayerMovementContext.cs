using System;
using Game.General;
using UnityEngine;

namespace Game.Gameplay
{
    public class PlayerMovementContext
    {
        public const float DefaultNoClipSpeed = 6f;

        public event Action OnJumpRequested;

        public readonly ConstParam<float> Height;
        
        public readonly Param<Vector2> MoveInput;
        public readonly Param<bool> RunRequested;

        // Transform that defines "forward" for the input
        public readonly Param<Transform> ViewTransform;

        public readonly Param<float> WalkSpeed;
        public readonly Param<float> RunSpeed;
        public readonly Param<float> Acceleration;
        public readonly Param<float> Deceleration;
        public readonly Param<float> TurnSpeed;

        public readonly Param<float> JumpCooldown;
        public readonly Param<float> JumpHeight;
        
        public readonly Param<bool> NoClip;
        public readonly Param<float> NoClipSpeed;
        public readonly Param<float> NoClipVerticalInput;

        public PlayerMovementContext(float height, PlayerSettings settings)
        {
            Height = new ConstParam<float>(height);
            MoveInput = new Param<Vector2>();
            RunRequested = new Param<bool>();
            ViewTransform = new Param<Transform>();

            WalkSpeed = new Param<float>(settings.WalkSpeed);
            RunSpeed = new Param<float>(settings.RunSpeed);
            Acceleration = new Param<float>(settings.Acceleration);
            Deceleration = new Param<float>(settings.Deceleration);
            TurnSpeed = new Param<float>(settings.TurnSpeed);

            JumpCooldown = new Param<float>(settings.JumpCooldown);
            JumpHeight = new Param<float>(settings.JumpHeight);

            NoClip = new Param<bool>();
            NoClipSpeed = new Param<float>(DefaultNoClipSpeed);
            NoClipVerticalInput = new Param<float>();
        }

        public void RequestJump()
        {
            OnJumpRequested?.Invoke();
        }
    }
}
