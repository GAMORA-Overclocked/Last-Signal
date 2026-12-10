using UnityEngine;

/// <summary>
/// Sunil's walkie-talkie, sitting in its holder by the radio. Its GPS module still works:
/// taking it switches on the compass that points to the current objective.
/// </summary>
public class Walkie : Interactable
{
    [Tooltip("Hidden when the walkie is taken, such as its glow.")]
    [SerializeField] private GameObject[] hideOnPickup;

    public override string Prompt => "Take Sunil's walkie-talkie";

    public override void Interact()
    {
        GpsMarker.Activate();
        QuestManager.Instance?.Announce("Sunil's walkie-talkie. The GPS still works: it points the way.");
        if (hideOnPickup != null)
            foreach (GameObject go in hideOnPickup)
                if (go != null)
                    go.SetActive(false);
        gameObject.SetActive(false);
    }
}
