using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// Places the radio quest in the open scene: the broken radio at a beach camp, three
/// crates holding radio parts (one floating out at sea), and a power cable. Running it
/// again rebuilds everything under the "RadioQuest" object.
/// </summary>
public static class RadioQuestSetup
{
    private const string RootName = "RadioQuest";
    private const string EnvFolder = "Assets/Environment/Environment_Objects";
    private const string MaterialFolder = "Assets/Environment/Quest";
    private const string InputAsset = "Assets/InputSystem_Actions.inputactions";

    private const string CrateModel = EnvFolder + "/wooden-crate-low-poly-pbr/source/Crate.fbx";
    private const string CrateTextures = EnvFolder + "/wooden-crate-low-poly-pbr/textures/";
    private const string CableFolder = EnvFolder + "/power_cable_vgyiea1aw_mid/";
    private const string CableModel = CableFolder + "Power_Cable_vgyiea1aw_Mid.fbx";
    private const string PartsFolder = EnvFolder + "/source/";

    private static readonly Color GlowColor = new Color(1f, 0.8f, 0.45f);

    private class Spots
    {
        public Vector3 Camp, Beach, Hill, Sea, Cable;
    }

    [MenuItem("Tools/Last Signal/Set Up Radio Quest")]
    public static void SetUp()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null)
        {
            EditorUtility.DisplayDialog("Radio Quest", "No GameObject tagged Player in the open scene. Open Level_01 first.", "OK");
            return;
        }

        float sea = SeaLevel();
        Debug.Log($"Radio Quest: player at {player.transform.position}, sea level {sea}.");
        if (float.IsNegativeInfinity(sea))
        {
            EditorUtility.DisplayDialog("Radio Quest", "The Ocean isn't swimmable yet. Run Tools > Last Signal > Make Ocean Swimmable first.", "OK");
            return;
        }

        Spots spots = FindSpots(player.transform.position, sea);
        if (spots == null)
            return;

        var materials = CreateMaterials();
        InputActionReference interact = FindInteractAction();

        GameObject old = GameObject.Find(RootName);
        if (old != null)
            Undo.DestroyObjectImmediate(old);

        var root = new GameObject(RootName);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, player.scene);
        Undo.RegisterCreatedObjectUndo(root, "Set Up Radio Quest");

        // Player interaction.
        var interactor = player.GetComponent<PlayerInteractor>();
        if (interactor == null)
            interactor = Undo.AddComponent<PlayerInteractor>(player);
        SetReference(interactor, "interactAction", interact);

        // Quest logic and HUD.
        var questObject = new GameObject("Quest");
        questObject.transform.SetParent(root.transform, false);
        questObject.AddComponent<QuestManager>();
        var hud = new GameObject("HUD");
        hud.transform.SetParent(questObject.transform, false);
        var questHud = hud.AddComponent<QuestHUD>();
        SetReference(questHud, "interactor", interactor);
        SetReference(questHud, "interactAction", interact);

        BuildCamp(root.transform, spots.Camp, player.transform.position, materials);
        BuildPartCrate(root.transform, "Crate_Battery", spots.Beach, "SM_RadioBattery", "Radio Battery", 0.24f, materials["Battery"], materials, false);
        BuildPartCrate(root.transform, "Crate_Antenna", spots.Hill, "SM_WalkieTalkie_LongAntenna", "Long Antenna", 0.42f, materials["Metal"], materials, false);
        BuildPartCrate(root.transform, "Crate_AmpFilter", spots.Sea, "SM_Ampfilter", "Amp Filter", 0.32f, materials["Body"], materials, true);
        BuildCable(root.transform, spots.Cable, materials);

        AddSceneToBuild(player.scene.path);

        EditorSceneManager.MarkSceneDirty(player.scene);
        Selection.activeGameObject = root.transform.Find("Camp").gameObject;
        SceneView.lastActiveSceneView?.FrameSelected();

        Debug.Log($"Radio Quest: camp {Distance(spots.Camp, player.transform.position)} m from the player. " +
                  $"Battery {Distance(spots.Beach, spots.Camp)} m, antenna {Distance(spots.Hill, spots.Camp)} m " +
                  $"(ground {CoconutTreePlacer.GroundHeight(spots.Hill, sea) - sea:F0} m above the sea), " +
                  $"amp filter {Distance(spots.Sea, spots.Camp)} m out at sea, cable {Distance(spots.Cable, spots.Camp)} m.");
    }

    // ---------- Building ----------

    private static void BuildCamp(Transform root, Vector3 spot, Vector3 player, Dictionary<string, Material> materials)
    {
        var camp = new GameObject("Camp");
        camp.transform.SetParent(root, false);
        camp.transform.position = spot;
        // Face the radio towards where the player starts.
        Vector3 toPlayer = player - spot;
        toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude > 0.01f)
            camp.transform.rotation = Quaternion.LookRotation(toPlayer);

        GameObject crate = Model(CrateModel, camp.transform, "Crate", 0.9f, materials["Crate"]);
        AddBoxCollider(camp, crate);
        float top = TopOf(crate, camp.transform);

        var radioRoot = new GameObject("Radio");
        radioRoot.transform.SetParent(camp.transform, false);
        radioRoot.transform.localPosition = new Vector3(0f, top, 0f);
        GameObject radio = Model(PartsFolder + "SM_Radio.fbx", radioRoot.transform, "Model", 0.55f, materials["Body"]);
        float radioTop = TopOf(radio, radioRoot.transform);

        // Parts that appear on the radio once repaired.
        var installed = new GameObject("InstalledParts");
        installed.transform.SetParent(radioRoot.transform, false);
        GameObject antenna = Model(PartsFolder + "SM_WalkieTalkie_LongAntenna.fbx", installed.transform, "Antenna", 0.42f, materials["Metal"]);
        antenna.transform.localPosition += new Vector3(0.18f, radioTop, 0f);
        installed.SetActive(false);

        // Status light on top of the radio.
        var lightObject = new GameObject("StatusLight");
        lightObject.transform.SetParent(radioRoot.transform, false);
        lightObject.transform.localPosition = new Vector3(-0.12f, radioTop + 0.08f, 0.1f);
        var light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 2.5f;
        light.intensity = 1.5f;
        light.color = Color.red;
        light.shadows = LightShadows.None;

        // Cable from the radio down to the ground, shown once power is connected.
        var connected = new GameObject("ConnectedCable");
        connected.transform.SetParent(camp.transform, false);
        GameObject cable = Model(CableModel, connected.transform, "Cable", 1.1f, materials["Cable"]);
        cable.transform.localPosition += new Vector3(0.75f, 0f, -0.1f);
        connected.SetActive(false);

        var station = radioRoot.AddComponent<RadioStation>();
        SetFloat(station, "range", 2.8f);
        SetReference(station, "statusLight", light);
        SetReference(station, "connectedCable", connected);
        SetReference(station, "installedParts", installed);
    }

    private static void BuildPartCrate(Transform root, string name, Vector3 spot, string model, string displayName,
        float size, Material material, Dictionary<string, Material> materials, bool floating)
    {
        var crateRoot = new GameObject(name);
        crateRoot.transform.SetParent(root, false);
        crateRoot.transform.SetPositionAndRotation(spot, Quaternion.Euler(0f, Random.Range(0f, 360f), floating ? 0f : Random.Range(-4f, 4f)));

        GameObject crate = Model(CrateModel, crateRoot.transform, "Crate", 0.9f, materials["Crate"]);
        AddBoxCollider(crateRoot, crate);
        float top = TopOf(crate, crateRoot.transform);

        var item = new GameObject(displayName);
        item.transform.SetParent(crateRoot.transform, false);
        item.transform.localPosition = new Vector3(0f, top, 0f);
        GameObject itemModel = Model(PartsFolder + model + ".fbx", item.transform, "Model", size, material);
        itemModel.transform.localRotation = Quaternion.Euler(0f, 35f, 0f);

        GameObject glow = Glow(item.transform, TopOf(itemModel, item.transform) + 0.35f);

        var questItem = item.AddComponent<QuestItem>();
        SetEnum(questItem, "kind", (int)QuestItem.Kind.RadioPart);
        SetString(questItem, "displayName", displayName);
        SetFloat(questItem, "range", floating ? 3f : 2.5f);
        SetArray(questItem, "hideOnPickup", new Object[] { glow });

        if (floating)
            crateRoot.AddComponent<FloatingObject>();
    }

    private static void BuildCable(Transform root, Vector3 spot, Dictionary<string, Material> materials)
    {
        var item = new GameObject("Power Cable");
        item.transform.SetParent(root, false);
        item.transform.SetPositionAndRotation(spot, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        GameObject model = Model(CableModel, item.transform, "Model", 1.1f, materials["Cable"]);
        GameObject glow = Glow(item.transform, TopOf(model, item.transform) + 0.6f);

        var questItem = item.AddComponent<QuestItem>();
        SetEnum(questItem, "kind", (int)QuestItem.Kind.PowerCable);
        SetString(questItem, "displayName", "Power Cable");
        SetArray(questItem, "hideOnPickup", new Object[] { glow });
    }

    private static GameObject Glow(Transform parent, float height)
    {
        var glow = new GameObject("Glow");
        glow.transform.SetParent(parent, false);
        glow.transform.localPosition = new Vector3(0f, height, 0f);
        var light = glow.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = GlowColor;
        light.range = 4f;
        light.intensity = 1.5f;
        light.shadows = LightShadows.None;
        glow.AddComponent<PulsingLight>();
        return glow;
    }

    /// <summary>Instantiates a model, scales its largest side to <paramref name="size"/> and sits it on the parent's origin.</summary>
    internal static GameObject Model(string path, Transform parent, string name, float size, Material material)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
        go.name = name;
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;

        foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>())
        {
            renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
            renderer.shadowCastingMode = ShadowCastingMode.On;
        }

        Bounds bounds = LocalBounds(go, parent);
        float largest = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
        if (largest > 0.0001f)
            go.transform.localScale *= size / largest;

        bounds = LocalBounds(go, parent);
        go.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        return go;
    }

    internal static Bounds LocalBounds(GameObject go, Transform space)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return new Bounds(Vector3.zero, Vector3.zero);

        bool first = true;
        var bounds = new Bounds();
        foreach (Renderer renderer in renderers)
        {
            Bounds world = renderer.bounds;
            Vector3 c = world.center, e = world.extents;
            for (int i = 0; i < 8; i++)
            {
                var corner = c + Vector3.Scale(e, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 local = space.InverseTransformPoint(corner);
                if (first) { bounds = new Bounds(local, Vector3.zero); first = false; }
                else bounds.Encapsulate(local);
            }
        }

        return bounds;
    }

    internal static float TopOf(GameObject go, Transform space) => LocalBounds(go, space).max.y;

    internal static void AddBoxCollider(GameObject owner, GameObject model)
    {
        Bounds bounds = LocalBounds(model, owner.transform);
        var box = owner.AddComponent<BoxCollider>();
        box.center = bounds.center;
        box.size = bounds.size;
    }

    // ---------- Materials ----------

    private static Dictionary<string, Material> CreateMaterials()
    {
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets/Environment", "Quest");

        MakeNormalMap(CrateTextures + "Crate_Normal.png");
        MakeNormalMap(CableFolder + "Power_Cable_vgyiea1aw_Mid_2K_Normal.jpg");

        var materials = new Dictionary<string, Material>
        {
            ["Crate"] = Lit("Crate", Color.white, 0f, 0.25f,
                CrateTextures + "Crate_Albedo.png", CrateTextures + "Crate_Normal.png", CrateTextures + "Crate_AO.png"),
            ["Cable"] = Lit("PowerCable", Color.white, 0f, 0.35f,
                CableFolder + "Power_Cable_vgyiea1aw_Mid_2K_BaseColor.jpg", CableFolder + "Power_Cable_vgyiea1aw_Mid_2K_Normal.jpg",
                CableFolder + "Power_Cable_vgyiea1aw_Mid_2K_AO.jpg"),
            ["Body"] = Lit("RadioBody", new Color(0.24f, 0.26f, 0.21f), 0.25f, 0.38f),
            ["Metal"] = Lit("RadioMetal", new Color(0.58f, 0.58f, 0.56f), 0.85f, 0.5f),
            ["Battery"] = Lit("RadioBattery", new Color(0.86f, 0.58f, 0.14f), 0.1f, 0.4f),
        };

        AssetDatabase.SaveAssets();
        return materials;
    }

    private static Material Lit(string name, Color color, float metallic, float smoothness,
        string baseMap = null, string normalMap = null, string occlusion = null)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }

        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smoothness);
        if (baseMap != null)
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(baseMap));
        if (normalMap != null)
        {
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalMap));
            material.EnableKeyword("_NORMALMAP");
        }
        if (occlusion != null)
        {
            material.SetTexture("_OcclusionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(occlusion));
            material.EnableKeyword("_OCCLUSIONMAP");
        }

        EditorUtility.SetDirty(material);
        return material;
    }

    private static void MakeNormalMap(string path)
    {
        if (AssetImporter.GetAtPath(path) is TextureImporter importer && importer.textureType != TextureImporterType.NormalMap)
        {
            importer.textureType = TextureImporterType.NormalMap;
            importer.SaveAndReimport();
        }
    }

    // ---------- Finding spots ----------

    private static Spots FindSpots(Vector3 player, float sea)
    {
        var random = new System.Random(4217);
        var spots = new Spots();

        // Camp: flat dry sand close to where the player starts.
        if (!Best(player, 5f, 14f, random, p => IsDry(p, sea, 0.6f, 3f) && IsFlat(p, 0.35f),
                p => Mathf.Abs(Distance(p, player) - 8f), out spots.Camp))
            return Fail("flat dry sand near the player for the camp");

        // Battery: up the beach, low dry ground.
        if (!Best(spots.Camp, 30f, 70f, random, p => IsDry(p, sea, 0.6f, 1.5f) && Height(p, sea) < sea + 4f && IsFlat(p, 0.6f),
                p => Mathf.Abs(Distance(p, spots.Camp) - 45f), out spots.Beach))
            return Fail("a dry beach spot for the battery crate");

        // Antenna: high ground the player has to climb to, but still walkable.
        if (!Best(spots.Camp, 40f, 160f, random, p => Height(p, sea) > sea + 8f && IsFlat(p, 0.7f) && Away(p, spots.Beach, 30f),
                p => Distance(p, spots.Camp), out spots.Hill))
            return Fail("walkable high ground for the antenna crate");

        // Amp filter: deep water a short swim from the shore.
        // Swimming starts at 1.3 m, so 2.2 m is always a swim.
        if (!Best(spots.Camp, 20f, 140f, random, p => Height(p, sea) < sea - 2.2f && NearDryLand(p, sea, 40f),
                p => Mathf.Abs(Distance(p, spots.Camp) - 40f), out spots.Sea))
            return Fail("deep water close to shore for the floating crate");
        spots.Sea.y = sea - 0.35f;

        // Cable: dry ground in another direction from the battery.
        if (!Best(spots.Camp, 25f, 70f, random, p => IsDry(p, sea, 0.6f, 1.5f) && IsFlat(p, 0.6f)
                    && Away(p, spots.Beach, 30f) && Away(p, spots.Hill, 30f),
                p => Mathf.Abs(Distance(p, spots.Camp) - 35f), out spots.Cable))
            return Fail("dry ground for the power cable");

        // Sit everything on the ground, crates slightly sunk into the sand.
        spots.Camp.y = Height(spots.Camp, sea) - 0.05f;
        spots.Beach.y = Height(spots.Beach, sea) - 0.08f;
        spots.Hill.y = Height(spots.Hill, sea) - 0.08f;
        spots.Cable.y = Height(spots.Cable, sea) + 0.02f;
        return spots;
    }

    private static Spots Fail(string what)
    {
        Debug.LogWarning($"Radio Quest: couldn't find {what}.");
        EditorUtility.DisplayDialog("Radio Quest", $"Couldn't find {what}. Move the Player closer to the beach and try again.", "OK");
        return null;
    }

    /// <summary>Samples rings around <paramref name="center"/> and returns the valid point with the lowest cost.</summary>
    private static bool Best(Vector3 center, float minRadius, float maxRadius, System.Random random,
        System.Func<Vector3, bool> valid, System.Func<Vector3, float> cost, out Vector3 best)
    {
        best = center;
        float bestCost = float.MaxValue;
        for (float r = minRadius; r <= maxRadius; r += 2.5f)
        {
            int steps = Mathf.Max(12, Mathf.RoundToInt(r * 0.8f));
            float offset = (float)random.NextDouble() * Mathf.PI * 2f;
            for (int i = 0; i < steps; i++)
            {
                float angle = offset + i * Mathf.PI * 2f / steps;
                Vector3 p = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * r;
                if (!valid(p))
                    continue;

                float c = cost(p) + (float)random.NextDouble() * 2f;
                if (c < bestCost)
                {
                    bestCost = c;
                    best = p;
                }
            }
        }

        return bestCost < float.MaxValue;
    }

    private static float Height(Vector3 p, float fallback) => CoconutTreePlacer.GroundHeight(p, fallback);

    private static bool IsDry(Vector3 p, float sea, float margin, float radius)
    {
        for (int i = 0; i <= 8; i++)
        {
            Vector3 q = p;
            if (i > 0)
            {
                float angle = i * Mathf.PI / 4f;
                q += new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            }

            if (Height(q, sea) < sea + margin)
                return false;
        }

        return true;
    }

    /// <summary>True when the ground rises less than <paramref name="maxSlope"/> metres per metre around the point.</summary>
    private static bool IsFlat(Vector3 p, float maxSlope)
    {
        float h = Height(p, p.y);
        foreach (Vector3 d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
        {
            if (Mathf.Abs(Height(p + d * 1.5f, p.y) - h) / 1.5f > maxSlope)
                return false;
        }

        return true;
    }

    private static bool NearDryLand(Vector3 p, float sea, float within)
    {
        for (int i = 0; i < 16; i++)
        {
            float angle = i * Mathf.PI / 8f;
            Vector3 q = p + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * within;
            if (Height(q, sea) > sea + 0.5f)
                return true;
        }

        return false;
    }

    private static bool Away(Vector3 p, Vector3 other, float distance) => Distance(p, other) >= distance;

    private static float Distance(Vector3 a, Vector3 b)
    {
        a.y = b.y = 0f;
        return Mathf.Round(Vector3.Distance(a, b));
    }

    private static float SeaLevel()
    {
        float level = float.NegativeInfinity;
        foreach (WaterVolume water in Object.FindObjectsByType<WaterVolume>())
            level = Mathf.Max(level, water.SurfaceHeight);
        return level;
    }

    // ---------- Wiring ----------

    private static InputActionReference FindInteractAction()
    {
        return AssetDatabase.LoadAllAssetsAtPath(InputAsset)
            .OfType<InputActionReference>()
            .FirstOrDefault(r => r.action != null && r.action.name == "Interact" && r.action.actionMap?.name == "Player");
    }

    private static void AddSceneToBuild(string scenePath)
    {
        var scenes = EditorBuildSettings.scenes.ToList();
        if (scenes.Any(s => s.path == scenePath))
            return;

        // The game starts in this level, so put it first.
        scenes.Insert(0, new EditorBuildSettingsScene(scenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    private static void SetReference(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetFloat(Object target, string field, float value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).floatValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetString(Object target, string field, string value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).stringValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetEnum(Object target, string field, int value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).enumValueIndex = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetArray(Object target, string field, Object[] values)
    {
        var so = new SerializedObject(target);
        SerializedProperty array = so.FindProperty(field);
        array.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
