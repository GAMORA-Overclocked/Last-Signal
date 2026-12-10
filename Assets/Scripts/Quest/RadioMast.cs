using System.Collections;
using UnityEngine;

/// <summary>
/// The rusted lattice mast on the antenna hill. Sunil hung his aerial from it, and the storm
/// brought the aerial down. Once the radio has power, the player holds Interact to winch it
/// back up. A red lamp on top then blinks.
/// Built by Tools/Last Signal/Raise Radio Mast.
/// </summary>
public class RadioMast : Interactable
{
    [SerializeField, Min(0.5f)] private float winchDuration = 3f;
    [Tooltip("The fallen aerial lying at the foot of the mast.")]
    [SerializeField] private Transform aerial;
    [Tooltip("Where the aerial ends up, in the mast's local space.")]
    [SerializeField] private Vector3 raisedPosition;
    [SerializeField] private Vector3 raisedEuler;
    [Tooltip("The lamp on top, lit once the aerial is up.")]
    [SerializeField] private Light beacon;
    [SerializeField] private Renderer beaconBulb;

    private bool raised;
    private float raisedAt;

    private QuestManager Quest => QuestManager.Instance;

    public void Configure(Transform aerial, Vector3 raisedPosition, Vector3 raisedEuler, Light beacon, Renderer beaconBulb)
    {
        this.aerial = aerial;
        this.raisedPosition = raisedPosition;
        this.raisedEuler = raisedEuler;
        this.beacon = beacon;
        this.beaconBulb = beaconBulb;
    }

    public override string Prompt
    {
        get
        {
            if (raised)
                return "Sunil's mast  -  the aerial is up";
            if (Quest != null && Quest.Current == QuestManager.Stage.RaiseAerial)
                return "Winch the aerial up";
            return "An old radio mast  -  its aerial lies in the grass";
        }
    }

    public override bool CanInteract => !raised && Quest != null && Quest.Current == QuestManager.Stage.RaiseAerial;

    public override float HoldDuration => winchDuration;

    private void Start() => SetBeacon(false);

    public override void Interact()
    {
        if (raised)
            return;
        raised = true;
        raisedAt = Time.time;
        StartCoroutine(Winch());
        Quest?.AerialRaised();
    }

    private IEnumerator Winch()
    {
        if (aerial != null)
        {
            Vector3 fromPos = aerial.localPosition;
            Quaternion fromRot = aerial.localRotation;
            Quaternion toRot = Quaternion.Euler(raisedEuler);
            const float time = 2.5f;
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / time);
                aerial.localPosition = Vector3.Lerp(fromPos, raisedPosition, k);
                aerial.localRotation = Quaternion.Slerp(fromRot, toRot, Mathf.Clamp01(k * 1.6f));
                yield return null;
            }
            aerial.localPosition = raisedPosition;
            aerial.localRotation = toRot;
        }
        SetBeacon(true);
    }

    private void Update()
    {
        if (!raised || beacon == null || !beacon.enabled)
            return;
        // A slow aircraft-warning blink.
        bool on = Mathf.Repeat(Time.time - raisedAt, 1.6f) < 0.5f;
        beacon.intensity = on ? 6f : 0f;
        if (beaconBulb != null)
            beaconBulb.enabled = on;
    }

    private void SetBeacon(bool on)
    {
        if (beacon != null)
            beacon.enabled = on;
        if (beaconBulb != null)
            beaconBulb.enabled = on;
    }
}
