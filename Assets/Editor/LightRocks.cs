using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The Poly Haven scans of the rocks, roots and driftwood carry 15k–225k triangles each, drawn
/// from anywhere on the island and again for shadows and depth. This swaps their prefabs, their
/// colliders and any loose copies in the scene to light versions (2.5k–9k triangles, made in
/// Blender with a collapse decimate; the textures and normal maps keep the surface detail).
/// Running it again changes nothing.
/// </summary>
internal static class LightRocks
{
    private const string Folder = "Assets/Environment/PolyHaven";
    private static readonly string[] Names =
    {
        "namaqualand_boulder_04", "boulder_01", "root_cluster_01", "dead_tree_trunk_02", "rock_07",
    };

    [MenuItem("Tools/Last Signal/Use Light Rocks")]
    public static void Run()
    {
        var swap = new Dictionary<Mesh, Mesh>();
        var report = new List<string>();
        foreach (string name in Names)
        {
            Mesh heavy = FirstMesh($"{Folder}/{name}/{name}_1k.gltf");
            Mesh light = FirstMesh($"{Folder}/{name}/{name}_low.gltf");
            if (heavy == null || light == null)
            {
                Debug.LogWarning($"LightRocks: missing mesh for {name} (heavy {heavy != null}, light {light != null})");
                continue;
            }
            swap[heavy] = light;
            report.Add($"{name} {Tris(heavy) / 1000}k→{Tris(light) / 1000f:F1}k");
        }

        int prefabs = 0;
        foreach (string name in Names)
        {
            string path = $"{Folder}/Prefabs/{name}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) continue;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            if (Swap(root.GetComponentsInChildren<Component>(true), swap) > 0)
            {
                PrefabUtility.SaveAsPrefabAsset(root, path);
                prefabs++;
            }
            PrefabUtility.UnloadPrefabContents(root);
        }

        // Copies in the scene: prefab instances pick up the change, but catch overrides and loose ones.
        Scene scene = SceneManager.GetActiveScene();
        int loose = 0;
        foreach (GameObject go in scene.GetRootGameObjects())
            loose += Swap(go.GetComponentsInChildren<Component>(true), swap);

        // Edits made in code don't mark the scene as changed, and SaveOpenScenes skips unchanged scenes.
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        Debug.Log($"LightRocks: {string.Join(", ", report)}; prefabs changed {prefabs}, scene components changed {loose}, scene saved {saved}");
    }

    private static int Swap(IEnumerable<Component> components, Dictionary<Mesh, Mesh> swap)
    {
        int changed = 0;
        foreach (Component c in components)
        {
            if (c is MeshFilter mf && mf.sharedMesh != null && swap.TryGetValue(mf.sharedMesh, out Mesh a))
            {
                mf.sharedMesh = a;
                EditorUtility.SetDirty(mf);
                changed++;
            }
            else if (c is MeshCollider mc && mc.sharedMesh != null && swap.TryGetValue(mc.sharedMesh, out Mesh b))
            {
                mc.sharedMesh = b;
                EditorUtility.SetDirty(mc);
                changed++;
            }
        }
        return changed;
    }

    private static Mesh FirstMesh(string path) =>
        AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault();

    private static long Tris(Mesh m)
    {
        long t = 0;
        for (int i = 0; i < m.subMeshCount; i++) t += m.GetIndexCount(i) / 3;
        return t;
    }
}
