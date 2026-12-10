using UnityEngine;

/// <summary>
/// Sunil's sealed tin box, lying on the seabed beside his boat. Optional: inside, wrapped
/// dry, is a photograph of Amaya. Finding it adds a last line to the ending.
/// </summary>
public class SunilsTin : Interactable
{
    /// <summary>True once the photograph has been found this game.</summary>
    public static bool Found { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Found = false;

    private void Start() => Found = false; // A new game, or a restart.

    public override string Prompt => "Open Sunil's tin box";

    public override void Interact()
    {
        JournalReader.Show("Sunil's tin box", "",
            "Sealed with wax, wrapped in oilcloth, dry after all this time: a photograph.\n\n" +
            "A little girl on her father's shoulders, under a sky full of paper lanterns. " +
            "Both of them laughing at something outside the picture.\n\n" +
            "On the back, in pencil: Amaya, six years old. Vesak, Galle.",
            "", () =>
            {
                Found = true;
                QuestManager.Instance?.Announce("You keep the photograph of Amaya.");
                gameObject.SetActive(false);
            });
    }
}
