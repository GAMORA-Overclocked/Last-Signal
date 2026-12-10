using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Makes coconut tree variants from the intact CoconutTree prefab: each one only changes
/// height, girth and lean of the whole tree, so the crown is never cut or re-attached.
/// </summary>
public static class CoconutTreeVariants
{
    private const string VariantFolder = CoconutTreePlacer.Folder + "/Variants";

    private struct Variant
    {
        public string Name;
        public float Height;   // Y scale
        public float Girth;    // X/Z scale
        public float Lean;     // degrees the whole tree tilts

        public Variant(string name, float height, float girth, float lean)
        {
            Name = name; Height = height; Girth = girth; Lean = lean;
        }
    }

    private static readonly Variant[] Variants =
    {
        new Variant("CoconutTree_Tall",     1.30f, 0.95f,  3f),
        new Variant("CoconutTree_Medium",   1.10f, 1.00f,  7f),
        new Variant("CoconutTree_Short",    0.85f, 1.10f,  5f),
        new Variant("CoconutTree_Leaning",  1.15f, 1.00f, 14f),
    };

    // Ring of trees around the Player, metres from the Player.
    private const float MinDistance = 7f;
    private const float MaxDistance = 16f;
    private const int TreesToPlace = 6;

    // Leaning trees need their base pushed a bit deeper so the low side doesn't float.
    private const float SinkDepth = 0.25f;

    [MenuItem("Tools/Last Signal/Build Coconut Tree Variants")]
    public static void BuildVariants()
    {
        GameObject basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CoconutTreePlacer.PrefabPath);
        if (basePrefab == null)
        {
            EditorUtility.DisplayDialog("Coconut Trees", $"Base prefab not found at {CoconutTreePlacer.PrefabPath}.", "OK");
            return;
        }

        if (!AssetDatabase.IsValidFolder(VariantFolder))
            AssetDatabase.CreateFolder(CoconutTreePlacer.Folder, "Variants");

        foreach (Variant v in Variants)
        {
            var root = new GameObject(v.Name);
            var tree = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab, root.transform);
            tree.name = "Tree";
            // Unity applies scale before rotation, so the lean never shears the mesh.
            tree.transform.localScale = new Vector3(v.Girth, v.Height, v.Girth);
            tree.transform.localRotation = Quaternion.Euler(v.Lean, 0f, 0f);

            PrefabUtility.SaveAsPrefabAsset(root, $"{VariantFolder}/{v.Name}.prefab");
            Object.DestroyImmediate(root);
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"Coconut Trees: built {Variants.Length} variants in {VariantFolder}.");
    }

    [MenuItem("Tools/Last Signal/Place Coconut Tree Variants Near Player")]
    public static void PlaceNearPlayer()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null)
        {
            EditorUtility.DisplayDialog("Coconut Trees", "No GameObject tagged Player in the open scene. Open Level_01 first.", "OK");
            return;
        }

        if (!AssetDatabase.IsValidFolder(VariantFolder))
            BuildVariants();

        var prefabs = new GameObject[Variants.Length];
        for (int i = 0; i < Variants.Length; i++)
            prefabs[i] = AssetDatabase.LoadAssetAtPath<GameObject>($"{VariantFolder}/{Variants[i].Name}.prefab");

        var parent = new GameObject("CoconutTrees");
        SceneManager_Move(parent, player);
        Undo.RegisterCreatedObjectUndo(parent, "Place Coconut Trees");

        Vector3 center = player.transform.position;
        for (int i = 0; i < TreesToPlace; i++)
        {
            // Spread evenly round the player with some jitter, so they don't clump.
            // Keep trying until the spot is dry sand, not sea.
            Vector3 position = center;
            bool found = false;
            for (int attempt = 0; attempt < 40 && !found; attempt++)
            {
                float angle = (i + Random.Range(-0.45f, 0.45f)) / TreesToPlace * Mathf.PI * 2f;
                float distance = Random.Range(MinDistance, MaxDistance);
                position = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                found = IsDry(position, center.y);
            }

            if (!found)
                continue;

            position.y = CoconutTreePlacer.GroundHeight(position, center.y) - SinkDepth;

            GameObject prefab = prefabs[i % prefabs.Length];
            var tree = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.transform);
            tree.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        }

        EditorSceneManager.MarkSceneDirty(player.scene);
        Selection.activeGameObject = parent;
        SceneView.lastActiveSceneView?.FrameSelected();
    }

    [MenuItem("Tools/Last Signal/Move Coconut Trees Out of Water")]
    public static void MoveTreesOutOfWater()
    {
        GameObject[] trees = FindCoconutTrees();
        int moved = 0, stuck = 0;

        foreach (GameObject tree in trees)
        {
            Vector3 start = tree.transform.position;
            if (IsDry(start, start.y))
                continue;

            if (TryFindDrySpot(tree, trees, out Vector3 spot))
            {
                Undo.RecordObject(tree.transform, "Move Coconut Trees Out of Water");
                spot.y = CoconutTreePlacer.GroundHeight(spot, start.y) - SinkDepth;
                tree.transform.position = spot;
                EditorSceneManager.MarkSceneDirty(tree.scene);
                moved++;
            }
            else
            {
                stuck++;
            }
        }

        Debug.Log($"Coconut Trees: moved {moved} out of the water" + (stuck > 0 ? $", {stuck} found no dry sand nearby." : "."));
    }

    // The sand must sit this far above the sea, all round the trunk, to count as dry.
    private const float DryMargin = 0.5f;
    private const float DryCheckRadius = 2f;
    private const float MinTreeSpacing = 4f;
    private const float SearchRadius = 40f;

    private static bool IsDry(Vector3 position, float fallbackHeight)
    {
        float sea = SeaLevel();
        if (float.IsNegativeInfinity(sea))
            return true;

        for (int i = 0; i <= 8; i++)
        {
            Vector3 p = position;
            if (i > 0)
            {
                float angle = i * Mathf.PI / 4f;
                p += new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * DryCheckRadius;
            }

            if (CoconutTreePlacer.GroundHeight(p, fallbackHeight) < sea + DryMargin)
                return false;
        }

        return true;
    }

    private static bool TryFindDrySpot(GameObject tree, GameObject[] others, out Vector3 spot)
    {
        Vector3 start = tree.transform.position;
        for (float r = 2f; r <= SearchRadius; r += 2f)
        {
            for (int a = 0; a < 24; a++)
            {
                float angle = a * Mathf.PI / 12f;
                spot = start + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * r;
                if (IsDry(spot, start.y) && FarFromOthers(spot, tree, others))
                    return true;
            }
        }

        spot = start;
        return false;
    }

    private static bool FarFromOthers(Vector3 spot, GameObject self, GameObject[] others)
    {
        foreach (GameObject other in others)
        {
            if (other == self)
                continue;

            Vector3 d = other.transform.position - spot;
            d.y = 0f;
            if (d.magnitude < MinTreeSpacing)
                return false;
        }

        return true;
    }

    private static GameObject[] FindCoconutTrees()
    {
        var trees = new System.Collections.Generic.List<GameObject>();
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            GameObject go = t.gameObject;
            if (!PrefabUtility.IsOutermostPrefabInstanceRoot(go))
                continue;

            string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
            if (path.StartsWith(CoconutTreePlacer.Folder) && path.EndsWith(".prefab"))
                trees.Add(go);
        }

        return trees.ToArray();
    }

    // WaterVolume only registers itself in Play mode, so look the sea up directly here.
    private static float SeaLevel()
    {
        float level = float.NegativeInfinity;
        foreach (WaterVolume water in Object.FindObjectsByType<WaterVolume>(FindObjectsSortMode.None))
            level = Mathf.Max(level, water.SurfaceHeight);
        return level;
    }

    private static void SceneManager_Move(GameObject go, GameObject inSceneOf)
    {
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, inSceneOf.scene);
    }
}
