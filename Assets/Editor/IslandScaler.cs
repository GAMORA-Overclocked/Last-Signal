using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Shrinks the island: scales the terrain's width and length about its centre and moves
/// everything placed on it (palms, props, quest objects, the player) with it, keeping each
/// object's height above the ground. The terrain's height is kept, so the hills stay tall.
/// Works on a copy of the terrain data; the original asset from the island pack is untouched.
/// </summary>
public static class IslandScaler
{
    private const float Factor = 0.6f;
    private const string CopyPath = "Assets/Environment/Island/IslandTerrain.asset";

    [MenuItem("Tools/Last Signal/Scale Island (0.6x)")]
    private static void Scale()
    {
        Terrain terrain = Terrain.activeTerrain;
        if (terrain == null)
        {
            Debug.LogWarning("IslandScaler: no terrain in the scene.");
            return;
        }

        string current = AssetDatabase.GetAssetPath(terrain.terrainData);
        if (current == CopyPath)
        {
            Debug.LogWarning("IslandScaler: the island is already scaled. Point the terrain back at the original data first.");
            return;
        }

        List<Transform> placed = Placements();
        // Remember how high each object sits above the ground before anything moves.
        var lift = placed.ToDictionary(t => t, t => t.position.y - CoconutTreePlacer.GroundHeight(t.position, t.position.y));

        // Copy the terrain data and point the terrain at the copy.
        if (!AssetDatabase.IsValidFolder("Assets/Environment/Island"))
            AssetDatabase.CreateFolder("Assets/Environment", "Island");
        AssetDatabase.CopyAsset(current, CopyPath);
        var data = AssetDatabase.LoadAssetAtPath<TerrainData>(CopyPath);

        Undo.RecordObject(terrain, "Scale Island");
        Undo.RecordObject(terrain.transform, "Scale Island");
        var collider = terrain.GetComponent<TerrainCollider>();
        if (collider != null)
            Undo.RecordObject(collider, "Scale Island");

        Vector3 size = data.size;
        Vector3 centre = terrain.transform.position + new Vector3(size.x, 0f, size.z) * 0.5f;
        Vector3 newSize = new Vector3(size.x * Factor, size.y, size.z * Factor);
        data.size = newSize;
        terrain.terrainData = data;
        if (collider != null)
            collider.terrainData = data;
        terrain.transform.position = centre - new Vector3(newSize.x, 0f, newSize.z) * 0.5f;
        EditorUtility.SetDirty(data);
        terrain.Flush();

        foreach (Transform t in placed)
        {
            Undo.RecordObject(t, "Scale Island");
            Vector3 p = t.position;
            p.x = centre.x + (p.x - centre.x) * Factor;
            p.z = centre.z + (p.z - centre.z) * Factor;
            p.y = CoconutTreePlacer.GroundHeight(p, p.y) + lift[t];
            t.position = p;
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        EditorSceneManager.SaveScene(terrain.gameObject.scene);
        Debug.Log($"IslandScaler: terrain {size.x:0}x{size.z:0} m -> {newSize.x:0}x{newSize.z:0} m, moved {placed.Count} objects.");
    }

    /// <summary>
    /// Second pass, 1500 m to 900 m. The width shrinks to 0.6 again, and this time the hills
    /// are lowered toward the sea as well (heights above and below the sea times 0.55), so the
    /// slopes stay walkable and the coastline keeps its shape.
    /// </summary>
    [MenuItem("Tools/Last Signal/Shrink Island Again (900 m)")]
    private static void ShrinkAgain()
    {
        const float heightFactor = 0.55f;
        Terrain terrain = Terrain.activeTerrain;
        if (terrain == null || AssetDatabase.GetAssetPath(terrain.terrainData) != CopyPath)
        {
            Debug.LogWarning("IslandScaler: run Scale Island (0.6x) first; the terrain must use " + CopyPath);
            return;
        }
        TerrainData data = terrain.terrainData;
        if (data.size.x < 1200f)
        {
            Debug.LogWarning($"IslandScaler: the island is already {data.size.x:0} m across.");
            return;
        }

        GameObject ocean = GameObject.Find("Ocean");
        float sea = ocean != null ? ocean.transform.position.y : 0f;

        List<Transform> placed = Placements();
        var lift = placed.ToDictionary(t => t, t => t.position.y - CoconutTreePlacer.GroundHeight(t.position, t.position.y));
        var wet = new HashSet<Transform>(placed.Where(t => CoconutTreePlacer.GroundHeight(t.position, t.position.y) < sea - 0.3f));

        Undo.RegisterCompleteObjectUndo(data, "Shrink Island Again");
        Undo.RecordObject(terrain.transform, "Shrink Island Again");

        // Lower the hills toward the sea, keeping the shoreline where it is.
        int res = data.heightmapResolution;
        float[,] heights = data.GetHeights(0, 0, res, res);
        float baseY = terrain.transform.position.y;
        float sizeY = data.size.y;
        for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                float world = baseY + heights[z, x] * sizeY;
                float lowered = sea + (world - sea) * heightFactor;
                heights[z, x] = Mathf.Clamp01((lowered - baseY) / sizeY);
            }
        data.SetHeights(0, 0, heights);

        Vector3 size = data.size;
        Vector3 centre = terrain.transform.position + new Vector3(size.x, 0f, size.z) * 0.5f;
        Vector3 newSize = new Vector3(size.x * Factor, size.y, size.z * Factor);
        data.size = newSize;
        terrain.transform.position = centre - new Vector3(newSize.x, 0f, newSize.z) * 0.5f;
        EditorUtility.SetDirty(data);
        terrain.Flush();

        foreach (Transform t in placed)
        {
            Undo.RecordObject(t, "Shrink Island Again");
            Vector3 p = t.position;
            p.x = centre.x + (p.x - centre.x) * Factor;
            p.z = centre.z + (p.z - centre.z) * Factor;
            float ground = CoconutTreePlacer.GroundHeight(p, p.y);
            // Things in the sea keep their height (they float); the rest stay on the ground.
            p.y = wet.Contains(t) ? Mathf.Max(p.y, ground + 0.2f) : ground + lift[t];
            t.position = p;
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        EditorSceneManager.SaveScene(terrain.gameObject.scene);
        Debug.Log($"IslandScaler: terrain {size.x:0} m -> {newSize.x:0} m, hills x{heightFactor}, moved {placed.Count} objects.");
    }

    // Everything that stands on the island, at the level where it was placed, so no object
    // is moved twice (once on its own and once with its parent).
    private static List<Transform> Placements()
    {
        var list = new List<Transform>();
        void Children(string path, params string[] skip)
        {
            GameObject group = GameObject.Find(path);
            if (group == null)
                return;
            foreach (Transform child in group.transform)
                if (!skip.Contains(child.name))
                    list.Add(child);
        }

        foreach (string root in new[] { "Player", "CoconutTree" })
        {
            GameObject go = GameObject.Find(root);
            if (go != null && go.transform.parent == null)
                list.Add(go.transform);
        }

        Children("CoconutTrees");
        Children("RadioQuest", "Story");
        Children("RadioQuest/Story");
        GameObject dressing = GameObject.Find("Island Dressing");
        if (dressing != null)
            foreach (Transform group in dressing.transform)
                list.AddRange(group.Cast<Transform>());
        return list;
    }
}
