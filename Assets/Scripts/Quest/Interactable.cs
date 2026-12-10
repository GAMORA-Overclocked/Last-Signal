using System.Collections.Generic;
using UnityEngine;

/// <summary>Something the player can use with the Interact key when standing close to it.</summary>
public abstract class Interactable : MonoBehaviour
{
    private static readonly List<Interactable> Active = new List<Interactable>();

    /// <summary>All interactables in the scene that are switched on.</summary>
    public static IReadOnlyList<Interactable> All => Active;

    [Tooltip("How close the player has to be, in metres.")]
    [SerializeField, Min(0.5f)] private float range = 2.5f;

    public float Range => range;

    /// <summary>Text shown next to the key, such as "Pick up Radio Battery".</summary>
    public abstract string Prompt { get; }

    /// <summary>False shows the prompt as information only, with no key.</summary>
    public virtual bool CanInteract => true;

    /// <summary>Seconds the key must be held. 0 means a single press.</summary>
    public virtual float HoldDuration => 0f;

    public abstract void Interact();

    protected virtual void OnEnable() => Active.Add(this);

    protected virtual void OnDisable() => Active.Remove(this);
}
