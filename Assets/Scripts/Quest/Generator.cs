using UnityEngine;

/// <summary>
/// Sunil's portable generator: dry until fuelled, then pull-started. Once running it
/// chugs, shakes a little and lights its lamp.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class Generator : Interactable
{
    [SerializeField, Min(0.5f)] private float pourDuration = 2.5f;
    [SerializeField] private Light runningLight;
    [SerializeField] private Transform body;

    private QuestManager Quest => QuestManager.Instance;
    private bool running;
    private Vector3 bodyRest;

    // Engine sound, synthesised.
    private volatile float engine;
    private int sampleRate;
    private double phase;
    private uint rng = 0xBEEFu;
    private float rumble;

    public override string Prompt
    {
        get
        {
            if (Quest == null)
                return "Generator";
            return Quest.Current switch
            {
                QuestManager.Stage.FuelGenerator => "Pour in the fuel",
                QuestManager.Stage.StartGenerator => "Pull the starter cord",
                _ when running => "Generator running",
                _ => "Generator  -  the tank is dry",
            };
        }
    }

    public override bool CanInteract => Quest != null && (Quest.Current == QuestManager.Stage.FuelGenerator
                                                          || Quest.Current == QuestManager.Stage.StartGenerator);

    public override float HoldDuration =>
        Quest != null && Quest.Current == QuestManager.Stage.FuelGenerator ? pourDuration : 0f;

    private void Start()
    {
        if (body != null)
            bodyRest = body.localPosition;
        if (runningLight != null)
            runningLight.enabled = false;

        sampleRate = AudioSettings.outputSampleRate;
        var source = GetComponent<AudioSource>();
        source.clip = AudioClip.Create("Generator", sampleRate, 1, sampleRate, true, Read);
        source.loop = true;
        source.spatialBlend = 1f;
        source.minDistance = 2f;
        source.maxDistance = 30f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.Play();
    }

    public override void Interact()
    {
        if (Quest == null)
            return;
        if (Quest.Current == QuestManager.Stage.FuelGenerator)
            Quest.FuelGenerator();
        else if (Quest.Current == QuestManager.Stage.StartGenerator)
            GeneratorScreen.Show(Started);
    }

    private void Started()
    {
        running = true;
        if (runningLight != null)
            runningLight.enabled = true;
        Quest?.GeneratorStarted();
    }

    private void Update()
    {
        engine = Mathf.MoveTowards(engine, running ? 1f : 0f, Time.deltaTime * 0.8f);
        if (body != null && running)
            body.localPosition = bodyRest + Random.insideUnitSphere * 0.004f;
        if (runningLight != null && running)
            runningLight.intensity = 1.2f + Mathf.PerlinNoise(Time.time * 8f, 0f) * 0.4f;
    }

    private void Read(float[] data)
    {
        float e = engine;
        float dt = 1f / sampleRate;
        for (int i = 0; i < data.Length; i++)
        {
            rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
            float n = (rng / (float)uint.MaxValue) * 2f - 1f;
            rumble += (n - rumble) * 0.05f;
            phase += 24.0 * dt;
            float firing = Mathf.Pow(Mathf.Max(0f, Mathf.Sin((float)(phase * 6.2831853))), 8f);
            data[i] = (rumble * 2.2f * (0.4f + firing) + firing * 0.25f) * e * 0.6f;
        }
    }
}
