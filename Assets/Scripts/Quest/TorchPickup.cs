using UnityEngine;

/// <summary>Sunil's torch, lying in his army crate beside the battery.</summary>
public class TorchPickup : Interactable
{
    public override string Prompt => "Take Sunil's torch";

    public override void Interact()
    {
        if (PlayerTorch.Instance == null)
            return;
        PlayerTorch.Instance.Give();
        gameObject.SetActive(false);
    }
}
