using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Places the things to drink for the survival meters: turns one of the barrels at Sunil's
/// camp into his rain drum, and drops little piles of king coconuts (thambili) under palms
/// round the island, two of them by the camp. Safe to run again.
/// </summary>
public static class SurvivalSetup
{
    private const string RootName = "Coconut Piles";
    private const string MaterialPath = "Assets/Environment/Quest/KingCoconut.mat";
    private const int Piles = 12;
    private const float Spacing = 70f;

    [MenuItem("Tools/Last Signal/Set Up Survival (rain drum, coconuts)")]
    private static void SetUp()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("SurvivalSetup: stop Play mode first.");
            return;
        }

        GameObject quest = GameObject.Find("RadioQuest");
        GameObject ocean = GameObject.Find("Ocean");
        Terrain terrain = Terrain.activeTerrain;
        Transform camp = quest != null ? quest.transform.Find("Camp") : null;
        if (camp == null || ocean == null || terrain == null)
        {
            Debug.LogWarning("SurvivalSetup: needs the camp, the ocean and the terrain.");
            return;
        }
        float sea = ocean.transform.position.y;

        string drum = RainDrum(camp.position);
        string nuts = Coconuts(terrain, camp.position, sea);

        EditorSceneManager.MarkSceneDirty(camp.gameObject.scene);
        EditorSceneManager.SaveScene(camp.gameObject.scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"SurvivalSetup: {drum} {nuts}");
    }

    // ---------- The rain drum ----------

    private static string RainDrum(Vector3 camp)
    {
        foreach (RainDrum old in Object.FindObjectsByType<RainDrum>(FindObjectsInactive.Include))
            Undo.DestroyObjectImmediate(old);

        GameObject dressing = GameObject.Find("Island Dressing");
        Transform group = dressing != null ? dressing.transform.Find("Sunil's Camp") : null;
        Transform barrel = group == null ? null : group.Cast<Transform>()
            .Where(t => t.name.StartsWith("Barrel") || t.name == "Rain Drum")
            .OrderBy(t => Vector3.Distance(t.position, camp))
            .FirstOrDefault();
        if (barrel == null)
            return "No barrel at the camp for the rain drum.";

        Undo.RecordObject(barrel.gameObject, "Set Up Survival");
        barrel.name = "Rain Drum";
        Undo.AddComponent<RainDrum>(barrel.gameObject);
        return $"Rain drum {Vector3.Distance(barrel.position, camp):0.0} m from the camp.";
    }

    // ---------- King coconuts ----------

    private static string Coconuts(Terrain terrain, Vector3 camp, float sea)
    {
        GameObject old = GameObject.Find(RootName);
        if (old != null)
            Undo.DestroyObjectImmediate(old);

        // Every palm: the hand-placed ones at the camp first, then the jungle's.
        var palms = new List<Vector3>();
        GameObject placed = GameObject.Find("CoconutTrees");
        if (placed != null)
            foreach (Transform t in placed.transform)
                palms.Add(t.position);
        int campPalms = palms.Count;

        TerrainData data = terrain.terrainData;
        TreePrototype[] prototypes = data.treePrototypes;
        foreach (TreeInstance tree in data.treeInstances)
        {
            GameObject prefab = prototypes[tree.prototypeIndex].prefab;
            if (prefab == null || !prefab.name.StartsWith("Palm"))
                continue;
            palms.Add(Vector3.Scale(tree.position, data.size) + terrain.transform.position);
        }

        // Two by the camp, then spread out round the island.
        var chosen = new List<Vector3>();
        foreach (Vector3 p in palms.Take(campPalms).OrderBy(p => Vector3.Distance(p, camp)))
        {
            if (Vector3.Distance(p, camp) < 4f || chosen.Any(c => Vector3.Distance(c, p) < 8f))
                continue;
            chosen.Add(p);
            if (chosen.Count == 2)
                break;
        }
        var candidates = palms.Where(p => Ground(terrain, p) > sea + 0.8f).ToList();
        while (chosen.Count < Piles && candidates.Count > 0)
        {
            Vector3 best = Vector3.zero;
            float far = -1f;
            foreach (Vector3 p in candidates)
            {
                float d = chosen.Count == 0 ? 0f : chosen.Min(c => Vector3.Distance(c, p));
                if (d > far)
                {
                    far = d;
                    best = p;
                }
            }
            if (far < Spacing)
                break;
            chosen.Add(best);
            candidates.Remove(best);
        }

        Material shell = KingCoconutMaterial();
        Mesh nut = NutMesh();
        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Set Up Survival");
        var random = new System.Random(311);
        int made = 0;
        foreach (Vector3 trunk in chosen)
        {
            // At the foot of the trunk, on the landward side and on dry ground.
            Vector3 spot = trunk;
            for (int tries = 0; tries < 12; tries++)
            {
                float a = (float)random.NextDouble() * Mathf.PI * 2f;
                Vector3 p = trunk + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.9f;
                if (Ground(terrain, p) > sea + 0.5f)
                {
                    spot = p;
                    break;
                }
            }
            spot.y = Ground(terrain, spot);
            if (spot.y < sea + 0.4f)
                continue;

            var pile = new GameObject("King Coconuts");
            pile.transform.SetParent(root.transform, false);
            pile.transform.position = spot;
            int count = 3 + random.Next(2);
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Coconut");
                go.transform.SetParent(pile.transform, false);
                float a = i / (float)count * Mathf.PI * 2f + (float)random.NextDouble();
                Vector3 local = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (0.16f + (float)random.NextDouble() * 0.1f);
                Vector3 world = pile.transform.TransformPoint(local);
                world.y = Ground(terrain, world) + 0.09f;
                go.transform.position = world;
                // Lying on its side, at any angle.
                go.transform.rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f) * Quaternion.Euler(80f + (float)random.NextDouble() * 20f, 0f, 0f);
                float s = 0.9f + (float)random.NextDouble() * 0.2f;
                go.transform.localScale = new Vector3(s, s, s);
                go.AddComponent<MeshFilter>().sharedMesh = nut;
                go.AddComponent<MeshRenderer>().sharedMaterial = shell;
            }
            LeftBehindSetup.ClearGrass(spot, 2.2f); // Visible from a few steps away.
            var interact = pile.AddComponent<CoconutPile>();
            var so = new SerializedObject(interact);
            SerializedProperty range = so.FindProperty("range");
            if (range != null)
            {
                range.floatValue = 2.8f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            made++;
        }
        return $"{made} piles of king coconuts ({palms.Count} palms to choose from).";
    }

    private static float Ground(Terrain terrain, Vector3 p) => terrain.SampleHeight(p) + terrain.transform.position.y;

    // The bright orange of a king coconut, a little glossy.
    private static Material KingCoconutMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, MaterialPath);
        }
        m.SetColor("_BaseColor", new Color(0.93f, 0.5f, 0.1f));
        m.SetFloat("_Smoothness", 0.45f);
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    // A king coconut: a rounded egg with a blunt point at one end, about 26 cm long.
    private static Mesh NutMesh()
    {
        const string path = "Assets/Environment/Quest/KingCoconut.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool fresh = mesh == null;
        if (fresh)
            mesh = new Mesh { name = "King Coconut" };
        mesh.Clear();

        const int rings = 12, sides = 16;
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        for (int r = 0; r <= rings; r++)
        {
            float v = r / (float)rings;                 // 0 at the stalk, 1 at the tip.
            float theta = v * Mathf.PI;
            float y = -Mathf.Cos(theta) * 0.13f;
            float radius = Mathf.Sin(theta) * 0.105f * (1f - 0.25f * v * v) ;
            for (int s = 0; s <= sides; s++)
            {
                float a = s / (float)sides * Mathf.PI * 2f;
                // Three faint ridges, like the real fruit.
                float ridge = 1f + 0.04f * Mathf.Cos(a * 3f) * Mathf.Sin(theta);
                vertices.Add(new Vector3(Mathf.Cos(a) * radius * ridge, y, Mathf.Sin(a) * radius * ridge));
            }
        }
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < sides; s++)
            {
                int i = r * (sides + 1) + s;
                int j = i + sides + 1;
                triangles.AddRange(new[] { i, j, i + 1, i + 1, j, j + 1 });
            }
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        if (fresh)
            AssetDatabase.CreateAsset(mesh, path);
        else
            EditorUtility.SetDirty(mesh);
        return mesh;
    }
}
