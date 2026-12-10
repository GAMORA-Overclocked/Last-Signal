using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Turns the radio quest into Sunil's story: his notes around the island, the battery locked
/// in his army crate, his generator at camp, and the wreck of the player's oruwa with the
/// fuel can. Run after Set Up Radio Quest and Dress Island; re-running rebuilds it all.
/// </summary>
public static class StorySetup
{
    private const string Prefabs = "Assets/Environment/PolyHaven/Prefabs/";
    private const string Models = "Assets/Environment/PolyHaven/";
    private const string MaterialFolder = "Assets/Environment/Quest/";
    private const string StoryName = "Story";

    [MenuItem("Tools/Last Signal/Set Up Story And Puzzles")]
    private static void SetUp()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("StorySetup: stop Play mode first.");
            return;
        }

        GameObject quest = GameObject.Find("RadioQuest");
        if (quest == null)
        {
            Debug.LogWarning("StorySetup: run Set Up Radio Quest first.");
            return;
        }

        float sea = SeaLevel();
        Transform camp = quest.transform.Find("Camp");
        Transform battery = quest.transform.Find("Crate_Battery");
        Transform antenna = quest.transform.Find("Crate_Antenna");
        Transform amp = quest.transform.Find("Crate_AmpFilter");
        Transform cable = quest.transform.Find("Power Cable");

        Transform old = quest.transform.Find(StoryName);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);
        var story = new GameObject(StoryName).transform;
        story.SetParent(quest.transform, false);
        Undo.RegisterCreatedObjectUndo(story.gameObject, "Story");

        Material paper = MakeMaterial("Paper", new Color(0.86f, 0.82f, 0.7f), 0.15f);
        Material hull = MakeMaterial("OruwaWood", new Color(0.36f, 0.27f, 0.19f), 0.25f);
        Material hullPaint = MakeMaterial("OruwaPaint", new Color(0.12f, 0.33f, 0.42f), 0.3f);
        Material brass = MakeMaterial("Brass", new Color(0.7f, 0.52f, 0.22f), 0.6f, 0.8f);
        Material glass = MakeMaterial("BottleGlass", new Color(0.35f, 0.55f, 0.4f), 0.85f);

        // ---- The code: Vesak month, the palms over the camp, the storm days ----
        int palms = CountPalms(camp.position, 30f);
        if (palms < 1 || palms > 9)
            palms = 4;
        int[] code = { 5, palms, 9 };
        Debug.Log($"StorySetup: lock code {code[0]}{code[1]}{code[2]} ({palms} palms within 30 m of the camp).");

        // ---- Note 1: at the camp, beside the radio ----
        Vector3 campRight = camp.right, campForward = camp.forward;
        Page(story, "Note - Camp", camp.position + campForward * 1.3f - campRight * 0.8f, sea, paper,
            "Day 3", "14 May",
            "If you are reading this, the sea brought you here too.\n\n" +
            "My name is Sunil Perera. I ran the radio on a supply boat out of Galle until the monsoon threw us onto this island. " +
            "The others took the raft to find help. They have not come back.\n\n" +
            "I took the radio apart to save it from the salt. The battery is locked in my army crate down the beach, " +
            "the antenna is drying up on the hill, and the amp filter went down with my little boat off the reef. I tied my orange float to her.\n\n" +
            "Three numbers open the lock: the month my Amaya was born, the palms that lean over this camp, and the days the storm raged.",
            "- Sunil", "Find the army crate, the antenna on the hill, and Sunil's boat under the orange float.");

        // ---- The battery, locked in the army crate ----
        if (battery != null)
            BuildLockedCrate(battery, code, brass);
        Page(story, "Note - Amaya", battery.position + battery.right * 1.6f + battery.forward * 0.4f, sea, paper,
            "For Amaya", "",
            "Amaya was born on the night of the Vesak full moon.\n\n" +
            "The whole lane in Galle was hung with paper lanterns, and I carried her outside to see them. " +
            "Every Vesak since, she makes me light one with her.\n\n" +
            "I have no lantern here. I hang the old lamp at the camp anyway, and I think of her.",
            "- Sunil", "");

        // ---- Note 3: on the hill, beside the antenna ----
        Page(story, "Note - Hill", antenna.position + antenna.right * 1.5f, sea, paper,
            "Day 12", "",
            "From up here I can see the whole island. No smoke. No boats. Nothing but sea.\n\n" +
            "The storm blew for nine days without stopping. I counted every one of them, scratched into the antenna case.\n\n" +
            "I have left the antenna up here in the sun. The sea air eats everything down at the beach.",
            "- Sunil", "");

        // ---- Note 4: a message in a bottle, floating with the amp filter crate ----
        if (amp != null)
        {
            GameObject bottle = Page(story, "Message In A Bottle", amp.position, sea, null,
                "Message in a bottle", "",
                "To whoever finds this:\n\n" +
                "Channel sixteen. 156.8. My captain said the coastguard always listens on sixteen.\n\n" +
                "I call every night. Sometimes I think someone answers. Sometimes I think it is only my own voice coming back to me.\n\n" +
                "If you get the radio working, call on sixteen. Do not stop calling.\n\n" +
                "P.S. The amp filter went down with my boat, right under the orange float. Fill your lungs and follow the rope down.",
                "- S.", "");
            bottle.transform.SetParent(amp, true);
            bottle.transform.localPosition = new Vector3(0.35f, 0.55f, 0.25f);
            BuildBottle(bottle.transform, glass, paper);
        }

        // ---- Sunil's generator at the camp ----
        BuildGenerator(story, camp, sea, paper);

        // ---- The wreck of the player's oruwa, with the fuel can ----
        Vector3 wreckSpot = cable != null ? cable.position : camp.position + campRight * 20f;
        wreckSpot = Shoreward(wreckSpot, sea);
        BuildWreck(story, wreckSpot, sea, hull, hullPaint);
        if (cable != null)
            Undo.DestroyObjectImmediate(cable.gameObject);

        EditorSceneManager.MarkSceneDirty(quest.scene);
        EditorSceneManager.SaveScene(quest.scene);
        Debug.Log("StorySetup: done.");
    }

    // ---------- Pieces ----------

    private static GameObject Page(Transform parent, string name, Vector3 at, float sea, Material paper,
        string title, string date, string body, string signature, string afterReading)
    {
        var root = new GameObject(name);
        root.transform.SetParent(parent, false);
        float ground = CoconutTreePlacer.GroundHeight(at, sea);
        root.transform.position = new Vector3(at.x, Mathf.Max(ground, sea) + 0.02f, at.z);
        root.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        if (paper != null)
        {
            // A sheet held down by a stone.
            GameObject sheet = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sheet.name = "Sheet";
            Object.DestroyImmediate(sheet.GetComponent<Collider>());
            sheet.transform.SetParent(root.transform, false);
            sheet.transform.localScale = new Vector3(0.24f, 0.006f, 0.32f);
            sheet.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            sheet.transform.localRotation = Quaternion.Euler(Random.Range(-3f, 3f), 0f, Random.Range(-3f, 3f));
            sheet.GetComponent<Renderer>().sharedMaterial = paper;

            var stone = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "rock_07.prefab");
            if (stone != null)
            {
                var s = (GameObject)PrefabUtility.InstantiatePrefab(stone, root.transform);
                s.transform.localPosition = new Vector3(0.05f, 0.01f, 0.08f);
                s.transform.localScale = Vector3.one * 0.55f;
                foreach (Collider c in s.GetComponentsInChildren<Collider>())
                    Object.DestroyImmediate(c);
            }
        }

        var glowObject = new GameObject("Glow");
        glowObject.transform.SetParent(root.transform, false);
        glowObject.transform.localPosition = new Vector3(0f, 0.45f, 0f);
        var glow = glowObject.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(0.75f, 0.85f, 1f);
        glow.range = 2.2f;
        glow.intensity = 0.7f;
        glow.shadows = LightShadows.None;

        var page = root.AddComponent<JournalPage>();
        var so = new SerializedObject(page);
        so.FindProperty("title").stringValue = title;
        so.FindProperty("date").stringValue = date;
        so.FindProperty("body").stringValue = body;
        so.FindProperty("signature").stringValue = signature;
        so.FindProperty("afterReading").stringValue = afterReading;
        so.FindProperty("glow").objectReferenceValue = glow;
        so.FindProperty("range").floatValue = 2.2f;
        so.ApplyModifiedPropertiesWithoutUndo();
        return root;
    }

    private static void BuildBottle(Transform parent, Material glass, Material paper)
    {
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Bottle";
        Object.DestroyImmediate(body.GetComponent<Collider>());
        body.transform.SetParent(parent, false);
        body.transform.localScale = new Vector3(0.09f, 0.14f, 0.09f);
        body.transform.localRotation = Quaternion.Euler(0f, 0f, 82f);
        body.GetComponent<Renderer>().sharedMaterial = glass;
        GameObject note = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        note.name = "Rolled Note";
        Object.DestroyImmediate(note.GetComponent<Collider>());
        note.transform.SetParent(parent, false);
        note.transform.localScale = new Vector3(0.04f, 0.08f, 0.04f);
        note.transform.localRotation = Quaternion.Euler(0f, 0f, 82f);
        note.GetComponent<Renderer>().sharedMaterial = paper;
    }

    private static void BuildLockedCrate(Transform crateRoot, int[] code, Material brass)
    {
        // Hide the plain wooden crate; the army crate takes its place.
        Transform plain = crateRoot.Find("Crate");
        if (plain != null)
            plain.gameObject.SetActive(false);
        var box = crateRoot.GetComponent<BoxCollider>();
        if (box != null)
            Object.DestroyImmediate(box);
        Transform oldArmy = crateRoot.Find("Army Crate");
        if (oldArmy != null)
            Object.DestroyImmediate(oldArmy.gameObject);
        // Running the setup again must not stack a second lock (with a stale code) on the crate.
        foreach (var oldLock in crateRoot.GetComponents<PadlockCrate>())
            Object.DestroyImmediate(oldLock);
        foreach (var child in crateRoot.Cast<Transform>().Where(t => t.name == "Padlock").ToList())
            Object.DestroyImmediate(child.gameObject);

        string armyPath = Prefabs + "old_military_crate_a.prefab";
        var armyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(armyPath);
        if (armyPrefab == null)
            armyPrefab = MakeVariant("old_military_crate", "_a", armyPath);

        var army = (GameObject)PrefabUtility.InstantiatePrefab(armyPrefab, crateRoot);
        army.name = "Army Crate";
        army.transform.localPosition = Vector3.zero;
        army.transform.localRotation = Quaternion.identity;
        army.transform.localScale = Vector3.one * 1.5f;
        Bounds b = LocalBounds(army, crateRoot);
        var collider = crateRoot.gameObject.AddComponent<BoxCollider>();
        collider.center = b.center;
        collider.size = b.size;

        // The battery waits inside, hidden until the lock opens.
        Transform item = crateRoot.Cast<Transform>().FirstOrDefault(t => t.GetComponent<QuestItem>() != null);
        if (item != null)
            item.localPosition = new Vector3(b.center.x, b.max.y - 0.12f, b.center.z);

        // The lid comes off; the padlock hangs on the front.
        Transform lid = army.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.Contains("lid"));
        GameObject padlock = GameObject.CreatePrimitive(PrimitiveType.Cube);
        padlock.name = "Padlock";
        Object.DestroyImmediate(padlock.GetComponent<Collider>());
        padlock.transform.SetParent(crateRoot, false);
        padlock.transform.localScale = new Vector3(0.09f, 0.11f, 0.04f);
        padlock.transform.localPosition = new Vector3(b.center.x, b.max.y - 0.14f, b.min.z - 0.02f);
        padlock.GetComponent<Renderer>().sharedMaterial = brass;

        var crate = crateRoot.gameObject.AddComponent<PadlockCrate>();
        var so = new SerializedObject(crate);
        SerializedProperty codeProp = so.FindProperty("code");
        codeProp.arraySize = code.Length;
        for (int i = 0; i < code.Length; i++)
            codeProp.GetArrayElementAtIndex(i).intValue = code[i];
        so.FindProperty("hint").stringValue = "Vesak falls in May. Count the palms around the camp. Sunil counted the storm days on the hill.";
        so.FindProperty("lid").objectReferenceValue = lid;
        so.FindProperty("contents").objectReferenceValue = item != null ? item.gameObject : null;
        so.FindProperty("padlock").objectReferenceValue = padlock;
        so.FindProperty("range").floatValue = 2.6f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void BuildGenerator(Transform parent, Transform camp, float sea, Material paper)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "portable_generator.prefab");
        if (prefab == null)
            prefab = MakeVariant("portable_generator", "", Prefabs + "portable_generator.prefab");

        var root = new GameObject("Generator");
        root.transform.SetParent(parent, false);
        Vector3 spot = camp.position + camp.right * 1.9f - camp.forward * 0.3f;
        root.transform.position = new Vector3(spot.x, CoconutTreePlacer.GroundHeight(spot, sea), spot.z);
        root.transform.rotation = camp.rotation * Quaternion.Euler(0f, -90f, 0f);

        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
        model.name = "Body";
        model.transform.localScale = Vector3.one * 1.3f;
        Bounds b = LocalBounds(model, root.transform);
        var box = root.AddComponent<BoxCollider>();
        box.center = b.center;
        box.size = b.size;

        var lightObject = new GameObject("Running Light");
        lightObject.transform.SetParent(root.transform, false);
        lightObject.transform.localPosition = new Vector3(0f, b.max.y + 0.15f, 0f);
        var light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.8f, 0.5f);
        light.range = 5f;
        light.intensity = 1.2f;
        light.shadows = LightShadows.None;

        root.AddComponent<AudioSource>().playOnAwake = false;
        var generator = root.AddComponent<Generator>();
        var so = new SerializedObject(generator);
        so.FindProperty("runningLight").objectReferenceValue = light;
        so.FindProperty("body").objectReferenceValue = model.transform;
        so.FindProperty("range").floatValue = 2.4f;
        so.ApplyModifiedPropertiesWithoutUndo();

        Page(parent, "Note - Generator", root.transform.position + root.transform.right * 1.1f, sea, paper,
            "The generator", "",
            "The old generator floods if you yank the cord.\n\n" +
            "Pull smoothly, and only when the needle swings into the green. Three good pulls and she starts.\n\n" +
            "The fuel ran out on Day 40. When the last of it is gone I cannot call any more.\n\n" +
            "I keep calling anyway. In my head.\n\n" +
            "One more thing. Keep the lamp lit after dark. Something walks the treeline at night when the radio hisses. It doesn't like the light.",
            "- Sunil", "");
    }

    private static void BuildWreck(Transform parent, Vector3 at, float sea, Material wood, Material paint)
    {
        var root = new GameObject("Oruwa Wreck");
        root.transform.SetParent(parent, false);
        float ground = CoconutTreePlacer.GroundHeight(at, sea);
        root.transform.position = new Vector3(at.x, Mathf.Max(ground, sea - 0.3f), at.z);
        root.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        // The dugout hull, snapped in two, half buried and tipped on its side.
        Hull(root.transform, "Hull Bow", new Vector3(0f, 0.15f, 1.6f), new Vector3(0f, 6f, 24f), 3.4f, wood, paint);
        Hull(root.transform, "Hull Stern", new Vector3(0.5f, 0.12f, -1.9f), new Vector3(0f, -14f, 30f), 2.6f, wood, paint);

        // The outrigger float and its two booms, torn loose.
        GameObject floatLog = Part(root.transform, "Outrigger", PrimitiveType.Cylinder, new Vector3(-2.1f, 0.12f, 0.2f),
            new Vector3(90f, 8f, 0f), new Vector3(0.22f, 1.6f, 0.22f), wood);
        GameObject boomA = Part(root.transform, "Boom A", PrimitiveType.Cylinder, new Vector3(-1.1f, 0.3f, 0.9f),
            new Vector3(0f, 0f, 78f), new Vector3(0.07f, 1.1f, 0.07f), wood);
        GameObject boomB = Part(root.transform, "Boom B", PrimitiveType.Cylinder, new Vector3(-1.3f, 0.08f, -0.8f),
            new Vector3(10f, 30f, 88f), new Vector3(0.07f, 1f, 0.07f), wood);
        GameObject mast = Part(root.transform, "Mast", PrimitiveType.Cylinder, new Vector3(0.9f, 0.1f, 0.3f),
            new Vector3(84f, 60f, 0f), new Vector3(0.09f, 1.7f, 0.09f), wood);

        // The fuel can, thrown clear of the hull.
        var canPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "metal_jerrycan.prefab");
        if (canPrefab == null)
            canPrefab = MakeVariant("metal_jerrycan", "", Prefabs + "metal_jerrycan.prefab");
        var item = new GameObject("Fuel Can");
        item.transform.SetParent(root.transform, false);
        Vector3 canSpot = root.transform.TransformPoint(new Vector3(1.4f, 0f, -0.2f));
        item.transform.position = new Vector3(canSpot.x, CoconutTreePlacer.GroundHeight(canSpot, sea), canSpot.z);
        item.transform.localRotation = Quaternion.Euler(0f, 40f, 12f);
        var can = (GameObject)PrefabUtility.InstantiatePrefab(canPrefab, item.transform);
        can.transform.localScale = Vector3.one * 1.4f;
        foreach (Collider c in can.GetComponentsInChildren<Collider>())
            Object.DestroyImmediate(c);

        var glowObject = new GameObject("Glow");
        glowObject.transform.SetParent(item.transform, false);
        glowObject.transform.localPosition = new Vector3(0f, 1f, 0f);
        var glow = glowObject.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.8f, 0.45f);
        glow.range = 4f;
        glow.intensity = 1.5f;
        glow.shadows = LightShadows.None;
        glowObject.AddComponent<PulsingLight>();

        var questItem = item.AddComponent<QuestItem>();
        var so = new SerializedObject(questItem);
        so.FindProperty("kind").enumValueIndex = (int)QuestItem.Kind.Fuel;
        so.FindProperty("displayName").stringValue = "Fuel Can";
        SerializedProperty hide = so.FindProperty("hideOnPickup");
        hide.arraySize = 1;
        hide.GetArrayElementAtIndex(0).objectReferenceValue = glowObject;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Hull(Transform parent, string name, Vector3 position, Vector3 rotation, float length, Material wood, Material paint)
    {
        var piece = new GameObject(name);
        piece.transform.SetParent(parent, false);
        piece.transform.localPosition = position;
        piece.transform.localRotation = Quaternion.Euler(rotation);
        // A narrow dugout: a long squashed capsule with a painted strake.
        Part(piece.transform, "Shell", PrimitiveType.Capsule, Vector3.zero, new Vector3(90f, 0f, 0f),
            new Vector3(0.62f, length * 0.5f, 0.5f), wood, collide: true);
        Part(piece.transform, "Strake", PrimitiveType.Capsule, new Vector3(0f, 0.17f, 0f), new Vector3(90f, 0f, 0f),
            new Vector3(0.64f, length * 0.48f, 0.12f), paint);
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
        go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
        return go;
    }

    // ---------- Helpers ----------

    private static GameObject MakeVariant(string model, string suffix, string path)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}{model}/{model}_1k.gltf");
        var clone = Object.Instantiate(source);
        if (!string.IsNullOrEmpty(suffix))
        {
            foreach (Renderer r in clone.GetComponentsInChildren<Renderer>().ToArray())
                if (!r.name.EndsWith(suffix))
                    Object.DestroyImmediate(r.gameObject);
        }

        Bounds bounds = WorldBounds(clone);
        var root = new GameObject(model + suffix);
        root.transform.position = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        clone.transform.SetParent(root.transform, true);
        root.transform.position = Vector3.zero;
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static Material MakeMaterial(string name, Color color, float smoothness, float metallic = 0f)
    {
        string path = MaterialFolder + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_Metallic", metallic);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static int CountPalms(Vector3 camp, float radius)
    {
        GameObject trees = GameObject.Find("CoconutTrees");
        if (trees == null)
            return 0;
        int count = 0;
        foreach (Transform t in trees.transform)
        {
            Vector2 d = new Vector2(t.position.x - camp.x, t.position.z - camp.z);
            if (d.magnitude <= radius)
                count++;
        }
        return count;
    }

    /// <summary>Walks toward the sea until just above the waterline, so the wreck sits on the beach.</summary>
    private static Vector3 Shoreward(Vector3 from, float sea)
    {
        Vector3 best = from;
        float bestScore = float.MaxValue;
        for (int a = 0; a < 24; a++)
        {
            Vector3 dir = Quaternion.Euler(0f, a * 15f, 0f) * Vector3.forward;
            for (float r = 0f; r < 40f; r += 1f)
            {
                Vector3 p = from + dir * r;
                float h = CoconutTreePlacer.GroundHeight(p, sea);
                if (h > sea + 0.15f && h < sea + 0.6f)
                {
                    if (r < bestScore)
                    {
                        bestScore = r;
                        best = p;
                    }
                    break;
                }
            }
        }
        return best;
    }

    private static float SeaLevel()
    {
        foreach (WaterVolume water in Object.FindObjectsByType<WaterVolume>())
            return WaterVolume.TryGetSurface(water.transform.position, out float s) ? s : water.transform.position.y;
        return 0f;
    }

    private static Bounds LocalBounds(GameObject go, Transform space)
    {
        bool first = true;
        var bounds = new Bounds();
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            Bounds w = r.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = w.center + Vector3.Scale(w.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 local = space.InverseTransformPoint(corner);
                if (first) { bounds = new Bounds(local, Vector3.zero); first = false; }
                else bounds.Encapsulate(local);
            }
        }
        return bounds;
    }

    private static Bounds WorldBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers)
            b.Encapsulate(r.bounds);
        return b;
    }
}
