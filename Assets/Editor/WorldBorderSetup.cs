using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The edge of the playable sea. The island terrain stops 40 to 110 m out from the beach,
/// and past it there was no sea floor at all, so a swimmer looked down into nothing. This
/// builds a sand "skirt" that carries on from the terrain's edge and slopes away into deep
/// water, and puts a WorldBorder on the Player so the current turns swimmers back just past
/// the edge of the terrain. Safe to run again: the old skirt is replaced.
/// </summary>
public static class WorldBorderSetup
{
    private const string Folder = "Assets/Environment/SeaBed";
    private const string SkirtName = "Sea Floor Skirt";
    private const string SandLayer = "Assets/_TerrainAutoUpgrade/layer_Sand_DiffuseSand_Normal2023054508611406.terrainlayer";

    // Rings of the skirt, outwards from the terrain edge: distance out, and how far the
    // floor has dropped towards its deep level (0 = the terrain edge's height, 1 = deep).
    private static readonly (float out_, float drop)[] Rings =
    {
        (-2f, 0f), (0f, 0f), (30f, 0.25f), (80f, 0.7f), (180f, 0.95f), (450f, 1f),
    };
    private const float DeepFloor = 20f;  // The far floor, metres below sea level.
    private const float Step = 8f;        // Spacing of points along the terrain edge.

    [MenuItem("Tools/Last Signal/Build World Border")]
    private static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("WorldBorderSetup: stop Play mode first.");
            return;
        }

        Terrain terrain = Terrain.activeTerrain;
        GameObject ocean = GameObject.Find("Ocean");
        GameObject player = GameObject.Find("Player");
        if (terrain == null || ocean == null || player == null)
        {
            Debug.LogWarning("WorldBorderSetup: needs the terrain, the Ocean and the Player.");
            return;
        }
        float sea = ocean.transform.position.y;

        Mesh mesh = BuildSkirt(terrain, sea);
        string meshPath = $"{Folder}/SeaFloorSkirt.asset";
        var oldMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (oldMesh != null)
        {
            oldMesh.Clear();
            EditorUtility.CopySerialized(mesh, oldMesh);
            mesh = oldMesh;
        }
        else
        {
            AssetDatabase.CreateAsset(mesh, meshPath);
        }

        GameObject old = GameObject.Find(SkirtName);
        if (old != null)
            Undo.DestroyObjectImmediate(old);
        var skirt = new GameObject(SkirtName);
        Undo.RegisterCreatedObjectUndo(skirt, "Build World Border");
        skirt.isStatic = true;
        skirt.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = skirt.AddComponent<MeshRenderer>();
        mr.sharedMaterial = SandMaterial();
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        // A floor to stand on, so a diver at the border can't sink through into nothing.
        skirt.AddComponent<MeshCollider>().sharedMesh = mesh;

        if (player.GetComponent<WorldBorder>() == null)
            Undo.AddComponent<WorldBorder>(player);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(skirt.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log($"WorldBorderSetup: sea floor skirt with {mesh.vertexCount} vertices; WorldBorder on the Player.");
        Selection.activeGameObject = skirt;
    }

    private static Mesh BuildSkirt(Terrain terrain, float sea)
    {
        Vector3 o = terrain.transform.position;
        Vector3 size = terrain.terrainData.size;
        Vector3 centre = o + new Vector3(size.x, 0f, size.z) * 0.5f;

        // Walk round the terrain's edge, corner to corner.
        var edge = new List<Vector3>();
        Vector3[] corners =
        {
            o, o + new Vector3(size.x, 0f, 0f), o + new Vector3(size.x, 0f, size.z), o + new Vector3(0f, 0f, size.z),
        };
        for (int c = 0; c < 4; c++)
        {
            Vector3 a = corners[c], b = corners[(c + 1) % 4];
            int steps = Mathf.CeilToInt(Vector3.Distance(a, b) / Step);
            for (int i = 0; i < steps; i++)
                edge.Add(Vector3.Lerp(a, b, i / (float)steps));
        }

        float deep = sea - DeepFloor;
        var vertices = new List<Vector3>();
        var uvs = new List<Vector2>();
        foreach (Vector3 e in edge)
        {
            Vector3 dir = e - centre;
            dir.y = 0f;
            dir.Normalize();
            // Height at the very edge, just under the terrain so the two never fight.
            Vector3 inside = e - dir * 0.5f;
            float h = terrain.SampleHeight(inside) + o.y - 0.08f;
            h = Mathf.Min(h, sea - 1.5f);
            foreach (var ring in Rings)
            {
                Vector3 p = e + dir * ring.out_;
                p.y = Mathf.Lerp(h, deep, Mathf.SmoothStep(0f, 1f, ring.drop));
                vertices.Add(p);
                uvs.Add(new Vector2(p.x, p.z)); // In metres; the material tiles them.
            }
        }

        int perRing = Rings.Length;
        int count = edge.Count;
        var triangles = new List<int>();
        for (int i = 0; i < count; i++)
        {
            int j = (i + 1) % count;
            for (int r = 0; r < perRing - 1; r++)
            {
                int a = i * perRing + r, b = i * perRing + r + 1;
                int c = j * perRing + r, d = j * perRing + r + 1;
                AddUp(vertices, triangles, a, b, c);
                AddUp(vertices, triangles, b, d, c);
            }
        }

        var mesh = new Mesh { name = "SeaFloorSkirt", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>Adds a triangle wound so its front faces up.</summary>
    private static void AddUp(List<Vector3> v, List<int> t, int a, int b, int c)
    {
        Vector3 n = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
        if (n.y < 0f)
            (b, c) = (c, b);
        t.Add(a);
        t.Add(b);
        t.Add(c);
    }

    private static Material SandMaterial()
    {
        string path = $"{Folder}/SeaFloorSand.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(SandLayer);
        Vector2 tile = new Vector2(10f, 10f);
        if (layer != null)
        {
            m.SetTexture("_BaseMap", layer.diffuseTexture);
            if (layer.normalMapTexture != null)
            {
                m.SetTexture("_BumpMap", layer.normalMapTexture);
                m.EnableKeyword("_NORMALMAP");
            }
            tile = layer.tileSize;
        }
        m.SetTextureScale("_BaseMap", new Vector2(1f / tile.x, 1f / tile.y));
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Smoothness", 0.1f);
        m.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(m);
        return m;
    }
}
