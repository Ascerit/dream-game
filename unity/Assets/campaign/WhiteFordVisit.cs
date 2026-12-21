using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DreamGame
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class WhiteFordVisit : MonoBehaviour
    {
        private const float Speed = 4f;
        private const float TalkDistance = 2.4f;
        [SerializeField] private Transform elder;
        [SerializeField] private Transform avatar;

        private CharacterController walker;
        private InputAction move;
        private InputAction interact;
        private InputAction cancel;
        private Vector2 direction;
        private float fallSpeed;
        private float stepPhase;
        private bool talking;
        private bool wasInReach;
        private bool backRequested;

        internal event Action TalkRequested;
        internal event Action BackRequested;
        internal event Action<bool> ProximityChanged;

        internal bool CanTalk
        {
            get
            {
                if (talking || (elder.position - transform.position).sqrMagnitude > TalkDistance * TalkDistance)
                    return false;
                var eyes = Vector3.up * 1.4f;
                return !Physics.Linecast(transform.position + eyes, elder.position + eyes, ~0,
                    QueryTriggerInteraction.Ignore);
            }
        }

        internal void Begin()
        {
            walker = GetComponent<CharacterController>();
            // Copies own their enabled state and leave the project-wide UI bindings active.
            move = InputSystem.actions.FindAction("Player/Move", throwIfNotFound: true).Clone();
            interact = InputSystem.actions.FindAction("Player/Interact", throwIfNotFound: true).Clone();
            cancel = InputSystem.actions.FindAction("UI/Cancel", throwIfNotFound: true).Clone();
            move.performed += ReadMovement;
            move.canceled += ReadMovement;
            // The common Interact action has a Hold interaction. Conversation opens on the press.
            interact.started += Interact;
            cancel.performed += Cancel;
            move.Enable();
            interact.Enable();
            cancel.Enable();
        }

        internal void SetTalking(bool value)
        {
            talking = value;
            direction = Vector2.zero;
        }

        private void ReadMovement(InputAction.CallbackContext context) => direction = context.ReadValue<Vector2>();
        private void Interact(InputAction.CallbackContext context)
        {
            if (CanTalk) TalkRequested?.Invoke();
        }
        private void Cancel(InputAction.CallbackContext context) => backRequested = true;

        private void Update()
        {
            if (move == null) return;
            if (backRequested)
            {
                backRequested = false;
                // Leaving the scene disposes its actions. Do that after the input callback has returned.
                BackRequested?.Invoke();
                return;
            }

            var motion = talking ? Vector3.zero : Vector3.ClampMagnitude(new Vector3(direction.x, 0f, direction.y), 1f);
            float delta = Time.deltaTime;
            fallSpeed = walker.isGrounded ? -2f : fallSpeed + Physics.gravity.y * delta;
            walker.Move((motion * Speed + Vector3.up * fallSpeed) * delta);
            if (motion.sqrMagnitude > 0.001f)
            {
                avatar.localRotation = Quaternion.RotateTowards(avatar.localRotation, Quaternion.LookRotation(motion), 720f * delta);
                stepPhase += 12f * delta;
                avatar.localPosition = Vector3.up * (Mathf.Abs(Mathf.Sin(stepPhase)) * 0.055f);
            }
            else
                avatar.localPosition = Vector3.MoveTowards(avatar.localPosition, Vector3.zero, delta);

            bool inReach = CanTalk;
            if (inReach == wasInReach) return;
            wasInReach = inReach;
            ProximityChanged?.Invoke(inReach);
        }

        private void OnDisable()
        {
            if (move == null) return;
            move.performed -= ReadMovement;
            move.canceled -= ReadMovement;
            interact.started -= Interact;
            cancel.performed -= Cancel;
            move.Dispose();
            interact.Dispose();
            cancel.Dispose();
            move = null;
        }
    }
}
