using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Builds the coconut tree prefab and places one on the ground near the Player.</summary>
public static class CoconutTreePlacer
{
    internal const string Folder = "Assets/Environment/Environment_Objects/coconut-tree-low-poly";
    internal const string ModelPath = Folder + "/source/coconut.fbx";
    internal const string PrefabPath = Folder + "/CoconutTree.prefab";

    // Where the tree goes relative to the Player, in metres.
    private static readonly Vector3 OffsetFromPlayer = new Vector3(3f, 0f, 3f);

    // Sink the base slightly so it doesn't float on slopes.
    private const float SinkDepth = 0.1f;

    private const float TrunkRadius = 0.15f;

    [MenuItem("Tools/Last Signal/Place Coconut Tree Near Player")]
    private static void PlaceNearPlayer()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null)
        {
            EditorUtility.DisplayDialog("Coconut Tree", "No GameObject tagged Player in the open scene. Open Level_01 first.", "OK");
            return;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) ?? CreatePrefab();
        if (prefab == null)
            return;

        Vector3 position = player.transform.position + OffsetFromPlayer;
        position.y = GroundHeight(position, player.transform.position.y) - SinkDepth;

        var tree = (GameObject)PrefabUtility.InstantiatePrefab(prefab, player.scene);
        tree.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        Undo.RegisterCreatedObjectUndo(tree, "Place Coconut Tree");

        EditorSceneManager.MarkSceneDirty(player.scene);
        Selection.activeGameObject = tree;
        SceneView.lastActiveSceneView?.FrameSelected();
    }

    private static GameObject CreatePrefab()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (model == null)
        {
            EditorUtility.DisplayDialog("Coconut Tree", $"Model not found at {ModelPath}.", "OK");
            return null;
        }

        var root = new GameObject("CoconutTree");
        var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
        visual.name = "Model";

        // The trunk leans, so two capsules follow it better than one. Sized for the
        // model imported at Scale Factor 5 (about 7.8 m tall). The fronds have no collider.
        AddTrunkCapsule(root, new Vector3(0.03f, 1.25f, 0.16f), 2.5f);
        AddTrunkCapsule(root, new Vector3(-0.03f, 3.6f, 0.4f), 2.25f);

        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject,
                StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI
                | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic
                | StaticEditorFlags.ReflectionProbeStatic);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static void AddTrunkCapsule(GameObject root, Vector3 center, float length)
    {
        var capsule = root.AddComponent<CapsuleCollider>();
        capsule.direction = 1;
        capsule.radius = TrunkRadius;
        capsule.height = length + TrunkRadius * 2f;
        capsule.center = center;
    }

    internal static float GroundHeight(Vector3 position, float fallback)
    {
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            Vector3 local = position - terrain.transform.position;
            Vector3 size = terrain.terrainData.size;
            if (local.x >= 0f && local.z >= 0f && local.x <= size.x && local.z <= size.z)
                return terrain.SampleHeight(position) + terrain.transform.position.y;
        }

        var origin = new Vector3(position.x, fallback + 50f, position.z);
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 200f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return hit.point.y;

        return fallback;
    }
}
