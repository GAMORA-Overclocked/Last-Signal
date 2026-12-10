using UnityEngine;

/// <summary>A radio part or the power cable that the player picks up.</summary>
public class QuestItem : Interactable
{
    public enum Kind
    {
        RadioPart,
        PowerCable,
        Fuel,
    }

    [SerializeField] private Kind kind = Kind.RadioPart;
    [SerializeField] private string displayName = "Radio Part";

    [Tooltip("Hidden when the item is picked up, such as the item's light. The item itself always hides.")]
    [SerializeField] private GameObject[] hideOnPickup;

    public Kind ItemKind => kind;

    public override string Prompt => $"Pick up {displayName}";

    public override void Interact()
    {
        QuestManager quest = QuestManager.Instance;
        if (quest != null)
        {
            if (kind == Kind.Fuel)
                quest.CollectFuel();
            else
                quest.CollectPart(displayName);
        }

        if (hideOnPickup != null)
        {
            foreach (GameObject go in hideOnPickup)
            {
                if (go != null)
                    go.SetActive(false);
            }
        }

        gameObject.SetActive(false);
    }
}
