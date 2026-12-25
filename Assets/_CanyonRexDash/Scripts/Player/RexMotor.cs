using System;
using UnityEngine;

namespace CanyonRexDash
{
    [Serializable]
    public sealed class RexMotorSettings
    {
        [Tooltip("Apex height of a full (held) jump, metres.")]
        [Min(0.1f)] public float maxJumpHeight = 2.6f;
        [Tooltip("Apex height of the shortest possible jump (a very quick tap), metres. Obstacle rules use this so tap-players can always clear them.")]
        [Min(0.1f)] public float minJumpHeight = 1.7f;
        [Tooltip("Gravity while rising, m/s².")]
        [Min(1f)] public float riseGravity = 55f;
        [Tooltip("Gravity multiplier while falling (snappier, less floaty landings).")]
        [Min(1f)] public float fallGravityMultiplier = 1.5f;
        [Tooltip("Upward velocity multiplier applied once when the jump button is released early.")]
        [Range(0.1f, 1f)] public float jumpCutMultiplier = 0.55f;
        [Min(1f)] public float maxFallSpeed = 35f;
        [Tooltip("Grace period after leaving the ground in which a jump is still accepted.")]
        [Min(0f)] public float coyoteTime = 0.08f;
        [Tooltip("A press this long before landing still triggers a jump on touchdown.")]
        [Min(0f)] public float jumpBufferTime = 0.12f;
        [Tooltip("Extra jumps allowed in the air (1 = double jump on a second tap).")]
        [Min(0)] public int airJumps = 1;
        [Tooltip("How much higher the second jump carries from where it starts, metres.")]
        [Min(0.1f)] public float airJumpHeight = 1.7f;
        [Tooltip("A double jump always reaches at least this height, however quickly the second tap follows.")]
        [Min(0f)] public float minDoubleJumpHeight = 3.4f;

        public float JumpVelocity => Mathf.Sqrt(2f * riseGravity * maxJumpHeight);
        public float FallGravity => riseGravity * fallGravityMultiplier;

        /// <summary>Total airtime of a full held jump on flat ground, seconds.</summary>
        public float FullJumpAirTime =>
            JumpVelocity / riseGravity + Mathf.Sqrt(2f * maxJumpHeight / FallGravity);

        /// <summary>Total airtime of the shortest (tap) jump, seconds.</summary>
        public float MinJumpAirTime =>
            Mathf.Sqrt(2f * minJumpHeight / riseGravity) + Mathf.Sqrt(2f * minJumpHeight / FallGravity);

        /// <summary>Horizontal distance covered by a tap jump at the given world speed.</summary>
        public float MinJumpDistance(float worldSpeed) => worldSpeed * MinJumpAirTime;
    }

    /// <summary>
    /// Pure, deterministic vertical jump physics (no MonoBehaviour, no allocations).
    /// Ground is at height 0. Uses exact constant-acceleration integration per step
    /// so the apex height does not depend on frame rate.
    /// </summary>
    public sealed class RexMotor
    {
        public readonly RexMotorSettings Settings;

        public float Height { get; private set; }
        public float VerticalVelocity { get; private set; }
        public bool IsGrounded { get; private set; } = true;

        /// <summary>True only for the step in which a jump started.</summary>
        public bool JustJumped { get; private set; }
        /// <summary>True (together with JustJumped) when that jump started in the air.</summary>
        public bool JustAirJumped { get; private set; }
        /// <summary>True only for the step in which the rex touched down.</summary>
        public bool JustLanded { get; private set; }
        /// <summary>Downward speed at the moment of the last landing (positive), for landing FX intensity.</summary>
        public float LastImpactSpeed { get; private set; }

        /// <summary>Seconds until he touches down if nothing changes; 0 on the ground.</summary>
        public float TimeToLand
        {
            get
            {
                if (IsGrounded) return 0f;
                float up = Mathf.Max(0f, VerticalVelocity) / Settings.riseGravity;
                float apex = Height + 0.5f * Settings.riseGravity * up * up;
                float v = Mathf.Max(0f, -VerticalVelocity), g = Settings.FallGravity;
                return up + (Mathf.Sqrt(v * v + 2f * g * apex) - v) / g;
            }
        }

        float _coyoteTimer;
        float _bufferTimer;
        bool _jumpHeld;
        int _airJumpsLeft;

        public RexMotor(RexMotorSettings settings)
        {
            Settings = settings ?? new RexMotorSettings();
        }

        public void Reset()
        {
            Height = 0f;
            VerticalVelocity = 0f;
            IsGrounded = true;
            JustJumped = JustAirJumped = JustLanded = false;
            _airJumpsLeft = Settings.airJumps;
            _coyoteTimer = _bufferTimer = 0f;
            _jumpHeld = false;
        }

        /// <param name="dt">Delta time, seconds.</param>
        /// <param name="jumpPressed">Jump pressed this frame.</param>
        /// <param name="jumpHeld">Jump currently held.</param>
        /// <param name="canJump">False while hit/game over/paused-in-menu.</param>
        public void Step(float dt, bool jumpPressed, bool jumpHeld, bool canJump)
        {
            JustJumped = JustAirJumped = false;
            JustLanded = false;
            if (dt <= 0f) return;

            var s = Settings;

            if (jumpPressed) _bufferTimer = s.jumpBufferTime + dt; // survives this step's decrement
            _coyoteTimer = IsGrounded ? s.coyoteTime : _coyoteTimer - dt;

            if (canJump && _bufferTimer > 0f && _coyoteTimer > 0f)
            {
                VerticalVelocity = s.JumpVelocity;
                IsGrounded = false;
                _bufferTimer = 0f;
                _coyoteTimer = 0f;
                _jumpHeld = true;
                JustJumped = true;
                _airJumpsLeft = s.airJumps;
            }
            else if (jumpPressed && canJump && !IsGrounded && _airJumpsLeft > 0 && !LandsWithin(s.jumpBufferTime))
            {
                // Second tap in the air. Just above the ground the tap is buffered as a normal jump instead.
                VerticalVelocity = Mathf.Sqrt(2f * s.riseGravity * Mathf.Max(s.airJumpHeight, VerticalVelocity > 0f ? s.minDoubleJumpHeight - Height : 0f));
                _airJumpsLeft--;
                _bufferTimer = 0f;
                _jumpHeld = false; // always the full second jump, however short the tap
                JustJumped = JustAirJumped = true;
            }
            _bufferTimer -= dt;

            if (IsGrounded) return;

            // Variable jump height: one cut on early release, never below the minimum apex.
            if (_jumpHeld && !jumpHeld)
            {
                _jumpHeld = false;
                if (VerticalVelocity > 0f)
                {
                    float remaining = Mathf.Max(0f, s.minJumpHeight - Height);
                    float vNeededForMin = Mathf.Sqrt(2f * s.riseGravity * remaining);
                    float cut = Mathf.Max(VerticalVelocity * s.jumpCutMultiplier, vNeededForMin);
                    VerticalVelocity = Mathf.Min(VerticalVelocity, cut);
                }
            }

            Integrate(dt);
        }

        bool LandsWithin(float time)
        {
            if (VerticalVelocity > 0f) return false;
            return Height <= -VerticalVelocity * time + 0.5f * Settings.FallGravity * time * time;
        }

        void Integrate(float dt)
        {
            var s = Settings;
            float remaining = dt;

            // Split the step at the apex so rise/fall gravities are applied exactly.
            if (VerticalVelocity > 0f)
            {
                float tApex = VerticalVelocity / s.riseGravity;
                float t = Mathf.Min(tApex, remaining);
                Height += VerticalVelocity * t - 0.5f * s.riseGravity * t * t;
                VerticalVelocity -= s.riseGravity * t;
                remaining -= t;
                if (remaining <= 0f) return;
                VerticalVelocity = 0f;
            }

            float g = s.FallGravity;
            float v0 = -VerticalVelocity; // downward speed, positive
            float v1 = Mathf.Min(v0 + g * remaining, s.maxFallSpeed);
            Height -= (v0 + v1) * 0.5f * remaining;
            VerticalVelocity = -v1;

            if (Height <= 0f)
            {
                LastImpactSpeed = v1;
                Height = 0f;
                VerticalVelocity = 0f;
                IsGrounded = true;
                JustLanded = true;
            }
        }
    }
}
