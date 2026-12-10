using System;
using UnityEngine;

/// <summary>
/// Tracks the rescue: recover Sunil's radio parts, repair the set, fuel and start his
/// generator, hook up the power, raise the aerial on the hill mast, tune to the distress
/// channel and transmit.
/// </summary>
public class QuestManager : MonoBehaviour
{
    public enum Stage
    {
        FindParts,
        RepairRadio,
        FindFuel,
        FuelGenerator,
        StartGenerator,
        ConnectPower,
        RaiseAerial,
        TuneRadio,
        SendSignal,
        Rescued,
    }

    public static QuestManager Instance { get; private set; }

    [SerializeField, Min(1)] private int partsNeeded = 3;

    /// <summary>Raised whenever the stage or a count changes.</summary>
    public event Action Changed;

    /// <summary>Raised with a short line for the player, such as "Found the Radio Battery".</summary>
    public event Action<string> Announced;

    public Stage Current { get; private set; } = Stage.FindParts;
    public int PartsFound { get; private set; }
    public int PartsNeeded => partsNeeded;
    public bool HasFuel { get; private set; }

    public string ObjectiveTitle => Current switch
    {
        Stage.FindParts => "Recover the radio parts",
        Stage.RepairRadio => "Repair Sunil's radio",
        Stage.FindFuel => "Find fuel",
        Stage.FuelGenerator => "Fuel the generator",
        Stage.StartGenerator => "Start the generator",
        Stage.ConnectPower => "Restore power",
        Stage.RaiseAerial => "Raise the aerial",
        Stage.TuneRadio => "Find the frequency",
        Stage.SendSignal => "Send the rescue signal",
        _ => "Rescue is coming",
    };

    public string ObjectiveDetail => Current switch
    {
        Stage.FindParts => "Sunil's notes tell where he hid them",
        Stage.RepairRadio => "Bring the parts back to the radio at camp",
        Stage.FindFuel => "Your oruwa carried a can of fuel. Find the wreck",
        Stage.FuelGenerator => "Pour the fuel into Sunil's generator",
        Stage.StartGenerator => "Pull the cord when the needle is in the green",
        Stage.ConnectPower => "Plug the generator into the radio",
        Stage.RaiseAerial => "Winch the aerial up Sunil's mast on the hill",
        Stage.TuneRadio => "Tune the radio to the channel in Sunil's message",
        Stage.SendSignal => "Hold E at the radio to transmit",
        _ => "Help is on the way",
    };

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
        GameState.Started -= OnGameStarted;
    }

    private void Start()
    {
        // Hold the intro until the player leaves the title screen.
        if (GameState.InTitle)
            GameState.Started += OnGameStarted;
        else
            OnGameStarted();
    }

    private void OnGameStarted()
    {
        GameState.Started -= OnGameStarted;
        // Tell the opening story; the first objective appears when it ends.
        StoryCard.Play(Introduce,
            "The monsoon came early this year.",
            "Three days out of Negombo, the storm took your oruwa and everything on it.",
            "You woke on a beach that is on no chart.",
            "Someone was here before you. Someone with a radio.");
    }

    private void Introduce()
    {
        Announce("A camp on the beach. Find out who left it.");
        Changed?.Invoke();
    }

    public void CollectPart(string partName)
    {
        PartsFound = Mathf.Min(PartsFound + 1, partsNeeded);
        Announce($"Found the {partName}");
        if (Current == Stage.FindParts && PartsFound >= partsNeeded)
        {
            Current = Stage.RepairRadio;
            Announce("All parts found. Head back to the radio.");
        }

        Changed?.Invoke();
    }

    public void CollectFuel()
    {
        HasFuel = true;
        Announce("Found a can of fuel");
        if (Current == Stage.FindFuel)
            Current = Stage.FuelGenerator;
        Changed?.Invoke();
    }

    public void RepairRadio()
    {
        Current = HasFuel ? Stage.FuelGenerator : Stage.FindFuel;
        Announce("Radio repaired. It needs power: Sunil's generator is dry.");
        Changed?.Invoke();
    }

    public void FuelGenerator()
    {
        Current = Stage.StartGenerator;
        Announce("Generator fuelled");
        Changed?.Invoke();
    }

    public void GeneratorStarted()
    {
        Current = Stage.ConnectPower;
        Announce("The generator coughs into life");
        Changed?.Invoke();
    }

    public void ConnectPower()
    {
        Current = Stage.RaiseAerial;
        Announce("Power restored. Only static: the set has no aerial. Sunil's mast is on the hill.");
        Changed?.Invoke();
    }

    public void AerialRaised()
    {
        Current = Stage.TuneRadio;
        Announce("The aerial is up. Get back to the radio.");
        Changed?.Invoke();
    }

    public void FrequencyFound()
    {
        Current = Stage.SendSignal;
        Announce("Channel 16. Someone is listening.");
        Changed?.Invoke();
    }

    public void SignalSent()
    {
        Current = Stage.Rescued;
        Changed?.Invoke();
    }

    public void Announce(string message) => Announced?.Invoke(message);
}
