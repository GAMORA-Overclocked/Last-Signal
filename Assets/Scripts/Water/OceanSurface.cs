using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Draws the sea as a dense, round mesh centred on the camera: fine near the player, so
/// the waves have shape, and coarse out to the horizon. It replaces the flat plane at
/// runtime; the plane stays in the scene as the water volume. Added automatically to
/// any water volume that uses the ocean shader.
/// </summary>
[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(WaterVolume))]
public class OceanSurface : MonoBehaviour
{
    private const int Segments = 192;
    private const float InnerRadius = 0.4f;
    private const float OuterRadius = 2600f;
    private const int WaterLayer = 4;

    private MeshRenderer plane;
    private MeshRenderer surface;
    private Transform surfaceTransform;
    private MaterialPropertyBlock block;
    private Camera view;

    // ---------- Installing ----------

    private static bool installed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => installed = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (!installed)
        {
            installed = true;
            SceneManager.sceneLoaded += (scene, mode) => Attach();
        }
        Attach();
    }

    private static void Attach()
    {
        foreach (WaterVolume water in FindObjectsByType<WaterVolume>())
        {
            var r = water.GetComponent<MeshRenderer>();
            if (r != null && r.sharedMaterial != null && r.sharedMaterial.shader.name == "Last Signal/Ocean"
                && water.GetComponent<OceanSurface>() == null)
                water.gameObject.AddComponent<OceanSurface>();
        }
    }

    // ---------- Setup ----------

    private void Start()
    {
        plane = GetComponent<MeshRenderer>();
        var water = GetComponent<WaterVolume>();
        water.HasWaves = true;
        OceanWaves.Begin(transform.position.y, Terrain.activeTerrain);
        OceanWaves.Tick(Time.time);

        var go = new GameObject("Ocean Surface") { layer = WaterLayer };
        surfaceTransform = go.transform;
        go.AddComponent<MeshFilter>().sharedMesh = BuildMesh();
        surface = go.AddComponent<MeshRenderer>();
        surface.sharedMaterial = plane.sharedMaterial;
        surface.shadowCastingMode = ShadowCastingMode.Off;
        surface.receiveShadows = true;
        surface.lightProbeUsage = LightProbeUsage.Off;
        surface.reflectionProbeUsage = ReflectionProbeUsage.Off;

        // The plane keeps its water volume; the round mesh does the drawing.
        plane.enabled = false;
        block = new MaterialPropertyBlock();
        go.AddComponent<OceanReflection>().Init(transform.position.y);
    }

    private void LateUpdate()
    {
        OceanWaves.Tick(Time.time);

        if (view == null || !view.isActiveAndEnabled)
            view = FindView();
        Vector3 centre = view != null ? view.transform.position : transform.position;
        surfaceTransform.position = new Vector3(centre.x, transform.position.y, centre.z);

        // TimeOfDay tints the plane's material per frame; pass that on to the surface.
        plane.GetPropertyBlock(block);
        surface.SetPropertyBlock(block);
    }

    private static Camera FindView()
    {
        var rig = FindFirstObjectByType<ThirdPersonCamera>();
        if (rig != null && rig.isActiveAndEnabled)
            return rig.GetComponent<Camera>();
        return Camera.main;
    }

    // Rings that grow outward at the same rate as the spacing round them, so every quad is
    // about square: a few centimetres wide at the centre, tens of metres at the horizon.
    private static Mesh BuildMesh()
    {
        float growth = 1f + 2f * Mathf.PI / Segments;
        int rings = Mathf.CeilToInt(Mathf.Log(OuterRadius / InnerRadius) / Mathf.Log(growth)) + 1;

        var vertices = new Vector3[1 + rings * Segments];
        vertices[0] = Vector3.zero;
        float radius = InnerRadius;
        for (int r = 0; r < rings; r++, radius *= growth)
        {
            for (int s = 0; s < Segments; s++)
            {
                float a = s * 2f * Mathf.PI / Segments + (r % 2) * Mathf.PI / Segments;
                vertices[1 + r * Segments + s] = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            }
        }

        var triangles = new int[(Segments + (rings - 1) * Segments * 2) * 3];
        int t = 0;
        for (int s = 0; s < Segments; s++)
        {
            triangles[t++] = 0;
            triangles[t++] = 1 + (s + 1) % Segments;
            triangles[t++] = 1 + s;
        }
        for (int r = 0; r < rings - 1; r++)
        {
            int inner = 1 + r * Segments;
            int outer = inner + Segments;
            for (int s = 0; s < Segments; s++)
            {
                int s1 = (s + 1) % Segments;
                triangles[t++] = inner + s;
                triangles[t++] = inner + s1;
                triangles[t++] = outer + s;
                triangles[t++] = inner + s1;
                triangles[t++] = outer + s1;
                triangles[t++] = outer + s;
            }
        }

        var normals = new Vector3[vertices.Length];
        for (int i = 0; i < normals.Length; i++)
            normals[i] = Vector3.up;

        var mesh = new Mesh { name = "Ocean Surface", indexFormat = IndexFormat.UInt32 };
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.triangles = triangles;
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(OuterRadius * 2f, 20f, OuterRadius * 2f));
        return mesh;
    }
}
