using UnityEngine;

/// <summary>A soft glow that breathes in and out, so items can be spotted from a distance.</summary>
[RequireComponent(typeof(Light))]
public class PulsingLight : MonoBehaviour
{
    [SerializeField, Min(0f)] private float minIntensity = 0.4f;
    [SerializeField, Min(0f)] private float maxIntensity = 2f;
    [SerializeField, Min(0f)] private float speed = 2f;

    private Light glow;
    private float phase;

    private void Awake()
    {
        glow = GetComponent<Light>();
        phase = Random.value * 10f;
    }

    private void Update()
    {
        float t = (Mathf.Sin(Time.time * speed + phase) + 1f) * 0.5f;
        glow.intensity = Mathf.Lerp(minIntensity, maxIntensity, t);
    }
}
