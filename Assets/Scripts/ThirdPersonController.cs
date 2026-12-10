using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Camera-relative walking, running, jumping, sliding and crouching for the player character.</summary>
[RequireComponent(typeof(CharacterController))]
public class ThirdPersonController : MonoBehaviour
{
    [Header("Input")]
    [SerializeField] private InputActionReference moveAction;
    [SerializeField] private InputActionReference jumpAction;
    [SerializeField] private InputActionReference sprintAction;
    [Tooltip("Slides while running. Otherwise crouches, or stands back up.")]
    [SerializeField] private InputActionReference slideAction;

    [Header("References")]
    [SerializeField] private Transform cameraTransform;

    [Header("Movement")]
    [SerializeField, Min(0f)] private float moveSpeed = 2f;
    [SerializeField, Min(0f)] private float runSpeed = 5f;
    [SerializeField, Min(0f)] private float turnSpeed = 720f;

    [Header("Jumping")]
    [SerializeField, Min(0f)] private float jumpHeight = 1.2f;
    [SerializeField] private float gravity = -20f;

    [Header("Sliding")]
    [Tooltip("Matches the Running Slide clip, up to the point where the character is running again.")]
    [SerializeField, Min(0.1f)] private float slideDuration = 1.4f;
    [Tooltip("Time into the slide when the character starts getting up. The slide waits here under low ceilings.")]
    [SerializeField, Min(0f)] private float slideRiseTime = 0.75f;
    [SerializeField, Min(0f)] private float slideStartSpeed = 5.8f;
    [SerializeField, Min(0f)] private float slideEndSpeed = 3.5f;
    [SerializeField, Min(0.6f)] private float slideHeight = 0.9f;

    [Header("Crouching")]
    [SerializeField, Min(0.6f)] private float crouchHeight = 1.1f;
    [Tooltip("Keep in step with the Crouched Walking threshold of the Crouch Locomotion blend tree.")]
    [SerializeField, Min(0f)] private float crouchSpeed = 1.2f;

    [Header("Water")]
    [Tooltip("Water deeper than this, measured from the feet, makes the character swim. About chest height.")]
    [SerializeField, Min(0.5f)] private float swimDepth = 1.3f;
    [Tooltip("Water deeper than this slows walking down, and stops crouching and sliding.")]
    [SerializeField, Min(0f)] private float wadeDepth = 0.5f;
    [SerializeField, Range(0.1f, 1f)] private float wadeSpeedMultiplier = 0.65f;
    [SerializeField, Min(0f)] private float swimSpeed = 2f;
    [SerializeField, Min(0f)] private float swimSprintSpeed = 3.5f;
    [Tooltip("Feet depth while swimming forward. The stroke lies the body flat, so it floats higher than when treading water.")]
    [SerializeField, Min(0.3f)] private float strokeDepth = 0.85f;
    [Tooltip("How strongly the water pushes the character back up to swimming depth.")]
    [SerializeField, Min(0.1f)] private float buoyancy = 3f;
    [Tooltip("How quickly the water slows a dive or a fall, in metres per second squared.")]
    [SerializeField, Min(1f)] private float waterDrag = 15f;
    [SerializeField, Min(0f)] private float bobHeight = 0.05f;

    [Header("Diving")]
    [Tooltip("How fast holding the crouch key (C) swims down.")]
    [SerializeField, Min(0f)] private float diveSpeed = 2.2f;
    [Tooltip("How fast holding jump (Space) swims back up.")]
    [SerializeField, Min(0f)] private float surfaceSpeed = 2.8f;
    [Tooltip("How fast a diver drifts back up with neither key held.")]
    [SerializeField, Min(0f)] private float diveFloat = 0.4f;
    [Tooltip("Seconds of breath with the head underwater.")]
    [SerializeField, Min(5f)] private float breathTime = 25f;
    [Tooltip("Seconds to get a full breath back at the surface.")]
    [SerializeField, Min(0.5f)] private float breathRefillTime = 3f;

    // Small constant downward speed that keeps the controller pressed against the ground.
    private const float GroundedVelocity = -2f;

    // Time off the ground that a slide tolerates, so small bumps don't block or cancel it.
    // Starting to crouch tolerates the same.
    private const float SlideAirTolerance = 0.15f;

    // A slide that is slower than this has run into something.
    private const float SlideBlockedSpeed = 0.5f;

    // Swimming stops once the water is this much shallower than swimDepth, so the
    // character doesn't flicker between walking and swimming at the edge.
    private const float SwimExitMargin = 0.15f;

    // A fall or dive into deep water keeps this share of its speed on entry.
    private const float WaterEntrySpeedKept = 0.3f;

    /// <summary>Raised on the frame the character leaves the ground by jumping.</summary>
    public event Action Jumped;

    /// <summary>Requested horizontal speed in metres per second.</summary>
    public float PlanarSpeed { get; private set; }

    /// <summary>True on the ground and while swimming, so the fall animation doesn't play in water.</summary>
    public bool IsGrounded => controller.isGrounded || IsSwimming;

    /// <summary>True while the water is deep enough that the character floats and swims.</summary>
    public bool IsSwimming { get; private set; }

    /// <summary>How far the water surface is above the feet, or 0 out of water.</summary>
    public float WaterDepth { get; private set; }

    /// <summary>True while swimming below the surface rather than at it.</summary>
    public bool IsDiving => IsSwimming && diving;

    /// <summary>True while the head is under the water, using up breath.</summary>
    public bool IsHeadUnderwater { get; private set; }

    /// <summary>Breath left, from 1 (full) to 0 (out).</summary>
    public float Breath01 { get; private set; } = 1f;

    /// <summary>Raised once when the breath runs out underwater.</summary>
    public event Action OutOfBreath;

    public bool IsSliding { get; private set; }

    /// <summary>True while a low ceiling keeps the character from getting up out of a slide.</summary>
    public bool IsSlideHeld { get; private set; }

    /// <summary>True while running or sprint-swimming: moving with the sprint key held.</summary>
    public bool IsSprinting { get; private set; }

    /// <summary>False stops the character sprinting, for when it is out of puff.</summary>
    public bool SprintAllowed { get; set; } = true;

    /// <summary>True while crouched. The character walks slowly and can't sprint or jump until it stands up.</summary>
    public bool IsCrouching { get; private set; }

    private CharacterController controller;
    private ThirdPersonCamera cameraRig;
    private float verticalVelocity;
    private float airTime;
    private float slideTime;
    private Vector3 slideDirection;
    private float standingHeight;
    private Vector3 standingCenter;
    private float waterSurface;
    private float diveDepth;
    // Dive state with a gap between going under and coming up, so drifting near the
    // threshold doesn't flip the view back and forth across the surface.
    private bool diving;
    private const float DiveEnter = 0.35f;
    private const float DiveExit = 0.12f;
    private bool breathGone;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        standingHeight = controller.height;
        standingCenter = controller.center;
        cameraRig = cameraTransform.GetComponent<ThirdPersonCamera>();
    }

    private void OnEnable()
    {
        moveAction.action.Enable();
        jumpAction.action.Enable();
        sprintAction.action.Enable();
        slideAction.action.Enable();
    }

    private void OnDisable()
    {
        moveAction.action.Disable();
        jumpAction.action.Disable();
        sprintAction.action.Disable();
        slideAction.action.Disable();
    }

    private void Update()
    {
        Vector3 direction = GetMoveDirection();
        // Sprinting gets you up from a crouch, so a forgotten crouch never blocks running.
        if (IsCrouching && sprintAction.action.IsPressed() && SprintAllowed && direction.sqrMagnitude > 0.01f && HasHeadroom())
        {
            IsCrouching = false;
            SetHeight(standingHeight);
        }
        bool isSprinting = sprintAction.action.IsPressed() && SprintAllowed;
        IsSprinting = isSprinting && direction.sqrMagnitude > 0.01f && !IsCrouching;
        airTime = controller.isGrounded ? 0f : airTime + Time.deltaTime;

        UpdateWaterState();
        UpdateBreath();
        if (IsSwimming)
        {
            Swim(direction, isSprinting);
            return;
        }

        if (!IsSliding && slideAction.action.WasPressedThisFrame())
            SlideOrToggleCrouch(direction, isSprinting);

        if (IsSliding)
            UpdateSlide(direction);

        if (!FaceCamera())
            TurnTowards(IsSliding ? slideDirection : direction);

        if (controller.isGrounded)
        {
            if (verticalVelocity < 0f)
                verticalVelocity = GroundedVelocity;

            if (jumpAction.action.WasPressedThisFrame() && !IsCrouching && (!IsSliding || HasHeadroom()))
            {
                if (IsSliding)
                    EndSlide();

                verticalVelocity = Mathf.Sqrt(-2f * gravity * jumpHeight);
                Jumped?.Invoke();
            }
        }

        verticalVelocity += gravity * Time.deltaTime;

        float speed = IsCrouching ? crouchSpeed : isSprinting ? runSpeed : moveSpeed;
        if (WaterDepth > wadeDepth)
            speed *= wadeSpeedMultiplier;

        if (IsSliding)
        {
            direction = slideDirection;
            speed = Mathf.Lerp(slideStartSpeed, slideEndSpeed, slideTime / slideDuration);
        }

        PlanarSpeed = direction.magnitude * speed;

        Vector3 velocity = direction * speed + Vector3.up * verticalVelocity;
        CollisionFlags collision = controller.Move(velocity * Time.deltaTime);

        // Start falling straight away after hitting a ceiling.
        if ((collision & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
            verticalVelocity = 0f;

        if (IsSliding && HasSlideStopped() && HasHeadroom())
            EndSlide();
    }

    private void SlideOrToggleCrouch(Vector3 direction, bool isSprinting)
    {
        if (IsCrouching)
        {
            if (HasHeadroom())
            {
                IsCrouching = false;
                SetHeight(standingHeight);
            }

            return;
        }

        // No crouching or sliding in water deep enough to put the head under.
        if (airTime > SlideAirTolerance || verticalVelocity > 0f || WaterDepth > wadeDepth)
            return;

        if (isSprinting && direction.sqrMagnitude > 0.01f)
        {
            StartSlide(direction.normalized);
        }
        else
        {
            IsCrouching = true;
            SetHeight(crouchHeight);
        }
    }

    private void UpdateWaterState()
    {
        Vector3 feet = transform.position;
        WaterDepth = WaterVolume.TryGetSurface(feet, out waterSurface)
            ? Mathf.Max(0f, waterSurface - feet.y)
            : 0f;

        if (!IsSwimming && WaterDepth > swimDepth)
            StartSwimming();
        else if (IsSwimming && controller.isGrounded && WaterDepth < swimDepth - SwimExitMargin)
            IsSwimming = false; // Feet found the bottom: walk out.

        if (!IsSwimming)
        {
            diveDepth = 0f;
            diving = false;
        }
    }

    private void UpdateBreath()
    {
        float head = transform.position.y + standingHeight * 0.9f;
        IsHeadUnderwater = WaterDepth > 0f && head < waterSurface - 0.05f;
        if (IsHeadUnderwater)
            Breath01 = Mathf.Max(0f, Breath01 - Time.deltaTime / breathTime);
        else
            Breath01 = Mathf.Min(1f, Breath01 + Time.deltaTime / breathRefillTime);

        if (Breath01 <= 0f && !breathGone)
        {
            breathGone = true;
            OutOfBreath?.Invoke();
        }
        else if (Breath01 > 0.5f)
            breathGone = false;
    }

    /// <summary>Moves the character straight to a spot, out of the water, with a full breath.</summary>
    public void Teleport(Vector3 position, float yaw)
    {
        controller.enabled = false;
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        controller.enabled = true;
        verticalVelocity = 0f;
        IsSwimming = false;
        diveDepth = 0f;
        diving = false;
        Breath01 = 1f;
        breathGone = false;
    }

    private void StartSwimming()
    {
        IsSwimming = true;
        if (IsSliding)
            EndSlide();

        if (IsCrouching)
        {
            IsCrouching = false;
            SetHeight(standingHeight);
        }

        // The water absorbs most of a fall, so jumping in doesn't sink the character far.
        verticalVelocity *= WaterEntrySpeedKept;
    }

    private void Swim(Vector3 direction, bool isSprinting)
    {
        if (!FaceCamera())
            TurnTowards(direction);

        float speed = isSprinting ? swimSprintSpeed : swimSpeed;
        PlanarSpeed = direction.magnitude * speed;

        // Hold C to dive, Space to swim up. Let go of both and the diver drifts back up.
        if (slideAction.action.IsPressed())
            diveDepth += diveSpeed * Time.deltaTime;
        else if (jumpAction.action.IsPressed())
            diveDepth -= surfaceSpeed * Time.deltaTime;
        else
            diveDepth -= diveFloat * Time.deltaTime;

        // Underwater, swimming forward follows the view: look down to go deeper, up to rise.
        // Looking steeply down while swimming at the surface starts a dive too.
        if (cameraTransform != null && direction.sqrMagnitude > 0.01f)
        {
            Vector3 look = cameraTransform.forward;
            Vector3 flat = Vector3.ProjectOnPlane(look, Vector3.up).normalized;
            float forward = Mathf.Max(0f, Vector3.Dot(direction, flat));
            if (diveDepth > 0f || look.y < -0.5f)
                diveDepth -= look.y * forward * speed * Time.deltaTime;
        }
        diveDepth = Mathf.Max(0f, diveDepth);
        if (!diving && diveDepth > DiveEnter)
            diving = true;
        else if (diving && diveDepth < DiveExit)
            diving = false;

        // Float with the shoulders at the surface when treading water, and a little
        // higher while stroking so the flat body stays at the surface. Bob gently.
        float stroke = diveDepth > 0f ? 0f : Mathf.Clamp01(direction.magnitude);
        float depth = Mathf.Lerp(swimDepth, strokeDepth, stroke);
        float bob = Mathf.Sin(Time.time * 2f) * bobHeight * (1f - Mathf.Clamp01(diveDepth));
        float targetHeight = waterSurface - depth - diveDepth + bob;
        float riseSpeed = (targetHeight - transform.position.y) * buoyancy;
        verticalVelocity = Mathf.MoveTowards(verticalVelocity, riseSpeed, waterDrag * Time.deltaTime);

        Vector3 velocity = direction * speed + Vector3.up * verticalVelocity;
        CollisionFlags collision = controller.Move(velocity * Time.deltaTime);

        // On the sea floor, stop counting extra depth, so letting go starts rising at once.
        if ((collision & CollisionFlags.Below) != 0)
            diveDepth = Mathf.Min(diveDepth, Mathf.Max(0f, waterSurface - depth - transform.position.y + 0.1f));
    }

    /// <summary>In first person the body always faces where the player looks.</summary>
    private bool FaceCamera()
    {
        if (cameraRig == null || !cameraRig.IsFirstPerson)
            return false;

        transform.rotation = Quaternion.Euler(0f, cameraTransform.eulerAngles.y, 0f);
        return true;
    }

    private void TurnTowards(Vector3 facing)
    {
        if (facing.sqrMagnitude <= 0.0001f)
            return;

        Quaternion targetRotation = Quaternion.LookRotation(facing);
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
    }

    private void StartSlide(Vector3 direction)
    {
        IsSliding = true;
        slideTime = 0f;
        slideDirection = direction;
        SetHeight(slideHeight);
    }

    private void UpdateSlide(Vector3 direction)
    {
        IsSlideHeld = slideTime >= slideRiseTime && !HasHeadroom();
        if (!IsSlideHeld)
        {
            slideTime += Time.deltaTime;
            return;
        }

        // Allow steering while held, so the player can't get stuck under an obstacle.
        if (direction.sqrMagnitude > 0.01f)
            slideDirection = direction.normalized;
    }

    private bool HasSlideStopped()
    {
        Vector3 velocity = controller.velocity;
        velocity.y = 0f;
        return slideTime >= slideDuration
            || airTime > SlideAirTolerance
            || velocity.magnitude < SlideBlockedSpeed;
    }

    private void EndSlide()
    {
        IsSliding = false;
        IsSlideHeld = false;
        SetHeight(standingHeight);
    }

    /// <summary>Resizes the collider while keeping its bottom at the feet.</summary>
    private void SetHeight(float height)
    {
        controller.height = height;
        controller.center = standingCenter + Vector3.down * ((standingHeight - height) * 0.5f);
    }

    /// <summary>Whether there is room above the shrunken collider to stand up.</summary>
    private bool HasHeadroom()
    {
        // The cast starts inside the player's own collider, which SphereCast ignores.
        float radius = controller.radius * 0.9f;
        Vector3 top = transform.TransformPoint(controller.center)
            + Vector3.up * (controller.height * 0.5f - controller.radius);
        float distance = standingHeight - controller.height + controller.radius - radius;
        return !Physics.SphereCast(top, radius, Vector3.up, out _, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    private Vector3 GetMoveDirection()
    {
        Vector2 input = Vector2.ClampMagnitude(moveAction.action.ReadValue<Vector2>(), 1f);
        Quaternion cameraYaw = Quaternion.Euler(0f, cameraTransform.eulerAngles.y, 0f);
        return cameraYaw * new Vector3(input.x, 0f, input.y);
    }
}
