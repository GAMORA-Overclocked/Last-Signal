using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// The graphics pass: filmic (ACES) tone mapping graded in HDR, softer and wider bloom so the
/// sun, lanterns and fire glow, deeper ambient occlusion under the jungle, the sun-shafts
/// effect on the renderer, and Sunil's fire pit at the camp. Safe to run again.
/// (Cloud shadows, fireflies and the time-of-day split toning run by themselves in play.)
/// </summary>
public static class GraphicsPolish
{
    private const string PipelinePath = "Assets/Settings/PC_RPAsset.asset";
    private const string RendererPath = "Assets/Settings/PC_Renderer.asset";
    private const string QuestMaterials = "Assets/Environment/Quest";

    [MenuItem("Tools/Last Signal/Polish Graphics (post, sun shafts, camp fire)")]
    private static void Polish()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("GraphicsPolish: stop Play mode first.");
            return;
        }

        var notes = new System.Collections.Generic.List<string>();
        notes.Add(PostProcessing());
        notes.Add(Pipeline());
        notes.Add(Renderer());
        notes.Add(FirePit());
        AssetDatabase.SaveAssets();
        Debug.Log("GraphicsPolish: " + string.Join(" ", notes));
    }

    // ---------- Post-processing ----------

    private static string PostProcessing()
    {
        Volume volume = Object.FindObjectsByType<Volume>(FindObjectsSortMode.None).FirstOrDefault(v => v.isGlobal && v.sharedProfile != null);
        if (volume == null)
            return "No global volume found.";
        VolumeProfile profile = volume.sharedProfile;
        Undo.RecordObject(profile, "Polish Graphics");

        if (!profile.TryGet(out Tonemapping tonemapping))
            tonemapping = profile.Add<Tonemapping>();
        tonemapping.active = true;
        tonemapping.mode.Override(TonemappingMode.ACES);

        if (!profile.TryGet(out Bloom bloom))
            bloom = profile.Add<Bloom>();
        bloom.active = true;
        bloom.threshold.Override(0.95f);
        bloom.intensity.Override(0.55f);
        bloom.scatter.Override(0.68f);
        bloom.highQualityFiltering.Override(true);

        if (!profile.TryGet(out Vignette vignette))
            vignette = profile.Add<Vignette>();
        vignette.active = true;
        vignette.intensity.Override(0.24f);
        vignette.smoothness.Override(0.45f);

        // ACES is darker and punchier than neutral: lift the exposure a touch to match.
        if (!profile.TryGet(out ColorAdjustments adjust))
            adjust = profile.Add<ColorAdjustments>();
        adjust.active = true;
        adjust.postExposure.Override(0.35f);

        foreach (VolumeComponent c in profile.components)
            EditorUtility.SetDirty(c);
        EditorUtility.SetDirty(profile);
        return $"Post-processing on {profile.name}: ACES, bloom, vignette.";
    }

    private static string Pipeline()
    {
        var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
        if (asset == null)
            return "No pipeline asset.";
        var so = new SerializedObject(asset);
        SetInt(so, "m_ColorGradingMode", (int)ColorGradingMode.HighDynamicRange);
        SetInt(so, "m_AdditionalLightShadowsSupported", 1);
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(asset);
        return "HDR grading.";
    }

    private static string Renderer()
    {
        var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
        if (data == null)
            return "No renderer.";

        string note = "";
        foreach (ScriptableRendererFeature feature in data.rendererFeatures)
        {
            if (feature == null || feature.GetType().Name != "ScreenSpaceAmbientOcclusion")
                continue;
            var so = new SerializedObject(feature);
            SetFloat(so, "m_Settings.Intensity", 0.9f);
            SetFloat(so, "m_Settings.Radius", 0.5f);
            SetFloat(so, "m_Settings.DirectLightingStrength", 0.35f);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(feature);
            note += "SSAO deeper. ";
        }

        if (!data.rendererFeatures.Any(f => f is SunShaftsFeature))
        {
            var shafts = ScriptableObject.CreateInstance<SunShaftsFeature>();
            shafts.name = "Sun Shafts";
            AssetDatabase.AddObjectToAsset(shafts, data);
            AssetDatabase.SaveAssets();
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(shafts, out string _, out long id);
            var so = new SerializedObject(data);
            SerializedProperty features = so.FindProperty("m_RendererFeatures");
            features.arraySize++;
            features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = shafts;
            SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
            so.ApplyModifiedProperties();
            data.SetDirty();
            EditorUtility.SetDirty(data);
            note += "Sun shafts added.";
        }
        else
            note += "Sun shafts already on.";
        return note;
    }

    private static void SetInt(SerializedObject so, string path, int value)
    {
        SerializedProperty p = so.FindProperty(path);
        if (p != null)
            p.intValue = value;
        else
            Debug.LogWarning("GraphicsPolish: no setting " + path);
    }

    private static void SetFloat(SerializedObject so, string path, float value)
    {
        SerializedProperty p = so.FindProperty(path);
        if (p != null)
            p.floatValue = value;
        else
            Debug.LogWarning("GraphicsPolish: no setting " + path);
    }

    // ---------- The fire pit ----------

    private static string FirePit()
    {
        GameObject quest = GameObject.Find("RadioQuest");
        GameObject ocean = GameObject.Find("Ocean");
        Terrain terrain = Terrain.activeTerrain;
        Transform camp = quest != null ? quest.transform.Find("Camp") : null;
        if (camp == null || ocean == null || terrain == null)
            return "No camp for the fire.";
        float sea = ocean.transform.position.y;

        GameObject old = GameObject.Find("Camp Fire");
        if (old != null)
            Undo.DestroyObjectImmediate(old);

        // A flat, dry, open spot a few steps from the camp, toward the sea.
        Vector3 c = camp.position;
        Vector3 toSea = Vector3.forward;
        float lowest = float.MaxValue;
        for (int i = 0; i < 16; i++)
        {
            Vector3 d = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward;
            float h = Ground(terrain, c + d * 25f);
            if (h < lowest)
            {
                lowest = h;
                toSea = d;
            }
        }
        // Plants and props without colliders count too: no fire in a fern.
        Renderer[] renderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude)
            .Where(rd => rd.bounds.size.y < 40f && Vector3.Distance(rd.bounds.center, c) < 20f).ToArray();
        Vector3? best = null;
        float bestScore = float.MaxValue;
        for (float r = 3.5f; r <= 7f; r += 0.5f)
            for (int i = 0; i < 32; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 11.25f, 0f) * Vector3.forward;
                Vector3 p = c + dir * r;
                p.y = Ground(terrain, p);
                if (p.y < sea + 0.6f || Up(terrain, p) < 0.93f)
                    continue;
                bool blocked = Physics.OverlapSphere(p + Vector3.up * 0.8f, 1.5f, ~0, QueryTriggerInteraction.Ignore)
                    .Any(col => !(col is TerrainCollider));
                blocked = blocked || renderers.Any(rd => { Bounds b = rd.bounds; b.Expand(new Vector3(3f, 0f, 3f)); return b.Contains(new Vector3(p.x, b.center.y, p.z)); });
                if (blocked)
                    continue;
                float score = Vector3.Angle(dir, toSea) / 90f + Mathf.Abs(r - 4.5f) * 0.3f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
        if (best == null)
            return "No room for the fire by the camp.";

        Vector3 spot = best.Value;
        var root = new GameObject("Camp Fire");
        Undo.RegisterCreatedObjectUndo(root, "Polish Graphics");
        root.transform.position = spot;
        var random = new System.Random(77);

        Material ash = MaterialAt($"{QuestMaterials}/Ash.mat", new Color(0.07f, 0.065f, 0.06f), null, 0.05f);
        Material wood = MaterialAt($"{QuestMaterials}/Firewood.mat", new Color(0.55f, 0.45f, 0.38f),
            AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Environment/Environment_Objects/Trees/Textures/Bark_BaseColor.jpg"), 0.15f);

        // Ash and charcoal in the middle.
        GameObject bed = Primitive(PrimitiveType.Cylinder, "Ash", root.transform, ash);
        bed.transform.localPosition = new Vector3(0f, 0.01f, 0f);
        bed.transform.localScale = new Vector3(0.95f, 0.012f, 0.95f);

        // A ring of stones.
        var stone = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Environment/PolyHaven/Prefabs/rock_07.prefab");
        if (stone != null)
            for (int i = 0; i < 10; i++)
            {
                float a = i / 10f * Mathf.PI * 2f + (float)random.NextDouble() * 0.2f;
                var s = (GameObject)PrefabUtility.InstantiatePrefab(stone, root.transform);
                s.name = "Stone";
                Vector3 local = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.62f;
                Vector3 world = root.transform.TransformPoint(local);
                world.y = Ground(terrain, world) - 0.03f;
                s.transform.position = world;
                s.transform.rotation = Quaternion.Euler((float)random.NextDouble() * 20f - 10f, a * Mathf.Rad2Deg + 90f, (float)random.NextDouble() * 20f - 10f);
                s.transform.localScale = Vector3.one * (1.5f + (float)random.NextDouble() * 0.6f);
                foreach (Collider col in s.GetComponentsInChildren<Collider>())
                    Object.DestroyImmediate(col);
            }

        // Logs leaning together over the ashes.
        for (int i = 0; i < 4; i++)
        {
            float a = i / 4f * 360f + 20f;
            GameObject log = Primitive(PrimitiveType.Cylinder, "Log", root.transform, wood);
            log.transform.localScale = new Vector3(0.11f, 0.42f, 0.11f);
            log.transform.localRotation = Quaternion.Euler(0f, a, 0f) * Quaternion.Euler(58f, 0f, 0f);
            log.transform.localPosition = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0.3f, -0.18f);
        }

        root.AddComponent<CampFire>();
        var blocker = root.AddComponent<CapsuleCollider>();
        blocker.radius = 0.6f;
        blocker.height = 0.8f;
        blocker.center = new Vector3(0f, 0.4f, 0f);

        // No ferns in the flames: clear the plants round the pit.
        LeftBehindSetup.ClearGrass(spot, 3f);

        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveScene(root.scene);
        return $"Fire pit {Vector3.Distance(spot, c):0.0} m from the camp.";
    }

    private static GameObject Primitive(PrimitiveType type, string name, Transform parent, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = material;
        return go;
    }

    private static Material MaterialAt(string path, Color colour, Texture texture, float smoothness)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", colour);
        m.SetTexture("_BaseMap", texture);
        m.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(m);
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
