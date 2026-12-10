using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// The padlock's last number, found rather than told: Sunil's nine storm days become nine tally
/// scratches cut into both long sides of the antenna case on the hill, and his note on the hill
/// no longer says how many. Safe to run again.
/// </summary>
public static class StormTally
{
    private const string MaterialPath = "Assets/Environment/Quest/TallyScratch.mat";

    [MenuItem("Tools/Last Signal/Scratch The Storm Tally")]
    private static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("StormTally: stop Play mode first.");
            return;
        }
        GameObject crateObject = GameObject.Find("Crate_Antenna");
        if (crateObject == null)
        {
            Debug.LogWarning("StormTally: no Crate_Antenna in the scene.");
            return;
        }
        Transform crate = crateObject.transform;
        Transform old = crate.Find("Storm Tally");
        if (old != null)
            Object.DestroyImmediate(old.gameObject);

        // The case's box in the crate's own space, leaving out the antenna lying on it.
        bool any = false;
        var box = new Bounds();
        foreach (Renderer r in crate.GetComponentsInChildren<Renderer>())
        {
            if (r.transform.name.Contains("Antenna") || r.GetComponentInParent<QuestItem>() != null)
                continue;
            Bounds local = r.localBounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = local.center + Vector3.Scale(local.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                Vector3 p = crate.InverseTransformPoint(r.transform.TransformPoint(corner));
                if (!any) { box = new Bounds(p, Vector3.zero); any = true; }
                else box.Encapsulate(p);
            }
        }
        if (!any)
        {
            Debug.LogWarning("StormTally: found no case mesh under Crate_Antenna.");
            return;
        }

        Material scratch = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (scratch == null)
        {
            scratch = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            scratch.SetColor("_BaseColor", new Color(0.86f, 0.76f, 0.6f));
            scratch.SetFloat("_Smoothness", 0.1f);
            AssetDatabase.CreateAsset(scratch, MaterialPath);
        }

        var tally = new GameObject("Storm Tally");
        tally.transform.SetParent(crate, false);
        // Cut into the two longer sides.
        bool alongX = box.size.x >= box.size.z;
        float faceWidth = alongX ? box.size.x : box.size.z;
        float height = Mathf.Min(box.size.y * 0.45f, 0.22f);
        float spacing = faceWidth * 0.5f / 10f;
        float y = box.center.y;
        foreach (float side in new[] { -1f, 1f })
        {
            var face = new GameObject(side < 0 ? "Side A" : "Side B");
            face.transform.SetParent(tally.transform, false);
            float out_ = (alongX ? box.extents.z : box.extents.x) + 0.003f;
            face.transform.localPosition = alongX
                ? new Vector3(box.center.x, y, box.center.z + side * out_)
                : new Vector3(box.center.x + side * out_, y, box.center.z);
            // Local x of the face runs along the side; local z points out of it.
            face.transform.localRotation = Quaternion.LookRotation(alongX ? new Vector3(0, 0, side) : new Vector3(side, 0, 0));

            // ||||\ ||||  : a struck-through five, then four.
            float start = -spacing * 4.5f;
            for (int i = 0; i < 9; i++)
            {
                float x = start + spacing * (i < 4 ? i : i == 4 ? 1.5f : i + 1);
                bool strike = i == 4;
                Mark(face.transform, scratch, new Vector3(x, 0f, 0f),
                    strike ? Quaternion.Euler(0, 0, 32f) : Quaternion.Euler(0, 0, Random.Range(-6f, 6f)),
                    strike ? height * 1.05f : height * Random.Range(0.9f, 1.05f));
            }
        }

        // The hill note now leaves the counting to you.
        int notes = 0;
        foreach (JournalPage page in Object.FindObjectsByType<JournalPage>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(page);
            SerializedProperty body = so.FindProperty("body");
            if (body == null || !body.stringValue.Contains("nine days"))
                continue;
            body.stringValue = body.stringValue.Replace(
                "The storm blew for nine days without stopping. I counted every one of them, scratched into the antenna case.",
                "The storm blew for days on end. I cut a mark into the side of the antenna case for every one of them, so I would not lose count.");
            so.ApplyModifiedProperties();
            notes++;
        }

        EditorSceneManager.MarkSceneDirty(crate.gameObject.scene);
        bool saved = EditorSceneManager.SaveOpenScenes();
        Debug.Log($"StormTally: case {box.size.x:0.00}x{box.size.y:0.00}x{box.size.z:0.00} m, marks {height:0.00} m tall, {notes} note(s) changed, scene saved {saved}");
    }

    private static void Mark(Transform face, Material material, Vector3 position, Quaternion rotation, float length)
    {
        GameObject mark = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(mark.GetComponent<Collider>());
        mark.name = "Mark";
        mark.transform.SetParent(face, false);
        mark.transform.localPosition = position;
        mark.transform.localRotation = rotation;
        mark.transform.localScale = new Vector3(0.014f, length, 0.004f);
        var renderer = mark.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
}
