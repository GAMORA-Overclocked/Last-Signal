using UnityEngine;

/// <summary>
/// Sunil's rain drum at the camp: as much rainwater as you like, a full drink every time.
/// </summary>
public class RainDrum : Interactable
{
    public override string Prompt => Survival.Instance != null && !Survival.Instance.IsThirsty
        ? "Sunil's rain drum. You're not thirsty"
        : "Drink rainwater from Sunil's drum";

    public override bool CanInteract => Survival.Instance != null && Survival.Instance.IsThirsty;

    public override void Interact()
    {
        if (CanInteract)
            Survival.Instance.Drink(1f, false);
    }
}
