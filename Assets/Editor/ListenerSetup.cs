using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// The scene side of the Listener: Sunil's torch in the army crate beside the battery, and
/// his warning added to the generator note. (The Listener itself and the torch's light are
/// added in play automatically.) Safe to run again.
/// </summary>
public static class ListenerSetup
{
    private const string QuestMaterials = "Assets/Environment/Quest";
    private const string Warning =
        "One more thing. Keep the lamp lit after dark. Something walks the treeline at night when the radio hisses. It doesn't like the light.";

    [MenuItem("Tools/Last Signal/Set Up Listener (torch, warning note)")]
    private static void SetUp()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("ListenerSetup: stop Play mode first.");
            return;
        }
        GameObject quest = GameObject.Find("RadioQuest");
        if (quest == null)
        {
            Debug.LogWarning("ListenerSetup: no RadioQuest in the scene.");
            return;
        }

        string torch = Torch(quest.transform);
        string note = Note();
        EditorSceneManager.MarkSceneDirty(quest.scene);
        EditorSceneManager.SaveScene(quest.scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"ListenerSetup: {torch} {note}");
    }

    private static string Torch(Transform quest)
    {
        Transform crateRoot = quest.Find("Crate_Battery");
        PadlockCrate crate = crateRoot != null ? crateRoot.GetComponent<PadlockCrate>() : null;
        if (crate == null)
            return "No army crate for the torch.";

        Transform old = crateRoot.Find("Sunil's Torch");
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        // Beside the battery, lying across the crate.
        Transform battery = crateRoot.Cast<Transform>().FirstOrDefault(t => t.GetComponent<QuestItem>() != null);
        Vector3 local = battery != null ? battery.localPosition + new Vector3(0.24f, -0.02f, 0.05f) : new Vector3(0.2f, 0.5f, 0f);

        Material body = MaterialAt($"{QuestMaterials}/TorchBody.mat", new Color(0.17f, 0.2f, 0.14f), 0.4f, Color.black);
        Material metal = MaterialAt($"{QuestMaterials}/TorchMetal.mat", new Color(0.55f, 0.55f, 0.52f), 0.7f, Color.black);
        Material lens = MaterialAt($"{QuestMaterials}/TorchLens.mat", new Color(0.9f, 0.9f, 0.82f), 0.95f, new Color(0.25f, 0.24f, 0.2f));

        var root = new GameObject("Sunil's Torch");
        Undo.RegisterCreatedObjectUndo(root, "Set Up Listener");
        root.transform.SetParent(crateRoot, false);
        root.transform.localPosition = local;
        root.transform.localRotation = Quaternion.Euler(0f, 25f, 90f); // On its side.
        Part(root.transform, "Body", body, new Vector3(0f, 0f, 0f), new Vector3(0.07f, 0.11f, 0.07f));
        Part(root.transform, "Head", metal, new Vector3(0f, 0.135f, 0f), new Vector3(0.1f, 0.035f, 0.1f));
        Part(root.transform, "Lens", lens, new Vector3(0f, 0.172f, 0f), new Vector3(0.085f, 0.003f, 0.085f));
        Part(root.transform, "Switch", metal, new Vector3(0.036f, 0.04f, 0f), new Vector3(0.015f, 0.012f, 0.02f), PrimitiveType.Cube);
        var pickup = root.AddComponent<TorchPickup>();
        var pso = new SerializedObject(pickup);
        pso.FindProperty("range").floatValue = 2.6f;
        pso.ApplyModifiedPropertiesWithoutUndo();

        // Hidden in the crate until the lock opens.
        var so = new SerializedObject(crate);
        SerializedProperty inside = so.FindProperty("alsoInside");
        inside.arraySize = 1;
        inside.GetArrayElementAtIndex(0).objectReferenceValue = root;
        so.ApplyModifiedProperties();
        return "Torch in the army crate.";
    }

    private static void Part(Transform parent, string name, Material material, Vector3 position, Vector3 scale,
        PrimitiveType type = PrimitiveType.Cylinder)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = material;
    }

    private static string Note()
    {
        JournalPage page = Object.FindObjectsByType<JournalPage>(FindObjectsInactive.Include)
            .FirstOrDefault(p => p.name == "Note - Generator");
        if (page == null)
            return "No generator note for the warning.";
        var so = new SerializedObject(page);
        SerializedProperty body = so.FindProperty("body");
        if (body.stringValue.Contains("doesn't like the light"))
            return "The warning is already in the generator note.";
        body.stringValue = body.stringValue.TrimEnd() + "\n\n" + Warning;
        so.ApplyModifiedProperties();
        return "Warning added to the generator note.";
    }

    private static Material MaterialAt(string path, Color colour, float smoothness, Color emission)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", colour);
        m.SetFloat("_Smoothness", smoothness);
        if (emission.maxColorComponent > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
        }
        EditorUtility.SetDirty(m);
        return m;
    }
}
