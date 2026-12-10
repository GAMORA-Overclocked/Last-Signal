using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Marks a flat body of water. Its surface is this object's Y position and it covers
/// the bounds of its renderer. The player and floating objects look water up here.
/// </summary>
[DisallowMultipleComponent]
public class WaterVolume : MonoBehaviour
{
    private static readonly List<WaterVolume> Active = new List<WaterVolume>();

    [Tooltip("How far below the surface the water reaches. Anything deeper is still treated as underwater.")]
    [SerializeField, Min(1f)] private float depth = 200f;

    /// <summary>Mean height of the surface, without waves.</summary>
    public float SurfaceHeight => transform.position.y;

    /// <summary>True when the surface moves with <see cref="OceanWaves"/>.</summary>
    public bool HasWaves { get; set; }

    private Bounds area;

    private void OnEnable()
    {
        var renderer = GetComponent<Renderer>();
        area = renderer != null ? renderer.bounds : new Bounds(transform.position, Vector3.one * 10000f);
        Active.Add(this);
    }

    private void OnDisable()
    {
        Active.Remove(this);
    }

    private bool Covers(Vector3 position)
    {
        return position.x >= area.min.x && position.x <= area.max.x
            && position.z >= area.min.z && position.z <= area.max.z
            && position.y >= SurfaceHeight - depth;
    }

    /// <summary>Finds the highest water surface above or around <paramref name="position"/>, waves included.</summary>
    public static bool TryGetSurface(Vector3 position, out float surfaceHeight)
    {
        surfaceHeight = float.NegativeInfinity;
        foreach (WaterVolume water in Active)
        {
            if (!water.Covers(position))
                continue;
            float height = water.SurfaceHeight;
            if (water.HasWaves)
                height += OceanWaves.HeightAt(position.x, position.z);
            if (height > surfaceHeight)
                surfaceHeight = height;
        }

        return !float.IsNegativeInfinity(surfaceHeight);
    }
}
