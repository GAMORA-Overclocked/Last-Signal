using UnityEngine;

/// <summary>
/// A few fallen king coconuts (thambili) under a palm. Each one is a good long drink; when
/// they are all gone, more fall in a few minutes.
/// </summary>
public class CoconutPile : Interactable
{
    [Tooltip("How much of the water bar one coconut fills.")]
    [SerializeField, Range(0.1f, 1f)] private float drink = 0.45f;

    [Tooltip("Seconds for another coconut to fall after one is drunk.")]
    [SerializeField, Min(5f)] private float regrowTime = 150f;

    private float[] regrowAt;

    private int Left
    {
        get
        {
            int n = 0;
            foreach (Transform nut in transform)
                if (nut.gameObject.activeSelf)
                    n++;
            return n;
        }
    }

    public override string Prompt
    {
        get
        {
            if (Left == 0)
                return "No coconuts left here. More will fall";
            if (Survival.Instance != null && !Survival.Instance.IsThirsty)
                return "King coconuts. You're not thirsty";
            return "Drink a king coconut (thambili)";
        }
    }

    public override bool CanInteract => Left > 0 && Survival.Instance != null && Survival.Instance.IsThirsty;

    private void Awake()
    {
        regrowAt = new float[transform.childCount];
        for (int i = 0; i < regrowAt.Length; i++)
            regrowAt[i] = -1f;
    }

    private void Update()
    {
        for (int i = 0; i < regrowAt.Length; i++)
            if (regrowAt[i] > 0f && Time.time >= regrowAt[i])
            {
                regrowAt[i] = -1f;
                transform.GetChild(i).gameObject.SetActive(true);
            }
    }

    public override void Interact()
    {
        if (!CanInteract)
            return;
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform nut = transform.GetChild(i);
            if (!nut.gameObject.activeSelf)
                continue;
            nut.gameObject.SetActive(false);
            regrowAt[i] = Time.time + regrowTime;
            break;
        }
        Survival.Instance.Drink(drink, true);
    }
}
