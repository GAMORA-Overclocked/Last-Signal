using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Finds the nearest interactable in front of the player and uses it with the Interact key.</summary>
public class PlayerInteractor : MonoBehaviour
{
    [SerializeField] private InputActionReference interactAction;

    [Tooltip("Height of the player's hands, where distances are measured from.")]
    [SerializeField] private float reachHeight = 1f;

    /// <summary>The interactable the prompt is showing, or null.</summary>
    public Interactable Current { get; private set; }

    /// <summary>0 to 1 while a hold interaction is in progress.</summary>
    public float HoldProgress { get; private set; }

    private float holdTime;

    private void OnEnable() => interactAction.action.Enable();

    private void OnDisable() => interactAction.action.Disable();

    private void Update()
    {
        Interactable nearest = FindNearest();
        if (nearest != Current)
        {
            Current = nearest;
            holdTime = 0f;
        }

        HoldProgress = 0f;
        if (Current == null || !Current.CanInteract)
            return;

        // The action has a Hold interaction in the asset, so read the key itself.
        InputAction action = interactAction.action;
        if (Current.HoldDuration <= 0f)
        {
            if (action.WasPressedThisFrame())
                Use();
            return;
        }

        holdTime = action.IsPressed() ? holdTime + Time.deltaTime : 0f;
        HoldProgress = Mathf.Clamp01(holdTime / Current.HoldDuration);
        if (holdTime >= Current.HoldDuration)
            Use();
    }

    private void Use()
    {
        Interactable used = Current;
        holdTime = 0f;
        HoldProgress = 0f;
        Current = null;
        used.Interact();
    }

    private Interactable FindNearest()
    {
        Vector3 origin = transform.position + Vector3.up * reachHeight;
        // Aim with the camera: what the player is looking at wins over what is merely closest.
        Camera view = Camera.main;
        Vector3 look = view != null ? view.transform.forward : transform.forward;
        look.y = 0f;
        look = look.sqrMagnitude > 0.001f ? look.normalized : transform.forward;
        Interactable best = null;
        float bestScore = float.MaxValue;

        foreach (Interactable candidate in Interactable.All)
        {
            Vector3 offset = candidate.transform.position - origin;
            float distance = offset.magnitude;
            if (distance > candidate.Range)
                continue;

            Vector3 flat = new Vector3(offset.x, 0f, offset.z);
            float facing = flat.sqrMagnitude > 0.01f ? Vector3.Dot(look, flat.normalized) : 1f;
            // Straight ahead scores half the distance; off to the side or behind, up to double.
            float score = distance * (1.25f - 0.75f * facing);
            // Things the quest needs win over notes and keepsakes lying beside them.
            if (candidate is QuestItem)
                score *= 0.6f;
            if (score < bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        return best;
    }
}
