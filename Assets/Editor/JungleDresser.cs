using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Grows the jungle. Coconut palms crowd the shore and lean out to sea; inland a canopy of
/// broadleaf trees and palms closes over ferns and calathea, broken by glades; worn trails
/// run from the camp to every landmark so the jungle never swallows the way. Everything
/// sways in the sea breeze (the Foliage shader).
///
/// Trees are terrain tree instances and the ground plants are instanced terrain details, so
/// thousands of plants stay cheap to draw. Seeded: running it again gives the same jungle.
/// </summary>
public static class JungleDresser
{
    private const string Folder = "Assets/Environment/Foliage";
    private const string FoliageShader = "Last Signal/Foliage";
    private const string PalmFolder = "Assets/Environment/Environment_Objects/coconut-tree-low-poly";
    private const string TreeFolder = "Assets/Environment/Environment_Objects/Trees";
    private const string PlantFolder = "Assets/Environment/PolyHaven/Prefabs";

    private const float Cell = 4f;          // Metres between tree candidates.
    private const float TrailWidth = 1.7f;  // Bare earth either side of a trail's centre.
    private const float TrailClear = 3.2f;  // No trees this close to a trail.

    private class Species
    {
        public string Name;
        public GameObject Prefab;
        public int Index;
        public float MinScale, MaxScale;
        public bool FacesSea;
    }

    [MenuItem("Tools/Last Signal/Grow Jungle")]
    private static void Grow()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("JungleDresser: stop Play mode first.");
            return;
        }
        Terrain terrain = Terrain.activeTerrain;
        GameObject ocean = GameObject.Find("Ocean");
        if (terrain == null || ocean == null)
        {
            Debug.LogWarning("JungleDresser: open Level_01 (needs the terrain and the Ocean).");
            return;
        }

        float sea = ocean.transform.position.y;
        TerrainData data = terrain.terrainData;
        Undo.RegisterCompleteObjectUndo(data, "Grow Jungle");
        Undo.RecordObject(terrain, "Grow Jungle");

        EnsureFolder(Folder);
        EnsureFolder(Folder + "/Materials");
        EnsureFolder(Folder + "/Meshes");
        EnsureFolder(Folder + "/Prefabs");

        // ---- Materials: everything leafy sways ----
        SwayLit(PalmFolder + "/Materials/CoconutTree_Leaves.mat", false, 0.35f, 9f, 0.05f);
        SwayLit(PalmFolder + "/Materials/CoconutTree_Bark.mat", true, 0.35f, 9f, 0f);
        SwayLit(TreeFolder + "/Materials/LowPolyTree_Leaves.mat", false, 0.18f, 10f, 0.035f);
        SwayLit(TreeFolder + "/Materials/LowPolyTree_Bark.mat", true, 0.18f, 10f, 0f);

        // ---- Trees ----
        var palms = new List<Species>();
        foreach (string v in new[] { "Tall", "Medium", "Short", "Leaning" })
            palms.Add(Wrap("Palm_" + v, $"{PalmFolder}/Variants/CoconutTree_{v}.prefab", 1f, 0.2f, 4.5f, 0.85f, 1.15f, v == "Leaning"));
        palms.Add(Wrap("Palm_Curved", $"{PalmFolder}/CoconutTree_Curved.prefab", 1f, 0.2f, 4.5f, 0.85f, 1.1f, true));

        // Broadleaf trees from the low-poly set, grown to jungle size.
        var broadleaf = new List<Species>();
        foreach (int n in new[] { 4, 5, 8, 9, 10, 11, 12, 13, 17, 19, 21, 22 })
        {
            string path = $"{TreeFolder}/Tree_{n:00}.prefab";
            // About 11 m tall before the per-tree variation.
            broadleaf.Add(Wrap($"Broadleaf_{n:00}", path, 1f, 0.3f, 3f, 0.75f, 1.3f, false, true, 11f));
        }

        var shrubs = new List<Species>();
        foreach (string v in new[] { "b" })
            shrubs.Add(Wrap("Pachira_" + v, $"{PlantFolder}/pachira_aquatica_01_{v}.prefab", 2.2f, 0f, 0f, 0.8f, 1.4f, false, false));

        var all = palms.Concat(broadleaf).Concat(shrubs).Where(s => s != null).ToList();
        data.SetTreeInstances(new TreeInstance[0], false);
        data.treePrototypes = all.Select(s => new TreePrototype { prefab = s.Prefab }).ToArray();
        for (int i = 0; i < all.Count; i++)
            all[i].Index = i;
        palms.RemoveAll(s => s == null);
        broadleaf.RemoveAll(s => s == null);
        shrubs.RemoveAll(s => s == null);

        // ---- What to keep clear ----
        var keep = new List<(Vector3 p, float r)>();
        GameObject quest = GameObject.Find("RadioQuest");
        Vector3 camp = Vector3.zero;
        if (quest != null)
        {
            foreach (Transform t in quest.GetComponentsInChildren<Transform>())
            {
                if (t == quest.transform || t.GetComponent<Renderer>() == null && t.GetComponent<Interactable>() == null && t.parent != quest.transform)
                    continue;
                keep.Add((t.position, 5f));
            }
            Transform c = quest.transform.Find("Camp");
            if (c != null)
            {
                camp = c.position;
                keep.Add((camp, 14f));
            }
        }
        GameObject palmGroup = GameObject.Find("CoconutTrees");
        if (palmGroup != null)
            foreach (Transform t in palmGroup.transform)
                keep.Add((t.position, 3f));

        // ---- Trails from the camp to each landmark ----
        var trails = new List<List<Vector3>>();
        if (quest != null && camp != Vector3.zero)
        {
            var grid = new TrailGrid(terrain, sea);
            foreach (Vector3 goal in TrailGoals(quest.transform, sea, terrain))
            {
                List<Vector3> trail = grid.Route(camp, goal);
                if (trail != null)
                    trails.Add(trail);
            }
        }
        var trailPoints = trails.SelectMany(t => t).ToList();
        var trailIndex = new SpatialHash(8f);
        foreach (Vector3 p in trailPoints)
            trailIndex.Add(p);

        // ---- Place trees ----
        var random = new System.Random(20261208);
        var trees = new List<TreeInstance>();
        Vector3 origin = terrain.transform.position;
        Vector3 size = data.size;
        int palmCount = 0, broadCount = 0, shrubCount = 0;
        long triangles = 0;
        var tris = all.ToDictionary(s => s.Index, s => Triangles(s.Prefab));

        for (float x = Cell * 0.5f; x < size.x; x += Cell)
            for (float z = Cell * 0.5f; z < size.z; z += Cell)
            {
                var p = new Vector3(origin.x + x + Jitter(random, Cell * 0.45f), 0f, origin.z + z + Jitter(random, Cell * 0.45f));
                float ground = Ground(terrain, p);
                p.y = ground;
                float h = ground - sea;
                if (h < 1.1f)
                    continue;
                float up = Up(terrain, p);
                if (up < 0.6f)
                    continue; // Cliffs and steep scree.
                if (Near(keep, p) || trailIndex.Within(p, TrailClear))
                    continue;

                float shore = ShoreDistance(terrain, p, sea);
                float glade = Mathf.PerlinNoise(p.x * 0.011f + 31f, p.z * 0.011f + 7f);
                float clump = Mathf.PerlinNoise(p.x * 0.045f + 3f, p.z * 0.045f + 91f);
                float roll = (float)random.NextDouble();

                // Thinner on the high ridges, none in the glades.
                float altitude = 1f - Mathf.InverseLerp(110f, 170f, h);
                bool inGlade = glade < 0.24f && h > 6f;

                float palmChance = up < 0.72f ? 0f : shore < 30f ? Mathf.Lerp(0.42f, 0.12f, shore / 30f) : 0.05f;
                float broadChance = h < 4f || shore < 10f ? 0f : Mathf.Lerp(0.08f, 0.34f, Mathf.InverseLerp(10f, 45f, shore));
                float shrubChance = h < 2f ? 0f : 0.035f;
                broadChance *= Mathf.Lerp(0.6f, 1.4f, clump) * altitude;
                palmChance *= altitude;
                if (inGlade)
                {
                    broadChance *= 0.08f;
                    palmChance *= 0.3f;
                    shrubChance *= 0.5f;
                }

                Species kind = null;
                if (roll < palmChance)
                    kind = palms[random.Next(palms.Count)];
                else if (roll < palmChance + broadChance)
                    kind = broadleaf[random.Next(broadleaf.Count)];
                else if (roll < palmChance + broadChance + shrubChance && shrubs.Count > 0)
                    kind = shrubs[random.Next(shrubs.Count)];
                if (kind == null)
                    continue;

                float scale = Range(random, kind.MinScale, kind.MaxScale);
                float yaw = (float)random.NextDouble() * Mathf.PI * 2f;
                if (kind.FacesSea && shore < 40f)
                {
                    Vector3 toSea = SeaDirection(terrain, p, sea);
                    yaw = Mathf.Atan2(toSea.x, toSea.z) + Jitter(random, 0.5f);
                }

                trees.Add(new TreeInstance
                {
                    prototypeIndex = kind.Index,
                    position = new Vector3((p.x - origin.x) / size.x, (Lowest(terrain, p, 0.9f * scale) - 0.25f - origin.y) / size.y, (p.z - origin.z) / size.z),
                    widthScale = scale * Range(random, 0.92f, 1.08f),
                    heightScale = scale,
                    rotation = yaw,
                    color = Color.Lerp(Color.white, new Color(0.82f, 0.9f, 0.75f), (float)random.NextDouble()),
                    lightmapColor = Color.white,
                });
                triangles += tris[kind.Index];
                if (palms.Contains(kind)) palmCount++;
                else if (broadleaf.Contains(kind)) broadCount++;
                else shrubCount++;
            }
        data.SetTreeInstances(trees.ToArray(), true);

        // ---- Ground cover ----
        int plants = Undergrowth(terrain, sea, keep, trailIndex, random);

        // ---- Trails ----
        PaintTrails(terrain, trailPoints);

        // ---- Drawing ----
        terrain.drawInstanced = true;
        terrain.treeDistance = 650f;
        terrain.detailObjectDistance = 70f;
        terrain.treeBillboardDistance = 650f;
        var collider = terrain.GetComponent<TerrainCollider>();
        if (collider != null)
        {
            var so = new SerializedObject(collider);
            SerializedProperty treeColliders = so.FindProperty("m_EnableTreeColliders");
            if (treeColliders != null)
            {
                treeColliders.boolValue = true;
                so.ApplyModifiedProperties();
            }
        }
        terrain.Flush();

        EditorUtility.SetDirty(data);
        EditorUtility.SetDirty(terrain);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        EditorSceneManager.SaveScene(terrain.gameObject.scene);
        Debug.Log($"JungleDresser: {palmCount} palms, {broadCount} broadleaf trees, {shrubCount} shrubs " +
                  $"({triangles / 1000000f:0.0} M triangles in all), {plants} ground plant patches, {trails.Count} trails " +
                  $"({trailPoints.Count * 2} m).");
    }

    // ---------- Materials ----------

    private static void SwayLit(string path, bool trunk, float strength, float height, float flutter)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Debug.LogWarning("JungleDresser: missing " + path);
            return;
        }
        Undo.RecordObject(m, "Grow Jungle");
        Texture baseMap = m.GetTexture("_BaseMap"), bump = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null;
        Color colour = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
        float cutoff = m.HasProperty("_Cutoff") ? m.GetFloat("_Cutoff") : 0.5f;
        m.shader = Shader.Find(FoliageShader);
        m.SetTexture("_BaseMap", baseMap);
        m.SetTexture("_BumpMap", bump);
        m.SetColor("_BaseColor", colour);
        m.SetFloat("_Cutoff", trunk ? 0f : cutoff);
        Tune(m, trunk, strength, height, flutter);
    }

    private static void Tune(Material m, bool trunk, float strength, float height, float flutter)
    {
        m.SetFloat("_Trunk", trunk ? 1f : 0f);
        m.SetFloat("_WindStrength", strength);
        m.SetFloat("_WindHeight", height);
        m.SetFloat("_Flutter", flutter);
        m.SetFloat("_Smoothness", trunk ? 0.1f : 0.3f);
        m.SetFloat("_Translucency", trunk ? 0f : 0.7f);
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
    }

    // A Foliage copy of an imported (glTF) plant material.
    private static Material FoliageCopy(Material source, float strength, float height, float flutter)
    {
        string path = $"{Folder}/Materials/{source.name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find(FoliageShader));
            AssetDatabase.CreateAsset(m, path);
        }
        Texture albedo = null, normal = null;
        foreach (string name in source.GetTexturePropertyNames())
        {
            string lower = name.ToLowerInvariant();
            Texture t = source.GetTexture(name);
            if (t == null)
                continue;
            if (albedo == null && (lower.Contains("basecolor") || lower.Contains("basemap") || lower == "_maintex"))
                albedo = t;
            else if (normal == null && (lower.Contains("normal") || lower.Contains("bump")))
                normal = t;
        }
        m.SetTexture("_BaseMap", albedo);
        m.SetTexture("_BumpMap", normal);
        bool bark = source.name.ToLowerInvariant().Contains("bark") || source.name.ToLowerInvariant().Contains("trunk");
        m.SetFloat("_Cutoff", bark ? 0f : 0.45f);
        Tune(m, bark, strength, height, flutter);
        return m;
    }

    // ---------- Tree prototypes ----------

    /// <summary>
    /// A terrain tree prototype: the model under a root that holds an LOD group (so the terrain
    /// draws the whole hierarchy and drops it when it is a speck) and one trunk collider.
    /// </summary>
    private static Species Wrap(string name, string sourcePath, float scale, float trunkRadius, float trunkHeight,
        float minScale, float maxScale, bool facesSea, bool impostor = true, float targetHeight = 0f)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
        if (source == null)
        {
            Debug.LogWarning("JungleDresser: missing " + sourcePath);
            return null;
        }

        var root = new GameObject(name);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(source, root.transform);
        model.name = "Model";
        Upright(model);
        if (targetHeight > 0f)
        {
            Bounds raw = WorldBounds(model);
            scale = targetHeight / Mathf.Max(raw.size.y, 0.01f);
        }
        model.transform.localScale *= scale;
        // Stand the base of the trunk on the root's pivot, which is where the terrain plants it.
        model.transform.position -= TrunkBase(model);
        foreach (Collider c in model.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(c);

        // Imported plants get swaying copies of their materials.
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
        {
            r.sharedMaterials = r.sharedMaterials.Select(m =>
                m != null && m.shader.name != FoliageShader ? FoliageCopy(m, 0.12f, 2f, 0.03f) : m).ToArray();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
        var lod = root.AddComponent<LODGroup>();
        Renderer card = impostor ? Impostor(root, model, name) : null;
        if (card != null)
            // Close up the full tree; further off a picture of it on crossed cards.
            lod.SetLODs(new[] { new LOD(0.1f, renderers), new LOD(0.006f, new[] { card }) });
        else
            lod.SetLODs(new[] { new LOD(0.03f, renderers) });
        lod.RecalculateBounds();

        if (trunkRadius > 0f)
        {
            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.radius = trunkRadius;
            capsule.height = trunkHeight;
            capsule.center = new Vector3(0f, trunkHeight * 0.5f, 0f);
        }

        string path = $"{Folder}/Prefabs/{name}.prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return new Species { Name = name, Prefab = prefab, MinScale = minScale, MaxScale = maxScale, FacesSea = facesSea };
    }

    // ---------- Impostors ----------

    private const int ImpostorSize = 512;
    private const int CaptureLayer = 31;

    /// <summary>
    /// Photographs the model from the side, unlit and on a clear background, and builds two
    /// crossed cards carrying that picture: four triangles in place of thousands, for trees
    /// far enough away that nobody can tell.
    /// </summary>
    private static Renderer Impostor(GameObject root, GameObject model, string name)
    {
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return null;
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers)
            b.Encapsulate(r.bounds);
        float side = Mathf.Max(b.size.y, b.size.x, b.size.z) * 1.02f;
        Vector3 centre = new Vector3(b.center.x, b.min.y + side * 0.5f, b.center.z);

        Texture2D picture = Capture(root, renderers, centre, side);
        if (picture == null)
            return null;
        string texturePath = $"{Folder}/Impostors/{name}.png";
        EnsureFolder(Folder + "/Impostors");
        System.IO.File.WriteAllBytes(texturePath, picture.EncodeToPNG());
        Object.DestroyImmediate(picture);
        AssetDatabase.ImportAsset(texturePath);
        var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = true;
        importer.mipMapsPreserveCoverage = true;
        importer.alphaTestReferenceValue = 0.5f;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.SaveAndReimport();
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);

        string materialPath = $"{Folder}/Impostors/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            material = new Material(Shader.Find(FoliageShader));
            AssetDatabase.CreateAsset(material, materialPath);
        }
        material.SetTexture("_BaseMap", texture);
        material.SetTexture("_BumpMap", null);
        material.SetFloat("_Cutoff", 0.5f);
        bool palm = name.StartsWith("Palm");
        Tune(material, false, palm ? 0.35f : 0.18f, palm ? 9f : 10f, 0f);
        // The picture is unlit albedo; shade it down to sit with the real trees, which
        // shadow themselves.
        material.SetColor("_BaseColor", new Color(0.72f, 0.78f, 0.7f, 1f));
        material.SetFloat("_Translucency", 0.2f);
        material.SetFloat("_Smoothness", 0.05f);

        Mesh mesh = CardMesh(name, side, centre.y - side * 0.5f, new Vector3(centre.x, 0f, centre.z));
        var go = new GameObject("Impostor");
        go.transform.SetParent(root.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        return renderer;
    }

    private static Texture2D Capture(GameObject root, Renderer[] renderers, Vector3 centre, float side)
    {
        // Out of the way of the island, on a layer of its own, drawn unlit.
        Vector3 away = new Vector3(0f, 4000f, 0f);
        root.transform.position = away;
        var layers = new Dictionary<GameObject, int>();
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            layers[t.gameObject] = t.gameObject.layer;
            t.gameObject.layer = CaptureLayer;
        }
        var originals = new Dictionary<Renderer, Material[]>();
        var temporary = new List<Material>();
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
        foreach (Renderer r in renderers)
        {
            originals[r] = r.sharedMaterials;
            r.sharedMaterials = r.sharedMaterials.Select(m =>
            {
                var u = new Material(unlit);
                if (m != null)
                {
                    u.SetTexture("_BaseMap", m.GetTexture("_BaseMap"));
                    u.SetColor("_BaseColor", m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white);
                    u.SetFloat("_Cutoff", Mathf.Max(0.3f, m.HasProperty("_Cutoff") ? m.GetFloat("_Cutoff") : 0.5f));
                }
                u.SetFloat("_AlphaClip", 1f);
                u.EnableKeyword("_ALPHATEST_ON");
                u.SetFloat("_Cull", 0f);
                temporary.Add(u);
                return u;
            }).ToArray();
        }

        var camGo = new GameObject("Impostor Camera");
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = side * 0.5f;
        cam.aspect = 1f;
        cam.cullingMask = 1 << CaptureLayer;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = side * 4f;
        cam.transform.SetPositionAndRotation(away + centre - Vector3.forward * side * 2f, Quaternion.identity);

        var rt = new RenderTexture(ImpostorSize, ImpostorSize, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        bool fog = RenderSettings.fog;
        RenderSettings.fog = false;
        cam.Render();
        RenderSettings.fog = fog;
        RenderTexture.active = rt;
        var picture = new Texture2D(ImpostorSize, ImpostorSize, TextureFormat.RGBA32, false);
        picture.ReadPixels(new Rect(0, 0, ImpostorSize, ImpostorSize), 0, 0);
        picture.Apply();
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(camGo);

        foreach (var pair in originals)
            pair.Key.sharedMaterials = pair.Value;
        foreach (Material m in temporary)
            Object.DestroyImmediate(m);
        foreach (var pair in layers)
            pair.Key.layer = pair.Value;
        root.transform.position = Vector3.zero;

        Bleed(picture);
        return picture;
    }

    // Spreads leaf colours into the clear pixels around them, so the far-off mipmaps don't
    // pick up a dark fringe from the background.
    private static void Bleed(Texture2D picture)
    {
        int n = picture.width;
        Color[] px = picture.GetPixels();
        int solid = px.Count(c => c.a > 0.5f);
        if (solid == 0)
        {
            Debug.LogWarning("JungleDresser: an impostor capture came out empty.");
            return;
        }
        var filled = px.Select(c => c.a > 0.5f).ToArray();
        for (int pass = 0; pass < 12; pass++)
        {
            var next = (bool[])filled.Clone();
            var colours = (Color[])px.Clone();
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int i = y * n + x;
                    if (filled[i])
                        continue;
                    Color sum = Color.clear;
                    int count = 0;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int xx = x + dx, yy = y + dy;
                            if (xx < 0 || yy < 0 || xx >= n || yy >= n || !filled[yy * n + xx])
                                continue;
                            sum += px[yy * n + xx];
                            count++;
                        }
                    if (count > 0)
                    {
                        Color c = sum / count;
                        colours[i] = new Color(c.r, c.g, c.b, 0f);
                        next[i] = true;
                    }
                }
            px = colours;
            filled = next;
        }
        for (int i = 0; i < px.Length; i++)
            if (px[i].a <= 0.5f)
                px[i].a = 0f;
            else
                px[i].a = 1f;
        picture.SetPixels(px);
        picture.Apply();
    }

    // Two cards crossed at right angles, normals tipped up and out so the crown shades round.
    private static Mesh CardMesh(string name, float side, float bottom, Vector3 offset)
    {
        string path = $"{Folder}/Impostors/{name}_Cards.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool fresh = mesh == null;
        if (fresh)
            mesh = new Mesh { name = name + " Cards" };
        mesh.Clear();
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tangents = new List<Vector4>();
        var triangles = new List<int>();
        foreach (Vector3 across in new[] { Vector3.right, Vector3.forward })
        {
            int start = vertices.Count;
            Vector3 facing = Vector3.Cross(across, Vector3.up);
            for (int j = 0; j < 4; j++)
            {
                float u = j == 0 || j == 3 ? 0f : 1f, v = j < 2 ? 0f : 1f;
                Vector3 p = offset + across * (u - 0.5f) * side + Vector3.up * (bottom + v * side);
                vertices.Add(p);
                uvs.Add(new Vector2(u, v));
                Vector3 outward = across * (u - 0.5f) * 2f;
                normals.Add((Vector3.up * 0.8f + outward * 0.35f - facing * 0.25f).normalized);
                tangents.Add(new Vector4(across.x, across.y, across.z, 1f));
            }
            triangles.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
        }
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTangents(tangents);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        if (fresh)
            AssetDatabase.CreateAsset(mesh, path);
        else
            EditorUtility.SetDirty(mesh);
        return mesh;
    }

    /// <summary>
    /// Some models come in lying on their side (made Z-up). Stands them up: the leaves go on
    /// top of the bark.
    /// </summary>
    private static void Upright(GameObject model)
    {
        Vector3 leaves = Vector3.zero, bark = Vector3.zero;
        int nl = 0, nb = 0;
        foreach (MeshFilter f in model.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh mesh = f.sharedMesh;
            var r = f.GetComponent<Renderer>();
            if (mesh == null || r == null)
                continue;
            Vector3[] v = mesh.vertices;
            for (int sub = 0; sub < mesh.subMeshCount && sub < r.sharedMaterials.Length; sub++)
            {
                Material m = r.sharedMaterials[sub];
                bool isBark = m != null && (m.name.ToLowerInvariant().Contains("bark") || m.name.ToLowerInvariant().Contains("trunk"));
                foreach (int i in mesh.GetIndices(sub))
                {
                    Vector3 p = f.transform.TransformPoint(v[i]);
                    if (isBark) { bark += p; nb++; }
                    else { leaves += p; nl++; }
                }
            }
        }
        if (nl == 0 || nb == 0)
            return;
        // Which way the crown sits from the trunk: that should be up.
        Vector3 up = leaves / nl - bark / nb;
        if (Mathf.Abs(up.y) >= Mathf.Max(Mathf.Abs(up.x), Mathf.Abs(up.z)))
            return;
        // Turn a quarter about whichever axis brings the crown's side to the top.
        Vector3 axis = Mathf.Abs(up.z) > Mathf.Abs(up.x) ? new Vector3(0f, 0f, Mathf.Sign(up.z)) : new Vector3(Mathf.Sign(up.x), 0f, 0f);
        model.transform.rotation = Quaternion.FromToRotation(axis, Vector3.up) * model.transform.rotation;
    }

    /// <summary>
    /// Where the trunk meets the ground: the middle of the lowest bark. Falls back to the
    /// bottom centre of the whole model when it has no bark.
    /// </summary>
    private static Vector3 TrunkBase(GameObject model)
    {
        var bark = new List<Vector3>();
        foreach (MeshFilter f in model.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh mesh = f.sharedMesh;
            var r = f.GetComponent<Renderer>();
            if (mesh == null || r == null)
                continue;
            Vector3[] v = mesh.vertices;
            for (int sub = 0; sub < mesh.subMeshCount && sub < r.sharedMaterials.Length; sub++)
            {
                Material m = r.sharedMaterials[sub];
                string name = m != null ? m.name.ToLowerInvariant() : "";
                if (!name.Contains("bark") && !name.Contains("trunk"))
                    continue;
                foreach (int i in mesh.GetIndices(sub))
                    bark.Add(f.transform.TransformPoint(v[i]));
            }
        }
        Bounds all = WorldBounds(model);
        if (bark.Count == 0)
            return new Vector3(all.center.x, all.min.y, all.center.z);

        float low = bark.Min(p => p.y), high = bark.Max(p => p.y);
        float cut = low + Mathf.Max(0.05f, (high - low) * 0.06f);
        var foot = bark.Where(p => p.y <= cut).ToList();
        return new Vector3(foot.Average(p => p.x), low, foot.Average(p => p.z));
    }

    private static Bounds WorldBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0)
            return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs)
            b.Encapsulate(r.bounds);
        return b;
    }

    private static float PrefabHeight(string path)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
            return 0f;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        float h = 0f;
        if (rs.Length > 0)
        {
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs)
                b.Encapsulate(r.bounds);
            h = b.max.y - go.transform.position.y;
        }
        Object.DestroyImmediate(go);
        return h;
    }

    private static long Triangles(GameObject prefab)
    {
        long n = 0;
        foreach (MeshFilter f in prefab.GetComponentsInChildren<MeshFilter>(true))
            if (f.sharedMesh != null)
                for (int s = 0; s < f.sharedMesh.subMeshCount; s++)
                    n += f.sharedMesh.GetIndexCount(s) / 3;
        return n;
    }

    // ---------- Ground cover ----------

    private class Plant
    {
        public string Source;
        public float MinSize, MaxSize;
        public float Chance; // Per detail cell, in the thick of the jungle.
        public bool Shade;   // Grows in the jungle; otherwise on open ground and glades too.
    }

    private static int Undergrowth(Terrain terrain, float sea, List<(Vector3 p, float r)> keep, SpatialHash trails, System.Random random)
    {
        TerrainData data = terrain.terrainData;
        var plants = new[]
        {
            new Plant { Source = "fern_02_a", MinSize = 2.4f, MaxSize = 3.8f, Chance = 0.05f, Shade = true },
            new Plant { Source = "fern_02_d", MinSize = 2.4f, MaxSize = 3.8f, Chance = 0.05f, Shade = true },
            new Plant { Source = "fern_02_b", MinSize = 1.3f, MaxSize = 2.2f, Chance = 0.010f, Shade = true },
            new Plant { Source = "calathea_orbifolia_01_b", MinSize = 2.5f, MaxSize = 4.5f, Chance = 0.012f, Shade = true },
            new Plant { Source = "calathea_orbifolia_01_c", MinSize = 2.5f, MaxSize = 4.5f, Chance = 0.012f, Shade = true },
        };

        // Keep the grass the island already had (the first layers); replace the plant layers.
        List<DetailPrototype> prototypes = data.detailPrototypes.Where(p => !p.usePrototypeMesh).ToList();
        int grassLayers = prototypes.Count;
        var grassMaps = new List<int[,]>();
        for (int i = 0; i < data.detailPrototypes.Length; i++)
            if (!data.detailPrototypes[i].usePrototypeMesh)
                grassMaps.Add(data.GetDetailLayer(0, 0, data.detailWidth, data.detailHeight, i));

        foreach (Plant plant in plants)
        {
            GameObject prefab = DetailPrefab(plant.Source);
            if (prefab == null)
                continue;
            prototypes.Add(new DetailPrototype
            {
                prototype = prefab,
                usePrototypeMesh = true,
                renderMode = DetailRenderMode.VertexLit,
                useInstancing = true,
                minWidth = plant.MinSize,
                maxWidth = plant.MaxSize,
                minHeight = plant.MinSize,
                maxHeight = plant.MaxSize,
                noiseSpread = 0.3f,
                healthyColor = Color.white,
                dryColor = new Color(0.85f, 0.88f, 0.7f),
                alignToGround = 0.3f,
                density = 1f,
            });
        }
        data.detailPrototypes = prototypes.ToArray();

        int w = data.detailWidth, hgt = data.detailHeight;
        var maps = new int[prototypes.Count][,];
        for (int i = 0; i < grassLayers; i++)
            maps[i] = grassMaps[i];
        for (int i = grassLayers; i < prototypes.Count; i++)
            maps[i] = new int[hgt, w];

        Vector3 origin = terrain.transform.position, size = data.size;
        float cx = size.x / w, cz = size.z / hgt;
        int patches = 0;
        for (int z = 0; z < hgt; z++)
            for (int x = 0; x < w; x++)
            {
                var p = new Vector3(origin.x + (x + 0.5f) * cx, 0f, origin.z + (z + 0.5f) * cz);
                bool onTrail = trails.Within(p, TrailWidth + 0.4f);
                if (onTrail)
                {
                    for (int i = 0; i < grassLayers; i++)
                        maps[i][z, x] = 0;
                    continue;
                }
                if ((x & 1) == 1 || (z & 1) == 1)
                    continue; // Every other cell is fine enough for plants, and four times quicker.

                p.y = Ground(terrain, p);
                float h = p.y - sea;
                if (h < 2.5f || Up(terrain, p) < 0.75f)
                    continue;
                float glade = Mathf.PerlinNoise(p.x * 0.011f + 31f, p.z * 0.011f + 7f);
                float patch = Mathf.PerlinNoise(p.x * 0.09f + 11f, p.z * 0.09f + 5f);
                float thick = Mathf.InverseLerp(2.5f, 12f, h) * (1f - Mathf.InverseLerp(120f, 170f, h))
                              * (glade < 0.3f ? 0.35f : 1f) * Mathf.Lerp(0.3f, 1.7f, patch);
                for (int i = 0; i < plants.Length && grassLayers + i < prototypes.Count; i++)
                {
                    if (random.NextDouble() < plants[i].Chance * thick && !Near(keep, p))
                    {
                        maps[grassLayers + i][z, x] = 1;
                        patches++;
                        break;
                    }
                }
            }

        for (int i = 0; i < prototypes.Count; i++)
            data.SetDetailLayer(0, 0, i, maps[i]);
        return patches;
    }

    // A single mesh with its pivot at the base, for instanced terrain detail.
    private static GameObject DetailPrefab(string source)
    {
        var plant = AssetDatabase.LoadAssetAtPath<GameObject>($"{PlantFolder}/{source}.prefab");
        MeshFilter filter = plant != null ? plant.GetComponentInChildren<MeshFilter>() : null;
        if (filter == null || filter.sharedMesh == null)
        {
            Debug.LogWarning("JungleDresser: no mesh in " + source);
            return null;
        }

        Matrix4x4 m = plant.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
        Mesh src = filter.sharedMesh;
        // Refill the saved mesh if there is one, so whatever uses it keeps its reference.
        string meshPath = $"{Folder}/Meshes/{source}.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        bool fresh = mesh == null;
        if (fresh)
            mesh = new Mesh { name = source };
        mesh.Clear();
        mesh.indexFormat = src.indexFormat;
        mesh.vertices = src.vertices.Select(v => m.MultiplyPoint3x4(v)).ToArray();
        mesh.normals = src.normals.Select(n => m.MultiplyVector(n).normalized).ToArray();
        if (src.tangents.Length == src.vertexCount)
            mesh.tangents = src.tangents.Select(t =>
            {
                Vector3 d = m.MultiplyVector(new Vector3(t.x, t.y, t.z)).normalized;
                return new Vector4(d.x, d.y, d.z, t.w);
            }).ToArray();
        mesh.uv = src.uv;
        mesh.triangles = src.triangles;
        mesh.RecalculateBounds();

        if (fresh)
            AssetDatabase.CreateAsset(mesh, meshPath);
        else
            EditorUtility.SetDirty(mesh);

        Material material = FoliageCopy(filter.GetComponent<Renderer>().sharedMaterial, 0.1f, 1.2f, 0.03f);
        var go = new GameObject("Detail_" + source);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{Folder}/Prefabs/Detail_{source}.prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    // ---------- Trails ----------

    private static IEnumerable<Vector3> TrailGoals(Transform quest, float sea, Terrain terrain)
    {
        foreach (string name in new[] { "Crate_Battery", "Crate_Antenna" })
        {
            Transform t = quest.Find(name);
            if (t != null)
                yield return t.position;
        }
        Transform story = quest.Find("Story");
        Transform wreck = story != null ? story.Find("Oruwa Wreck") : null;
        if (wreck != null)
            yield return wreck.position;
        // The amp filter floats offshore: the trail ends on the nearest beach.
        Transform amp = quest.Find("Crate_AmpFilter");
        if (amp != null)
        {
            Vector3 best = Vector3.zero;
            float bestD = float.MaxValue;
            for (float r = 4f; r < 120f; r += 4f)
                for (int i = 0; i < 24; i++)
                {
                    Vector3 q = amp.position + Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward * r;
                    float h = Ground(terrain, q) - sea;
                    if (h > 0.6f && h < 3f && r < bestD)
                    {
                        bestD = r;
                        best = q;
                    }
                }
            if (bestD < float.MaxValue)
                yield return best;
        }
    }

    /// <summary>Finds walkable routes over the terrain: short, gentle and dry.</summary>
    private class TrailGrid
    {
        private const float Step = 3f;
        private readonly Terrain terrain;
        private readonly float sea;
        private readonly int n, m;
        private readonly float[,] height;
        private readonly Vector3 origin;

        public TrailGrid(Terrain terrain, float sea)
        {
            this.terrain = terrain;
            this.sea = sea;
            origin = terrain.transform.position;
            n = Mathf.FloorToInt(terrain.terrainData.size.x / Step);
            m = Mathf.FloorToInt(terrain.terrainData.size.z / Step);
            height = new float[n, m];
            for (int i = 0; i < n; i++)
                for (int j = 0; j < m; j++)
                    height[i, j] = Ground(terrain, World(i, j));
        }

        private Vector3 World(int i, int j) => origin + new Vector3((i + 0.5f) * Step, 0f, (j + 0.5f) * Step);

        private (int, int) Cell(Vector3 p) =>
            (Mathf.Clamp(Mathf.FloorToInt((p.x - origin.x) / Step), 0, n - 1), Mathf.Clamp(Mathf.FloorToInt((p.z - origin.z) / Step), 0, m - 1));

        public List<Vector3> Route(Vector3 from, Vector3 to)
        {
            (int sx, int sz) = Cell(from);
            (int gx, int gz) = Cell(to);
            var cost = new float[n, m];
            var came = new int[n, m];
            for (int i = 0; i < n; i++)
                for (int j = 0; j < m; j++)
                    cost[i, j] = float.MaxValue;
            cost[sx, sz] = 0f;
            var open = new SortedSet<(float, int, int)>();
            open.Add((0f, sx, sz));
            int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 }, dz = { 0, 0, 1, -1, 1, -1, 1, -1 };
            while (open.Count > 0)
            {
                (float _, int x, int z) = open.Min;
                open.Remove(open.Min);
                if (x == gx && z == gz)
                    break;
                for (int k = 0; k < 8; k++)
                {
                    int nx = x + dx[k], nz = z + dz[k];
                    if (nx < 0 || nz < 0 || nx >= n || nz >= m)
                        continue;
                    float run = k < 4 ? Step : Step * 1.4142f;
                    float rise = Mathf.Abs(height[nx, nz] - height[x, z]);
                    float grade = rise / run;
                    bool wet = height[nx, nz] < sea + 0.4f && !(nx == gx && nz == gz);
                    if (grade > 0.75f || wet)
                        continue;
                    float c = cost[x, z] + run * (1f + grade * grade * 14f);
                    if (c < cost[nx, nz])
                    {
                        if (cost[nx, nz] < float.MaxValue)
                            open.Remove((cost[nx, nz] + Heuristic(nx, nz, gx, gz), nx, nz));
                        cost[nx, nz] = c;
                        came[nx, nz] = x * m + z;
                        open.Add((c + Heuristic(nx, nz, gx, gz), nx, nz));
                    }
                }
            }
            if (cost[gx, gz] == float.MaxValue)
            {
                Debug.LogWarning($"JungleDresser: no trail to {to}");
                return null;
            }

            var cells = new List<Vector3>();
            int cxp = gx, czp = gz;
            while (!(cxp == sx && czp == sz))
            {
                cells.Add(World(cxp, czp));
                int prev = came[cxp, czp];
                cxp = prev / m;
                czp = prev % m;
            }
            cells.Add(World(sx, sz));
            cells.Reverse();

            // Smooth the zig-zags of the grid, then sample every 2 m.
            for (int pass = 0; pass < 3; pass++)
                for (int i = 1; i < cells.Count - 1; i++)
                    cells[i] = (cells[i - 1] + cells[i] * 2f + cells[i + 1]) * 0.25f;
            var points = new List<Vector3>();
            for (int i = 0; i < cells.Count - 1; i++)
            {
                float d = Vector3.Distance(cells[i], cells[i + 1]);
                int steps = Mathf.Max(1, Mathf.CeilToInt(d / 2f));
                for (int s = 0; s < steps; s++)
                    points.Add(Vector3.Lerp(cells[i], cells[i + 1], s / (float)steps));
            }
            points.Add(cells[cells.Count - 1]);
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 p = points[i];
                p.y = Ground(terrain, p);
                points[i] = p;
            }
            return points;
        }

        private float Heuristic(int x, int z, int gx, int gz) => Mathf.Sqrt((x - gx) * (x - gx) + (z - gz) * (z - gz)) * Step;
    }

    private static void PaintTrails(Terrain terrain, List<Vector3> points)
    {
        TerrainData data = terrain.terrainData;
        int dirt = -1;
        for (int i = 0; i < data.terrainLayers.Length; i++)
            if (data.terrainLayers[i] != null && data.terrainLayers[i].name.Contains("Dirt_1"))
                dirt = i;
        if (dirt < 0 || points.Count == 0)
            return;

        int w = data.alphamapWidth, h = data.alphamapHeight, layers = data.alphamapLayers;
        float[,,] maps = data.GetAlphamaps(0, 0, w, h);
        Vector3 origin = terrain.transform.position, size = data.size;
        float cx = size.x / w, cz = size.z / h;
        var done = new HashSet<int>();
        foreach (Vector3 p in points)
        {
            int px = Mathf.FloorToInt((p.x - origin.x) / cx), pz = Mathf.FloorToInt((p.z - origin.z) / cz);
            int r = Mathf.CeilToInt((TrailWidth + 1.2f) / cx);
            for (int z = pz - r; z <= pz + r; z++)
                for (int x = px - r; x <= px + r; x++)
                {
                    if (x < 0 || z < 0 || x >= w || z >= h)
                        continue;
                    float d = new Vector2((x + 0.5f) * cx + origin.x - p.x, (z + 0.5f) * cz + origin.z - p.z).magnitude;
                    float worn = 1f - Mathf.InverseLerp(TrailWidth * 0.45f, TrailWidth + 1.2f, d);
                    // A broken edge, so it reads as a path walked into the ground and not a ribbon.
                    worn *= Mathf.Lerp(0.65f, 1f, Mathf.PerlinNoise(x * 0.37f, z * 0.37f));
                    if (worn <= 0f)
                        continue;
                    int key = z * w + x;
                    float current = maps[z, x, dirt];
                    if (done.Contains(key) && current >= worn)
                        continue;
                    done.Add(key);
                    float target = Mathf.Max(current, worn);
                    float rest = 0f;
                    for (int l = 0; l < layers; l++)
                        if (l != dirt)
                            rest += maps[z, x, l];
                    float scale = rest > 0f ? (1f - target) / rest : 0f;
                    for (int l = 0; l < layers; l++)
                        maps[z, x, l] = l == dirt ? target : maps[z, x, l] * scale;
                }
        }
        data.SetAlphamaps(0, 0, maps);
    }

    // ---------- The ground ----------

    private static float Ground(Terrain terrain, Vector3 p) => terrain.SampleHeight(p) + terrain.transform.position.y;

    // The lowest ground in a ring round a point, so a trunk on a slope never shows a gap below.
    private static float Lowest(Terrain terrain, Vector3 p, float radius)
    {
        float low = Ground(terrain, p);
        for (int i = 0; i < 6; i++)
            low = Mathf.Min(low, Ground(terrain, p + Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward * radius));
        return low;
    }

    private static float Up(Terrain terrain, Vector3 p)
    {
        Vector3 local = p - terrain.transform.position;
        Vector3 size = terrain.terrainData.size;
        return terrain.terrainData.GetInterpolatedNormal(Mathf.Clamp01(local.x / size.x), Mathf.Clamp01(local.z / size.z)).y;
    }

    private static float ShoreDistance(Terrain terrain, Vector3 p, float sea)
    {
        for (float r = 5f; r <= 60f; r += 5f)
            for (int i = 0; i < 8; i++)
                if (Ground(terrain, p + Quaternion.Euler(0f, i * 45f + r, 0f) * Vector3.forward * r) < sea)
                    return r;
        return 60f;
    }

    private static Vector3 SeaDirection(Terrain terrain, Vector3 p, float sea)
    {
        Vector3 best = Vector3.forward;
        float lowest = float.MaxValue;
        for (int i = 0; i < 16; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward;
            float h = Ground(terrain, p + dir * 20f);
            if (h < lowest)
            {
                lowest = h;
                best = dir;
            }
        }
        return best;
    }

    private static bool Near(List<(Vector3 p, float r)> keep, Vector3 p)
    {
        foreach ((Vector3 q, float r) in keep)
        {
            float dx = p.x - q.x, dz = p.z - q.z;
            if (dx * dx + dz * dz < r * r)
                return true;
        }
        return false;
    }

    private static float Jitter(System.Random random, float amount) => ((float)random.NextDouble() * 2f - 1f) * amount;

    private static float Range(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;
        int slash = path.LastIndexOf('/');
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }

    /// <summary>Points bucketed on a flat grid, for quick "is anything within r" checks.</summary>
    private class SpatialHash
    {
        private readonly float cell;
        private readonly Dictionary<(int, int), List<Vector3>> buckets = new Dictionary<(int, int), List<Vector3>>();

        public SpatialHash(float cell) => this.cell = cell;

        private (int, int) Key(Vector3 p) => (Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.z / cell));

        public void Add(Vector3 p)
        {
            var key = Key(p);
            if (!buckets.TryGetValue(key, out var list))
                buckets[key] = list = new List<Vector3>();
            list.Add(p);
        }

        public bool Within(Vector3 p, float r)
        {
            (int kx, int kz) = Key(p);
            int span = Mathf.CeilToInt(r / cell);
            for (int x = kx - span; x <= kx + span; x++)
                for (int z = kz - span; z <= kz + span; z++)
                    if (buckets.TryGetValue((x, z), out var list))
                        foreach (Vector3 q in list)
                        {
                            float dx = p.x - q.x, dz = p.z - q.z;
                            if (dx * dx + dz * dz < r * r)
                                return true;
                        }
            return false;
        }
    }
}
