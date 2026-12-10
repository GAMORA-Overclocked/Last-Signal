using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Puts a rusted lattice radio mast on the antenna hill, inside the ravine. Sunil's aerial lies
/// in the grass at its foot, with a note beside it. At night, once the radio has power, the
/// player winches the aerial back up (RadioMast). The lattice is merged into one mesh, so
/// it costs a single draw call.
/// Safe to run again: it rebuilds RadioQuest/Radio Mast each time.
/// </summary>
public static class RadioMastSetup
{
    private const string Mats = "Assets/Environment/Quest/";
    private const float Height = 15f;
    private const float BaseHalf = 1.6f;
    private const float TopHalf = 0.35f;
    private const float Level = 1.5f;

    [MenuItem("Tools/Last Signal/Raise Radio Mast")]
    private static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("RadioMastSetup: stop Play mode first.");
            return;
        }
        Terrain terrain = Terrain.activeTerrain;
        GameObject quest = GameObject.Find("RadioQuest");
        Transform antenna = quest != null ? quest.transform.Find("Crate_Antenna") : null;
        Transform camp = quest != null ? quest.transform.Find("Camp") : null;
        Ravine ravine = quest != null ? quest.GetComponentInChildren<Ravine>() : null;
        if (terrain == null || antenna == null || camp == null || ravine == null)
        {
            Debug.LogWarning("RadioMastSetup: open Level_01 and run Build Bridge Crossing first.");
            return;
        }

        var so = new SerializedObject(ravine);
        Vector3 centre = so.FindProperty("centre").vector3Value;
        float baseRadius = so.FindProperty("baseRadius").floatValue;
        float halfWidth = so.FindProperty("halfWidth").floatValue;

        Transform old = quest.transform.Find("Radio Mast");
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        // ---- A level spot on the hilltop, clear of the crate, the telephone and the bridge ----
        var avoid = new List<(Vector3 p, float r)> { (antenna.position, 5f) };
        Transform phone = quest.transform.Find("Left Behind/Lookout Telephone");
        if (phone != null) avoid.Add((phone.position, 4.5f));
        Transform note = quest.transform.Find("Story/Note - Hill");
        if (note != null) avoid.Add((note.position, 3.5f));
        Transform bridge = quest.transform.Find("Bridge Crossing/Footbridge");
        if (bridge != null)
        {
            Bounds bb = new Bounds(bridge.position, Vector3.zero);
            foreach (Renderer r in bridge.GetComponentsInChildren<Renderer>())
                bb.Encapsulate(r.bounds);
            avoid.Add((bb.center, Mathf.Max(bb.extents.x, bb.extents.z) + 3f));
        }

        Vector3 best = Vector3.zero;
        float bestScore = float.MinValue, bestRange = 0f;
        for (float d = 0f; d <= baseRadius; d += 1f)
            for (int i = 0; i < 48; i++)
            {
                float a = i * Mathf.PI * 2f / 48f;
                Vector3 p = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * d;
                // Keep the whole base and the fallen aerial well inside the ravine's edge.
                if (d > Ravine.Radius(baseRadius, a) - halfWidth - BaseHalf - 3.5f)
                    continue;
                if (avoid.Any(x => Flat(p - x.p).magnitude < x.r + BaseHalf))
                    continue;
                float[] corners = Corners(p).Select(c => Ground(terrain, c)).ToArray();
                float range = corners.Max() - corners.Min();
                float score = -range * 3f + Ground(terrain, p) * 0.15f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                    bestRange = range;
                }
            }
        if (bestScore == float.MinValue)
        {
            Debug.LogWarning("RadioMastSetup: no clear spot on the hilltop for the mast. Nothing changed.");
            return;
        }
        float baseY = Corners(best).Min(c => Ground(terrain, c)) - 0.25f;
        best.y = baseY;

        // ---- Materials ----
        Material rust = Mat("RustedSteel", new Color(0.36f, 0.19f, 0.11f), 0.55f, 0.22f, Color.black);
        Material steel = Mat("AerialSteel", new Color(0.55f, 0.56f, 0.55f), 0.8f, 0.45f, Color.black);
        Material lamp = Mat("MastLamp", new Color(0.5f, 0.05f, 0.03f), 0f, 0.6f, new Color(4f, 0.25f, 0.15f));
        Material concrete = Mat("MastFooting", new Color(0.5f, 0.49f, 0.46f), 0f, 0.1f, Color.black);

        // ---- The mast ----
        var root = new GameObject("Radio Mast");
        root.transform.SetParent(quest.transform, false);
        Undo.RegisterCreatedObjectUndo(root, "Raise Radio Mast");
        Vector3 toCamp = Flat(camp.position - best).normalized;
        root.transform.SetPositionAndRotation(best, Quaternion.LookRotation(toCamp));

        var lattice = new GameObject("Lattice");
        lattice.transform.SetParent(root.transform, false);
        Mesh mesh = LatticeMesh();
        string meshPath = Mats + "RadioMastLattice.asset";
        AssetDatabase.DeleteAsset(meshPath);
        AssetDatabase.CreateAsset(mesh, meshPath);
        lattice.AddComponent<MeshFilter>().sharedMesh = mesh;
        lattice.AddComponent<MeshRenderer>().sharedMaterial = rust;
        lattice.AddComponent<MeshCollider>().sharedMesh = mesh;

        // Concrete footings under each leg, sunk into the slope.
        foreach (Vector3 c in Corners(Vector3.zero))
        {
            var foot = GameObject.CreatePrimitive(PrimitiveType.Cube);
            foot.name = "Footing";
            foot.transform.SetParent(root.transform, false);
            float ground = Ground(terrain, root.transform.TransformPoint(c)) - baseY;
            // From a little under the ground to a hand's breadth above it.
            foot.transform.localPosition = new Vector3(c.x, ground - 0.025f, c.z);
            foot.transform.localScale = new Vector3(0.55f, 0.55f, 0.55f);
            foot.GetComponent<Renderer>().sharedMaterial = concrete;
            Object.DestroyImmediate(foot.GetComponent<Collider>());
        }

        // The fallen aerial: a pole with two cross arms. Its pivot is the foot of the pole.
        var aerial = new GameObject("Aerial").transform;
        aerial.SetParent(root.transform, false);
        Part(aerial, PrimitiveType.Cylinder, "Pole", new Vector3(0f, 1.8f, 0f), Vector3.zero, new Vector3(0.07f, 1.8f, 0.07f), steel);
        Part(aerial, PrimitiveType.Cylinder, "Arm Low", new Vector3(0f, 2.6f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.04f, 0.9f, 0.04f), steel);
        Part(aerial, PrimitiveType.Cylinder, "Arm High", new Vector3(0f, 3.3f, 0f), new Vector3(90f, 0f, 0f), new Vector3(0.04f, 0.7f, 0.04f), steel);
        Vector3 fallenAt = new Vector3(BaseHalf + 1.1f, 0f, -0.8f);
        float fallenGround = Ground(terrain, root.transform.TransformPoint(fallenAt)) - baseY;
        aerial.localPosition = new Vector3(fallenAt.x, fallenGround + 0.12f, fallenAt.z);
        aerial.localRotation = Quaternion.Euler(0f, 20f, -86f);

        // The warning lamp at the top, dark until the aerial is up.
        var lampRoot = new GameObject("Lamp").transform;
        lampRoot.SetParent(root.transform, false);
        lampRoot.localPosition = new Vector3(TopHalf, Height + 0.15f, TopHalf);
        Renderer bulb = Part(lampRoot, PrimitiveType.Sphere, "Bulb", Vector3.zero, Vector3.zero, Vector3.one * 0.28f, lamp);
        var light = lampRoot.gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.15f, 0.08f);
        light.range = 30f;
        light.intensity = 6f;
        light.shadows = LightShadows.None;

        var mast = root.AddComponent<RadioMast>();
        mast.Configure(aerial, new Vector3(0f, Height + 0.3f, 0f), Vector3.zero, light, bulb);
        var mso = new SerializedObject(mast);
        mso.FindProperty("range").floatValue = 5.5f; // From the centre: covers the legs and the fallen aerial.
        mso.ApplyModifiedPropertiesWithoutUndo();

        // ---- Sunil's note by the aerial ----
        string noteReport = "";
        Transform story = quest.transform.Find("Story");
        Transform oldNote = story != null ? story.Find("Note - Mast") : null;
        if (oldNote != null)
            Undo.DestroyObjectImmediate(oldNote.gameObject);
        if (note != null && story != null)
        {
            GameObject copy = Object.Instantiate(note.gameObject, story);
            copy.name = "Note - Mast";
            Undo.RegisterCreatedObjectUndo(copy, "Raise Radio Mast");
            Vector3 at = root.transform.TransformPoint(fallenAt + new Vector3(0.9f, 0f, 1.6f));
            at.y = Ground(terrain, at) + 0.02f;
            copy.transform.position = at;
            var page = copy.GetComponent<JournalPage>();
            if (page != null)
            {
                var pso = new SerializedObject(page);
                pso.FindProperty("date").stringValue = "Day 31";
                pso.FindProperty("body").stringValue =
                    "The mast was here long before me. Rusted the colour of a king coconut husk, but it stands.\n\n" +
                    "I hung my aerial from the top. From up there the set reaches the shipping lanes. From the beach it reaches nothing.\n\n" +
                    "If the wind brings it down again, winch it back up before you call. Without it you are only talking to yourself.";
                pso.FindProperty("afterReading").stringValue = "";
                pso.ApplyModifiedPropertiesWithoutUndo();
                noteReport = " Note beside it.";
            }
        }

        // ---- Clear trees and plants from the foot of the mast ----
        TerrainData data = terrain.terrainData;
        Undo.RegisterCompleteObjectUndo(data, "Raise Radio Mast");
        Vector3 origin = terrain.transform.position, size = data.size;
        var trees = data.treeInstances.ToList();
        int before = trees.Count;
        trees.RemoveAll(t => Flat(origin + Vector3.Scale(t.position, size) - best).magnitude < BaseHalf + 4.5f);
        data.SetTreeInstances(trees.ToArray(), true);
        int w = data.detailWidth, h = data.detailHeight;
        for (int layer = 0; layer < data.detailPrototypes.Length; layer++)
        {
            int[,] map = data.GetDetailLayer(0, 0, w, h, layer);
            for (int z = 0; z < h; z++)
                for (int x = 0; x < w; x++)
                {
                    Vector3 p = origin + new Vector3((x + 0.5f) / w * size.x, 0f, (z + 0.5f) / h * size.z);
                    if (map[z, x] != 0 && Flat(p - best).magnitude < BaseHalf + 1.5f)
                        map[z, x] = 0;
                }
            data.SetDetailLayer(0, 0, layer, map);
        }

        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(quest.scene);
        EditorSceneManager.SaveScene(quest.scene);

        float fromCamp = Flat(best - camp.position).magnitude;
        Debug.Log($"RadioMastSetup: {Height:0} m mast at ({best.x:0}, {best.z:0}), {Flat(best - antenna.position).magnitude:0.0} m from the antenna crate, " +
                  $"{fromCamp:0} m from camp; ground varies {bestRange:0.00} m under the legs. {mesh.vertexCount} vertices in one mesh. " +
                  $"Removed {before - trees.Count} trees.{noteReport}");
    }

    // ---------- the lattice ----------

    private static IEnumerable<Vector3> Corners(Vector3 p) => new[]
    {
        p + new Vector3(BaseHalf, 0f, BaseHalf), p + new Vector3(-BaseHalf, 0f, BaseHalf),
        p + new Vector3(-BaseHalf, 0f, -BaseHalf), p + new Vector3(BaseHalf, 0f, -BaseHalf),
    };

    private static Mesh LatticeMesh()
    {
        Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        var parts = new List<CombineInstance>();
        void Strut(Vector3 a, Vector3 b, float thick)
        {
            Vector3 mid = (a + b) * 0.5f;
            Vector3 dir = b - a;
            Matrix4x4 m = Matrix4x4.TRS(mid, Quaternion.LookRotation(dir.normalized, Mathf.Abs(dir.normalized.y) > 0.95f ? Vector3.forward : Vector3.up),
                new Vector3(thick, thick, dir.magnitude + thick));
            parts.Add(new CombineInstance { mesh = cube, transform = m });
        }

        int levels = Mathf.RoundToInt(Height / Level);
        Vector3[] Ring(int i)
        {
            float y = i * Level;
            float half = Mathf.Lerp(BaseHalf, TopHalf, y / Height);
            // A slight lean and wobble: old steel, not a fresh build.
            float sag = Mathf.Sin(i * 1.7f) * 0.015f;
            return new[]
            {
                new Vector3(half + sag, y, half), new Vector3(-half, y, half + sag),
                new Vector3(-half - sag, y, -half), new Vector3(half, y, -half - sag),
            };
        }

        for (int i = 0; i < levels; i++)
        {
            Vector3[] low = Ring(i), high = Ring(i + 1);
            for (int c = 0; c < 4; c++)
            {
                int n = (c + 1) % 4;
                Strut(low[c], high[c], 0.11f);           // leg
                Strut(high[c], high[n], 0.06f);          // horizontal
                // Cross braces, with the odd one missing where it has rusted through.
                if ((i * 4 + c) % 11 != 5)
                    Strut(low[c], high[n], 0.045f);
                if ((i * 4 + c) % 13 != 7)
                    Strut(low[n], high[c], 0.045f);
            }
        }
        // A small platform and a stub pole at the top.
        Vector3[] top = Ring(levels);
        Strut(top[0], top[2], 0.06f);
        Strut(top[1], top[3], 0.06f);
        Strut(new Vector3(0f, levels * Level, 0f), new Vector3(0f, levels * Level + 0.3f, 0f), 0.09f);

        var mesh = new Mesh { name = "RadioMastLattice", indexFormat = IndexFormat.UInt32 };
        mesh.CombineMeshes(parts.ToArray(), true, true);
        mesh.RecalculateBounds();
        return mesh;
    }

    // ---------- helpers ----------

    private static Renderer Part(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 euler, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = scale;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = type == PrimitiveType.Sphere ? ShadowCastingMode.Off : ShadowCastingMode.On;
        return r;
    }

    private static Material Mat(string name, Color color, float metallic, float smoothness, Color emission)
    {
        string path = Mats + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);
        if (emission.maxColorComponent > 0f)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static float Ground(Terrain terrain, Vector3 p) => terrain.SampleHeight(p) + terrain.transform.position.y;

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
