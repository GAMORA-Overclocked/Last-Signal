using System.Collections.Generic;
using TreeEditor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds a second coconut tree. Its trunk comes from Unity's Tree Creator, and its crown
/// (fronds and coconuts) comes from the coconut-tree-low-poly model.
/// </summary>
/// <remarks>
/// Tree Creator's own Tree component needs Built-in pipeline shaders, which render pink in URP.
/// So the generated trunk is baked into a plain mesh that uses the URP bark material.
/// </remarks>
public static class CurvedCoconutTreeBuilder
{
    private const string Folder = CoconutTreePlacer.Folder;
    private const string PrefabPath = Folder + "/CoconutTree_Curved.prefab";
    private const string MeshFolder = Folder + "/Meshes";
    private const string MeshPath = MeshFolder + "/CoconutTree_Curved.asset";
    private const string BarkMaterialPath = Folder + "/Materials/CoconutTree_Bark.mat";
    private const string LeafMaterialPath = Folder + "/Materials/CoconutTree_Leaves.mat";

    // Trunk shape.
    private const int TrunkSeed = 4217;
    private const float TrunkHeight = 6.8f;
    private const float TrunkBaseRadius = 0.2f;
    private const float TrunkTopRadiusScale = 0.6f;
    // Sideways drift of the top of the trunk. The trunk arcs up to it.
    private const float TrunkLean = 1.4f;
    private const float TrunkCrinkle = 0.06f;
    private const float TrunkNoise = 0.12f;
    private const float RootFlareSize = 0.55f;
    private const float RootFlareHeight = 0.1f;

    // In the imported model (Scale Factor 5) the original trunk ends 4.76 m up. Everything that
    // reaches above this height is crown: fronds, coconuts and the stub they grow from.
    private const float CrownCutHeight = 5f;

    // Sink the crown into the trunk top so there is no gap between them.
    private const float CrownSink = 0.08f;

    private const int ColliderSegments = 3;

    // Where the tree goes relative to the first coconut tree, in metres.
    private static readonly Vector3 OffsetFromFirstTree = new Vector3(3.5f, 0f, -2.5f);

    // Used when the first tree isn't in the open scene. Matches where it is placed near the Player.
    private static readonly Vector3 FirstTreeOffsetFromPlayer = new Vector3(3f, 0f, 3f);

    private const float SinkDepth = 0.1f;

    [MenuItem("Tools/Last Signal/Place Curved Coconut Tree")]
    private static void Place()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null)
        {
            EditorUtility.DisplayDialog("Coconut Tree", "No GameObject tagged Player in the open scene. Open Level_01 first.", "OK");
            return;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) ?? Build();
        if (prefab == null)
            return;

        Transform firstTree = FindFirstTree(player.scene);
        Vector3 anchor = firstTree != null
            ? firstTree.position
            : player.transform.position + FirstTreeOffsetFromPlayer;

        Vector3 position = anchor + OffsetFromFirstTree;
        position.y = CoconutTreePlacer.GroundHeight(position, anchor.y) - SinkDepth;

        var tree = (GameObject)PrefabUtility.InstantiatePrefab(prefab, player.scene);
        tree.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        Undo.RegisterCreatedObjectUndo(tree, "Place Curved Coconut Tree");

        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(player.scene);
        Selection.activeGameObject = tree;
        SceneView.lastActiveSceneView?.FrameSelected();
    }

    /// <summary>Regenerates the meshes and prefab. Placed trees update with it.</summary>
    [MenuItem("Tools/Last Signal/Rebuild Curved Coconut Tree Prefab")]
    private static GameObject Build()
    {
        var bark = AssetDatabase.LoadAssetAtPath<Material>(BarkMaterialPath);
        var leaves = AssetDatabase.LoadAssetAtPath<Material>(LeafMaterialPath);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(CoconutTreePlacer.ModelPath);
        if (bark == null || leaves == null || model == null)
        {
            EditorUtility.DisplayDialog("Coconut Tree", "Missing the coconut model or its materials in " + Folder + ".", "OK");
            return null;
        }

        Mesh trunk = GenerateTrunk(bark);
        Vector3 trunkTop = RingCenter(trunk.vertices, trunk.bounds.max.y, 0.03f);
        Mesh crown = ExtractCrown(model, trunkTop + Vector3.down * CrownSink, bark, leaves);

        if (!AssetDatabase.IsValidFolder(MeshFolder))
            AssetDatabase.CreateFolder(Folder, "Meshes");
        AssetDatabase.DeleteAsset(MeshPath);
        AssetDatabase.CreateAsset(trunk, MeshPath);
        AssetDatabase.AddObjectToAsset(crown, MeshPath);
        AssetDatabase.SaveAssets();

        var root = new GameObject("CoconutTree_Curved");
        AddMeshChild(root, "Trunk", trunk, new[] { bark });
        AddMeshChild(root, "Crown", crown, new[] { bark, leaves });
        AddTrunkColliders(root, trunk.vertices, trunk.bounds);

        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject,
                StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI
                | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic
                | StaticEditorFlags.ReflectionProbeStatic);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    /// <summary>Generates a trunk with Tree Creator, then bends it into an arc.</summary>
    private static Mesh GenerateTrunk(Material bark)
    {
        var data = ScriptableObject.CreateInstance<TreeData>();
        var materials = new List<TreeMaterial>();
        var vertices = new List<TreeVertex>();
        var triangles = new List<TreeTriangle>();
        try
        {
            data.Initialize();
            data.root.seed = TrunkSeed;
            data.root.adaptiveLODQuality = 1f;
            data.root.enableAmbientOcclusion = false;
            data.root.enableWelding = false;
            data.root.enableMaterialOptimize = false;

            // Initialize() adds one branch group, which is the trunk.
            TreeGroupBranch trunk = data.branchGroups[0];
            trunk.geometryMode = TreeGroupBranch.GeometryMode.Branch;
            trunk.materialBranch = bark;
            trunk.height = new Vector2(TrunkHeight, TrunkHeight);
            trunk.radius = TrunkBaseRadius;
            trunk.radiusCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.15f, 0.85f), new Keyframe(1f, TrunkTopRadiusScale));
            trunk.capSmoothing = 0f;
            trunk.crinklyness = TrunkCrinkle;
            trunk.seekBlend = 0f;
            trunk.noise = TrunkNoise;
            trunk.noiseScaleU = 0.4f;
            trunk.noiseScaleV = 0.15f;
            trunk.flareSize = RootFlareSize;
            trunk.flareHeight = RootFlareHeight;
            trunk.flareNoise = 0.4f;
            trunk.breakingChance = 0f;

            data.UpdateMesh(Matrix4x4.identity, materials, vertices, triangles, new List<TreeAOSphere>(),
                0, data.root.adaptiveLODQuality, data.root.aoDensity);
        }
        finally
        {
            Object.DestroyImmediate(data);
        }

        int count = vertices.Count;
        var positions = new Vector3[count];
        var normals = new Vector3[count];
        var tangents = new Vector4[count];
        var uvs = new Vector2[count];
        float minY = float.MaxValue, maxY = float.MinValue;
        for (int i = 0; i < count; i++)
        {
            minY = Mathf.Min(minY, vertices[i].pos.y);
            maxY = Mathf.Max(maxY, vertices[i].pos.y);
        }

        // Normalise to the intended height whatever units Tree Creator used, with the base at y = 0.
        float scale = TrunkHeight / Mathf.Max(0.01f, maxY - minY);
        for (int i = 0; i < count; i++)
        {
            TreeVertex v = vertices[i];
            Vector3 p = (v.pos - Vector3.up * minY) * scale;

            // Shear sideways by Lean * t^2: upright at the base, arcing towards the top.
            float t = p.y / TrunkHeight;
            float slope = 2f * TrunkLean * t / TrunkHeight;
            p.x += TrunkLean * t * t;

            Vector3 n = new Vector3(v.nor.x, v.nor.y - slope * v.nor.x, v.nor.z).normalized;
            Vector3 tan = new Vector3(v.tangent.x + slope * v.tangent.y, v.tangent.y, v.tangent.z).normalized;

            positions[i] = p;
            normals[i] = n;
            tangents[i] = new Vector4(tan.x, tan.y, tan.z, v.tangent.w < 0f ? -1f : 1f);
            uvs[i] = v.uv0;
        }

        var indices = new List<int>(triangles.Count * 3);
        foreach (TreeTriangle tri in triangles)
            indices.AddRange(tri.v);

        var mesh = new Mesh { name = "CurvedTrunk" };
        if (count > 65000)
            mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(positions);
        mesh.SetNormals(normals);
        mesh.SetTangents(tangents);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// Copies the fronds and coconuts out of the imported model, without its trunk, and moves
    /// them so the base of the crown sits on <paramref name="attachPoint"/>.
    /// Submesh 0 uses the bark material and submesh 1 the leaf material.
    /// </summary>
    private static Mesh ExtractCrown(GameObject model, Vector3 attachPoint, Material bark, Material leaves)
    {
        var positions = new List<Vector3>();
        var normals = new List<Vector3>();
        var tangents = new List<Vector4>();
        var uvs = new List<Vector2>();
        var barkTriangles = new List<int>();
        var leafTriangles = new List<int>();

        GameObject instance = Object.Instantiate(model);
        try
        {
            foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>())
            {
                Mesh source = filter.sharedMesh;
                Material[] sourceMaterials = filter.GetComponent<MeshRenderer>().sharedMaterials;
                Matrix4x4 toRoot = instance.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;

                Vector3[] sv = source.vertices;
                Vector3[] sn = source.normals;
                Vector4[] st = source.tangents;
                Vector2[] su = source.uv;
                var moved = new Vector3[sv.Length];
                for (int i = 0; i < sv.Length; i++)
                    moved[i] = toRoot.MultiplyPoint3x4(sv[i]);

                var remap = new Dictionary<int, int>();
                for (int s = 0; s < source.subMeshCount; s++)
                {
                    Material material = s < sourceMaterials.Length ? sourceMaterials[s] : null;
                    bool isLeaf = material == leaves
                        || (material != null && material.name.ToLowerInvariant().Contains("leaf"));
                    List<int> target = isLeaf ? leafTriangles : barkTriangles;

                    int[] tris = source.GetTriangles(s);
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                        if (Mathf.Max(moved[a].y, moved[b].y, moved[c].y) <= CrownCutHeight)
                            continue;

                        foreach (int index in new[] { a, b, c })
                        {
                            if (!remap.TryGetValue(index, out int newIndex))
                            {
                                newIndex = positions.Count;
                                remap[index] = newIndex;
                                positions.Add(moved[index]);
                                normals.Add(sn.Length > index ? toRoot.MultiplyVector(sn[index]).normalized : Vector3.up);
                                Vector4 tangent = st.Length > index ? st[index] : new Vector4(1f, 0f, 0f, 1f);
                                Vector3 tangentDir = toRoot.MultiplyVector(tangent).normalized;
                                tangents.Add(new Vector4(tangentDir.x, tangentDir.y, tangentDir.z, tangent.w));
                                uvs.Add(su.Length > index ? su[index] : Vector2.zero);
                            }

                            target.Add(newIndex);
                        }
                    }
                }
            }
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }

        // The lowest ring of the crown is where the original trunk ended.
        float lowest = float.MaxValue;
        foreach (Vector3 p in positions)
            lowest = Mathf.Min(lowest, p.y);
        Vector3 shift = attachPoint - RingCenter(positions.ToArray(), lowest, 0.03f);
        for (int i = 0; i < positions.Count; i++)
            positions[i] += shift;

        var mesh = new Mesh { name = "Crown" };
        if (positions.Count > 65000)
            mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(positions);
        mesh.SetNormals(normals);
        mesh.SetTangents(tangents);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(barkTriangles, 0);
        mesh.SetTriangles(leafTriangles, 1);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>Capsules along the arc of the trunk. The crown has no collider.</summary>
    private static void AddTrunkColliders(GameObject root, Vector3[] vertices, Bounds bounds)
    {
        // Skip the root flare so its spread doesn't push the first centre off the axis.
        float bottom = bounds.min.y + RootFlareHeight * TrunkHeight + 0.1f;
        float top = bounds.max.y - 0.05f;
        float step = (top - bottom) / ColliderSegments;

        for (int i = 0; i < ColliderSegments; i++)
        {
            Vector3 a = RingCenter(vertices, bottom + step * i, 0.1f);
            Vector3 b = RingCenter(vertices, bottom + step * (i + 1), 0.1f);
            if (i == 0)
                a.y = bounds.min.y;

            float radius = Mathf.Max(0.12f, RingRadius(vertices, Vector3.Lerp(a, b, 0.5f), 0.1f) * 0.95f);
            Vector3 axis = b - a;

            var segment = new GameObject("TrunkCollider_" + i);
            segment.transform.SetParent(root.transform, false);
            segment.transform.localPosition = (a + b) * 0.5f;
            segment.transform.localRotation = Quaternion.FromToRotation(Vector3.up, axis.normalized);

            var capsule = segment.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.radius = radius;
            capsule.height = axis.magnitude + radius * 2f;
        }
    }

    private static Vector3 RingCenter(Vector3[] vertices, float y, float tolerance)
    {
        Vector3 sum = Vector3.zero;
        int count = 0;
        foreach (Vector3 v in vertices)
        {
            if (Mathf.Abs(v.y - y) > tolerance)
                continue;
            sum += v;
            count++;
        }

        return count > 0 ? new Vector3(sum.x / count, y, sum.z / count) : new Vector3(0f, y, 0f);
    }

    private static float RingRadius(Vector3[] vertices, Vector3 center, float tolerance)
    {
        float total = 0f;
        int count = 0;
        foreach (Vector3 v in vertices)
        {
            if (Mathf.Abs(v.y - center.y) > tolerance)
                continue;
            total += new Vector2(v.x - center.x, v.z - center.z).magnitude;
            count++;
        }

        return count > 0 ? total / count : TrunkBaseRadius;
    }

    private static void AddMeshChild(GameObject root, string name, Mesh mesh, Material[] materials)
    {
        var child = new GameObject(name);
        child.transform.SetParent(root.transform, false);
        child.AddComponent<MeshFilter>().sharedMesh = mesh;
        child.AddComponent<MeshRenderer>().sharedMaterials = materials;
    }

    private static Transform FindFirstTree(UnityEngine.SceneManagement.Scene scene)
    {
        foreach (GameObject rootObject in scene.GetRootGameObjects())
        {
            foreach (Transform t in rootObject.GetComponentsInChildren<Transform>(true))
            {
                if (PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)
                    && AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)) == CoconutTreePlacer.PrefabPath)
                    return t;
            }
        }

        return null;
    }
}
