using UnityEngine;

/// <summary>
/// The ravine that rings the antenna hill. The only way over is the bridge. Anyone who
/// drops into it blacks out and comes round on the near side of the bridge.
/// Placed and sized by Tools/Last Signal/Build Bridge Crossing.
/// </summary>
public class Ravine : MonoBehaviour
{
    [SerializeField] private Vector3 centre;
    [SerializeField] private float baseRadius = 30f;
    [SerializeField] private float halfWidth = 4.5f;
    [SerializeField] private Vector3 wakeSpot;
    [SerializeField] private Vector3 wakeLook;

    private ThirdPersonController player;
    private float nextCheck;

    /// <summary>Distance from the hill's centre to the middle of the ravine, which wanders with the angle.</summary>
    public static float Radius(float baseRadius, float angle) =>
        baseRadius + (Mathf.PerlinNoise(Mathf.Cos(angle) * 1.4f + 7.3f, Mathf.Sin(angle) * 1.4f + 3.1f) - 0.5f) * 5f;

    public void Configure(Vector3 centre, float baseRadius, float halfWidth, Vector3 wakeSpot, Vector3 wakeLook)
    {
        this.centre = centre;
        this.baseRadius = baseRadius;
        this.halfWidth = halfWidth;
        this.wakeSpot = wakeSpot;
        this.wakeLook = wakeLook;
    }

    private void Update()
    {
        if (Time.time < nextCheck || Blackout.IsRunning)
            return;
        nextCheck = Time.time + 0.2f;

        if (player == null)
            player = FindFirstObjectByType<ThirdPersonController>();
        Terrain terrain = Terrain.activeTerrain;
        if (player == null || terrain == null || player.IsSwimming)
            return;

        Vector3 p = player.transform.position;
        Vector3 flat = new Vector3(p.x - centre.x, 0f, p.z - centre.z);
        float distance = flat.magnitude;
        float angle = Mathf.Atan2(flat.z, flat.x);
        float r = Radius(baseRadius, angle);
        if (Mathf.Abs(distance - r) > halfWidth - 0.6f)
            return;

        Vector3 dir = distance > 0.01f ? flat / distance : Vector3.forward;
        float ground = Height(terrain, p);
        float rim = Mathf.Min(Height(terrain, centre + dir * (r - halfWidth - 1.5f)),
                              Height(terrain, centre + dir * (r + halfWidth + 1.5f)));
        // Standing on the ravine's floor itself, not on the bridge (or anything else) above it.
        bool onTerrain = Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 2f, ~0, QueryTriggerInteraction.Ignore)
                         && hit.collider is TerrainCollider;
        if (onTerrain && rim - ground > 3f && p.y < ground + 0.6f)
            Blackout.At("The rocks give way under you. You haul yourself out by the bridge, bruised.", wakeSpot, wakeLook);
    }

    private static float Height(Terrain terrain, Vector3 p) => terrain.SampleHeight(p) + terrain.transform.position.y;
}
