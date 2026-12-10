using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Step 8, diving for the last part. Sinks Sunil's little boat about six metres down off the
/// shore, with the amp filter's crate beside it in a cloud of glowing plankton. An orange float
/// marks the spot from the beach, its rope running down to the wreck. The message in a bottle
/// drifts by the float and now points down; the camp note says so too. Sunil's sealed tin, with
/// a photograph of Amaya, lies on the sand for anyone who looks around. Safe to run again.
/// </summary>
public static class DiveSetup
{
    private const string Folder = "Assets/Environment/Quest/";
    private const float Depth = 6f;

    [MenuItem("Tools/Last Signal/Sink The Amp Filter (dive, float, tin)")]
    private static void SetUp()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("DiveSetup: stop Play mode first.");
            return;
        }
        GameObject quest = GameObject.Find("RadioQuest");
        GameObject ocean = GameObject.Find("Ocean");
        Terrain terrain = Terrain.activeTerrain;
        Transform crate = quest != null ? quest.transform.Find("Crate_AmpFilter") : null;
        if (crate == null || ocean == null || terrain == null)
        {
            Debug.LogWarning("DiveSetup: needs the amp filter crate, the ocean and the terrain.");
            return;
        }
        float sea = ocean.transform.position.y;

        // Start from where the crate was first set down, so running again doesn't wander.
        GameObject oldBoat = GameObject.Find("Sunken Boat");
        Vector3 near = oldBoat != null ? oldBoat.transform.position : crate.position;
        if (!FindSpot(terrain, sea, near, out Vector3 spot, out float shore))
        {
            Debug.LogWarning($"DiveSetup: found no sand about six metres down near the shore. {Survey(terrain, sea, near)}");
            return;
        }

        foreach (string old in new[] { "Sunken Boat", "Orange Float", "Floating Bottle" })
        {
            GameObject go = GameObject.Find(old);
            if (go != null)
            {
                // Keep the bottle and the crate: they are moved, not rebuilt.
                foreach (JournalPage page in go.GetComponentsInChildren<JournalPage>(true))
                    page.transform.SetParent(crate, true);
                if (crate.IsChildOf(go.transform))
                    crate.SetParent(quest.transform, true);
                Undo.DestroyObjectImmediate(go);
            }
        }

        Material wood = Load("OruwaWood", new Color(0.36f, 0.27f, 0.19f), 0.25f);
        Material paint = Load("OruwaPaint", new Color(0.12f, 0.33f, 0.42f), 0.3f);
        Material buoyPaint = Load("Buoy", new Color(1f, 0.42f, 0.08f), 0.5f, new Color(0.25f, 0.08f, 0f));
        Material white = Load("BuoyBand", new Color(0.9f, 0.88f, 0.82f), 0.4f);
        Material rope = Load("Rope", new Color(0.62f, 0.55f, 0.42f), 0.1f);
        Material tin = Load("Tin", new Color(0.32f, 0.42f, 0.5f), 0.55f, metallic: 0.6f);

        // ---- The boat on the bottom ----
        var boat = new GameObject("Sunken Boat");
        Undo.RegisterCreatedObjectUndo(boat, "Sink The Amp Filter");
        boat.transform.SetParent(quest.transform, false);
        boat.transform.position = spot;
        boat.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        var hull = new GameObject("Hull");
        hull.transform.SetParent(boat.transform, false);
        hull.transform.localPosition = new Vector3(0f, 0.15f, 0f);
        hull.transform.localRotation = Quaternion.Euler(0f, 0f, 22f); // Settled on its side.
        Part(hull.transform, "Shell", PrimitiveType.Capsule, Vector3.zero, new Vector3(90f, 0f, 0f), new Vector3(1.05f, 2.2f, 0.72f), wood, true);
        Part(hull.transform, "Strake", PrimitiveType.Capsule, new Vector3(0f, 0.25f, 0f), new Vector3(90f, 0f, 0f), new Vector3(1.08f, 2.1f, 0.14f), paint);
        Part(hull.transform, "Thwart Fore", PrimitiveType.Cube, new Vector3(0f, 0.36f, 0.9f), Vector3.zero, new Vector3(0.95f, 0.06f, 0.26f), wood);
        Part(hull.transform, "Thwart Aft", PrimitiveType.Cube, new Vector3(0f, 0.36f, -0.8f), Vector3.zero, new Vector3(0.9f, 0.06f, 0.26f), wood);
        Part(boat.transform, "Broken Mast", PrimitiveType.Cylinder, new Vector3(-1.1f, 0.12f, 0.4f), new Vector3(86f, 35f, 0f), new Vector3(0.09f, 1.5f, 0.09f), wood);

        // ---- The crate with the amp filter, spilled beside it ----
        Undo.RecordObject(crate, "Sink The Amp Filter");
        foreach (FloatingObject f in crate.GetComponents<FloatingObject>())
            Undo.DestroyObjectImmediate(f);
        Vector3 crateSpot = boat.transform.TransformPoint(new Vector3(1.3f, 0f, 0.5f));
        crate.position = new Vector3(crateSpot.x, Ground(terrain, crateSpot) - 0.05f, crateSpot.z);
        crate.rotation = boat.transform.rotation * Quaternion.Euler(6f, 30f, -8f);
        Transform item = crate.Cast<Transform>().FirstOrDefault(t => t.GetComponent<QuestItem>() != null);
        if (item != null && item.GetComponent<PlanktonGlow>() == null)
            Undo.AddComponent<PlanktonGlow>(item.gameObject);

        // ---- The orange float above, with its rope down to the bow ----
        var buoy = new GameObject("Orange Float");
        Undo.RegisterCreatedObjectUndo(buoy, "Sink The Amp Filter");
        buoy.transform.SetParent(quest.transform, false);
        Vector3 bow = boat.transform.TransformPoint(new Vector3(0f, 0.5f, 2.1f));
        buoy.transform.position = new Vector3(bow.x + 0.6f, sea + 0.05f, bow.z + 0.4f);
        Part(buoy.transform, "Ball", PrimitiveType.Sphere, Vector3.zero, Vector3.zero, new Vector3(0.6f, 0.55f, 0.6f), buoyPaint);
        Part(buoy.transform, "Band", PrimitiveType.Cylinder, Vector3.zero, Vector3.zero, new Vector3(0.62f, 0.04f, 0.62f), white);
        Part(buoy.transform, "Pole", PrimitiveType.Cylinder, new Vector3(0f, 0.55f, 0f), Vector3.zero, new Vector3(0.04f, 0.3f, 0.04f), white);
        Part(buoy.transform, "Flag", PrimitiveType.Cube, new Vector3(0.12f, 0.75f, 0f), Vector3.zero, new Vector3(0.22f, 0.14f, 0.01f), buoyPaint);
        buoy.AddComponent<FloatingObject>();
        var ropeObject = new GameObject("Rope");
        ropeObject.transform.SetParent(buoy.transform, false);
        var line = ropeObject.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.widthMultiplier = 0.025f;
        line.sharedMaterial = rope;
        const int points = 12;
        line.positionCount = points;
        Vector3 top = new Vector3(0f, -0.25f, 0f);
        Vector3 bottom = buoy.transform.InverseTransformPoint(bow);
        for (int i = 0; i < points; i++)
        {
            float t = i / (points - 1f);
            Vector3 p = Vector3.Lerp(top, bottom, t);
            p.x += Mathf.Sin(t * Mathf.PI) * 0.35f; // A lazy curve in the current.
            line.SetPosition(i, p);
        }

        // ---- The message in a bottle, drifting by the float ----
        JournalPage bottle = crate.GetComponentsInChildren<JournalPage>(true).FirstOrDefault(p => p.name == "Message In A Bottle")
            ?? Object.FindObjectsByType<JournalPage>(FindObjectsInactive.Include).FirstOrDefault(p => p.name == "Message In A Bottle");
        string bottleNote = "No message in a bottle.";
        if (bottle != null)
        {
            var drift = new GameObject("Floating Bottle");
            Undo.RegisterCreatedObjectUndo(drift, "Sink The Amp Filter");
            drift.transform.SetParent(quest.transform, false);
            drift.transform.position = buoy.transform.position + new Vector3(1.8f, -0.02f, -1.2f);
            Undo.SetTransformParent(bottle.transform, drift.transform, "Sink The Amp Filter");
            bottle.transform.localPosition = Vector3.zero;
            drift.AddComponent<FloatingObject>();
            bottleNote = AddLine(bottle, "The amp filter went down with my boat",
                "P.S. The amp filter went down with my boat, right under the orange float. Fill your lungs and follow the rope down.");
        }

        // ---- Sunil's tin, on the sand ----
        var box = new GameObject("Sunil's Tin");
        Undo.RegisterCreatedObjectUndo(box, "Sink The Amp Filter");
        box.transform.SetParent(boat.transform, false);
        Vector3 tinSpot = boat.transform.TransformPoint(new Vector3(-1.4f, 0f, -1.5f));
        box.transform.position = new Vector3(tinSpot.x, Ground(terrain, tinSpot) + 0.05f, tinSpot.z);
        box.transform.rotation = boat.transform.rotation * Quaternion.Euler(4f, 63f, 3f);
        Part(box.transform, "Box", PrimitiveType.Cube, Vector3.zero, Vector3.zero, new Vector3(0.26f, 0.1f, 0.18f), tin);
        Part(box.transform, "Lid", PrimitiveType.Cube, new Vector3(0f, 0.055f, 0f), Vector3.zero, new Vector3(0.27f, 0.02f, 0.19f), tin);
        var tinBox = box.AddComponent<SunilsTin>();
        var so = new SerializedObject(tinBox);
        so.FindProperty("range").floatValue = 2.6f;
        so.ApplyModifiedPropertiesWithoutUndo();

        // ---- The camp note now sends you diving ----
        string campNote = CampNote();

        EditorSceneManager.MarkSceneDirty(quest.scene);
        EditorSceneManager.SaveScene(quest.scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"DiveSetup: boat {sea - spot.y:0.0} m down, {shore:0} m from the shore, {Vector3.Distance(spot, near):0} m from the old crate. {bottleNote} {campNote}");
    }

    // Flat sand about six metres down, a short swim from the beach, nearest to `near`.
    private static bool FindSpot(Terrain terrain, float sea, Vector3 near, out Vector3 best, out float bestShore)
    {
        best = Vector3.zero;
        bestShore = 0f;
        float bestScore = float.MaxValue;
        for (float x = -160f; x <= 160f; x += 3f)
            for (float z = -160f; z <= 160f; z += 3f)
            {
                Vector3 p = near + new Vector3(x, 0f, z);
                float ground = Ground(terrain, p);
                float depth = sea - ground;
                if (depth < Depth - 1.2f || depth > Depth + 1.2f || Up(terrain, p) < 0.93f)
                    continue;
                float shore = Shore(terrain, sea, p);
                if (shore < 14f || shore > 80f)
                    continue;
                float score = new Vector2(x, z).magnitude * 0.5f + shore * 2f + Mathf.Abs(depth - Depth) * 8f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = new Vector3(p.x, ground, p.z);
                    bestShore = shore;
                }
            }
        return bestScore < float.MaxValue;
    }

    // What the seabed looks like round here, for when no spot fits.
    private static string Survey(Terrain terrain, float sea, Vector3 near)
    {
        var bands = new int[12];
        int inBand = 0, flat = 0;
        float deepest = 0f;
        for (float x = -160f; x <= 160f; x += 4f)
            for (float z = -160f; z <= 160f; z += 4f)
            {
                Vector3 p = near + new Vector3(x, 0f, z);
                float depth = sea - Ground(terrain, p);
                deepest = Mathf.Max(deepest, depth);
                if (depth > 0f)
                    bands[Mathf.Min(11, (int)depth)]++;
                if (Mathf.Abs(depth - Depth) < 1.2f)
                {
                    inBand++;
                    if (Up(terrain, p) >= 0.93f)
                        flat++;
                }
            }
        return $"Deepest {deepest:0.0} m; by metre {string.Join(",", bands)}; in band {inBand}, flat {flat}; near {near}, sea {sea}.";
    }

    private static float Shore(Terrain terrain, float sea, Vector3 p)
    {
        float nearest = float.MaxValue;
        for (int i = 0; i < 16; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward;
            for (float d = 3f; d <= 90f; d += 3f)
                if (Ground(terrain, p + dir * d) > sea + 0.3f)
                {
                    nearest = Mathf.Min(nearest, d);
                    break;
                }
        }
        return nearest;
    }

    private static string CampNote()
    {
        JournalPage note = Object.FindObjectsByType<JournalPage>(FindObjectsInactive.Include).FirstOrDefault(p => p.name == "Note - Camp");
        if (note == null)
            return "No camp note.";
        var so = new SerializedObject(note);
        SerializedProperty body = so.FindProperty("body");
        body.stringValue = body.stringValue.Replace("and the tide stole the crate with the amp filter.",
            "and the amp filter went down with my little boat off the reef. I tied my orange float to her.");
        so.FindProperty("afterReading").stringValue = "Find the army crate, the antenna on the hill, and Sunil's boat under the orange float.";
        so.ApplyModifiedProperties();
        return "Camp note points to the float.";
    }

    private static string AddLine(JournalPage page, string marker, string line)
    {
        var so = new SerializedObject(page);
        SerializedProperty body = so.FindProperty("body");
        if (body.stringValue.Contains(marker))
            return "Bottle already points down.";
        body.stringValue = body.stringValue.TrimEnd() + "\n\n" + line;
        so.ApplyModifiedProperties();
        return "Bottle now points down.";
    }

    private static GameObject Part(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 rotation,
        Vector3 scale, Material material, bool collide = false)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        if (!collide)
            Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localRotation = Quaternion.Euler(rotation);
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = material;
        return go;
    }

    private static Material Load(string name, Color colour, float smoothness, Color emission = default, float metallic = 0f)
    {
        string path = Folder + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            if (emission.maxColorComponent > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
            }
            AssetDatabase.CreateAsset(m, path);
        }
        return m;
    }

    private static float Ground(Terrain terrain, Vector3 p) => terrain.SampleHeight(p) + terrain.transform.position.y;

    private static float Up(Terrain terrain, Vector3 p)
    {
        Vector3 local = p - terrain.transform.position;
        Vector3 size = terrain.terrainData.size;
        return terrain.terrainData.GetInterpolatedNormal(Mathf.Clamp01(local.x / size.x), Mathf.Clamp01(local.z / size.z)).y;
    }
}
