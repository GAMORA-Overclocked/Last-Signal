using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Dresses the sea floor round the island with a living reef: staghorn, brain and table
/// corals, swaying sea fans, tube sponges, anemones and sea grass, with urchins, blue and
/// orange starfish, conch shells and reef rocks on the sand. A small reef round Sunil's sunken
/// boat, where the player dives, and patches spread evenly over the sea floor round the island. No fish.
///
/// The coral shapes are built here as meshes (there are no free coral scans to use) and
/// saved in Assets/Environment/SeaBed. Everything is decoration: no colliders (so nothing
/// snags a swimmer, apart from the reef rocks), and each piece drops out at a distance. Safe to run again: the old
/// "Sea Bed" object is replaced and the same seed gives the same reef.
/// </summary>
public static class SeaBedDresser
{
    private const string Folder = "Assets/Environment/SeaBed";
    private const string RootName = "Sea Bed";

    // ---------- Menu ----------

    [MenuItem("Tools/Last Signal/Dress Sea Bed (corals)")]
    private static void Dress()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("SeaBedDresser: stop Play mode first.");
            return;
        }

        GameObject ocean = GameObject.Find("Ocean");
        Terrain terrain = Terrain.activeTerrain;
        if (ocean == null || terrain == null)
        {
            Debug.LogWarning("SeaBedDresser: needs the Ocean and the island terrain.");
            return;
        }
        float sea = ocean.transform.position.y;

        Kit kit = BuildKit();

        GameObject old = GameObject.Find(RootName);
        if (old != null)
            Undo.DestroyObjectImmediate(old);
        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Dress Sea Bed");

        // Things the reef must not swallow: the boat, the amp filter's crate, Sunil's tin.
        var keepClear = new List<Bounds>();
        GameObject quest = GameObject.Find("RadioQuest");
        GameObject boat = GameObject.Find("Sunken Boat");
        if (quest != null)
            foreach (Renderer r in quest.GetComponentsInChildren<Renderer>(true))
                if (r.bounds.center.y < sea)
                {
                    Bounds b = r.bounds;
                    b.Expand(new Vector3(1.6f, 4f, 1.6f));
                    keepClear.Add(b);
                }

        var random = new System.Random(1207);
        var placer = new Placer(terrain, sea, root.transform, kit, random, keepClear);

        int patches = 0;
        // The dive site: a small reef round the wreck, so the dive has something to look at.
        if (boat != null)
        {
            Vector3 c = boat.transform.position;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2f / 8f + (float)random.NextDouble() * 0.4f;
                float d = 6f + (float)random.NextDouble() * 6f;
                if (placer.Patch(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * d, 2.4f + (float)random.NextDouble() * 1f, 26, true))
                    patches++;
            }
        }

        // The rest spread evenly over the whole sea floor round the island: one chance of a
        // patch in each cell of a jittered grid, wherever the water is 2 to 12 m deep.
        TerrainData data = terrain.terrainData;
        Vector3 origin = terrain.transform.position;
        const float Cell = 22f;
        int spread = 0;
        for (float x = Cell * 0.5f; x < data.size.x; x += Cell)
            for (float z = Cell * 0.5f; z < data.size.z; z += Cell)
            {
                if (random.NextDouble() > 0.42)
                    continue;
                var p = new Vector3(origin.x + x + ((float)random.NextDouble() - 0.5f) * Cell * 0.8f, 0f,
                    origin.z + z + ((float)random.NextDouble() - 0.5f) * Cell * 0.8f);
                float depth = sea - placer.Ground(p);
                if (depth < 2f || depth > 12f)
                    continue;
                bool rich = random.NextDouble() < 0.2;
                float radius = rich ? 2.6f + (float)random.NextDouble() * 1.2f : 1.8f + (float)random.NextDouble() * 1.6f;
                if (placer.Patch(p, radius, rich ? 20 : 7 + random.Next(7), rich))
                    spread++;
            }

        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log($"SeaBedDresser: {placer.Count} pieces in {patches + spread} reef patches ({spread} spread round the island).");
        Selection.activeGameObject = boat != null ? boat : root;
    }

    // ---------- Placing ----------

    private class Placer
    {
        private readonly Terrain terrain;
        private readonly float sea;
        private readonly Transform root;
        private readonly Kit kit;
        private readonly System.Random random;
        private readonly List<Bounds> keepClear;
        public int Count;

        public Placer(Terrain terrain, float sea, Transform root, Kit kit, System.Random random, List<Bounds> keepClear)
        {
            this.terrain = terrain;
            this.sea = sea;
            this.root = root;
            this.kit = kit;
            this.random = random;
            this.keepClear = keepClear;
        }

        private float R(float min, float max) => min + (float)random.NextDouble() * (max - min);

        public float Ground(Vector3 p) => terrain.SampleHeight(p) + terrain.transform.position.y;

        private bool OnTerrain(Vector3 p)
        {
            Vector3 l = p - terrain.transform.position;
            Vector3 size = terrain.terrainData.size;
            return l.x > 2f && l.z > 2f && l.x < size.x - 2f && l.z < size.z - 2f;
        }

        private Vector3 Normal(Vector3 p)
        {
            TerrainData data = terrain.terrainData;
            Vector3 o = terrain.transform.position;
            return data.GetInterpolatedNormal((p.x - o.x) / data.size.x, (p.z - o.z) / data.size.z);
        }

        /// <summary>A cluster of reef round <paramref name="centre"/>. False if the water there doesn't suit.</summary>
        public bool Patch(Vector3 centre, float radius, int pieces, bool rich)
        {
            float depth = sea - Ground(centre);
            if (depth < 1.8f)
                return false;

            var patch = new GameObject("Reef Patch").transform;
            patch.SetParent(root, false);
            patch.position = new Vector3(centre.x, Ground(centre), centre.z);

            int placed = 0;
            for (int i = 0; i < pieces * 3 && placed < pieces; i++)
            {
                // Denser in the middle of the patch.
                float a = R(0f, Mathf.PI * 2f);
                float d = radius * Mathf.Sqrt(R(0f, 1f)) * (i == 0 ? 0f : 1f);
                Vector3 p = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * d;
                if (!OnTerrain(p))
                    continue;
                float ground = Ground(p);
                float here = sea - ground;
                // Keep 1.4 m of water over everything, so nothing breaks the surface or blocks the wading shallows.
                if (here < 1.8f || Normal(p).y < 0.8f)
                    continue;
                p.y = ground;
                if (Blocked(p))
                    continue;

                Piece piece = kit.Pick(random, d / Mathf.Max(radius, 0.01f), here, rich);
                float maxHeight = here - 1.4f;
                float scale = Mathf.Min(R(piece.MinScale, piece.MaxScale), maxHeight / Mathf.Max(piece.Height, 0.01f));
                if (scale < piece.MinScale * 0.5f)
                    continue;

                Place(piece, p, scale, patch);
                placed++;
            }

            if (placed == 0)
            {
                Object.DestroyImmediate(patch.gameObject);
                return false;
            }
            Count += placed;
            return true;
        }

        private bool Blocked(Vector3 p)
        {
            foreach (Bounds b in keepClear)
                if (b.Contains(p))
                    return true;
            return false;
        }

        private void Place(Piece piece, Vector3 p, float scale, Transform parent)
        {
            Vector3 up = Vector3.Slerp(Vector3.up, Normal(p), piece.FollowSlope).normalized;
            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, R(0f, 360f), 0f);
            if (piece.Tilt > 0f)
                rotation *= Quaternion.Euler(R(-piece.Tilt, piece.Tilt), 0f, R(-piece.Tilt, piece.Tilt));

            GameObject go;
            if (piece.Prefab != null)
            {
                // Reef rocks keep their colliders: a swimmer can push off them.
                go = (GameObject)PrefabUtility.InstantiatePrefab(piece.Prefab, parent);
            }
            else
            {
                go = new GameObject(piece.Name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = piece.Mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = piece.Materials[random.Next(piece.Materials.Length)];
                mr.shadowCastingMode = piece.Shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            go.name = piece.Name;
            go.transform.SetPositionAndRotation(p - up * piece.Sink * scale, rotation);
            go.transform.localScale = Vector3.one * scale;

            // Drop out once small on screen: a reef costs nothing from the beach.
            var renderers = go.GetComponentsInChildren<Renderer>();
            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(piece.CullSize, renderers) });
            lod.RecalculateBounds();
        }
    }

    // ---------- The kit of pieces ----------

    private class Piece
    {
        public string Name;
        public Mesh Mesh;
        public GameObject Prefab;
        public Material[] Materials;
        public float Height = 1f;       // Height of the mesh at scale 1, to keep it under the surface.
        public float MinScale = 1f, MaxScale = 1f;
        public float Sink = 0.03f;
        public float FollowSlope = 0.5f;
        public float Tilt;
        public bool Shadows;
        public float CullSize = 0.012f;
        public float Weight = 1f;
        public bool Centre;             // Big pieces that anchor the middle of a patch.
        public float MinDepth;
    }

    private class Kit
    {
        public readonly List<Piece> Pieces = new List<Piece>();

        public Piece Pick(System.Random random, float fromCentre, float depth, bool rich)
        {
            float total = 0f;
            foreach (Piece p in Pieces)
                total += Weigh(p, fromCentre, depth, rich);
            float roll = (float)random.NextDouble() * total;
            foreach (Piece p in Pieces)
            {
                roll -= Weigh(p, fromCentre, depth, rich);
                if (roll <= 0f)
                    return p;
            }
            return Pieces[0];
        }

        private static float Weigh(Piece p, float fromCentre, float depth, bool rich)
        {
            if (depth < p.MinDepth)
                return 0f;
            float w = p.Weight;
            if (p.Centre)
                w *= Mathf.Lerp(3f, 0.3f, fromCentre);
            if (!rich && p.Name.StartsWith("Sea Fan"))
                w *= 0.4f;
            return w;
        }
    }

    private static Kit BuildKit()
    {
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/Environment", "SeaBed");

        // Colours of an Indian Ocean reef, a little brighter than life: the water eats the reds.
        Material tan = Lit("Coral_Tan", new Color(0.92f, 0.7f, 0.5f));
        Material lilac = Lit("Coral_Lilac", new Color(0.75f, 0.5f, 0.9f));
        Material blueTip = Lit("Coral_BlueTip", new Color(0.5f, 0.75f, 0.95f));
        Material olive = Lit("Coral_Brain_Olive", new Color(0.55f, 0.6f, 0.35f), 0.15f);
        Material ochre = Lit("Coral_Brain_Ochre", new Color(0.8f, 0.6f, 0.3f), 0.15f);
        Material table = Lit("Coral_Table", new Color(0.58f, 0.66f, 0.48f));
        Material spongeOrange = Lit("Sponge_Orange", new Color(0.95f, 0.45f, 0.12f), 0.1f);
        Material spongeYellow = Lit("Sponge_Yellow", new Color(0.95f, 0.78f, 0.22f), 0.1f);
        Material spongePurple = Lit("Sponge_Purple", new Color(0.5f, 0.22f, 0.55f), 0.1f);
        Material urchin = Lit("Urchin", new Color(0.06f, 0.04f, 0.08f), 0.5f);
        Material starOrange = Lit("Starfish_Orange", new Color(0.95f, 0.38f, 0.12f), 0.25f);
        Material starBlue = Lit("Starfish_Blue", new Color(0.18f, 0.4f, 0.9f), 0.3f);

        Material fanRed = Sway("SeaFan_Red", new Color(0.8f, 0.16f, 0.24f), 0.07f, 1.4f, 0f);
        Material fanPurple = Sway("SeaFan_Purple", new Color(0.55f, 0.2f, 0.65f), 0.07f, 1.4f, 0f);
        Material fanOrange = Sway("SeaFan_Orange", new Color(0.95f, 0.5f, 0.15f), 0.07f, 1.4f, 0f);
        Material anemone = Sway("Anemone", new Color(0.95f, 0.55f, 0.7f), 0.05f, 0.35f, 0.015f);
        Material anemoneGreen = Sway("Anemone_Green", new Color(0.55f, 0.85f, 0.55f), 0.05f, 0.35f, 0.015f);
        Material grass = Sway("SeaGrass", new Color(0.24f, 0.5f, 0.2f), 0.22f, 1.2f, 0.02f);
        Material weed = Sway("Seaweed_Brown", new Color(0.45f, 0.42f, 0.16f), 0.25f, 1.4f, 0.02f);

        var kit = new Kit();
        for (int v = 0; v < 3; v++)
        {
            Mesh m = Save(Staghorn(1000 + v), $"Staghorn_{v}");
            kit.Pieces.Add(new Piece { Name = "Staghorn Coral", Mesh = m, Materials = new[] { tan, lilac, blueTip },
                Height = m.bounds.max.y, MinScale = 0.9f, MaxScale = 1.6f, Weight = 2.2f, Shadows = true, MinDepth = 2.2f, CullSize = 0.015f });
        }
        for (int v = 0; v < 2; v++)
        {
            Mesh m = Save(Brain(2000 + v), $"BrainCoral_{v}");
            kit.Pieces.Add(new Piece { Name = "Brain Coral", Mesh = m, Materials = new[] { olive, ochre },
                Height = m.bounds.max.y, MinScale = 0.7f, MaxScale = 1.5f, Weight = 1.2f, Centre = true, Shadows = true, Sink = 0.04f, FollowSlope = 0.8f });
        }
        {
            Mesh m = Save(TableCoral(3000), "TableCoral");
            kit.Pieces.Add(new Piece { Name = "Table Coral", Mesh = m, Materials = new[] { table, tan },
                Height = m.bounds.max.y, MinScale = 0.6f, MaxScale = 1.3f, Weight = 0.7f, Centre = true, Shadows = true, MinDepth = 3f, FollowSlope = 0.2f });
        }
        for (int v = 0; v < 2; v++)
        {
            Mesh m = Save(SeaFan(4000 + v), $"SeaFan_{v}");
            kit.Pieces.Add(new Piece { Name = "Sea Fan", Mesh = m, Materials = new[] { fanRed, fanPurple, fanOrange },
                Height = m.bounds.max.y, MinScale = 0.7f, MaxScale = 1.3f, Weight = 0.9f, FollowSlope = 0.3f, Tilt = 8f, MinDepth = 3f, CullSize = 0.02f });
        }
        for (int v = 0; v < 2; v++)
        {
            Mesh m = Save(TubeSponges(5000 + v), $"TubeSponge_{v}");
            kit.Pieces.Add(new Piece { Name = "Tube Sponge", Mesh = m, Materials = new[] { spongeOrange, spongeYellow, spongePurple },
                Height = m.bounds.max.y, MinScale = 0.7f, MaxScale = 1.3f, Weight = 0.9f, FollowSlope = 0.6f, Tilt = 6f, MinDepth = 2.5f });
        }
        {
            Mesh m = Save(Anemone(6000), "Anemone");
            kit.Pieces.Add(new Piece { Name = "Anemone", Mesh = m, Materials = new[] { anemone, anemone, anemoneGreen },
                Height = m.bounds.max.y, MinScale = 0.8f, MaxScale = 1.4f, Weight = 0.8f, FollowSlope = 0.7f, CullSize = 0.02f });
        }
        for (int v = 0; v < 3; v++)
        {
            Mesh m = Save(SeaGrass(7000 + v, v == 2), $"SeaGrass_{v}");
            kit.Pieces.Add(new Piece { Name = v == 2 ? "Seaweed" : "Sea Grass", Mesh = m, Materials = v == 2 ? new[] { weed } : new[] { grass, grass, weed },
                Height = m.bounds.max.y, MinScale = 0.8f, MaxScale = 1.3f, Weight = 1.0f, FollowSlope = 0.3f, Sink = 0.05f, CullSize = 0.02f });
        }
        {
            Mesh m = Save(Urchin(8000), "Urchin");
            kit.Pieces.Add(new Piece { Name = "Sea Urchin", Mesh = m, Materials = new[] { urchin },
                Height = m.bounds.max.y, MinScale = 0.8f, MaxScale = 1.3f, Weight = 0.8f, FollowSlope = 0.9f, Sink = 0.25f, CullSize = 0.03f });
        }
        {
            Mesh m = Save(Starfish(9000), "Starfish");
            kit.Pieces.Add(new Piece { Name = "Starfish", Mesh = m, Materials = new[] { starOrange, starBlue, starBlue },
                Height = m.bounds.max.y, MinScale = 0.8f, MaxScale = 1.4f, Weight = 0.6f, FollowSlope = 1f, Sink = 0f, CullSize = 0.03f });
        }

        var shell = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Environment/PolyHaven/Prefabs/lambis_shell.prefab");
        if (shell != null)
            kit.Pieces.Add(new Piece { Name = "Conch Shell", Prefab = shell, MinScale = 0.9f, MaxScale = 1.3f, Weight = 0.35f, FollowSlope = 1f, Sink = 0f, Tilt = 10f, CullSize = 0.03f });
        var rock = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Environment/PolyHaven/Prefabs/rock_07.prefab");
        if (rock != null)
            kit.Pieces.Add(new Piece { Name = "Reef Rock", Prefab = rock, Height = 1f, MinScale = 0.35f, MaxScale = 0.9f, Weight = 0.7f, Centre = true, FollowSlope = 0.6f, Sink = 0.15f, Tilt = 15f, CullSize = 0.01f });

        AssetDatabase.SaveAssets();
        return kit;
    }

    // ---------- Materials ----------

    private static Material Lit(string name, Color colour, float smoothness = 0.2f)
    {
        string path = $"{Folder}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", colour);
        m.SetFloat("_Smoothness", smoothness);
        m.SetFloat("_Metallic", 0f);
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    // Soft things that lean with the current: the foliage shader's wind, slowed right down.
    private static Material Sway(string name, Color colour, float sway, float height, float flutter)
    {
        string path = $"{Folder}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Last Signal/Foliage");
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = shader;
        m.SetColor("_BaseColor", colour);
        m.SetFloat("_Cutoff", 0.01f);
        m.SetFloat("_Smoothness", 0.2f);
        m.SetFloat("_Translucency", 0.5f);
        m.SetFloat("_WindStrength", sway);
        m.SetFloat("_WindHeight", height);
        m.SetFloat("_WindSpeed", 0.45f);
        m.SetFloat("_Flutter", flutter);
        m.SetFloat("_Trunk", 0f);
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Mesh Save(Mesh mesh, string name)
    {
        string path = $"{Folder}/{name}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        mesh.name = name;
        if (existing != null)
        {
            EditorUtility.CopySerialized(mesh, existing);
            existing.name = name;
            EditorUtility.SetDirty(existing);
            return existing;
        }
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    // ---------- Mesh building ----------

    private class Builder
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<int> Triangles = new List<int>();

        public void Tri(int a, int b, int c)
        {
            Triangles.Add(a);
            Triangles.Add(b);
            Triangles.Add(c);
        }

        /// <summary>A tube along a path, with a radius at each point, closed at the tip.</summary>
        public void Tube(IList<Vector3> path, IList<float> radii, int sides)
        {
            int start = Vertices.Count;
            Vector3 side = Vector3.right;
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 along = i < path.Count - 1 ? path[i + 1] - path[i] : path[i] - path[i - 1];
                along.Normalize();
                // Carry the frame along the path so the tube doesn't twist.
                side = Vector3.Cross(along, Vector3.Cross(side, along)).normalized;
                if (side.sqrMagnitude < 0.01f)
                    side = Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                Vector3 other = Vector3.Cross(along, side);
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    Vertices.Add(path[i] + (side * Mathf.Cos(a) + other * Mathf.Sin(a)) * radii[i]);
                }
            }
            for (int i = 0; i < path.Count - 1; i++)
                for (int s = 0; s < sides; s++)
                {
                    int a = start + i * sides + s;
                    int b = start + i * sides + (s + 1) % sides;
                    int c = a + sides;
                    int d = b + sides;
                    Tri(a, b, c);
                    Tri(b, d, c);
                }
            // Round off the tip.
            int tip = Vertices.Count;
            Vector3 end = path[path.Count - 1];
            Vector3 dir = (end - path[path.Count - 2]).normalized;
            Vertices.Add(end + dir * radii[radii.Count - 1] * 0.8f);
            int last = start + (path.Count - 1) * sides;
            for (int s = 0; s < sides; s++)
                Tri(last + s, last + (s + 1) % sides, tip);
        }

        public Mesh ToMesh()
        {
            var mesh = new Mesh { indexFormat = Vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(Vertices);
            mesh.SetTriangles(Triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    private static float Rnd(System.Random r, float min, float max) => min + (float)r.NextDouble() * (max - min);

    private static Vector3 Bend(System.Random r, Vector3 dir, float degrees, float upward)
    {
        Quaternion turn = Quaternion.AngleAxis(Rnd(r, -degrees, degrees), Vector3.Cross(dir, Vector3.up).sqrMagnitude > 0.001f ? Vector3.Cross(dir, Vector3.up).normalized : Vector3.right)
                          * Quaternion.AngleAxis(Rnd(r, -degrees, degrees), Vector3.up);
        return (turn * dir + Vector3.up * upward).normalized;
    }

    // Staghorn: antler-like branches that fork and reach up and out.
    private static Mesh Staghorn(int seed)
    {
        var r = new System.Random(seed);
        var b = new Builder();
        int trunks = 7 + r.Next(4);
        for (int i = 0; i < trunks; i++)
        {
            float a = Rnd(r, 0f, Mathf.PI * 2f);
            Vector3 dir = new Vector3(Mathf.Cos(a) * 0.7f, 1f, Mathf.Sin(a) * 0.7f).normalized;
            Branch(b, r, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Rnd(r, 0f, 0.15f), dir, Rnd(r, 0.22f, 0.36f), 0.05f, 3);
        }
        return b.ToMesh();
    }

    private static void Branch(Builder b, System.Random r, Vector3 start, Vector3 dir, float length, float radius, int depth)
    {
        const int Steps = 4;
        var path = new List<Vector3> { start };
        var radii = new List<float> { radius };
        Vector3 p = start;
        for (int i = 1; i <= Steps; i++)
        {
            dir = Bend(r, dir, 12f, 0.12f);
            p += dir * (length / Steps);
            path.Add(p);
            radii.Add(Mathf.Lerp(radius, radius * 0.75f, i / (float)Steps));
        }
        b.Tube(path, radii, 6);
        if (depth <= 0)
            return;
        int forks = 2 + (r.NextDouble() < 0.3 ? 1 : 0);
        for (int f = 0; f < forks; f++)
        {
            Vector3 from = path[Steps - r.Next(2)];
            Vector3 child = Bend(r, dir, 38f, 0.05f);
            Branch(b, r, from, child, length * Rnd(r, 0.6f, 0.8f), radius * 0.8f, depth - 1);
        }
    }

    // Brain coral: a squat dome covered in winding ridges.
    private static Mesh Brain(int seed)
    {
        var r = new System.Random(seed);
        float ox = Rnd(r, 0f, 10f), oz = Rnd(r, 0f, 10f);
        var b = new Builder();
        const int Lat = 28, Lon = 48;
        for (int i = 0; i <= Lat; i++)
        {
            float v = i / (float)Lat;
            float theta = v * Mathf.PI * 0.62f; // From the top down to a little past the equator.
            for (int j = 0; j < Lon; j++)
            {
                float phi = j * Mathf.PI * 2f / Lon;
                var n = new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi));
                float meander = Mathf.Sin(14f * (n.x + ox) + 4f * Mathf.Sin(9f * (n.z + oz)) + 3f * Mathf.Sin(7f * n.y));
                float ridge = 1f - Mathf.Abs(meander);
                float lump = 1f + 0.08f * Mathf.Sin(3f * phi + ox) * Mathf.Sin(theta);
                Vector3 p = n * (0.5f * lump + 0.035f * ridge * ridge);
                p.y = p.y * 0.72f;
                b.Vertices.Add(p);
            }
        }
        for (int i = 0; i < Lat; i++)
            for (int j = 0; j < Lon; j++)
            {
                int a = i * Lon + j, c = i * Lon + (j + 1) % Lon;
                b.Tri(a, c, a + Lon);
                b.Tri(c, c + Lon, a + Lon);
            }
        Mesh mesh = b.ToMesh();
        return mesh;
    }

    // Table coral: a wide, wavy plate on a short stalk, ridged on top.
    private static Mesh TableCoral(int seed)
    {
        var r = new System.Random(seed);
        var b = new Builder();
        b.Tube(new[] { Vector3.zero, new Vector3(0f, 0.12f, 0f), new Vector3(0.02f, 0.25f, 0f) }, new[] { 0.09f, 0.07f, 0.06f }, 8);

        const int Rings = 7, Seg = 36;
        float phase = Rnd(r, 0f, 6f);
        for (int side = 0; side < 2; side++)
        {
            int start = b.Vertices.Count;
            float lift = side == 0 ? 0.03f : 0f;
            b.Vertices.Add(new Vector3(0.02f, 0.27f + lift, 0f));
            for (int i = 1; i <= Rings; i++)
            {
                float t = i / (float)Rings;
                for (int j = 0; j < Seg; j++)
                {
                    float a = j * Mathf.PI * 2f / Seg;
                    float radius = t * (0.75f + 0.08f * Mathf.Sin(a * 3f + phase) + 0.05f * Mathf.Sin(a * 7f));
                    float y = 0.27f + lift + t * t * 0.12f + 0.03f * Mathf.Sin(a * 5f + phase) * t;
                    b.Vertices.Add(new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius));
                }
            }
            for (int j = 0; j < Seg; j++)
            {
                int a0 = start + 1 + j, a1 = start + 1 + (j + 1) % Seg;
                if (side == 0) b.Tri(start, a1, a0); else b.Tri(start, a0, a1);
            }
            for (int i = 0; i < Rings - 1; i++)
                for (int j = 0; j < Seg; j++)
                {
                    int a = start + 1 + i * Seg + j, c = start + 1 + i * Seg + (j + 1) % Seg;
                    if (side == 0) { b.Tri(a, c, a + Seg); b.Tri(c, c + Seg, a + Seg); }
                    else { b.Tri(a, a + Seg, c); b.Tri(c, a + Seg, c + Seg); }
                }
        }
        // Rim: join the outer rings of the top and bottom faces.
        int perSide = 1 + Rings * Seg;
        int stalk = 3 * 8 + 1; // The stalk: 3 rings of 8, and its tip.
        int topOuter = stalk + 1 + (Rings - 1) * Seg;
        int bottomOuter = stalk + perSide + 1 + (Rings - 1) * Seg;
        for (int j = 0; j < Seg; j++)
        {
            int a = topOuter + j, c = topOuter + (j + 1) % Seg;
            int d = bottomOuter + j, e = bottomOuter + (j + 1) % Seg;
            b.Tri(a, c, d);
            b.Tri(c, e, d);
        }
        return b.ToMesh();
    }

    // Sea fan: a flat lace of fine branches fanning up from one stem.
    private static Mesh SeaFan(int seed)
    {
        var r = new System.Random(seed);
        var b = new Builder();
        FanBranch(b, r, Vector3.zero, Vector3.up, 0.28f, 0.018f, 5);
        return b.ToMesh();
    }

    private static void FanBranch(Builder b, System.Random r, Vector3 start, Vector3 dir, float length, float radius, int depth)
    {
        var path = new List<Vector3> { start };
        var radii = new List<float> { radius };
        Vector3 p = start;
        for (int i = 1; i <= 3; i++)
        {
            // Stay in the fan's plane (x-y).
            dir = Quaternion.AngleAxis(Rnd(r, -10f, 10f), Vector3.forward) * dir;
            dir.z = 0f;
            dir = (dir.normalized + Vector3.up * 0.08f).normalized;
            p += dir * (length / 3f);
            p.z = Rnd(r, -0.01f, 0.01f);
            path.Add(p);
            radii.Add(Mathf.Lerp(radius, radius * 0.75f, i / 3f));
        }
        b.Tube(path, radii, 4);
        if (depth <= 0)
            return;
        for (int f = 0; f < 2; f++)
        {
            float angle = (f == 0 ? 1f : -1f) * Rnd(r, 18f, 34f);
            Vector3 child = Quaternion.AngleAxis(angle, Vector3.forward) * dir;
            FanBranch(b, r, p, child, length * Rnd(r, 0.72f, 0.88f), Mathf.Max(0.006f, radius * 0.75f), depth - 1);
        }
    }

    // Tube sponges: a clump of hollow, open-topped tubes.
    private static Mesh TubeSponges(int seed)
    {
        var r = new System.Random(seed);
        var b = new Builder();
        int count = 3 + r.Next(4);
        for (int i = 0; i < count; i++)
        {
            float a = Rnd(r, 0f, Mathf.PI * 2f);
            Vector3 foot = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Rnd(r, 0f, 0.16f);
            Vector3 lean = new Vector3(foot.x, 1f, foot.z).normalized;
            float height = Rnd(r, 0.25f, 0.6f);
            float radius = Rnd(r, 0.05f, 0.09f);
            OpenTube(b, foot, lean, height, radius, 10);
        }
        return b.ToMesh();
    }

    private static void OpenTube(Builder b, Vector3 foot, Vector3 dir, float height, float radius, int sides)
    {
        Vector3 side = Vector3.Cross(dir, Vector3.forward).normalized;
        Vector3 other = Vector3.Cross(dir, side);
        const int Rings = 4;
        float wall = radius * 0.22f;
        int outer = b.Vertices.Count;
        for (int i = 0; i <= Rings; i++)
        {
            float t = i / (float)Rings;
            float rr = radius * (1f + 0.25f * t);
            for (int s = 0; s < sides; s++)
            {
                float a = s * Mathf.PI * 2f / sides;
                b.Vertices.Add(foot + dir * height * t + (side * Mathf.Cos(a) + other * Mathf.Sin(a)) * rr);
            }
        }
        int inner = b.Vertices.Count;
        for (int i = 0; i <= Rings; i++)
        {
            float t = i / (float)Rings;
            float rr = radius * (1f + 0.25f * t) - wall;
            for (int s = 0; s < sides; s++)
            {
                float a = s * Mathf.PI * 2f / sides;
                b.Vertices.Add(foot + dir * Mathf.Lerp(height * 0.4f, height, t) + (side * Mathf.Cos(a) + other * Mathf.Sin(a)) * rr);
            }
        }
        for (int i = 0; i < Rings; i++)
            for (int s = 0; s < sides; s++)
            {
                int a = i * sides + s, c = i * sides + (s + 1) % sides;
                b.Tri(outer + a, outer + c, outer + a + sides);
                b.Tri(outer + c, outer + c + sides, outer + a + sides);
                b.Tri(inner + a, inner + a + sides, inner + c);
                b.Tri(inner + c, inner + a + sides, inner + c + sides);
            }
        // The lip, joining outside to inside at the top, and a floor deep inside.
        int ot = outer + Rings * sides, it = inner + Rings * sides;
        for (int s = 0; s < sides; s++)
        {
            int s1 = (s + 1) % sides;
            b.Tri(ot + s, ot + s1, it + s);
            b.Tri(ot + s1, it + s1, it + s);
        }
        int floor = b.Vertices.Count;
        b.Vertices.Add(foot + dir * height * 0.4f);
        for (int s = 0; s < sides; s++)
            b.Tri(floor, inner + s, inner + (s + 1) % sides);
    }

    // Anemone: a fat column crowned with soft tentacles that curl outward.
    private static Mesh Anemone(int seed)
    {
        var r = new System.Random(seed);
        var b = new Builder();
        b.Tube(new[] { Vector3.zero, new Vector3(0f, 0.06f, 0f), new Vector3(0f, 0.1f, 0f) }, new[] { 0.09f, 0.08f, 0.1f }, 12);
        const int Tentacles = 46;
        for (int i = 0; i < Tentacles; i++)
        {
            float a = i * 2.39996f;
            float ring = Mathf.Sqrt((i + 0.5f) / Tentacles) * 0.09f;
            Vector3 root = new Vector3(Mathf.Cos(a) * ring, 0.1f, Mathf.Sin(a) * ring);
            Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            var path = new List<Vector3>();
            var radii = new List<float>();
            float length = Rnd(r, 0.12f, 0.2f);
            for (int s = 0; s <= 4; s++)
            {
                float t = s / 4f;
                path.Add(root + Vector3.up * length * Mathf.Sin(t * 1.3f) + outward * length * t * (0.4f + ring * 6f));
                radii.Add(Mathf.Lerp(0.012f, 0.005f, t));
            }
            b.Tube(path, radii, 4);
        }
        return b.ToMesh();
    }

    // Sea grass or seaweed: a tuft of long ribbons that lean and twist.
    private static Mesh SeaGrass(int seed, bool kelp)
    {
        var r = new System.Random(seed);
        var b = new Builder();
        int blades = kelp ? 12 : 16;
        for (int i = 0; i < blades; i++)
        {
            float a = Rnd(r, 0f, Mathf.PI * 2f);
            Vector3 foot = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Rnd(r, 0f, kelp ? 0.15f : 0.25f);
            Vector3 lean = new Vector3(Rnd(r, -0.25f, 0.25f), 1f, Rnd(r, -0.25f, 0.25f)).normalized;
            float length = kelp ? Rnd(r, 0.9f, 1.7f) : Rnd(r, 0.35f, 0.8f);
            float width = kelp ? Rnd(r, 0.016f, 0.026f) : Rnd(r, 0.012f, 0.022f);
            float twist = kelp ? Rnd(r, -5f, 5f) : Rnd(r, -2f, 2f);
            float facing = Rnd(r, 0f, Mathf.PI);
            const int Steps = 8;
            int start = b.Vertices.Count;
            for (int s = 0; s <= Steps; s++)
            {
                float t = s / (float)Steps;
                Vector3 c = foot + lean * length * t + new Vector3(lean.x, 0f, lean.z) * length * t * t * 0.6f;
                if (kelp)
                    c += new Vector3(Mathf.Sin(t * 9f + facing), 0f, Mathf.Cos(t * 7f + facing)) * 0.04f * t;
                float ang = facing + twist * t;
                Vector3 across = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * width * (kelp ? Mathf.Sin(Mathf.Lerp(0.3f, 3.0f, t)) : (1f - t * 0.8f));
                b.Vertices.Add(c - across);
                b.Vertices.Add(c + across);
            }
            for (int s = 0; s < Steps; s++)
            {
                int v = start + s * 2;
                b.Tri(v, v + 2, v + 1);
                b.Tri(v + 1, v + 2, v + 3);
            }
        }
        return b.ToMesh();
    }

    // Sea urchin: a dark ball bristling with long spines.
    private static Mesh Urchin(int seed)
    {
        var r = new System.Random(seed);
        var b = new Builder();
        const int Lat = 8, Lon = 12;
        int start = b.Vertices.Count;
        for (int i = 0; i <= Lat; i++)
        {
            float theta = i * Mathf.PI / Lat;
            for (int j = 0; j < Lon; j++)
            {
                float phi = j * Mathf.PI * 2f / Lon;
                b.Vertices.Add(new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta) * 0.8f, Mathf.Sin(theta) * Mathf.Sin(phi)) * 0.06f);
            }
        }
        for (int i = 0; i < Lat; i++)
            for (int j = 0; j < Lon; j++)
            {
                int a = start + i * Lon + j, c = start + i * Lon + (j + 1) % Lon;
                b.Tri(a, c, a + Lon);
                b.Tri(c, c + Lon, a + Lon);
            }
        for (int i = 0; i < 70; i++)
        {
            Vector3 d = Random3(r);
            if (d.y < -0.3f)
                d.y = -d.y;
            d.Normalize();
            Vector3 root = Vector3.Scale(d * 0.055f, new Vector3(1f, 0.8f, 1f));
            float length = Rnd(r, 0.12f, 0.22f);
            b.Tube(new[] { root, root + d * length }, new[] { 0.004f, 0.0012f }, 3);
        }
        return b.ToMesh();
    }

    private static Vector3 Random3(System.Random r)
    {
        while (true)
        {
            var v = new Vector3(Rnd(r, -1f, 1f), Rnd(r, -1f, 1f), Rnd(r, -1f, 1f));
            if (v.sqrMagnitude > 0.01f && v.sqrMagnitude <= 1f)
                return v.normalized;
        }
    }

    // Starfish: five plump, tapering arms lying flat on the sand.
    private static Mesh Starfish(int seed)
    {
        var r = new System.Random(seed);
        var b = new Builder();
        const int Seg = 80, Rings = 6;
        float inner = 0.035f, outer = 0.14f, height = 0.025f;
        float spin = Rnd(r, 0f, 1f);
        // Top: a raised centre falling away to the edge of each arm.
        b.Vertices.Add(new Vector3(0f, height, 0f));
        for (int i = 1; i <= Rings; i++)
        {
            float t = i / (float)Rings;
            for (int j = 0; j < Seg; j++)
            {
                float a = j * Mathf.PI * 2f / Seg + spin;
                float arm = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 2.5f)), 2.2f);
                float radius = Mathf.Lerp(inner, outer, arm) * t;
                float y = height * (1f - t * t) * Mathf.Lerp(1f, 0.6f, t * arm) + 0.004f;
                b.Vertices.Add(new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius));
            }
        }
        for (int j = 0; j < Seg; j++)
            b.Tri(0, 1 + (j + 1) % Seg, 1 + j);
        for (int i = 0; i < Rings - 1; i++)
            for (int j = 0; j < Seg; j++)
            {
                int a = 1 + i * Seg + j, c = 1 + i * Seg + (j + 1) % Seg;
                b.Tri(a, c, a + Seg);
                b.Tri(c, c + Seg, a + Seg);
            }
        // Underside: flat, joined to the outer edge.
        int under = b.Vertices.Count;
        b.Vertices.Add(new Vector3(0f, 0f, 0f));
        int edge = 1 + (Rings - 1) * Seg;
        for (int j = 0; j < Seg; j++)
        {
            Vector3 e = b.Vertices[edge + j];
            b.Vertices.Add(new Vector3(e.x, 0f, e.z));
        }
        for (int j = 0; j < Seg; j++)
        {
            int j1 = (j + 1) % Seg;
            b.Tri(under, under + 1 + j, under + 1 + j1);
            b.Tri(edge + j, edge + j1, under + 1 + j);
            b.Tri(edge + j1, under + 1 + j1, under + 1 + j);
        }
        return b.ToMesh();
    }
}
