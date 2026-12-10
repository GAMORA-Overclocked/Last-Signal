using UnityEngine;

/// <summary>A lamp that glows as the day ends, with a soft flame flicker.</summary>
[RequireComponent(typeof(Light))]
public class NightLight : MonoBehaviour
{
    [SerializeField] private float maxIntensity = 2.2f;
    [Tooltip("Time of day (0 afternoon .. 3 night) at which the lamp starts to glow, and is fully lit.")]
    [SerializeField] private Vector2 fadeIn = new Vector2(1.4f, 2.6f);

    private Light lamp;
    private float seed;

    private void Awake()
    {
        lamp = GetComponent<Light>();
        seed = Random.value * 100f;
        // After dark, the lamp keeps the Listener away.
        if (GetComponent<SafeLight>() == null)
            gameObject.AddComponent<SafeLight>().Radius = 7f;
    }

    private void Update()
    {
        TimeOfDay clock = TimeOfDay.Instance;
        float on = clock != null ? Mathf.InverseLerp(fadeIn.x, fadeIn.y, clock.Position) : 0f;
        float flicker = 0.88f + 0.12f * Mathf.PerlinNoise(seed, Time.time * 3.2f);
        lamp.intensity = maxIntensity * on * flicker;
        lamp.enabled = on > 0.001f;
    }
}
