using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Dresses the island with the Poly Haven models: rocks along the shore and on the hills,
/// driftwood and shells on the beach, undergrowth under the palms, and Sunil's abandoned camp.
/// Placement is seeded, capped per model, and keeps clear of the quest objects. Re-running
/// replaces the previous dressing.
/// </summary>
public static class IslandDresser
{
    private const string ModelFolder = "Assets/Environment/PolyHaven";
    private const string PrefabFolder = ModelFolder + "/Prefabs";
    private const string RootName = "Island Dressing";

    private enum Collide { None, Mesh }

    /// <summary>A placeable piece: one variant of a model, saved as a prefab with its pivot at the base.</summary>
    private class Piece
    {
        public GameObject Prefab;
        public float Height;
    }

    [MenuItem("Tools/Last Signal/Dress Island")]
    private static void Dress()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("IslandDresser: stop Play mode first.");
            return;
        }

        float sea = SeaLevel();
        Terrain terrain = Terrain.activeTerrains.FirstOrDefault();
        if (terrain == null || float.IsNegativeInfinity(sea))
        {
            Debug.LogWarning("IslandDresser: needs a terrain and a swimmable ocean.");
            return;
        }

        // ---- Pieces ----
        var rocks = new List<Piece>
        {
            Make("rock_07", null, Collide.Mesh),
            Make("boulder_01", null, Collide.Mesh),
            Make("namaqualand_boulder_04", null, Collide.Mesh),
        };
        Piece driftwood = Make("dead_tree_trunk_02", null, Collide.Mesh);
        Piece roots = Make("root_cluster_01", null, Collide.Mesh);
        Piece shell = Make("lambis_shell", null, Collide.None);
        List<Piece> ferns = Variants("fern_02", new[] { "a", "b", "c", "d" });
        List<Piece> calatheas = Variants("calathea_orbifolia_01", new[] { "a", "b", "c", "d", "e" });
        List<Piece> shrubs = Variants("pachira_aquatica_01", new[] { "a", "b", "c", "d" });
        Piece barrel = Make("Barrel_01", null, Collide.Mesh);
        Piece lantern = Make("Lantern_01", null, Collide.None);
        AssetDatabase.SaveAssets();

        // ---- Scene ----
        GameObject old = GameObject.Find(RootName);
        if (old != null)
            Undo.DestroyObjectImmediate(old);
        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Dress Island");
        root.isStatic = true;

        var random = new System.Random(20261207);
        var placed = new List<(Vector3 p, float r)>();
        foreach (Vector3 keep in QuestSpots())
            placed.Add((keep, 3.5f));
        Vector3 camp = QuestSpot("Camp");
        if (camp != Vector3.zero)
            placed.Add((camp, 4.5f));

        Bounds area = TerrainBounds(terrain);
        int counted;

        // Rocks where the sand meets the sea, in small clusters.
        Transform shore = Group(root, "Shore Rocks");
        counted = Scatter(random, area, 900, 14, p => Band(p, sea, -0.8f, 1.2f), p =>
        {
            int n = random.Next(2, 5);
            for (int i = 0; i < n; i++)
            {
                Vector3 q = p + Flat(random, 0.5f, 3.5f);
                Piece rock = rocks[random.Next(rocks.Count)];
                float scale = rock == rocks[0] ? Range(random, 6f, 14f) : Range(random, 0.45f, 1.4f);
                Place(rock, shore, q, sea, scale, random, sink: 0.25f, tilt: 18f);
            }
            return true;
        }, placed, 10f);
        Debug.Log($"IslandDresser: {counted} shore rock clusters.");

        // Boulders on the slopes.
        Transform hills = Group(root, "Hill Boulders");
        counted = Scatter(random, area, 1500, 16, p => Height(p, sea) > sea + 6f && Slope(terrain, p) > 0.25f, p =>
        {
            Piece rock = rocks[1 + random.Next(2)];
            Place(rock, hills, p, sea, Range(random, 0.9f, 2.6f), random, sink: 0.3f, tilt: 25f);
            return true;
        }, placed, 12f);
        Debug.Log($"IslandDresser: {counted} hill boulders.");

        // Driftwood and shells along the beach, washed up by the same storm.
        Transform beach = Group(root, "Beach Debris");
        counted = Scatter(random, area, 900, 9, p => Band(p, sea, 0.3f, 2f) && Slope(terrain, p) < 0.2f, p =>
        {
            Place(driftwood, beach, p, sea, Range(random, 0.55f, 0.95f), random, sink: 0.25f, tilt: 4f);
            return true;
        }, placed, 14f);
        Scatter(random, area, 900, 18, p => Band(p, sea, 0.05f, 0.8f), p =>
        {
            Place(shell, beach, p, sea, Range(random, 1.6f, 2.4f), random, sink: 0.01f, tilt: 10f);
            return true;
        }, placed, 4f);
        Debug.Log($"IslandDresser: {counted} driftwood logs and shells.");

        // Undergrowth: mostly around the palms, some on the grassy slopes.
        Transform plants = Group(root, "Undergrowth");
        List<Vector3> palms = PalmPositions();
        int plantCount = 0;
        foreach (Vector3 palm in palms)
        {
            int n = random.Next(1, 4);
            for (int i = 0; i < n; i++)
            {
                Vector3 q = palm + Flat(random, 1.2f, 4f);
                if (Height(q, sea) < sea + 0.8f || Blocked(placed, q, 1f))
                    continue;
                List<Piece> kind = random.NextDouble() < 0.6 ? ferns : calatheas;
                Place(kind[random.Next(kind.Count)], plants, q, sea, Range(random, 1.4f, 2.6f), random, sink: 0.02f, tilt: 6f);
                plantCount++;
            }
        }
        plantCount += Scatter(random, area, 1500, 40, p => Height(p, sea) > sea + 2.5f && Slope(terrain, p) < 0.45f, p =>
        {
            int n = random.Next(2, 5);
            for (int i = 0; i < n; i++)
            {
                Vector3 q = p + Flat(random, 0.4f, 2.5f);
                double roll = random.NextDouble();
                List<Piece> kind = roll < 0.5 ? ferns : roll < 0.8 ? calatheas : shrubs;
                float scale = kind == shrubs ? Range(random, 1.1f, 1.8f) : Range(random, 1.4f, 2.6f);
                Place(kind[random.Next(kind.Count)], plants, q, sea, scale, random, sink: 0.03f, tilt: 6f);
            }
            return true;
        }, placed, 6f);
        Scatter(random, area, 800, 5, p => Height(p, sea) > sea + 3f && Slope(terrain, p) < 0.35f, p =>
        {
            Place(roots, plants, p, sea, Range(random, 0.6f, 1f), random, sink: 0.35f, tilt: 3f);
            return true;
        }, placed, 20f);
        Debug.Log($"IslandDresser: about {plantCount} plant clusters around {palms.Count} palms.");

        // Sunil's camp: barrels and a lantern that lights up after dark.
        if (camp != Vector3.zero)
        {
            Transform campGroup = Group(root, "Sunil's Camp");
            Vector3 toSea = SeaDirection(camp, sea);
            Vector3 side = Vector3.Cross(Vector3.up, toSea).normalized;
            Place(barrel, campGroup, camp - toSea * 2.2f + side * 1.6f, sea, 1f, random, sink: 0.02f, tilt: 2f);
            Place(barrel, campGroup, camp - toSea * 2.6f + side * 2.3f, sea, 0.95f, random, sink: 0.02f, tilt: 2f);
            GameObject lamp = Place(lantern, campGroup, camp - toSea * 1.2f - side * 1.4f, sea, 1.6f, random, sink: 0f, tilt: 0f);
            var lightObject = new GameObject("Lantern Light");
            lightObject.transform.SetParent(lamp.transform, false);
            lightObject.transform.localPosition = new Vector3(0f, lantern.Height * 0.55f, 0f);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.72f, 0.4f);
            light.range = 9f;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            lightObject.AddComponent<NightLight>();
        }

        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveScene(root.scene);
        Debug.Log("IslandDresser: done.");
    }

    // ---------- Pieces ----------

    private static Piece Make(string model, System.Func<string, bool> keep, Collide collide, string suffix = "")
    {
        string path = $"{ModelFolder}/{model}/{model}_1k.gltf";
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (source == null)
        {
            Debug.LogWarning("IslandDresser: missing " + path);
            return null;
        }

        string name = model + suffix;
        var clone = Object.Instantiate(source);
        clone.name = name;
        if (keep != null)
        {
            foreach (Transform child in clone.GetComponentsInChildren<Transform>(true).ToArray())
            {
                if (child == clone.transform || child == null)
                    continue;
                if (child.GetComponent<Renderer>() != null && !keep(child.name))
                    Object.DestroyImmediate(child.gameObject);
            }
        }

        // Re-centre so the pivot sits at the middle of the base.
        Bounds bounds = WorldBounds(clone);
        var root = new GameObject(name);
        root.transform.position = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        clone.transform.SetParent(root.transform, true);
        root.transform.position = Vector3.zero;

        foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            if (collide == Collide.Mesh && r.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
                r.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        }

        if (!AssetDatabase.IsValidFolder(PrefabFolder))
            AssetDatabase.CreateFolder(ModelFolder, "Prefabs");
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabFolder}/{name}.prefab");
        Object.DestroyImmediate(root);
        return new Piece { Prefab = prefab, Height = bounds.size.y };
    }

    private static List<Piece> Variants(string model, string[] letters)
    {
        var list = new List<Piece>();
        foreach (string letter in letters)
        {
            string tag = "_" + letter;
            Piece piece = Make(model, n => n.EndsWith(tag), Collide.None, tag);
            if (piece != null)
                list.Add(piece);
        }
        return list;
    }

    private static GameObject Place(Piece piece, Transform parent, Vector3 at, float sea, float scale,
        System.Random random, float sink, float tilt)
    {
        if (piece == null)
            return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(piece.Prefab, parent);
        float ground = Height(at, sea);
        go.transform.position = new Vector3(at.x, ground - piece.Height * scale * sink, at.z);
        go.transform.rotation = Quaternion.Euler(Range(random, -tilt, tilt), (float)random.NextDouble() * 360f, Range(random, -tilt, tilt));
        go.transform.localScale = Vector3.one * scale;
        go.isStatic = true;
        return go;
    }

    // ---------- Scattering ----------

    /// <summary>Tries random points until <paramref name="count"/> have been accepted.</summary>
    private static int Scatter(System.Random random, Bounds area, int tries, int count, System.Func<Vector3, bool> valid,
        System.Func<Vector3, bool> spawn, List<(Vector3 p, float r)> placed, float spacing)
    {
        int made = 0;
        for (int i = 0; i < tries && made < count; i++)
        {
            var p = new Vector3(Range(random, area.min.x, area.max.x), 0f, Range(random, area.min.z, area.max.z));
            if (!valid(p) || Blocked(placed, p, spacing))
                continue;
            if (spawn(p))
            {
                placed.Add((p, spacing * 0.5f));
                made++;
            }
        }
        return made;
    }

    private static bool Blocked(List<(Vector3 p, float r)> placed, Vector3 p, float spacing)
    {
        foreach ((Vector3 q, float r) in placed)
        {
            float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(q.x, q.z));
            if (d < Mathf.Max(r, spacing * 0.5f))
                return true;
        }
        return false;
    }

    private static bool Band(Vector3 p, float sea, float below, float above)
    {
        float h = Height(p, sea);
        return h > sea + below && h < sea + above;
    }

    private static Vector3 Flat(System.Random random, float min, float max)
    {
        float a = (float)random.NextDouble() * Mathf.PI * 2f;
        float r = Range(random, min, max);
        return new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
    }

    private static float Range(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);

    // ---------- The level ----------

    private static float Height(Vector3 p, float fallback) => CoconutTreePlacer.GroundHeight(p, fallback);

    private static float Slope(Terrain terrain, Vector3 p)
    {
        Vector3 local = p - terrain.transform.position;
        Vector3 size = terrain.terrainData.size;
        Vector3 n = terrain.terrainData.GetInterpolatedNormal(local.x / size.x, local.z / size.z);
        return Mathf.Sqrt(Mathf.Max(0f, 1f - n.y * n.y)) / Mathf.Max(n.y, 0.01f);
    }

    private static Bounds TerrainBounds(Terrain terrain)
    {
        Vector3 size = terrain.terrainData.size;
        var b = new Bounds(terrain.transform.position + size * 0.5f, size);
        foreach (Terrain t in Terrain.activeTerrains)
            b.Encapsulate(new Bounds(t.transform.position + t.terrainData.size * 0.5f, t.terrainData.size));
        return b;
    }

    private static float SeaLevel()
    {
        foreach (WaterVolume water in Object.FindObjectsByType<WaterVolume>(FindObjectsSortMode.None))
        {
            if (WaterVolume.TryGetSurface(water.transform.position, out float surface))
                return surface;
            return water.transform.position.y;
        }
        return float.NegativeInfinity;
    }

    private static Vector3 SeaDirection(Vector3 from, float sea)
    {
        Vector3 best = Vector3.forward;
        float lowest = float.MaxValue;
        for (int i = 0; i < 16; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward;
            float h = Height(from + dir * 25f, sea);
            if (h < lowest)
            {
                lowest = h;
                best = dir;
            }
        }
        return best;
    }

    private static Transform Group(GameObject root, string name)
    {
        var go = new GameObject(name) { isStatic = true };
        go.transform.SetParent(root.transform, false);
        return go.transform;
    }

    private static List<Vector3> PalmPositions()
    {
        var list = new List<Vector3>();
        GameObject trees = GameObject.Find("CoconutTrees");
        if (trees != null)
            foreach (Transform t in trees.transform)
                list.Add(t.position);
        return list;
    }

    private static Vector3 QuestSpot(string name)
    {
        GameObject quest = GameObject.Find("RadioQuest");
        Transform t = quest != null ? quest.transform.Find(name) : null;
        return t != null ? t.position : Vector3.zero;
    }

    private static IEnumerable<Vector3> QuestSpots()
    {
        GameObject quest = GameObject.Find("RadioQuest");
        if (quest == null)
            yield break;
        foreach (Transform t in quest.transform)
            yield return t.position;
    }

    private static Bounds WorldBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers)
            b.Encapsulate(r.bounds);
        return b;
    }
}
