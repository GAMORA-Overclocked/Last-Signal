using UnityEngine;

/// <summary>
/// The broken radio at camp. It takes the parts, then the power cable, then sends the
/// rescue signal while the player holds the Interact key.
/// </summary>
public class RadioStation : Interactable
{
    [SerializeField, Min(0.5f)] private float transmitDuration = 4f;
    [SerializeField, Min(0.5f)] private float repairDuration = 2f;
    [Tooltip("The distress channel written in Sunil's message, in MHz.")]
    [SerializeField] private float frequency = 156.8f;

    [Header("Feedback")]
    [Tooltip("Glows red while broken, amber while unpowered and green once live.")]
    [SerializeField] private Light statusLight;
    [Tooltip("The cable running from the radio, shown once it is connected.")]
    [SerializeField] private GameObject connectedCable;
    [Tooltip("Parts shown on the radio once it is repaired.")]
    [SerializeField] private GameObject installedParts;

    private static readonly Color Broken = new Color(1f, 0.25f, 0.2f);
    private static readonly Color Unpowered = new Color(1f, 0.65f, 0.2f);
    private static readonly Color Live = new Color(0.3f, 1f, 0.45f);

    private QuestManager Quest => QuestManager.Instance;

    public override string Prompt
    {
        get
        {
            if (Quest == null)
                return "Radio";

            return Quest.Current switch
            {
                QuestManager.Stage.FindParts => $"Sunil's radio  -  {Quest.PartsNeeded - Quest.PartsFound} parts missing",
                QuestManager.Stage.RepairRadio => "Fit the parts",
                QuestManager.Stage.FindFuel or QuestManager.Stage.FuelGenerator or QuestManager.Stage.StartGenerator
                    => "Repaired  -  no power",
                QuestManager.Stage.ConnectPower => "Plug in the generator",
                QuestManager.Stage.RaiseAerial => "Only static  -  no aerial",
                QuestManager.Stage.TuneRadio => "Tune the radio",
                QuestManager.Stage.SendSignal => "Hold to send the rescue signal",
                _ => "Signal sent",
            };
        }
    }

    public override bool CanInteract => Quest != null && Quest.Current switch
    {
        QuestManager.Stage.RepairRadio => true,
        QuestManager.Stage.ConnectPower => true,
        QuestManager.Stage.TuneRadio => true,
        QuestManager.Stage.SendSignal => true,
        _ => false,
    };

    public override float HoldDuration => Quest == null ? 0f : Quest.Current switch
    {
        QuestManager.Stage.SendSignal => transmitDuration,
        QuestManager.Stage.RepairRadio => repairDuration,
        _ => 0f,
    };

    private void Start()
    {
        if (Quest != null)
            Quest.Changed += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        if (Quest != null)
            Quest.Changed -= Refresh;
    }

    public override void Interact()
    {
        switch (Quest.Current)
        {
            case QuestManager.Stage.RepairRadio:
                Quest.RepairRadio();
                break;
            case QuestManager.Stage.ConnectPower:
                Quest.ConnectPower();
                break;
            case QuestManager.Stage.TuneRadio:
                TuningScreen.Show(frequency, Quest.FrequencyFound);
                break;
            case QuestManager.Stage.SendSignal:
                Quest.SignalSent();
                break;
        }
    }

    private void Update()
    {
        // A slow pulse so the light reads as a live indicator, faster once transmitting is possible.
        if (statusLight == null || Quest == null)
            return;

        float speed = Quest.Current >= QuestManager.Stage.SendSignal ? 4f : 1.5f;
        // Once powered the set hisses quietly when you stand beside it.
        if ((Quest.Current == QuestManager.Stage.TuneRadio || Quest.Current == QuestManager.Stage.RaiseAerial) && !ModalScreen.IsOpen)
        {
            var player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                float near = Mathf.Clamp01(1f - Vector3.Distance(player.transform.position, transform.position) / 10f);
                SignalAudio.Instance.Set(near * 0.4f, 0f);
            }
        }
        statusLight.intensity = Mathf.Lerp(0.6f, 2.2f, (Mathf.Sin(Time.time * speed) + 1f) * 0.5f);
    }

    private void Refresh()
    {
        QuestManager.Stage stage = Quest != null ? Quest.Current : QuestManager.Stage.FindParts;
        bool repaired = stage >= QuestManager.Stage.FindFuel;
        bool powered = stage >= QuestManager.Stage.RaiseAerial;

        if (statusLight != null)
            statusLight.color = powered ? Live : repaired ? Unpowered : Broken;
        if (connectedCable != null)
            connectedCable.SetActive(powered);
        if (installedParts != null)
            installedParts.SetActive(repaired);
    }
}
