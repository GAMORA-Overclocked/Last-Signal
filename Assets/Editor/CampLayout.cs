using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Spreads Sunil's camp out so each thing has its own patch of ground and its own prompt:
/// the radio stays put, the walkie's table moves to its left, the generator (with its note)
/// a few steps to its right, the rain drums behind, and the camp note in front. The power
/// cable is re-laid along the ground from the radio to the generator. Safe to run again.
/// </summary>
public static class CampLayout
{
    // Where each thing goes, in the camp's own frame (x right, z forward toward the sea), metres.
    private static readonly (string path, Vector3 local)[] Moves =
    {
        ("RadioQuest/Story/Note - Camp", new Vector3(0.9f, 0f, 1.3f)),
        ("RadioQuest/Left Behind/Radio Table", new Vector3(-2.4f, 0f, 2.0f)),
        ("RadioQuest/Story/Generator", new Vector3(4.2f, 0f, -0.8f)),
        ("RadioQuest/Story/Note - Generator", new Vector3(4.4f, 0f, 0.7f)),
        ("Island Dressing/Sunil's Camp/Rain Drum", new Vector3(-1.2f, 0f, -3.4f)),
    };

    [MenuItem("Tools/Last Signal/Space Out Camp (radio, generator, notes, drums)")]
    private static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("CampLayout: stop Play mode first.");
            return;
        }
        GameObject quest = GameObject.Find("RadioQuest");
        Transform camp = quest != null ? quest.transform.Find("Camp") : null;
        GameObject ocean = GameObject.Find("Ocean");
        Terrain terrain = Terrain.activeTerrain;
        if (camp == null || ocean == null || terrain == null)
        {
            Debug.LogWarning("CampLayout: needs the camp, the ocean and the terrain.");
            return;
        }
        float sea = ocean.transform.position.y;
        var notes = new List<string>();
        var placed = new List<Vector3> { camp.position };
        // Keep clear of the coconut piles too, so their prompts don't overlap.
        foreach (CoconutPile pile in Object.FindObjectsByType<CoconutPile>(FindObjectsInactive.Include))
            placed.Add(pile.transform.position);

        foreach ((string path, Vector3 local) in Moves)
        {
            Transform thing = Find(path);
            if (thing == null)
            {
                notes.Add($"(no {path.Split('/').Last()})");
                continue;
            }
            Vector3 want = camp.TransformPoint(local);
            Vector3 spot = Clear(terrain, want, sea, thing, placed);
            Move(terrain, thing, spot);
            placed.Add(spot);
            notes.Add($"{thing.name} {Flat(spot - camp.position):0.0} m");
        }

        // The second drum keeps its place beside the rain drum.
        Transform drum = Find("Island Dressing/Sunil's Camp/Rain Drum");
        Transform group = Find("Island Dressing/Sunil's Camp");
        if (drum != null && group != null)
        {
            Transform other = group.Cast<Transform>().FirstOrDefault(t => t != drum && t.name.StartsWith("Barrel"));
            if (other != null)
            {
                Vector3 beside = drum.position + camp.right * -0.75f + camp.forward * -0.2f;
                Move(terrain, other, Clear(terrain, beside, sea, other, new List<Vector3>()));
            }
        }

        string cable = LayCable(terrain, camp);
        EditorSceneManager.MarkSceneDirty(quest.scene);
        EditorSceneManager.SaveScene(quest.scene);
        Debug.Log($"CampLayout: {string.Join(", ", notes)}. {cable} Run Set Up Echoes again to re-place the echoes.");
    }

    private static Transform Find(string path)
    {
        string[] parts = path.Split('/');
        GameObject root = GameObject.Find(parts[0]);
        if (root == null)
            return null;
        Transform t = root.transform;
        for (int i = 1; i < parts.Length && t != null; i++)
            t = t.Find(parts[i]);
        return t;
    }

    private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

    // The nearest patch of dry, open ground to `want`, away from things already placed.
    private static Vector3 Clear(Terrain terrain, Vector3 want, float sea, Transform self, List<Vector3> placed)
    {
        for (float r = 0f; r <= 2.5f; r += 0.35f)
        {
            int steps = r == 0f ? 1 : 12;
            for (int i = 0; i < steps; i++)
            {
                Vector3 p = want + Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * r;
                p.y = Ground(terrain, p);
                if (p.y < sea + 0.4f)
                    continue;
                if (placed.Any(q => Flat(q - p) < 2.2f))
                    continue;
                bool blocked = Physics.OverlapCapsule(p + Vector3.up * 0.3f, p + Vector3.up * 1.4f, 0.45f, ~0, QueryTriggerInteraction.Ignore)
                    .Any(c => !(c is TerrainCollider) && !(c is CharacterController) && !c.transform.IsChildOf(self));
                if (!blocked)
                    return p;
            }
        }
        want.y = Ground(terrain, want);
        return want;
    }

    // Moves a thing to a new patch of ground, keeping its height above the ground.
    private static void Move(Terrain terrain, Transform thing, Vector3 spot)
    {
        Undo.RecordObject(thing, "Space Out Camp");
        float above = thing.position.y - Ground(terrain, thing.position);
        thing.position = new Vector3(spot.x, Ground(terrain, spot) + above, spot.z);
    }

    private static float Ground(Terrain terrain, Vector3 p) => terrain.SampleHeight(p) + terrain.transform.position.y;

    // A cable along the ground from the radio to the generator, shown once power is connected.
    private static string LayCable(Terrain terrain, Transform camp)
    {
        Transform connected = camp.Find("ConnectedCable");
        var generator = Object.FindFirstObjectByType<Generator>();
        if (connected == null || generator == null)
            return "No cable to lay.";

        Material material = connected.GetComponentsInChildren<Renderer>(true)
            .Where(r => !(r is LineRenderer)).Select(r => r.sharedMaterial).FirstOrDefault(m => m != null);
        Transform old = connected.Find("Run");
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        var run = new GameObject("Run");
        Undo.RegisterCreatedObjectUndo(run, "Space Out Camp");
        run.transform.SetParent(connected, false);
        var line = run.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.widthMultiplier = 0.035f;
        line.numCapVertices = 2;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        line.sharedMaterial = material != null ? material : new Material(Shader.Find("Universal Render Pipeline/Lit"));

        // From the foot of the radio crate, snaking a little, to the foot of the generator.
        Vector3 from = camp.position + camp.right * 0.45f;
        Vector3 to = generator.transform.position - (generator.transform.position - camp.position).normalized * 0.45f;
        Vector3 side = Vector3.Cross(Vector3.up, (to - from).normalized);
        const int points = 16;
        var path = new Vector3[points];
        for (int i = 0; i < points; i++)
        {
            float t = i / (points - 1f);
            Vector3 p = Vector3.Lerp(from, to, t) + side * Mathf.Sin(t * Mathf.PI * 2f) * 0.25f;
            p.y = Ground(terrain, p) + 0.03f;
            path[i] = p;
        }
        path[0].y += 0.25f; // Up into the radio.
        line.positionCount = points;
        line.SetPositions(path);
        return $"Cable laid, {Vector3.Distance(from, to):0.0} m.";
    }
}
