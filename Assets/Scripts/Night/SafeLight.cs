using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A light the Listener won't come into: the camp fire, the camp lantern. While it burns,
/// anywhere within <see cref="Radius"/> is safe.
/// </summary>
public class SafeLight : MonoBehaviour
{
    private static readonly List<SafeLight> All = new List<SafeLight>();

    [Tooltip("Metres around the light that it keeps safe.")]
    public float Radius = 8f;

    private Light lamp;

    /// <summary>True while the light is actually on.</summary>
    public bool Lit => lamp == null || (lamp.enabled && lamp.intensity > 0.3f);

    private void Awake() => lamp = GetComponentInChildren<Light>();

    private void OnEnable() => All.Add(this);

    private void OnDisable() => All.Remove(this);

    /// <summary>True if <paramref name="point"/> is within a lit safe light, plus a margin.</summary>
    public static bool Covers(Vector3 point, float margin = 0f)
    {
        foreach (SafeLight light in All)
        {
            if (!light.Lit)
                continue;
            Vector3 d = point - light.transform.position;
            d.y = 0f;
            if (d.magnitude < light.Radius + margin)
                return true;
        }
        return false;
    }
}
