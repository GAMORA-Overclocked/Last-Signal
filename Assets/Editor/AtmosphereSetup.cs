using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Adds the sky, the day/night clock and the ambient sound to the open level.</summary>
public static class AtmosphereSetup
{
    private const string SkyShaderPath = "Assets/Environment/Sky/Sky.shader";
    private const string SkyMaterialPath = "Assets/Environment/Sky/Sky.mat";

    [MenuItem("Tools/Last Signal/Set Up Atmosphere")]
    private static void SetUp()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("AtmosphereSetup: stop Play mode first.");
            return;
        }

        var material = AssetDatabase.LoadAssetAtPath<Material>(SkyMaterialPath);
        if (material == null)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(SkyShaderPath);
            material = new Material(shader) { name = "Sky" };
            AssetDatabase.CreateAsset(material, SkyMaterialPath);
        }

        Light sun = RenderSettings.sun;
        if (sun == null)
        {
            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (light.type == LightType.Directional) { sun = light; break; }
        }
        if (sun != null)
        {
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
        }

        RenderSettings.skybox = material;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;

        GameObject root = GameObject.Find("Atmosphere");
        if (root != null)
            Undo.DestroyObjectImmediate(root);
        root = new GameObject("Atmosphere");
        Undo.RegisterCreatedObjectUndo(root, "Create Atmosphere");

        var clock = root.AddComponent<TimeOfDay>();
        var so = new SerializedObject(clock);
        so.FindProperty("sun").objectReferenceValue = sun;
        so.FindProperty("skyMaterial").objectReferenceValue = material;
        so.ApplyModifiedPropertiesWithoutUndo();

        var audioObject = new GameObject("Ambient Audio");
        audioObject.transform.SetParent(root.transform, false);
        audioObject.AddComponent<AudioSource>();
        audioObject.AddComponent<AmbientAudio>();

        // Longer shadows so palms on the far side of a clearing still ground themselves.
        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp && urp.shadowDistance < 120f)
        {
            urp.shadowDistance = 120f;
            EditorUtility.SetDirty(urp);
            AssetDatabase.SaveAssets();
        }

        // Preview the afternoon look in the editor too.
        clock.JumpTo(0f);

        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveScene(root.scene);
        Debug.Log("AtmosphereSetup: sky, clock and ambient audio ready.");
    }

    [MenuItem("Tools/Last Signal/Preview Time/Afternoon")] private static void P0() => Preview(0f);
    [MenuItem("Tools/Last Signal/Preview Time/Golden Hour")] private static void P1() => Preview(1f);
    [MenuItem("Tools/Last Signal/Preview Time/Sunset")] private static void P2() => Preview(2f);
    [MenuItem("Tools/Last Signal/Preview Time/Night")] private static void P3() => Preview(3f);

    private static void Preview(float time)
    {
        var clock = Object.FindAnyObjectByType<TimeOfDay>();
        if (clock == null)
        {
            Debug.LogWarning("AtmosphereSetup: run Set Up Atmosphere first.");
            return;
        }

        clock.JumpTo(time);
        SceneView.RepaintAll();
    }
}
