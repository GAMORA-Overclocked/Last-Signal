using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Makes the official footbridge a crossing the player has to use. A ravine, too wide to
/// jump and too steep to climb, is cut in a ring round the antenna hill. The bridge spans
/// it where the trail from the camp meets it. The jetty copy of the bridge is taken off the
/// beach.
///
/// Safe to run again: on its first run the tool saves the terrain (heights, paint, trees,
/// plants) to Backups/BridgeCrossing, and later runs start from that copy. If Grow Jungle
/// is run again, delete that folder first so a fresh copy is taken.
/// </summary>
public static class BridgeCrossing
{
    private const string BridgePath = "Assets/Environment/Environment_Objects/bridge.fbx";
    private const string WoodPath = "Assets/Environment/Quest/OruwaWood.mat";
    private const string SnapshotPath = "Backups/BridgeCrossing/terrain-before.bin";
    private const string Hidden = " (ravine)";

    private const float HalfWidth = 4.6f;  // 9.2 m across the top: more than a running jump.
    private const float Depth = 6f;
    private const float Bearing = 1.5f;    // How far each end of the deck rests on solid ground.
    private const float MinRim = 6f;       // The ground along the ravine must be this far above the sea.
    private const float MaxTilt = 12f;     // Degrees.
    private const int Angles = 180;

    [MenuItem("Tools/Last Signal/Build Bridge Crossing")]
    private static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("BridgeCrossing: stop Play mode first.");
            return;
        }
        Terrain terrain = Terrain.activeTerrain;
        GameObject ocean = GameObject.Find("Ocean");
        GameObject quest = GameObject.Find("RadioQuest");
        Transform camp = quest != null ? quest.transform.Find("Camp") : null;
        Transform antenna = quest != null ? quest.transform.Find("Crate_Antenna") : null;
        if (terrain == null || ocean == null || camp == null || antenna == null)
        {
            Debug.LogWarning("BridgeCrossing: open Level_01 (needs the terrain, Ocean, RadioQuest/Camp and Crate_Antenna).");
            return;
        }

        float sea = ocean.transform.position.y;
        TerrainData data = terrain.terrainData;
        Undo.RegisterCompleteObjectUndo(data, "Build Bridge Crossing");

        // ---- Start from the terrain as it was before the first run ----
        string snapshot = File.Exists(SnapshotPath) ? "restored the saved terrain" : "saved the terrain";
        if (!File.Exists(SnapshotPath) || !Restore(data))
        {
            Save(data);
            snapshot = "saved the terrain";
        }
        RestoreHidden();

        var map = new Ground(terrain);
        Vector3 centre = antenna.position;
        centre.y = map.Height(centre);

        // ---- Which ring: round everything on the hilltop, on high ground all the way ----
        // The mast, its note and the old bridge are left out: Raise Radio Mast places them inside whatever ring this makes.
        Transform mastRoot = quest.transform.Find("Radio Mast"), mastNote = quest.transform.Find("Story/Note - Mast");
        Transform crossing = quest.transform.Find("Bridge Crossing");
        var questThings = quest.GetComponentsInChildren<Transform>()
            .Where(t => t.GetComponent<Renderer>() != null || t.GetComponent<Interactable>() != null)
            .Where(t => (mastRoot == null || !t.IsChildOf(mastRoot)) && (mastNote == null || !t.IsChildOf(mastNote)))
            .Where(t => crossing == null || !t.IsChildOf(crossing))
            .ToList();
        var hillThings = questThings.Where(t => Flat(t.position - centre).magnitude < 40f).ToList();
        var others = questThings.Except(hillThings).ToList();
        float inner = Mathf.Max(16f, hillThings.Count > 0 ? hillThings.Max(t => Flat(t.position - centre).magnitude) + HalfWidth + 4f : 0f);

        float baseRadius = -1f, bestLow = float.MinValue, bestLowRadius = 0f;
        for (float r = inner; r <= inner + 70f && baseRadius < 0f; r += 2f)
        {
            float low = float.MaxValue;
            bool clear = true;
            for (int i = 0; i < Angles; i++)
            {
                float a = i * Mathf.PI * 2f / Angles;
                float ra = Ravine.Radius(r, a);
                Vector3 dir = Dir(a);
                // Keep the inner edge clear of the hilltop things, which the noise can push it towards.
                if (ra - HalfWidth - 2f < inner - HalfWidth - 4f)
                    clear = false;
                foreach (float off in new[] { -HalfWidth - 2f, 0f, HalfWidth + 2f })
                    low = Mathf.Min(low, map.Height(centre + dir * (ra + off)) - sea);
            }
            if (clear)
                foreach (Transform t in others)
                {
                    Vector3 f = Flat(t.position - centre);
                    if (Mathf.Abs(f.magnitude - Ravine.Radius(r, Mathf.Atan2(f.z, f.x))) < HalfWidth + 4f)
                    {
                        clear = false;
                        break;
                    }
                }
            if (clear && low > bestLow)
            {
                bestLow = low;
                bestLowRadius = r;
            }
            if (clear && low >= MinRim)
                baseRadius = r;
        }
        if (baseRadius < 0f)
        {
            Debug.LogWarning($"BridgeCrossing: no ring round the hill stays {MinRim} m above the sea. Best was {bestLowRadius:0} m out, " +
                             $"{bestLow:0.0} m above the sea at its lowest; inner limit {inner:0} m. Nothing changed.");
            return;
        }

        // ---- Where the bridge goes: where the trail meets the ring, on the camp side ----
        int dirt = LayerIndex(data, "Dirt_1");
        Vector3 toCamp = Flat(camp.position - centre).normalized;
        float bestScore = float.MinValue, bridgeAngle = 0f, trailWeight = 0f;
        for (int i = 0; i < Angles; i++)
        {
            float a = i * Mathf.PI * 2f / Angles;
            float ra = Ravine.Radius(baseRadius, a);
            Vector3 dir = Dir(a);
            float worn = 0f;
            foreach (float off in new[] { -HalfWidth - 2f, -HalfWidth, 0f, HalfWidth, HalfWidth + 2f })
                worn += map.Paint(centre + dir * (ra + off), dirt);
            worn /= 5f;
            float hIn = map.Height(centre + dir * (ra - HalfWidth - 0.8f));
            float hOut = map.Height(centre + dir * (ra + HalfWidth + 0.8f));
            float score = worn * 2f + Vector3.Dot(dir, toCamp) * 0.6f - Mathf.Max(0f, Mathf.Abs(hIn - hOut) - 2f) * 0.25f;
            if (score > bestScore)
            {
                bestScore = score;
                bridgeAngle = a;
                trailWeight = worn;
            }
        }
        float rb = Ravine.Radius(baseRadius, bridgeAngle);
        Vector3 outward = Dir(bridgeAngle);
        Vector3 padIn = centre + outward * (rb - HalfWidth - 0.8f);
        Vector3 padOut = centre + outward * (rb + HalfWidth + 0.8f);
        float padInH = map.Height(padIn), padOutH = map.Height(padOut);
        float span = HalfWidth * 2f + Bearing * 2f;
        float maxRise = Mathf.Tan(MaxTilt * Mathf.Deg2Rad) * span;
        // A steep pair of banks: build the lower one up so the deck isn't too steep.
        if (padInH - padOutH > maxRise) padOutH = padInH - maxRise;
        if (padOutH - padInH > maxRise) padInH = padOutH - maxRise;
        padIn.y = padInH;
        padOut.y = padOutH;

        // ---- Cut the ravine ----
        int res = data.heightmapResolution;
        float[,] heights = data.GetHeights(0, 0, res, res);
        Vector3 origin = terrain.transform.position, size = data.size;
        float floorMin = sea + 0.8f;
        int cut = 0;
        for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                Vector3 p = origin + new Vector3(x / (float)(res - 1) * size.x, 0f, z / (float)(res - 1) * size.z);
                Vector3 f = Flat(p - centre);
                float d = f.magnitude;
                if (d < inner - HalfWidth - 6f || d > baseRadius + HalfWidth + 12f)
                    continue;
                float a = Mathf.Atan2(f.z, f.x);
                float off = Mathf.Abs(d - Ravine.Radius(baseRadius, a));
                float h = origin.y + heights[z, x] * size.y;

                // The two ends of the bridge sit on level pads.
                float target = h;
                float padBlend = 0f;
                foreach (Vector3 pad in new[] { padIn, padOut })
                {
                    float pd = Flat(p - pad).magnitude;
                    float w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.4f, 5f, pd));
                    if (w > padBlend)
                    {
                        padBlend = w;
                        target = Mathf.Lerp(h, pad.y, w);
                    }
                }
                if (off < HalfWidth)
                {
                    // Flat floor, then walls that rise steeply to the rim.
                    float t = off / HalfWidth;
                    float depthFactor = t < 0.5f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.5f) / 0.5f);
                    float rough = (Mathf.PerlinNoise(p.x * 0.21f, p.z * 0.21f) - 0.5f) * 0.9f;
                    float floor = Mathf.Max(floorMin, h - Depth + rough);
                    target = Mathf.Lerp(Mathf.Max(target, h), floor, Mathf.Clamp01(depthFactor * 1.05f));
                    cut++;
                }
                heights[z, x] = Mathf.Clamp01((target - origin.y) / size.y);
            }
        data.SetHeights(0, 0, heights);

        // ---- Rock on the walls and floor ----
        int cliff = LayerIndex(data, "Cliff_1");
        if (cliff >= 0)
            PaintRock(terrain, centre, baseRadius, cliff);

        // ---- Clear trees and plants out of the ravine and off the pads ----
        bool InCut(Vector3 p, float margin)
        {
            Vector3 f = Flat(p - centre);
            float off = Mathf.Abs(f.magnitude - Ravine.Radius(baseRadius, Mathf.Atan2(f.z, f.x)));
            return off < HalfWidth + margin || Flat(p - padIn).magnitude < 3.5f || Flat(p - padOut).magnitude < 3.5f;
        }
        var trees = data.treeInstances.ToList();
        int treesBefore = trees.Count;
        trees.RemoveAll(t => InCut(origin + Vector3.Scale(t.position, size), 2.5f));
        data.SetTreeInstances(trees.ToArray(), true);
        int plants = ClearDetails(terrain, p => InCut(p, 1f));
        int hidden = HideDressing(p => InCut(p, 1.5f));

        // ---- The bridge ----
        Transform oldCrossing = quest.transform.Find("Bridge Crossing");
        if (oldCrossing != null)
            Undo.DestroyObjectImmediate(oldCrossing.gameObject);
        Transform jetty = quest.transform.Find("Left Behind/Jetty");
        string jettyNote = "";
        if (jetty != null)
        {
            Undo.DestroyObjectImmediate(jetty.gameObject);
            jettyNote = " Took the jetty off the beach.";
        }

        var root = new GameObject("Bridge Crossing");
        root.transform.SetParent(quest.transform, false);
        Undo.RegisterCreatedObjectUndo(root, "Build Bridge Crossing");
        string bridgeNote = PlaceBridge(root.transform, padIn, padOut, span, out Vector3 outerEnd);

        Vector3 wake = padOut + outward * 3f;
        wake.y = map.Height(wake);
        var ravine = root.AddComponent<Ravine>();
        ravine.Configure(centre, baseRadius, HalfWidth, wake, padIn);

        terrain.Flush();
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(quest.scene);
        EditorSceneManager.SaveScene(quest.scene);

        Debug.Log($"BridgeCrossing: ravine {baseRadius:0} m round the antenna (±2.5 m), {HalfWidth * 2f:0.0} m wide, {Depth:0} m deep, " +
                  $"lowest rim {bestLow:0.0} m above the sea; {cut} height samples cut. Bridge at ({padOut.x:0}, {padOut.z:0})→({padIn.x:0}, {padIn.z:0}), " +
                  $"{Flat(padOut - camp.position).magnitude:0} m from camp, trail paint {trailWeight:0.00}, banks {padOutH - sea:0.0}/{padInH - sea:0.0} m above the sea. " +
                  $"{bridgeNote} Removed {treesBefore - trees.Count} trees, {plants} plant cells; hid {hidden} dressing objects.{jettyNote} ({snapshot})");
    }

    // ---------- the bridge ----------

    private static string PlaceBridge(Transform root, Vector3 padIn, Vector3 padOut, float span, out Vector3 outerEnd)
    {
        outerEnd = padOut;
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(BridgePath);
        if (asset == null)
            return "bridge.fbx not found!";
        var bridge = (GameObject)PrefabUtility.InstantiatePrefab(asset, root);
        PrefabUtility.UnpackPrefabInstance(bridge, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        bridge.name = "Footbridge";
        foreach (string drop in new[] { "Earth", "Water", "Bucket" })
        {
            Transform t = bridge.transform.Find(drop);
            if (t != null)
                Object.DestroyImmediate(t.gameObject);
        }
        Transform deck = bridge.transform.Find("Bridge");
        if (deck == null)
            return "bridge.fbx has no 'Bridge' part!";

        var wood = AssetDatabase.LoadAssetAtPath<Material>(WoodPath);
        if (wood != null)
            foreach (Renderer r in bridge.GetComponentsInChildren<Renderer>())
                r.sharedMaterials = Enumerable.Repeat(wood, r.sharedMaterials.Length).ToArray();

        // Measure the deck as imported: its long axis and length.
        bridge.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        bridge.transform.localScale = Vector3.one;
        Bounds b = deck.GetComponent<Renderer>().bounds;
        bool longX = b.size.x >= b.size.z;
        float length = longX ? b.size.x : b.size.z;
        float scale = Mathf.Clamp(span / length, 0.6f, 3f);

        // Line the long axis up with the crossing, then tilt it to meet both banks.
        Vector3 along = Flat(padIn - padOut).normalized;
        Quaternion yaw = Quaternion.LookRotation(along) * (longX ? Quaternion.Euler(0f, -90f, 0f) : Quaternion.identity);
        float horizontal = Flat(padIn - padOut).magnitude;
        float tilt = Mathf.Atan2(padIn.y - padOut.y, horizontal) * Mathf.Rad2Deg;
        Vector3 across = Vector3.Cross(Vector3.up, along).normalized;
        bridge.transform.rotation = Quaternion.AngleAxis(-tilt, across) * yaw;
        bridge.transform.localScale = Vector3.one * scale;
        bridge.transform.position = Vector3.zero;

        // Find the feet: the lowest points near each end.
        Mesh mesh = deck.GetComponent<MeshFilter>().sharedMesh;
        Vector3[] world = mesh.vertices.Select(v => deck.TransformPoint(v)).ToArray();
        float minA = world.Min(v => Vector3.Dot(v, along)), maxA = world.Max(v => Vector3.Dot(v, along));
        float endBand = (maxA - minA) * 0.1f;
        var outFeet = world.Where(v => Vector3.Dot(v, along) < minA + endBand).ToArray();
        var inFeet = world.Where(v => Vector3.Dot(v, along) > maxA - endBand).ToArray();
        float outFoot = outFeet.Min(v => v.y), inFoot = inFeet.Min(v => v.y);
        float middle = (minA + maxA) * 0.5f;

        Vector3 crossingMiddle = (padIn + padOut) * 0.5f;
        Vector3 shift = Flat(crossingMiddle) - along * middle;
        // Rest both feet a little into the ground.
        float lift = ((padOut.y - outFoot) + (padIn.y - inFoot)) * 0.5f - 0.08f;
        bridge.transform.position = shift + Vector3.up * lift;
        outerEnd = Flat(crossingMiddle) - along * (maxA - minA) * 0.5f + Vector3.up * padOut.y;

        // The mesh keeps the rails solid. The planks get a smooth walkway on top, because the
        // scaled-up steps at the ends are too tall for the player to climb.
        var collider = deck.gameObject.AddComponent<MeshCollider>();
        collider.sharedMesh = mesh;
        bridge.isStatic = false;
        // Measure again where the bridge now stands.
        Vector3[] placed = mesh.vertices.Select(v => deck.TransformPoint(v)).ToArray();
        string walkway = Walkway(bridge.transform, collider, along,
            placed.Min(v => Vector3.Dot(v, along)), placed.Max(v => Vector3.Dot(v, along)), placed);

        return $"Deck {length:0.0} m as imported, scaled ×{scale:0.00} to {length * scale:0.0} m, tilted {tilt:0.0}°. {walkway}";
    }

    // Lays box colliders along the deck that rise no steeper than a gentle ramp, resting on the
    // highest plank or step under them and meeting the ground beyond each end.
    private static string Walkway(Transform bridge, Collider deck, Vector3 along, float minA, float maxA, Vector3[] world)
    {
        Physics.SyncTransforms();
        Terrain terrain = Terrain.activeTerrain;
        Vector3 across = Vector3.Cross(Vector3.up, along).normalized;
        float acrossMid = world.Average(v => Vector3.Dot(v, across));
        float width = (world.Max(v => Vector3.Dot(v, across)) - world.Min(v => Vector3.Dot(v, across))) * 0.62f;
        Vector3 centre = world.Aggregate(Vector3.zero, (s, v) => s + v) / world.Length;

        const float step = 0.2f, maxSlope = 0.55f; // about 29 degrees
        var s = new List<float>();
        var h = new List<float>();
        // Far enough past each end for the ramps to come down to the ground.
        for (float a = minA - 5f; a <= maxA + 5f; a += step)
        {
            Vector3 top = along * a + across * acrossMid;
            top.y = centre.y + 30f;
            float ground = terrain.SampleHeight(top) + terrain.transform.position.y;
            float height = ground;
            // The planks near the centre line only: further out the rays catch the handrails.
            for (float c = -0.3f; c <= 0.31f; c += 0.3f)
                if (deck.Raycast(new Ray(top + across * c, Vector3.down), out RaycastHit hit, 80f))
                    height = Mathf.Max(height, hit.point.y);
            s.Add(a);
            h.Add(height);
        }
        // Spread each high point into ramps no steeper than maxSlope on both sides.
        var surface = new float[h.Count];
        for (int i = 0; i < h.Count; i++)
        {
            float best = float.MinValue;
            for (int j = 0; j < h.Count; j++)
                best = Mathf.Max(best, h[j] - Mathf.Abs(s[i] - s[j]) * maxSlope);
            surface[i] = best;
        }

        var root = new GameObject("Walkway").transform;
        root.SetParent(bridge, true);
        const float thick = 0.3f;
        int boxes = 0;
        for (int i = 0; i < h.Count - 1; i++)
        {
            Vector3 a = along * s[i] + across * acrossMid + Vector3.up * surface[i];
            Vector3 b = along * s[i + 1] + across * acrossMid + Vector3.up * surface[i + 1];
            // Skip pieces that lie on the open ground beyond the bridge.
            float groundA = terrain.SampleHeight(a) + terrain.transform.position.y;
            float groundB = terrain.SampleHeight(b) + terrain.transform.position.y;
            if (surface[i] - groundA < 0.03f && surface[i + 1] - groundB < 0.03f)
                continue;
            var piece = new GameObject("Step");
            piece.transform.SetParent(root, false);
            Vector3 dir = b - a;
            piece.transform.SetPositionAndRotation((a + b) * 0.5f, Quaternion.LookRotation(dir.normalized, Vector3.up));
            piece.transform.position -= piece.transform.up * thick * 0.5f;
            var box = piece.AddComponent<BoxCollider>();
            // World-sized box under a scaled parent.
            Vector3 lossy = piece.transform.lossyScale;
            box.size = new Vector3(width / lossy.x, thick / lossy.y, (dir.magnitude + 0.04f) / lossy.z);
            boxes++;
        }
        return $"Walkway of {boxes} ramp pieces, {width:0.0} m wide, highest step {h.Max() - h.Min():0.0} m above the lowest point.";
    }

    // ---------- clearing ----------

    private static int ClearDetails(Terrain terrain, System.Func<Vector3, bool> inCut)
    {
        TerrainData data = terrain.terrainData;
        int w = data.detailWidth, h = data.detailHeight, cleared = 0;
        Vector3 origin = terrain.transform.position, size = data.size;
        for (int layer = 0; layer < data.detailPrototypes.Length; layer++)
        {
            int[,] map = data.GetDetailLayer(0, 0, w, h, layer);
            for (int z = 0; z < h; z++)
                for (int x = 0; x < w; x++)
                {
                    if (map[z, x] == 0)
                        continue;
                    Vector3 p = origin + new Vector3((x + 0.5f) / w * size.x, 0f, (z + 0.5f) / h * size.z);
                    if (inCut(p))
                    {
                        map[z, x] = 0;
                        cleared++;
                    }
                }
            data.SetDetailLayer(0, 0, layer, map);
        }
        return cleared;
    }

    // Scene dressing (piles, rocks, placed palms) standing in the ravine is hidden, not deleted,
    // and marked so a later run can bring it back.
    private static int HideDressing(System.Func<Vector3, bool> inCut)
    {
        int hidden = 0;
        foreach (string group in new[] { "Coconut Piles", "Island Dressing", "CoconutTrees" })
        {
            GameObject g = GameObject.Find(group);
            if (g != null)
                hidden += HideIn(g.transform, inCut);
        }
        return hidden;
    }

    private static int HideIn(Transform parent, System.Func<Vector3, bool> inCut)
    {
        int hidden = 0;
        foreach (Transform child in parent)
        {
            if (!child.gameObject.activeSelf)
                continue;
            var renderers = child.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                continue;
            Bounds b = renderers[0].bounds;
            foreach (Renderer r in renderers)
                b.Encapsulate(r.bounds);
            bool small = b.size.x < 25f && b.size.z < 25f;
            if (small && inCut(child.position))
            {
                Undo.RecordObject(child.gameObject, "Build Bridge Crossing");
                child.gameObject.SetActive(false);
                child.name += Hidden;
                hidden++;
            }
            else if (!small)
                hidden += HideIn(child, inCut);
        }
        return hidden;
    }

    private static void RestoreHidden()
    {
        foreach (string group in new[] { "Coconut Piles", "Island Dressing", "CoconutTrees" })
        {
            GameObject g = GameObject.Find(group);
            if (g == null)
                continue;
            foreach (Transform t in g.GetComponentsInChildren<Transform>(true))
                if (t.name.EndsWith(Hidden))
                {
                    Undo.RecordObject(t.gameObject, "Build Bridge Crossing");
                    t.name = t.name.Substring(0, t.name.Length - Hidden.Length);
                    t.gameObject.SetActive(true);
                }
        }
    }

    private static void PaintRock(Terrain terrain, Vector3 centre, float baseRadius, int rock)
    {
        TerrainData data = terrain.terrainData;
        int w = data.alphamapWidth, h = data.alphamapHeight, layers = data.alphamapLayers;
        float[,,] maps = data.GetAlphamaps(0, 0, w, h);
        Vector3 origin = terrain.transform.position, size = data.size;
        for (int z = 0; z < h; z++)
            for (int x = 0; x < w; x++)
            {
                Vector3 p = origin + new Vector3((x + 0.5f) / w * size.x, 0f, (z + 0.5f) / h * size.z);
                Vector3 f = Flat(p - centre);
                float off = Mathf.Abs(f.magnitude - Ravine.Radius(baseRadius, Mathf.Atan2(f.z, f.x)));
                float weight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(HalfWidth - 0.2f, HalfWidth + 1.2f, off));
                if (weight <= 0f)
                    continue;
                float rest = 0f;
                for (int l = 0; l < layers; l++)
                    if (l != rock)
                        rest += maps[z, x, l];
                float target = Mathf.Max(maps[z, x, rock], weight);
                float scale = rest > 0f ? (1f - target) / rest : 0f;
                for (int l = 0; l < layers; l++)
                    maps[z, x, l] = l == rock ? target : maps[z, x, l] * scale;
            }
        data.SetAlphamaps(0, 0, maps);
    }

    // ---------- the saved terrain ----------

    private static void Save(TerrainData data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SnapshotPath));
        using var w = new BinaryWriter(File.Open(SnapshotPath, FileMode.Create));
        int res = data.heightmapResolution;
        w.Write(res);
        float[,] heights = data.GetHeights(0, 0, res, res);
        foreach (float v in heights) w.Write(v);

        int aw = data.alphamapWidth, ah = data.alphamapHeight, al = data.alphamapLayers;
        w.Write(aw); w.Write(ah); w.Write(al);
        foreach (float v in data.GetAlphamaps(0, 0, aw, ah)) w.Write(v);

        int dw = data.detailWidth, dh = data.detailHeight, dl = data.detailPrototypes.Length;
        w.Write(dw); w.Write(dh); w.Write(dl);
        for (int l = 0; l < dl; l++)
            foreach (int v in data.GetDetailLayer(0, 0, dw, dh, l)) w.Write(v);

        TreeInstance[] trees = data.treeInstances;
        w.Write(trees.Length);
        foreach (TreeInstance t in trees)
        {
            w.Write(t.position.x); w.Write(t.position.y); w.Write(t.position.z);
            w.Write(t.widthScale); w.Write(t.heightScale); w.Write(t.rotation);
            w.Write(t.color.r); w.Write(t.color.g); w.Write(t.color.b); w.Write(t.color.a);
            w.Write(t.lightmapColor.r); w.Write(t.lightmapColor.g); w.Write(t.lightmapColor.b); w.Write(t.lightmapColor.a);
            w.Write(t.prototypeIndex);
        }
    }

    private static bool Restore(TerrainData data)
    {
        using var r = new BinaryReader(File.OpenRead(SnapshotPath));
        int res = r.ReadInt32();
        if (res != data.heightmapResolution)
        {
            Debug.LogWarning("BridgeCrossing: the saved terrain is a different size; taking a new copy.");
            return false;
        }
        var heights = new float[res, res];
        for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
                heights[z, x] = r.ReadSingle();

        int aw = r.ReadInt32(), ah = r.ReadInt32(), al = r.ReadInt32();
        if (aw != data.alphamapWidth || ah != data.alphamapHeight || al != data.alphamapLayers)
        {
            Debug.LogWarning("BridgeCrossing: the saved paint doesn't match; taking a new copy.");
            return false;
        }
        var maps = new float[ah, aw, al];
        for (int z = 0; z < ah; z++)
            for (int x = 0; x < aw; x++)
                for (int l = 0; l < al; l++)
                    maps[z, x, l] = r.ReadSingle();

        int dw = r.ReadInt32(), dh = r.ReadInt32(), dl = r.ReadInt32();
        if (dw != data.detailWidth || dh != data.detailHeight || dl != data.detailPrototypes.Length)
        {
            Debug.LogWarning("BridgeCrossing: the saved plants don't match; taking a new copy.");
            return false;
        }
        var details = new int[dl][,];
        for (int l = 0; l < dl; l++)
        {
            details[l] = new int[dh, dw];
            for (int z = 0; z < dh; z++)
                for (int x = 0; x < dw; x++)
                    details[l][z, x] = r.ReadInt32();
        }

        int count = r.ReadInt32();
        var trees = new TreeInstance[count];
        for (int i = 0; i < count; i++)
        {
            trees[i] = new TreeInstance
            {
                position = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                widthScale = r.ReadSingle(),
                heightScale = r.ReadSingle(),
                rotation = r.ReadSingle(),
                color = new Color32((byte)r.ReadByte(), (byte)r.ReadByte(), (byte)r.ReadByte(), (byte)r.ReadByte()),
                lightmapColor = new Color32((byte)r.ReadByte(), (byte)r.ReadByte(), (byte)r.ReadByte(), (byte)r.ReadByte()),
                prototypeIndex = r.ReadInt32(),
            };
        }

        data.SetHeights(0, 0, heights);
        data.SetAlphamaps(0, 0, maps);
        for (int l = 0; l < dl; l++)
            data.SetDetailLayer(0, 0, l, details[l]);
        data.SetTreeInstances(trees, true);
        return true;
    }

    // ---------- helpers ----------

    private static int LayerIndex(TerrainData data, string name)
    {
        for (int i = 0; i < data.terrainLayers.Length; i++)
            if (data.terrainLayers[i] != null && data.terrainLayers[i].name.Contains(name))
                return i;
        return -1;
    }

    private static Vector3 Dir(float angle) => new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    private class Ground
    {
        private readonly Terrain terrain;
        private readonly TerrainData data;
        private readonly float[,,] maps;

        public Ground(Terrain terrain)
        {
            this.terrain = terrain;
            data = terrain.terrainData;
            maps = data.GetAlphamaps(0, 0, data.alphamapWidth, data.alphamapHeight);
        }

        public float Height(Vector3 p) => terrain.SampleHeight(p) + terrain.transform.position.y;

        public float Paint(Vector3 p, int layer)
        {
            if (layer < 0)
                return 0f;
            Vector3 local = p - terrain.transform.position;
            int x = Mathf.Clamp(Mathf.FloorToInt(local.x / data.size.x * data.alphamapWidth), 0, data.alphamapWidth - 1);
            int z = Mathf.Clamp(Mathf.FloorToInt(local.z / data.size.z * data.alphamapHeight), 0, data.alphamapHeight - 1);
            return maps[z, x, layer];
        }
    }
}
