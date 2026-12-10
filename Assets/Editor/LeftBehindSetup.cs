using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Puts the rest of the official asset pack to use, as things Sunil left behind:
/// - by the radio, a second crate as a table with his headphones on their holder and his
///   walkie-talkie (case, GPS, battery and short antenna) in its holder. Taking the walkie
///   switches on the GPS compass;
/// - at the hilltop lookout, his field telephone on a crate, with a coil of cable;
/// - at the Oruwa wreck, the hand radio, still catching a fisherman's broadcast;
/// (The footbridge used to be a jetty here; it now spans the ravine, see BridgeCrossing.)
/// Everything goes under RadioQuest/Left Behind, which is rebuilt when run again.
/// </summary>
public static class LeftBehindSetup
{
    private const string Objects = "Assets/Environment/Environment_Objects/";
    private const string Parts = Objects + "source/";
    private const string Mats = "Assets/Environment/Quest/";
    private static readonly Color Glow = new Color(1f, 0.8f, 0.45f);

    [MenuItem("Tools/Last Signal/Place Left-Behind Things (radio set)")]
    private static void Place()
    {
        GameObject quest = GameObject.Find("RadioQuest");
        GameObject ocean = GameObject.Find("Ocean");
        if (quest == null || ocean == null || Terrain.activeTerrain == null)
        {
            Debug.LogWarning("LeftBehindSetup: open Level_01 first.");
            return;
        }

        float sea = ocean.transform.position.y;
        Transform camp = quest.transform.Find("Camp");
        Transform antenna = quest.transform.Find("Crate_Antenna");
        Transform wreck = quest.transform.Find("Story/Oruwa Wreck");

        Transform old = quest.transform.Find("Left Behind");
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);
        var root = new GameObject("Left Behind").transform;
        root.SetParent(quest.transform, false);
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Place Left-Behind Things");

        var crate = Load("Crate");
        var body = Load("RadioBody");
        var metal = Load("RadioMetal");
        var battery = Load("RadioBattery");
        var wood = Load("OruwaWood");
        var cable = Load("PowerCable");

        string report = "";
        if (camp != null)
            report += RadioTable(root, camp, crate, body, metal, battery) + " ";
        if (antenna != null)
            report += Lookout(root, antenna, crate, body, cable) + " ";
        if (wreck != null)
            report += HandRadio(root, wreck, body) + " ";
        // The footbridge is no longer a jetty: Build Bridge Crossing puts it over the ravine.

        EditorSceneManager.MarkSceneDirty(quest.scene);
        EditorSceneManager.SaveScene(quest.scene);
        Debug.Log("LeftBehindSetup: " + report);
    }

    // ---------- the radio table ----------

    private static string RadioTable(Transform root, Transform camp, Material crate, Material body, Material metal, Material battery)
    {
        var table = new GameObject("Radio Table").transform;
        table.SetParent(root, false);
        table.position = Ground(camp.TransformPoint(new Vector3(-1.05f, 0f, 0.15f)));
        table.rotation = camp.rotation;

        GameObject box = RadioQuestSetup.Model(Objects + "wooden-crate-low-poly-pbr/source/Crate.fbx", table, "Crate", 0.7f, crate);
        RadioQuestSetup.AddBoxCollider(table.gameObject, box);
        float top = RadioQuestSetup.TopOf(box, table);

        GameObject holder = RadioQuestSetup.Model(Parts + "SM_HeadphonesHolder.fbx", table, "Headphones Holder", 0.22f, metal);
        holder.transform.localPosition += new Vector3(-0.18f, top, 0.12f);
        GameObject phones = RadioQuestSetup.Model(Parts + "SM_Headphones.fbx", table, "Headphones", 0.3f, body);
        phones.transform.localPosition += new Vector3(-0.12f, top, -0.12f);
        phones.transform.localRotation = Quaternion.Euler(0f, 25f, 0f);

        GameObject dock = RadioQuestSetup.Model(Parts + "SM_WailkieTalkieHolder.fbx", table, "Walkie Holder", 0.2f, metal);
        dock.transform.localPosition += new Vector3(0.17f, top, 0.05f);
        float dockTop = RadioQuestSetup.TopOf(dock, table);

        // The walkie-talkie is built from its parts, which are modelled to fit together.
        var walkie = new GameObject("Walkie-Talkie");
        walkie.transform.SetParent(table, false);
        walkie.transform.localPosition = new Vector3(0.17f, dockTop, 0.05f);
        var assembly = new GameObject("Model").transform;
        assembly.SetParent(walkie.transform, false);
        Part(assembly, "SM_WalkieTalkie_empty.fbx", body);
        Part(assembly, "SM_WalkieTalkie_GPS.fbx", metal);
        Part(assembly, "SM_WalkieTalkie_battery.fbx", battery);
        Part(assembly, "SM_WalkieTalkie_ShortAntenna.fbx", metal);
        Bounds b = RadioQuestSetup.LocalBounds(assembly.gameObject, walkie.transform);
        assembly.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);

        Light light = AddGlow(walkie.transform, new Vector3(0f, 0.3f, 0f), 1.6f, 0.5f);
        var pickup = walkie.AddComponent<Walkie>();
        var so = new SerializedObject(pickup);
        var hide = so.FindProperty("hideOnPickup");
        hide.arraySize = 1;
        hide.GetArrayElementAtIndex(0).objectReferenceValue = light.gameObject;
        so.ApplyModifiedPropertiesWithoutUndo();
        // The glow stays with the dock once the walkie is gone, so park it outside the walkie.
        light.transform.SetParent(table, true);
        return "Radio table with headphones and walkie-talkie set up.";
    }

    private static void Part(Transform parent, string file, Material material)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Parts + file);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            r.sharedMaterials = Enumerable.Repeat(material, r.sharedMaterials.Length).ToArray();
    }

    // ---------- the lookout ----------

    private static string Lookout(Transform root, Transform antenna, Material crate, Material body, Material cable)
    {
        var spot = new GameObject("Lookout Telephone").transform;
        spot.SetParent(root, false);
        spot.position = Ground(antenna.position + antenna.right * 1.8f + antenna.forward * 0.6f);
        spot.rotation = Quaternion.LookRotation(Flat(antenna.position - spot.position) + Vector3.forward * 0.001f);

        GameObject box = RadioQuestSetup.Model(Objects + "wooden-crate-low-poly-pbr/source/Crate.fbx", spot, "Crate", 0.6f, crate);
        RadioQuestSetup.AddBoxCollider(spot.gameObject, box);
        float top = RadioQuestSetup.TopOf(box, spot);
        GameObject phone = RadioQuestSetup.Model(Parts + "SM_Telephone.fbx", spot, "Field Telephone", 0.3f, body);
        phone.transform.localPosition += new Vector3(0f, top, 0f);
        GameObject coil = RadioQuestSetup.Model(Objects + "power_cable_vgyiea1aw_mid/Power_Cable_vgyiea1aw_Mid.fbx", spot, "Cable Coil", 0.6f, cable);
        coil.transform.localPosition += new Vector3(0.55f, 0f, 0.2f);

        AddGlow(spot, new Vector3(0f, top + 0.4f, 0f), 2f, 0.5f);
        // Trample the tall hilltop grass round the crates, so they can be seen.
        ClearGrass((spot.position + antenna.position) * 0.5f, 4.5f);
        Readable(spot.gameObject, "Listen to the field telephone", "Field telephone",
            "The handset is warm from the sun. Under the hiss there is a voice, very far away, reading numbers in Sinhala, " +
            "the way the coast radio reads the weather. Then a click, and only the sea.\n\n" +
            "Sunil ran the wire up here so he could listen above the noise of the surf. Whatever he heard, he heard it from this hill.",
            "", "Someone was listening from this hill.");
        return "Field telephone on the hilltop.";
    }

    internal static void ClearGrass(Vector3 centre, float radius)
    {
        Terrain terrain = Terrain.activeTerrain;
        TerrainData data = terrain.terrainData;
        if (data.detailPrototypes.Length == 0)
            return;
        Undo.RegisterCompleteObjectUndo(data, "Clear Grass");
        Vector3 local = centre - terrain.transform.position;
        float cellX = data.size.x / data.detailWidth, cellZ = data.size.z / data.detailHeight;
        int x0 = Mathf.Clamp(Mathf.FloorToInt((local.x - radius) / cellX), 0, data.detailWidth - 1);
        int z0 = Mathf.Clamp(Mathf.FloorToInt((local.z - radius) / cellZ), 0, data.detailHeight - 1);
        int w = Mathf.Min(Mathf.CeilToInt(radius * 2f / cellX) + 1, data.detailWidth - x0);
        int h = Mathf.Min(Mathf.CeilToInt(radius * 2f / cellZ) + 1, data.detailHeight - z0);
        for (int layer = 0; layer < data.detailPrototypes.Length; layer++)
        {
            int[,] map = data.GetDetailLayer(x0, z0, w, h, layer);
            for (int z = 0; z < h; z++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x0 + x + 0.5f) * cellX - local.x, dz = (z0 + z + 0.5f) * cellZ - local.z;
                    float d = Mathf.Sqrt(dx * dx + dz * dz) / radius;
                    if (d < 0.7f)
                        map[z, x] = 0;
                    else if (d < 1f)
                        map[z, x] = Mathf.Min(map[z, x], Mathf.RoundToInt(map[z, x] * (d - 0.7f) / 0.3f));
                }
            data.SetDetailLayer(x0, z0, layer, map);
        }
        EditorUtility.SetDirty(data);
    }

    // ---------- the hand radio at the wreck ----------

    private static string HandRadio(Transform root, Transform wreck, Material body)
    {
        var spot = new GameObject("Hand Radio").transform;
        spot.SetParent(root, false);
        spot.position = Ground(wreck.position + wreck.right * 1.6f - wreck.forward * 1.2f);
        spot.rotation = Quaternion.Euler(0f, wreck.eulerAngles.y + 140f, 0f);
        GameObject radio = RadioQuestSetup.Model(Parts + "SM_HandRadio.fbx", spot, "Model", 0.32f, body);
        radio.transform.localRotation = Quaternion.Euler(0f, 0f, 12f) * radio.transform.localRotation;
        AddGlow(spot, new Vector3(0f, 0.45f, 0f), 2f, 0.45f);
        Readable(spot.gameObject, "Listen to the hand radio", "Your hand radio",
            "Your own radio from the oruwa, full of sea water. The speaker still crackles when you shake it.\n\n" +
            "\"...storm warning for the western coast... all boats return to Negombo... all boats return...\"\n\n" +
            "The warning came too late for you. And by the sound of his notes, too late for Sunil.",
            "", "");
        return "Hand radio at the wreck.";
    }

    // ---------- the jetty ----------

    private static string Jetty(Transform root, Vector3 camp, float sea, Material wood, Material metal)
    {
        // A bit of shore near the camp where the water deepens quickly.
        Vector3 best = Vector3.zero, bestDir = Vector3.zero;
        float bestScore = float.MaxValue;
        for (float r = 25f; r <= 80f; r += 3f)
            for (int a = 0; a < 72; a++)
            {
                Vector3 p = camp + Quaternion.Euler(0f, a * 5f, 0f) * Vector3.forward * r;
                float h = Height(p) - sea;
                if (h < 0.15f || h > 0.8f)
                    continue;
                Vector3 dir = SeaDirection(p);
                if (dir == Vector3.zero)
                    continue;
                float far = Height(p + dir * 8f) - sea;
                if (far > -0.6f || far < -3f)
                    continue;
                float score = Mathf.Abs(r - 40f) + Mathf.Abs(far + 1.5f) * 3f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = p;
                    bestDir = dir;
                }
            }
        if (bestScore == float.MaxValue)
            return "No shore spot found for the jetty.";

        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Objects + "bridge.fbx");
        var jetty = (GameObject)PrefabUtility.InstantiatePrefab(asset, root);
        PrefabUtility.UnpackPrefabInstance(jetty, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        jetty.name = "Jetty";
        Transform deck = jetty.transform.Find("Bridge");
        Transform bucket = jetty.transform.Find("Bucket");
        foreach (string drop in new[] { "Earth", "Water" })
        {
            Transform t = jetty.transform.Find(drop);
            if (t != null)
                Object.DestroyImmediate(t.gameObject);
        }

        // The end with the steps goes on the sand.
        float stepsSide = StepsSide(deck);
        Vector3 along = -bestDir * stepsSide; // local +z points this way
        jetty.transform.rotation = Quaternion.LookRotation(along);
        Bounds deckBounds = deck.GetComponent<Renderer>().bounds;
        float footDrop = jetty.transform.position.y - deckBounds.min.y; // steps foot below the pivot
        float halfLength = deckBounds.extents.z > deckBounds.extents.x ? deckBounds.extents.z : deckBounds.extents.x;
        jetty.transform.position = best + bestDir * (halfLength - 0.6f) + Vector3.up * (Height(best) - best.y + footDrop - 0.05f);

        foreach (Renderer r in deck.GetComponentsInChildren<Renderer>())
            r.sharedMaterials = Enumerable.Repeat(wood, r.sharedMaterials.Length).ToArray();
        deck.gameObject.AddComponent<MeshCollider>();

        // Piles from the deck down into the sea bed, so the jetty stands in the water.
        Vector3 across = Vector3.Cross(Vector3.up, bestDir).normalized;
        float deckUnder = jetty.transform.position.y - 0.1f;
        for (float d = 2.5f; d < halfLength * 2f - 1f; d += 2.2f)
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 top = best + bestDir * d + across * (0.85f * s);
                float bed = Height(top) - 0.4f;
                if (deckUnder - bed < 0.3f)
                    continue;
                var pile = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pile.name = "Pile";
                pile.transform.SetParent(jetty.transform, true);
                pile.transform.position = new Vector3(top.x, (deckUnder + bed) * 0.5f, top.z);
                pile.transform.localScale = new Vector3(0.16f, (deckUnder - bed) * 0.5f, 0.16f);
                pile.GetComponent<Renderer>().sharedMaterial = wood;
                Object.DestroyImmediate(pile.GetComponent<Collider>());
            }

        if (bucket != null)
        {
            bucket.SetParent(root, true);
            bucket.name = "Bucket";
            Vector3 side = Vector3.Cross(Vector3.up, bestDir).normalized;
            bucket.position = Ground(best - bestDir * 1.2f + side * 1.3f);
            Bounds bb = bucket.GetComponent<Renderer>().bounds;
            bucket.position += Vector3.up * (bucket.position.y - bb.min.y);
            foreach (Renderer r in bucket.GetComponentsInChildren<Renderer>())
                r.sharedMaterials = Enumerable.Repeat(metal, r.sharedMaterials.Length).ToArray();
        }

        return $"Jetty at ({best.x:0}, {best.z:0}), {Vector3.Distance(Flat(best), Flat(camp)):0} m from camp.";
    }

    // +1 if the steps (the lowest vertices) are at the +z end of the deck mesh, -1 if at -z.
    private static float StepsSide(Transform deck)
    {
        Mesh mesh = deck.GetComponent<MeshFilter>().sharedMesh;
        Vector3[] v = mesh.vertices;
        float minY = v.Min(p => p.y), maxY = v.Max(p => p.y);
        float low = minY + (maxY - minY) * 0.15f;
        float sum = 0f;
        int count = 0;
        // The mesh's long axis may be x or z; use whichever is longer.
        bool zLong = mesh.bounds.size.z >= mesh.bounds.size.x;
        foreach (Vector3 p in v)
            if (p.y < low)
            {
                sum += zLong ? p.z : p.x;
                count++;
            }
        float side = count > 0 && sum / count > (zLong ? mesh.bounds.center.z : mesh.bounds.center.x) ? 1f : -1f;
        // Map the mesh axis to the object's local z.
        Vector3 axis = deck.TransformDirection(zLong ? Vector3.forward : Vector3.right);
        Vector3 localAxis = deck.parent.InverseTransformDirection(axis);
        return side * Mathf.Sign(Vector3.Dot(localAxis, Vector3.forward) + 0.0001f);
    }

    // ---------- helpers ----------

    private static Material Load(string name) => AssetDatabase.LoadAssetAtPath<Material>(Mats + name + ".mat");

    private static float Height(Vector3 p) => Terrain.activeTerrain.SampleHeight(p) + Terrain.activeTerrain.transform.position.y;

    private static Vector3 Ground(Vector3 p) => new Vector3(p.x, Height(p), p.z);

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    private static Vector3 SeaDirection(Vector3 p)
    {
        Vector3 best = Vector3.zero;
        float lowest = Height(p);
        for (int a = 0; a < 24; a++)
        {
            Vector3 dir = Quaternion.Euler(0f, a * 15f, 0f) * Vector3.forward;
            float h = Height(p + dir * 6f);
            if (h < lowest)
            {
                lowest = h;
                best = dir;
            }
        }
        return best;
    }

    private static Light AddGlow(Transform parent, Vector3 local, float range, float intensity)
    {
        var go = new GameObject("Glow");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = Glow;
        light.range = range;
        light.intensity = intensity;
        light.shadows = LightShadows.None;
        return light;
    }

    private static void Readable(GameObject go, string prompt, string title, string body, string signature, string after)
    {
        var page = go.AddComponent<JournalPage>();
        var so = new SerializedObject(page);
        so.FindProperty("prompt").stringValue = prompt;
        so.FindProperty("title").stringValue = title;
        so.FindProperty("body").stringValue = body;
        so.FindProperty("signature").stringValue = signature;
        so.FindProperty("afterReading").stringValue = after;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
