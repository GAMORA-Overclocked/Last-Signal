using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Spreads the quest over the whole island instead of around the camp. The camp stays put;
/// each part moves to a landmark of its own, with the notes that belong to it:
/// the army crate with the battery to a beach down the coast, the Oruwa wreck with the fuel
/// to a shore on the other side, the antenna crate to a hilltop that can be walked up to, and
/// the floating amp filter out over deeper water. Safe to run again.
/// </summary>
public static class IslandLayout
{
    [MenuItem("Tools/Last Signal/Spread Quest Over Island")]
    private static void Spread()
    {
        Terrain terrain = Terrain.activeTerrain;
        GameObject quest = GameObject.Find("RadioQuest");
        GameObject ocean = GameObject.Find("Ocean");
        if (terrain == null || quest == null || ocean == null)
        {
            Debug.LogWarning("IslandLayout: open Level_01 (needs the terrain, RadioQuest and Ocean).");
            return;
        }

        float sea = ocean.transform.position.y;
        Transform root = quest.transform;
        Transform story = root.Find("Story");
        Transform camp = root.Find("Camp");
        Vector3 c = camp.position;

        var map = new Ground(terrain, sea);
        RemoveDuplicateNotes(root);

        // The battery: a flat bit of beach a good walk along the shore.
        Vector3? battery = map.Best(c, 150f, 260f,
            p => map.Above(p) is > 0.8f and < 4f && map.Flatness(p) > 0.94f && map.NearSea(p, 25f),
            p => Mathf.Abs(Flat(p - c).magnitude - 200f));
        // The wreck: washed up at the water's edge, on the other side of the camp.
        Vector3? wreck = battery == null ? null : map.Best(c, 180f, 340f,
            p => map.Above(p) is > 0.1f and < 1.2f && map.Flatness(p) > 0.9f && Angle(p - c, battery.Value - c) > 100f,
            p => Mathf.Abs(Flat(p - c).magnitude - 250f));
        // The antenna: high ground with a walkable way up from the camp.
        // Tried strictest first: a gentle climb to a flat top, then steeper ones (the player
        // can walk up 45 degrees).
        Vector3? hill = null;
        foreach ((float low, float flat, float grade) in new[] { (30f, 0.93f, 0.72f), (20f, 0.9f, 0.9f), (15f, 0.87f, 1.0f) })
        {
            hill = map.Best(c, 120f, 420f,
                p => map.Above(p) > low && map.Above(p) < 100f && map.Flatness(p) > flat && map.Walkable(c, p, grade),
                p => Mathf.Abs(Flat(p - c).magnitude - 260f) * 0.4f + Mathf.Abs(map.Above(p) - 55f));
            if (hill != null)
                break;
        }
        // The amp filter: bobbing over 2.5 to 5 m of water, in a direction of its own.
        Vector3? amp = map.Best(c, 110f, 280f,
            p => map.Above(p) is < -2.5f and > -5f && map.NearLand(p, 70f)
                 && (battery == null || Angle(p - c, battery.Value - c) > 50f)
                 && (wreck == null || Angle(p - c, wreck.Value - c) > 50f),
            p => Mathf.Abs(Flat(p - c).magnitude - 170f));

        var moved = new List<string>();
        if (battery != null)
            moved.Add(Move(map, "battery", battery.Value, root.Find("Crate_Battery"), Find(story, "Note - Amaya")));
        if (wreck != null)
            moved.Add(Move(map, "wreck", wreck.Value, Find(story, "Oruwa Wreck")));
        if (hill != null)
            moved.Add(Move(map, "antenna", hill.Value, root.Find("Crate_Antenna"), Find(story, "Note - Hill")));
        if (amp != null)
            moved.Add(Move(map, "amp filter", amp.Value, root.Find("Crate_AmpFilter")));

        var missing = new List<string>();
        if (battery == null) missing.Add("battery beach");
        if (wreck == null) missing.Add("wreck shore");
        if (hill == null) missing.Add("hilltop");
        if (amp == null) missing.Add("amp filter water");

        EditorSceneManager.MarkSceneDirty(quest.scene);
        EditorSceneManager.SaveScene(quest.scene);
        Debug.Log("IslandLayout: " + string.Join("; ", moved)
                  + (missing.Count > 0 ? ". No spot found for: " + string.Join(", ", missing) : "."));
    }

    // Moves a group so its first object lands on the spot, keeping each object's height above
    // the ground (or, for floating things, its height in the water).
    private static string Move(Ground map, string label, Vector3 spot, params Transform[] group)
    {
        group = group.Where(t => t != null).ToArray();
        if (group.Length == 0)
            return label + ": not in the scene";

        Vector3 delta = Flat(spot - group[0].position);
        foreach (Transform t in group)
        {
            Undo.RecordObject(t, "Spread Quest");
            Vector3 p = t.position;
            float oldGround = map.Height(p);
            bool floating = oldGround < map.Sea - 0.3f;
            float lift = p.y - oldGround;
            p += delta;
            p.y = floating ? Mathf.Max(p.y, map.Height(p) + 0.3f) : map.Height(p) + lift;
            t.position = p;
        }

        Vector3 to = group[0].position;
        return $"{label} -> ({to.x:0}, {to.z:0}), {map.Above(to):0.0} m above the sea";
    }

    private static void RemoveDuplicateNotes(Transform root)
    {
        foreach (Transform parent in root.GetComponentsInChildren<Transform>(true))
        {
            if (parent == null)
                continue;
            var seen = new HashSet<string>();
            foreach (Transform child in parent.Cast<Transform>().ToList())
            {
                if (!child.name.StartsWith("Message In A Bottle") && !child.name.StartsWith("Note - "))
                    continue;
                if (!seen.Add(child.name) && Vector3.Distance(child.position, parent.Find(child.name).position) < 0.5f)
                {
                    Debug.Log("IslandLayout: removed a duplicate " + child.name);
                    Undo.DestroyObjectImmediate(child.gameObject);
                }
            }
        }
    }

    private static Transform Find(Transform parent, string name) => parent != null ? parent.Find(name) : null;

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    private static float Angle(Vector3 a, Vector3 b) => Vector3.Angle(Flat(a), Flat(b));

    /// <summary>Questions about the terrain: heights, slopes, the shore, walkable routes.</summary>
    private class Ground
    {
        private readonly Terrain terrain;
        private readonly TerrainData data;
        public readonly float Sea;

        public Ground(Terrain terrain, float sea)
        {
            this.terrain = terrain;
            data = terrain.terrainData;
            Sea = sea;
        }

        public float Height(Vector3 p) => terrain.SampleHeight(p) + terrain.transform.position.y;

        public float Above(Vector3 p) => Height(p) - Sea;

        /// <summary>The up component of the ground's normal: 1 is flat.</summary>
        public float Flatness(Vector3 p)
        {
            Vector3 local = p - terrain.transform.position;
            float u = Mathf.Clamp01(local.x / data.size.x), v = Mathf.Clamp01(local.z / data.size.z);
            float flat = data.GetInterpolatedNormal(u, v).y;
            // Check a little round the spot too, so a crate doesn't sit on a ledge.
            for (int i = 0; i < 4; i++)
            {
                Vector3 q = p + Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward * 3f;
                Vector3 lq = q - terrain.transform.position;
                flat = Mathf.Min(flat, data.GetInterpolatedNormal(Mathf.Clamp01(lq.x / data.size.x), Mathf.Clamp01(lq.z / data.size.z)).y);
            }
            return flat;
        }

        public bool NearSea(Vector3 p, float range) => Around(p, range, q => Above(q) < 0f);

        public bool NearLand(Vector3 p, float range) => Around(p, range, q => Above(q) > 0.5f);

        private static bool Around(Vector3 p, float range, Func<Vector3, bool> test)
        {
            for (float r = range * 0.25f; r <= range; r += range * 0.25f)
                for (int i = 0; i < 12; i++)
                    if (test(p + Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * r))
                        return true;
            return false;
        }

        /// <summary>True if a straight walk from a to b never climbs steeper than the grade and stays dry.</summary>
        public bool Walkable(Vector3 a, Vector3 b, float grade)
        {
            Vector3 flat = Flat(b - a);
            int steps = Mathf.Max(2, Mathf.CeilToInt(flat.magnitude / 4f));
            float last = Height(a);
            for (int i = 1; i <= steps; i++)
            {
                Vector3 q = a + flat * (i / (float)steps);
                float h = Height(q);
                if (h < Sea + 0.2f && i > 2)
                    return false;
                if (Mathf.Abs(h - last) / (flat.magnitude / steps) > grade)
                    return false;
                last = h;
            }
            return true;
        }

        /// <summary>The lowest-scoring spot that passes the test, on a 6 m grid in a ring round the centre.</summary>
        public Vector3? Best(Vector3 centre, float minDistance, float maxDistance, Func<Vector3, bool> test, Func<Vector3, float> score)
        {
            Vector3? best = null;
            float bestScore = float.MaxValue;
            for (float x = -maxDistance; x <= maxDistance; x += 6f)
                for (float z = -maxDistance; z <= maxDistance; z += 6f)
                {
                    float d = Mathf.Sqrt(x * x + z * z);
                    if (d < minDistance || d > maxDistance)
                        continue;
                    Vector3 p = centre + new Vector3(x, 0f, z);
                    Vector3 local = p - terrain.transform.position;
                    if (local.x < 5f || local.z < 5f || local.x > data.size.x - 5f || local.z > data.size.z - 5f)
                        continue;
                    p.y = Height(p);
                    float s = score(p);
                    if (s < bestScore && test(p))
                    {
                        best = p;
                        bestScore = s;
                    }
                }
            return best;
        }
    }
}
