using UnityEngine;

/// <summary>Sunil's army crate, shut with a three-digit lock. Opening it reveals what he hid.</summary>
public class PadlockCrate : Interactable
{
    [SerializeField] private int[] code = { 5, 6, 7 };
    [SerializeField] private string hint = "Sunil's notes hold all three numbers.";
    [Tooltip("Thrown off when the lock is solved.")]
    [SerializeField] private Transform lid;
    [Tooltip("Hidden until the crate opens, such as the radio part inside.")]
    [SerializeField] private GameObject contents;
    [SerializeField] private GameObject padlock;
    [Tooltip("More things hidden inside, such as Sunil's torch.")]
    [SerializeField] private GameObject[] alsoInside = new GameObject[0];

    private bool open;

    public override string Prompt => "Try the padlock";

    public override bool CanInteract => !open;

    private void Start()
    {
        if (contents != null)
            contents.SetActive(false);
        foreach (GameObject thing in alsoInside)
            if (thing != null)
                thing.SetActive(false);
    }

    public override void Interact()
    {
        PadlockScreen.Show(code, hint, Unlock);
    }

    private void Unlock()
    {
        open = true;
        if (padlock != null)
            padlock.SetActive(false);
        if (lid != null)
            lid.gameObject.SetActive(false);
        if (contents != null)
            contents.SetActive(true);
        foreach (GameObject thing in alsoInside)
            if (thing != null)
                thing.SetActive(true);
        // The crate itself no longer needs a prompt; the part inside takes over.
        enabled = false;
    }
}
