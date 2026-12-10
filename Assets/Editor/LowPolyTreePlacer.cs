using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Pulls the trees out of the low poly tree scene (a .glb) and saves each of its 23 trees as its
/// own prefab in the Trees folder, at its size and angle in that scene. The prefabs share
/// meshes, materials and textures saved alongside them, so they keep working without the .glb.
/// Can also scatter them around the Player.
/// The scene's grass, ground and water are left behind.
/// </summary>
public static class LowPolyTreePlacer
{
    private const string ModelPath = "Assets/Environment/Environment_Objects/low_poly_tree_scene_free.glb";
    private const string TreeFolder = "Assets/Environment/Environment_Objects/Trees";
    private const string MeshFolder = TreeFolder + "/Meshes";
    private const string MaterialFolder = TreeFolder + "/Materials";
    private const string TextureFolder = TreeFolder + "/Textures";

    // Prefabs from an earlier version of this tool, which depended on the .glb.
    private const string OldPrefabFolder = "Assets/Environment/Environment_Objects/LowPolyTrees";

    private const string ParentName = "Low Poly Trees";

    // Trees in the source scene have their meshes under a node named Bark, Bark.001, ...
    private const string TreeNodePrefix = "Bark";

    // Scatter ring around the Player, in metres.
    private const float MinDistance = 6f;
    private const float MaxDistance = 35f;
    private const float MinSpacing = 5f;
    private const float MaxSlope = 30f;

    // Sink the base slightly so it doesn't float on slopes.
    private const float SinkDepth = 0.15f;

    // Keep trees this far above the sea.
    private const float ShoreClearance = 0.3f;

    [MenuItem("Tools/Last Signal/Export Low Poly Trees")]
    private static void ExportMenu()
    {
        List<GameObject> prefabs = ExportTrees();
        if (prefabs == null)
            return;

        // Trees placed earlier used prefabs the export just replaced: place them again.
        GameObject player = GameObject.FindWithTag("Player");
        if (player != null && GameObject.Find(ParentName) != null)
            PlaceTrees(player, prefabs);

        Selection.activeObject = prefabs[0];
        EditorGUIUtility.PingObject(prefabs[0]);
        Debug.Log($"Low Poly Trees: saved {prefabs.Count} tree prefabs to {TreeFolder}.");
    }

    [MenuItem("Tools/Last Signal/Place Low Poly Trees Near Player")]
    private static void PlaceNearPlayer()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null)
        {
            EditorUtility.DisplayDialog("Low Poly Trees", "No GameObject tagged Player in the open scene. Open Level_01 first.", "OK");
            return;
        }

        List<GameObject> prefabs = LoadPrefabs();
        if (prefabs.Count == 0)
            prefabs = ExportTrees();
        if (prefabs == null || prefabs.Count == 0)
            return;

        PlaceTrees(player, prefabs);
    }

    // ---------- Export ----------

    private static List<GameObject> LoadPrefabs()
    {
        if (!AssetDatabase.IsValidFolder(TreeFolder))
            return new List<GameObject>();

        return AssetDatabase.FindAssets("Tree_ t:Prefab", new[] { TreeFolder })
            .Select(guid => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(p => p != null && p.name.StartsWith("Tree_"))
            .OrderBy(p => p.name)
            .ToList();
    }

    private static List<GameObject> ExportTrees()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (model == null)
        {
            EditorUtility.DisplayDialog("Low Poly Trees", $"Model not found at {ModelPath}.", "OK");
            return null;
        }

        EnsureFolder(TreeFolder);
        EnsureFolder(MeshFolder);
        EnsureFolder(MaterialFolder);
        EnsureFolder(TextureFolder);
        DeleteOldAssets();
        Material bark = BarkMaterial();
        Material leaves = LeavesMaterial();

        // Instantiate the whole scene once at the origin to read each tree's world pose.
        var source = Object.Instantiate(model);
        source.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        source.transform.localScale = Vector3.one;

        try
        {
            List<Transform> trees = source.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name.StartsWith(TreeNodePrefix) && t.GetComponentInChildren<MeshFilter>() != null)
                .OrderBy(t => SourceNumber(t.name))
                .ToList();
            if (trees.Count == 0)
            {
                EditorUtility.DisplayDialog("Low Poly Trees", "Found no tree nodes in the model.", "OK");
                return null;
            }

            var meshes = BakeSharedMeshes(trees);
            var prefabs = new List<GameObject>();
            for (int i = 0; i < trees.Count; i++)
                prefabs.Add(CreatePrefab(trees[i], $"Tree_{i + 1:00}", meshes, bark, leaves));

            AssetDatabase.SaveAssets();
            return prefabs;
        }
        finally
        {
            Object.DestroyImmediate(source);
        }
    }

    /// <summary>Bark = 0, Bark.001 = 1, ...: the order of the trees in the source scene.</summary>
    private static int SourceNumber(string nodeName)
    {
        string name = nodeName.Split('_')[0];
        int dot = name.IndexOf('.');
        return dot >= 0 && int.TryParse(name.Substring(dot + 1), out int number) ? number : 0;
    }

    private static void EnsureFolder(string path)
    {
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'), System.IO.Path.GetFileName(path));
    }

    /// <summary>Removes prefabs and meshes from earlier versions of this tool.</summary>
    private static void DeleteOldAssets()
    {
        if (AssetDatabase.IsValidFolder(OldPrefabFolder))
            AssetDatabase.DeleteAsset(OldPrefabFolder);

        foreach (string guid in AssetDatabase.FindAssets("LowPolyTree_", new[] { TreeFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.EndsWith(".prefab") || path.StartsWith(MeshFolder + "/"))
                AssetDatabase.DeleteAsset(path);
        }
    }

    private static bool HasMaterial(MeshFilter filter, string name)
    {
        return filter.GetComponent<MeshRenderer>().sharedMaterials.Any(m => m != null && m.name.StartsWith(name));
    }

    private static string PartName(MeshFilter filter)
    {
        return HasMaterial(filter, "Bark") ? "Bark" : "Leaves";
    }

    private static string MeshKey(MeshFilter filter)
    {
        return $"{PartName(filter)}_{filter.sharedMesh.vertexCount}";
    }

    private class SharedMesh
    {
        public Mesh Mesh;

        // The matrix baked into the mesh: from the source copy's own mesh space to the
        // shared mesh's space.
        public Matrix4x4 Bake;
    }

    /// <summary>
    /// The trees are copies of a few models, each copy with identical geometry. Bake each
    /// model's bark and leaves once, upright and with the pivot at the trunk base, from the
    /// smallest copy, and share them between all the tree prefabs.
    /// </summary>
    private static Dictionary<string, SharedMesh> BakeSharedMeshes(List<Transform> trees)
    {
        var result = new Dictionary<string, SharedMesh>();
        var filters = trees
            .OrderBy(t => t.lossyScale.x)
            .SelectMany(t => t.GetComponentsInChildren<MeshFilter>().Select(f => (tree: t, filter: f)));

        foreach (var (tree, filter) in filters)
        {
            string key = MeshKey(filter);
            if (result.ContainsKey(key))
                continue;

            Vector3 basePoint = BasePoint(tree);
            Matrix4x4 bake = Matrix4x4.Translate(-basePoint) * filter.transform.localToWorldMatrix;
            result[key] = new SharedMesh
            {
                Mesh = BakeMesh(filter.sharedMesh, bake, key),
                Bake = bake,
            };
        }

        // Name them by size: the bigger model is A.
        foreach (string part in new[] { "Bark", "Leaves" })
        {
            char letter = 'A';
            foreach (var pair in result.Where(p => p.Key.StartsWith(part)).OrderByDescending(p => p.Value.Mesh.vertexCount).ToList())
            {
                string name = $"{part}_{letter++}";
                pair.Value.Mesh.name = name;
                pair.Value.Mesh = SaveAsset(pair.Value.Mesh, $"{MeshFolder}/{name}.asset");
            }
        }

        return result;
    }

    /// <summary>The bottom centre of a tree's trunk, in source world space.</summary>
    private static Vector3 BasePoint(Transform tree)
    {
        MeshFilter[] filters = tree.GetComponentsInChildren<MeshFilter>();
        Bounds bounds = WorldBounds(filters);
        MeshFilter barkFilter = filters.FirstOrDefault(f => HasMaterial(f, "Bark")) ?? filters[0];
        Bounds trunk = WorldBounds(new[] { barkFilter });
        return new Vector3(trunk.center.x, bounds.min.y, trunk.center.z);
    }

    /// <summary>
    /// One prefab per tree in the source scene, keeping its size and angle there, with the
    /// pivot at the trunk base.
    /// </summary>
    private static GameObject CreatePrefab(Transform tree, string name, Dictionary<string, SharedMesh> meshes,
        Material bark, Material leaves)
    {
        MeshFilter[] filters = tree.GetComponentsInChildren<MeshFilter>()
            .OrderBy(f => HasMaterial(f, "Bark") ? 0 : 1)
            .ToArray();
        Vector3 basePoint = BasePoint(tree);
        Bounds bounds = WorldBounds(filters);

        var root = new GameObject(name);
        float trunkRadius = 0.2f;
        foreach (MeshFilter filter in filters)
        {
            SharedMesh shared = meshes[MeshKey(filter)];

            // Shared mesh space -> this copy's mesh space -> source world -> relative to this tree's base.
            // The copies have identical geometry, so this places the shared mesh exactly where the copy was.
            Matrix4x4 local = Matrix4x4.Translate(-basePoint) * filter.transform.localToWorldMatrix * shared.Bake.inverse;

            string part = PartName(filter);
            var child = new GameObject(part);
            child.transform.SetParent(root.transform, false);
            child.transform.localPosition = local.GetPosition();
            child.transform.localRotation = local.rotation;
            child.transform.localScale = local.lossyScale;
            child.AddComponent<MeshFilter>().sharedMesh = shared.Mesh;
            child.AddComponent<MeshRenderer>().sharedMaterial = part == "Bark" ? bark : leaves;

            if (part == "Bark")
                trunkRadius = TrunkRadius(shared.Mesh) * child.transform.localScale.x;
        }

        // A capsule for the trunk only, so the player can walk under the branches.
        var capsule = root.AddComponent<CapsuleCollider>();
        capsule.direction = 1;
        capsule.radius = Mathf.Clamp(trunkRadius, 0.1f, 1.5f);
        capsule.height = bounds.size.y * 0.5f;
        capsule.center = Vector3.up * (capsule.height * 0.5f);

        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject,
                StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI
                | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic
                | StaticEditorFlags.ReflectionProbeStatic);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{TreeFolder}/{name}.prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    /// <summary>Copies a mesh with a transform applied to its vertices.</summary>
    private static Mesh BakeMesh(Mesh source, Matrix4x4 matrix, string name)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var tangents = new List<Vector4>();
        source.GetVertices(vertices);
        source.GetNormals(normals);
        source.GetTangents(tangents);

        Matrix4x4 normalMatrix = matrix.inverse.transpose;
        bool mirrored = matrix.determinant < 0f;

        for (int i = 0; i < vertices.Count; i++)
            vertices[i] = matrix.MultiplyPoint3x4(vertices[i]);
        for (int i = 0; i < normals.Count; i++)
            normals[i] = normalMatrix.MultiplyVector(normals[i]).normalized;
        for (int i = 0; i < tangents.Count; i++)
        {
            Vector3 t = matrix.MultiplyVector(tangents[i]).normalized;
            tangents[i] = new Vector4(t.x, t.y, t.z, mirrored ? -tangents[i].w : tangents[i].w);
        }

        var mesh = new Mesh { name = name, indexFormat = source.indexFormat };
        mesh.SetVertices(vertices);
        if (normals.Count > 0)
            mesh.SetNormals(normals);
        if (tangents.Count > 0)
            mesh.SetTangents(tangents);

        var uvs = new List<Vector4>();
        for (int channel = 0; channel < 8; channel++)
        {
            if (!source.HasVertexAttribute(VertexAttribute.TexCoord0 + channel))
                continue;
            source.GetUVs(channel, uvs);
            mesh.SetUVs(channel, uvs);
        }

        var colors = new List<Color>();
        source.GetColors(colors);
        if (colors.Count > 0)
            mesh.SetColors(colors);

        mesh.subMeshCount = source.subMeshCount;
        var triangles = new List<int>();
        for (int sub = 0; sub < source.subMeshCount; sub++)
        {
            source.GetTriangles(triangles, sub);
            if (mirrored)
            {
                for (int i = 0; i < triangles.Count; i += 3)
                    (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
            }
            mesh.SetTriangles(triangles, sub, false);
        }

        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>Saves an asset, or overwrites the one already there so references to it survive.</summary>
    private static T SaveAsset<T>(T asset, string path) where T : Object
    {
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        EditorUtility.CopySerialized(asset, existing);
        Object.DestroyImmediate(asset);
        EditorUtility.SetDirty(existing);
        return existing;
    }

    private static Bounds WorldBounds(IEnumerable<MeshFilter> filters)
    {
        Bounds? bounds = null;
        foreach (MeshFilter filter in filters)
        {
            Bounds b = filter.GetComponent<MeshRenderer>().bounds;
            if (bounds == null)
                bounds = b;
            else
            {
                Bounds merged = bounds.Value;
                merged.Encapsulate(b);
                bounds = merged;
            }
        }

        return bounds ?? new Bounds();
    }

    /// <summary>Measures the trunk near the ground, where it isn't spread out by branches.</summary>
    private static float TrunkRadius(Mesh bark)
    {
        Bounds bounds = bark.bounds;
        float cutoff = bounds.min.y + bounds.size.y * 0.1f;
        float radius = 0f;
        foreach (Vector3 v in bark.vertices)
        {
            if (v.y <= cutoff)
                radius = Mathf.Max(radius, new Vector2(v.x, v.z).magnitude);
        }

        return radius > 0f ? Mathf.Clamp(radius * 0.8f, 0.1f, 1f) : 0.2f;
    }

    // ---------- Materials ----------

    // Values from the .glb. URP Lit can't read glTF's packed roughness map, so the bark
    // uses a constant smoothness instead.
    private static Material BarkMaterial()
    {
        Material material = LitMaterial("LowPolyTree_Bark",
            Texture($"{TextureFolder}/Bark_BaseColor.jpg", false),
            Texture($"{TextureFolder}/Bark_Normal.png", true));
        material.SetFloat("_Smoothness", 0.2f);
        return material;
    }

    private static Material LeavesMaterial()
    {
        Material material = LitMaterial("LowPolyTree_Leaves",
            Texture($"{TextureFolder}/Leaves_BaseColor.png", false),
            Texture($"{TextureFolder}/Leaves_Normal.png", true));
        material.SetFloat("_Smoothness", 0.5f);

        // Cut out the leaf shapes from the texture's alpha.
        material.SetFloat("_AlphaClip", 1f);
        material.SetFloat("_Cutoff", 0.5f);
        material.EnableKeyword("_ALPHATEST_ON");
        material.renderQueue = (int)RenderQueue.AlphaTest;
        material.SetOverrideTag("RenderType", "TransparentCutout");
        return material;
    }

    private static Material LitMaterial(string name, Texture2D baseMap, Texture2D normalMap)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }

        material.SetColor("_BaseColor", Color.white);
        material.SetTexture("_BaseMap", baseMap);
        material.SetFloat("_Metallic", 0f);
        if (normalMap != null)
        {
            material.SetTexture("_BumpMap", normalMap);
            material.EnableKeyword("_NORMALMAP");
        }

        // Both glTF materials are double-sided: the leaf cards are seen from both sides.
        material.SetFloat("_Cull", (float)CullMode.Off);
        material.doubleSidedGI = true;

        EditorUtility.SetDirty(material);
        return material;
    }

    private static Texture2D Texture(string path, bool isNormalMap)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning($"Low Poly Trees: texture missing at {path}.");
            return null;
        }

        TextureImporterType type = isNormalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (importer.textureType != type)
        {
            importer.textureType = type;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ---------- Placement ----------

    /// <summary>Scatters each tree once around the Player, at its size in the source scene.</summary>
    private static void PlaceTrees(GameObject player, List<GameObject> prefabs)
    {
        // Replace an earlier run's trees.
        GameObject old = GameObject.Find(ParentName);
        if (old != null)
            Undo.DestroyObjectImmediate(old);

        var parent = new GameObject(ParentName);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(parent, player.scene);
        Undo.RegisterCreatedObjectUndo(parent, "Place Low Poly Trees");

        float sea = SeaLevel();
        Vector3 center = player.transform.position;
        var placed = new List<Vector3>();
        int count = prefabs.Count;
        var random = new System.Random(1234);

        int attempts = 0;
        while (placed.Count < count && attempts++ < count * 200)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float distance = Mathf.Lerp(MinDistance, MaxDistance, Mathf.Sqrt((float)random.NextDouble()));
            Vector3 position = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;

            if (!TryGround(position, out position, out Vector3 normal))
                continue;
            if (position.y < sea + ShoreClearance)
                continue;
            if (Vector3.Angle(normal, Vector3.up) > MaxSlope)
                continue;
            if (placed.Any(p => (p - position).sqrMagnitude < MinSpacing * MinSpacing))
                continue;

            var tree = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[placed.Count], parent.transform);
            tree.transform.SetPositionAndRotation(
                position + Vector3.down * SinkDepth,
                Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f));
            placed.Add(position);
        }

        EditorSceneManager.MarkSceneDirty(player.scene);
        Selection.activeGameObject = parent;
        SceneView.lastActiveSceneView?.FrameSelected();

        if (placed.Count < count)
            Debug.LogWarning($"Low Poly Trees: placed {placed.Count} of {count}; not enough dry, flat ground near the Player.");
        else
            Debug.Log($"Low Poly Trees: placed {placed.Count} trees around the Player.");
    }

    private static bool TryGround(Vector3 position, out Vector3 ground, out Vector3 normal)
    {
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            Vector3 local = position - terrain.transform.position;
            Vector3 size = terrain.terrainData.size;
            if (local.x < 0f || local.z < 0f || local.x > size.x || local.z > size.z)
                continue;

            ground = new Vector3(position.x, terrain.SampleHeight(position) + terrain.transform.position.y, position.z);
            normal = terrain.terrainData.GetInterpolatedNormal(local.x / size.x, local.z / size.z);
            return true;
        }

        ground = position;
        normal = Vector3.up;
        return false;
    }

    /// <summary>The highest water surface in the scene, or -infinity without water.</summary>
    private static float SeaLevel()
    {
        float sea = float.NegativeInfinity;
        foreach (WaterVolume water in Object.FindObjectsByType<WaterVolume>(FindObjectsSortMode.None))
            sea = Mathf.Max(sea, water.SurfaceHeight);
        return sea;
    }
}
