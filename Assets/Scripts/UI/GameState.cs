using System;

/// <summary>
/// Whether the player is in a menu or playing. The title screen sets it; the HUD and the
/// quest wait for <see cref="Started"/> so nothing pops up over the menu.
/// </summary>
public static class GameState
{
    /// <summary>True while the title screen is showing.</summary>
    public static bool InTitle { get; private set; }

    /// <summary>Set before reloading the level to go straight into play (Restart, Play Again).</summary>
    public static bool SkipTitle;

    /// <summary>Raised when the player leaves the title screen.</summary>
    public static event Action Started;

    public static void EnterTitle() => InTitle = true;

    public static void Begin()
    {
        if (!InTitle)
            return;
        InTitle = false;
        Started?.Invoke();
    }

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        InTitle = false;
        SkipTitle = false;
        Started = null;
    }
}
