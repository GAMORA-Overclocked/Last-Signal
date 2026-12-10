using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// Looks through the target's eyes with the Look input, or orbits behind it when
/// first person is turned off.
/// </summary>
public class ThirdPersonCamera : MonoBehaviour
{
    [SerializeField] private InputActionReference lookAction;
    [SerializeField] private Transform target;

    [Header("First Person")]
    [SerializeField] private bool firstPerson = true;
    [Tooltip("Height of the eyes above the head bone's position.")]
    [SerializeField] private float eyeOffset = 0.1f;
    [Tooltip("How fast the eyes follow the head up and down. Lower values smooth out the run bob.")]
    [SerializeField, Min(1f)] private float eyeFollowSpeed = 12f;
    [SerializeField, Min(0.01f)] private float firstPersonNearClip = 0.05f;
    [SerializeField] private float firstPersonMinPitch = -80f;
    [SerializeField] private float firstPersonMaxPitch = 80f;
    [Tooltip("How far above the water surface the eyes stay while swimming.")]
    [SerializeField, Min(0f)] private float firstPersonWaterClearance = 0.12f;
    [Tooltip("Seconds the eyes take to pass through the surface when diving or coming up.")]
    [SerializeField, Min(0.01f)] private float surfaceCrossTime = 0.22f;
    [Tooltip("Seconds to swing between the over-the-shoulder view and the eyes when a dive starts or ends.")]
    [SerializeField, Min(0.01f)] private float viewBlendTime = 0.45f;

    [Header("Framing")]
    [SerializeField] private float targetHeight = 1.5f;
    [SerializeField, Min(0.5f)] private float distance = 4.5f;

    [Header("Look")]
    [SerializeField] private float mouseSensitivity = 0.1f;
    [SerializeField] private float stickSpeed = 150f;
    [SerializeField] private float minPitch = -30f;
    [SerializeField] private float maxPitch = 70f;

    [Header("Collision")]
    [SerializeField] private LayerMask collisionMask = Physics.DefaultRaycastLayers;
    [SerializeField, Min(0.01f)] private float collisionRadius = 0.2f;
    [Tooltip("How far above the water surface the camera stays. The surface is one-sided, so from underneath the sea would vanish.")]
    [SerializeField, Min(0f)] private float waterClearance = 0.4f;

    // The body is hidden from the camera once it comes this close to the eyes.
    private const float HideBodyDistance = 1f;

    private float yaw;
    private float pitch;
    private Camera cam;
    private Transform head;
    private CharacterController body;
    private ThirdPersonController mover;
    private Renderer[] bodyRenderers;
    private ShadowCastingMode[] bodyShadowModes;
    private float eyeHeight;
    private bool hasEyeHeight;
    private bool bodyHidden;

    // 0 = eyes held above the surface, 1 = held under it. Eased, so the view slides through
    // the waterline instead of jumping across it.
    private float submerged;
    // 0 = over the shoulder, 1 = through the eyes.
    private float eyesBlend = -1f;

    /// <summary>True when the camera looks through the target's eyes (always, while diving).</summary>
    public bool IsFirstPerson => firstPerson || Diving;

    private bool Diving => mover != null && mover.IsDiving;

    private float MinPitch => IsFirstPerson ? firstPersonMinPitch : minPitch;
    private float MaxPitch => IsFirstPerson ? firstPersonMaxPitch : maxPitch;

    private void Awake()
    {
        yaw = transform.eulerAngles.y;
        pitch = Mathf.DeltaAngle(0f, transform.eulerAngles.x);

        cam = GetComponent<Camera>();
        body = target.GetComponent<CharacterController>();
        mover = target.GetComponent<ThirdPersonController>();
        Animator animator = target.GetComponentInChildren<Animator>();
        if (animator != null && animator.isHuman)
            head = animator.GetBoneTransform(HumanBodyBones.Head);

        bodyRenderers = target.GetComponentsInChildren<Renderer>();
        bodyShadowModes = new ShadowCastingMode[bodyRenderers.Length];

        if (firstPerson && cam != null)
            cam.nearClipPlane = Mathf.Min(cam.nearClipPlane, firstPersonNearClip);

        // Registered for the object's lifetime, not while enabled: the rig is switched off
        // during the title screen and pause menu, and the body must stay hidden from the
        // eyes then too.
        RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        RenderPipelineManager.endCameraRendering += OnEndCameraRendering;

        ApplySettings();
        Settings.Changed += ApplySettings;
    }

    private void ApplySettings()
    {
        if (cam != null)
            cam.fieldOfView = Settings.FieldOfView;
    }

    private void OnDestroy()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
        Settings.Changed -= ApplySettings;
    }

    private void OnEnable()
    {
        lookAction.action.Enable();
        Cursor.lockState = CursorLockMode.Locked;
    }

    private void OnDisable()
    {
        lookAction.action.Disable();
        Cursor.lockState = CursorLockMode.None;
    }

    private void LateUpdate()
    {
        // Mouse delta is already per frame; a stick value is a rate and needs deltaTime.
        bool isPointer = lookAction.action.activeControl?.device is Pointer;
        float scale = (isPointer ? mouseSensitivity : stickSpeed * Time.deltaTime) * Settings.Sensitivity;
        Vector2 look = lookAction.action.ReadValue<Vector2>() * scale;
        if (Settings.InvertY)
            look.y = -look.y;

        yaw += look.x;
        // Clamp to the wider first-person range, then ease back into the current one, so
        // coming up from a dive looking skywards doesn't jerk the view down.
        pitch = Mathf.Clamp(pitch - look.y, Mathf.Min(MinPitch, firstPersonMinPitch), Mathf.Max(MaxPitch, firstPersonMaxPitch));
        float settle = 160f * Time.deltaTime;
        if (pitch < MinPitch)
            pitch = Mathf.Min(MinPitch, pitch + settle);
        else if (pitch > MaxPitch)
            pitch = Mathf.Max(MaxPitch, pitch - settle);

        float dt = Time.deltaTime;
        submerged = Mathf.MoveTowards(submerged, Diving ? 1f : 0f, dt / surfaceCrossTime);
        if (eyesBlend < 0f)
            eyesBlend = IsFirstPerson ? 1f : 0f;
        eyesBlend = Mathf.MoveTowards(eyesBlend, IsFirstPerson ? 1f : 0f, dt / viewBlendTime);

        GetPose(out Vector3 position, out Quaternion rotation);
        transform.SetPositionAndRotation(position, rotation);
    }

    /// <summary>Points the camera the way the target faces: over its shoulder, or level through its eyes.</summary>
    public void FaceBehindTarget(float lookPitch = 12f)
    {
        yaw = target.eulerAngles.y;
        pitch = Mathf.Clamp(firstPerson ? 0f : lookPitch, MinPitch, MaxPitch);
    }

    /// <summary>Where the camera sits for the current look angles, so other code can blend into it.</summary>
    public void GetPose(out Vector3 position, out Quaternion rotation)
    {
        // Under the water the over-the-shoulder view only shows murk and the body's back,
        // so a dive is always seen through the eyes.
        float eyes = eyesBlend < 0f ? (IsFirstPerson ? 1f : 0f) : eyesBlend;
        if (eyes >= 1f)
        {
            GetFirstPersonPose(out position, out rotation);
            return;
        }

        GetShoulderPose(out position, out rotation);
        if (eyes > 0f)
        {
            // Swinging into or out of the eyes as a dive starts or ends.
            GetFirstPersonPose(out Vector3 eyePosition, out Quaternion eyeRotation);
            float t = Mathf.SmoothStep(0f, 1f, eyes);
            position = Vector3.Lerp(position, eyePosition, t);
            rotation = Quaternion.Slerp(rotation, eyeRotation, t);
        }
    }

    private void GetShoulderPose(out Vector3 position, out Quaternion rotation)
    {
        rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 pivot = target.position + Vector3.up * targetHeight;
        Vector3 back = rotation * Vector3.back;

        // The cast starts inside the player's own collider, which SphereCast ignores.
        float currentDistance = distance;
        if (Physics.SphereCast(pivot, collisionRadius, back, out RaycastHit hit, distance,
                collisionMask, QueryTriggerInteraction.Ignore))
        {
            currentDistance = hit.distance;
        }

        position = pivot + back * currentDistance;

        // Never dip under the sea: lift the camera and keep it aimed at the player.
        if (WaterVolume.TryGetSurface(position, out float surface) && position.y < surface + waterClearance)
        {
            position.y = surface + waterClearance;
            Vector3 toPivot = pivot - position;
            if (toPivot.sqrMagnitude > 0.01f)
                rotation = Quaternion.LookRotation(toPivot);
        }
    }

    private void GetFirstPersonPose(out Vector3 position, out Quaternion rotation)
    {
        rotation = Quaternion.Euler(pitch, yaw, 0f);

        // Follow the head bone's height so crouching, sliding and swimming lower the view,
        // but stay over the collider so the camera never pokes through walls.
        float targetEye = head != null
            ? head.position.y - target.position.y + eyeOffset
            : targetHeight;
        if (body != null)
            targetEye = Mathf.Min(targetEye, body.center.y + body.height * 0.5f);

        if (!hasEyeHeight || !Application.isPlaying)
        {
            eyeHeight = targetEye;
            hasEyeHeight = true;
        }
        else
        {
            eyeHeight = Mathf.Lerp(eyeHeight, targetEye, 1f - Mathf.Exp(-eyeFollowSpeed * Time.deltaTime));
        }

        Vector3 center = body != null ? target.TransformPoint(new Vector3(body.center.x, 0f, body.center.z)) : target.position;
        position = center + Vector3.up * eyeHeight;

        // Never leave the lens sitting on the waterline. At the surface the eyes stay just
        // above the swell; once diving they go fully under with the body.
        // Between the two the eyes are eased through the surface over a fraction of a second.
        if (WaterVolume.TryGetSurface(position, out float surface))
        {
            float above = Mathf.Max(position.y, surface + firstPersonWaterClearance);
            float below = Mathf.Min(position.y, surface - firstPersonWaterClearance * 2f);
            position.y = Mathf.Lerp(above, below, Mathf.SmoothStep(0f, 1f, submerged));
        }
    }

    // ---------- Hiding the body from its own eyes ----------

    private void OnBeginCameraRendering(ScriptableRenderContext context, Camera rendering)
    {
        if (rendering != cam || !IsFirstPerson || bodyHidden)
            return;

        Vector3 eyes = target.position + Vector3.up * (hasEyeHeight ? eyeHeight : targetHeight);
        if ((transform.position - eyes).sqrMagnitude > HideBodyDistance * HideBodyDistance)
            return;

        // Shadows only, so the player still sees their own shadow on the ground.
        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            if (bodyRenderers[i] == null)
                continue;
            bodyShadowModes[i] = bodyRenderers[i].shadowCastingMode;
            bodyRenderers[i].shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }

        bodyHidden = true;
    }

    private void OnEndCameraRendering(ScriptableRenderContext context, Camera rendering)
    {
        if (rendering != cam || !bodyHidden)
            return;

        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            if (bodyRenderers[i] != null)
                bodyRenderers[i].shadowCastingMode = bodyShadowModes[i];
        }

        bodyHidden = false;
    }
}
