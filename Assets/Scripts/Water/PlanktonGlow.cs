using UnityEngine;

/// <summary>
/// A cloud of glowing plankton drifting round something on the seabed, so a diver can find it
/// in the murk: slow blue-green motes and a soft pulsing light. Built when play starts.
/// </summary>
public class PlanktonGlow : MonoBehaviour
{
    [SerializeField, Min(0.5f)] private float radius = 2.2f;
    [SerializeField] private Color colour = new Color(0.35f, 1f, 0.85f);

    private Light glow;
    private float phase;

    private void Start()
    {
        phase = Random.value * 10f;

        var lightObject = new GameObject("Plankton Light");
        lightObject.transform.SetParent(transform, false);
        lightObject.transform.localPosition = Vector3.up * 0.8f;
        glow = lightObject.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = colour;
        glow.range = radius * 3f;
        glow.shadows = LightShadows.None;

        var ps = gameObject.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.12f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
        main.startColor = new Color(colour.r * 2.2f, colour.g * 2.2f, colour.b * 2.2f, 1f);
        main.maxParticles = 120;
        main.gravityModifier = -0.01f;
        var emission = ps.emission;
        emission.rateOverTime = 18f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius;
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.25f;
        noise.frequency = 0.4f;
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;
        var renderer = GetComponent<ParticleSystemRenderer>();
        renderer.material = new Material(Shader.Find("LastSignal/Glow"));
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
    }

    private void Update()
    {
        if (glow != null)
            glow.intensity = 1.6f + 0.8f * Mathf.Sin(Time.time * 1.3f + phase);
    }
}
