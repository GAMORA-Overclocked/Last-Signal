using UnityEngine;

/// <summary>Feeds the movement state of <see cref="ThirdPersonController"/> to the Animator.</summary>
[RequireComponent(typeof(ThirdPersonController))]
public class ThirdPersonAnimation : MonoBehaviour
{
    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int BlendSpeedId = Animator.StringToHash("BlendSpeed");
    private static readonly int PlaybackRateId = Animator.StringToHash("PlaybackRate");
    private static readonly int GroundedId = Animator.StringToHash("Grounded");
    private static readonly int JumpId = Animator.StringToHash("Jump");
    private static readonly int SlidingId = Animator.StringToHash("Sliding");
    private static readonly int SlideRateId = Animator.StringToHash("SlideRate");
    private static readonly int CrouchingId = Animator.StringToHash("Crouching");
    private static readonly int SwimmingId = Animator.StringToHash("Swimming");

    [SerializeField] private Animator animator;

    [Tooltip("Ground speed of the Running clip at normal playback. Faster movement speeds the clip up.")]
    [SerializeField, Min(0.1f)] private float runClipSpeed = 4.56f;
    [SerializeField, Min(0f)] private float blendTime = 0.1f;

    [Tooltip("Time off the ground before the fall animation starts, so small bumps don't trigger it.")]
    [SerializeField, Min(0f)] private float fallDelay = 0.1f;

    private ThirdPersonController controller;
    private float airTime;

    private void Awake()
    {
        controller = GetComponent<ThirdPersonController>();
    }

    private void OnEnable()
    {
        controller.Jumped += OnJumped;
    }

    private void OnDisable()
    {
        controller.Jumped -= OnJumped;
    }

    private void Update()
    {
        airTime = controller.IsGrounded ? 0f : airTime + Time.deltaTime;

        float speed = controller.PlanarSpeed;
        animator.SetFloat(SpeedId, speed);
        animator.SetFloat(BlendSpeedId, speed, blendTime, Time.deltaTime);
        animator.SetFloat(PlaybackRateId, Mathf.Max(1f, speed / runClipSpeed));
        animator.SetBool(GroundedId, airTime <= fallDelay);
        animator.SetBool(SlidingId, controller.IsSliding);
        animator.SetFloat(SlideRateId, controller.IsSlideHeld ? 0f : 1f);
        animator.SetBool(CrouchingId, controller.IsCrouching);
        animator.SetBool(SwimmingId, controller.IsSwimming);
    }

    private void OnJumped()
    {
        // A jump is airborne immediately; skip the fall delay.
        airTime = fallDelay + Time.deltaTime;
        animator.SetBool(GroundedId, false);
        animator.SetTrigger(JumpId);
    }
}
