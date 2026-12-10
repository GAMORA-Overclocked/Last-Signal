using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Places Sunil's three echoes: counting the palms at the camp, pulling the generator cord,
/// and tuning the radio. Each is a copy of the character with the ghost material, an idle
/// animation with IK on, and an <see cref="EchoMemory"/>. Safe to run again.
/// </summary>
public static class EchoSetup
{
    private const string RootName = "Sunil's Echoes";
    private const string ModelPath = "Assets/Character/character.fbx";
    private const string IdlePath = "Assets/Animations/Ch36_nonPBR@Standing Idle.fbx";
    private const string ControllerPath = "Assets/Animations/EchoAnimator.controller";
    private const string MaterialPath = "Assets/Environment/Quest/Echo.mat";

    [MenuItem("Tools/Last Signal/Set Up Echoes (Sunil's memories)")]
    private static void SetUp()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("EchoSetup: stop Play mode first.");
            return;
        }
        GameObject quest = GameObject.Find("RadioQuest");
        Transform camp = quest != null ? quest.transform.Find("Camp") : null;
        var generator = Object.FindFirstObjectByType<Generator>();
        var radio = Object.FindFirstObjectByType<RadioStation>();
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (camp == null || generator == null || radio == null || model == null)
        {
            Debug.LogWarning("EchoSetup: needs the camp, the generator, the radio and the character model.");
            return;
        }

        GameObject old = GameObject.Find(RootName);
        if (old != null)
            Undo.DestroyObjectImmediate(old);
        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Set Up Echoes");

        AnimatorController controller = Controller();
        Material ghost = GhostMaterial();
        var notes = new List<string>();

        // 1. Counting the palms over the camp, once the camp note has been read.
        Transform[] palms = PalmsOverCamp(camp.position, 30f);
        Vector3 palmSpot = Spot(camp.position, 2.2f, camp.position + camp.forward * 5f);
        Vector3 centre = palms.Length > 0 ? palms.Aggregate(Vector3.zero, (s, p) => s + p.position) / palms.Length : camp.position;
        // Count them round in a circle, the way you would.
        palms = palms.OrderBy(p => Mathf.Atan2(p.position.x - palmSpot.x, p.position.z - palmSpot.z)).ToArray();
        JournalPage campNote = Object.FindObjectsByType<JournalPage>(FindObjectsInactive.Include).FirstOrDefault(n => n.name == "Note - Camp");
        Echo(root.transform, "Echo - Palms", model, controller, ghost, palmSpot, centre, EchoMemory.Kind.Palms, null, palms, campNote, 8f);
        int code = PadlockMiddle();
        notes.Add($"Palms echo counts {palms.Length}" + (code >= 0 ? $" (padlock middle number {code})." : "."));
        if (code >= 0 && code != palms.Length)
            Debug.LogWarning($"EchoSetup: the echo counts {palms.Length} palms but the padlock wants {code}.");

        // 2. Pulling the generator cord.
        Vector3 genSpot = Spot(generator.transform.position, Reach(generator.gameObject) + 0.45f, camp.position);
        Echo(root.transform, "Echo - Generator", model, controller, ghost, genSpot, generator.transform.position,
            EchoMemory.Kind.Generator, generator.transform, null, null, 7f);
        notes.Add("Generator echo placed.");

        // 3. Tuning the radio.
        Vector3 radioSpot = Spot(radio.transform.position, Reach(radio.gameObject) + 0.4f, camp.position + (camp.position - radio.transform.position));
        Echo(root.transform, "Echo - Radio", model, controller, ghost, radioSpot, radio.transform.position,
            EchoMemory.Kind.Radio, radio.transform, null, null, 7f);
        notes.Add("Radio echo placed.");

        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveScene(root.scene);
        AssetDatabase.SaveAssets();
        Debug.Log("EchoSetup: " + string.Join(" ", notes));
    }

    private static void Echo(Transform parent, string name, GameObject model, AnimatorController controller, Material ghost,
        Vector3 spot, Vector3 face, EchoMemory.Kind kind, Transform target, Transform[] palms, JournalPage note, float range)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
        go.name = name;
        go.transform.position = spot;
        Vector3 flat = face - spot;
        flat.y = 0f;
        if (flat.sqrMagnitude > 0.01f)
            go.transform.rotation = Quaternion.LookRotation(flat);

        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            r.sharedMaterials = Enumerable.Repeat(ghost, r.sharedMaterials.Length).ToArray();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(c);

        Animator animator = go.GetComponent<Animator>();
        if (animator == null)
            animator = go.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var echo = go.AddComponent<EchoMemory>();
        var so = new SerializedObject(echo);
        so.FindProperty("kind").enumValueIndex = (int)kind;
        so.FindProperty("target").objectReferenceValue = target;
        SerializedProperty list = so.FindProperty("palms");
        list.arraySize = palms != null ? palms.Length : 0;
        for (int i = 0; palms != null && i < palms.Length; i++)
            list.GetArrayElementAtIndex(i).objectReferenceValue = palms[i];
        so.FindProperty("afterReading").objectReferenceValue = note;
        so.FindProperty("triggerRange").floatValue = range;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // A clear patch of ground about `radius` from `centre`, as close as possible to the side
    // facing `prefer`.
    private static Vector3 Spot(Vector3 centre, float radius, Vector3 prefer)
    {
        Terrain terrain = Terrain.activeTerrain;
        Vector3 toward = prefer - centre;
        toward.y = 0f;
        var tries = new List<(Vector3 p, float score)>();
        for (int i = 0; i < 24; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward;
            foreach (float r in new[] { radius, radius + 0.4f, radius + 0.8f })
            {
                Vector3 p = centre + dir * r;
                p.y = terrain.SampleHeight(p) + terrain.transform.position.y;
                bool blocked = Physics.OverlapCapsule(p + Vector3.up * 0.35f, p + Vector3.up * 1.6f, 0.28f, ~0, QueryTriggerInteraction.Ignore)
                    .Any(c => !(c is TerrainCollider) && !(c is CharacterController));
                if (!blocked)
                {
                    tries.Add((p, Vector3.Angle(dir, toward) + r * 10f));
                    break;
                }
            }
        }
        if (tries.Count == 0)
        {
            Vector3 p = centre + toward.normalized * radius;
            p.y = terrain.SampleHeight(p) + terrain.transform.position.y;
            return p;
        }
        return tries.OrderBy(t => t.score).First().p;
    }

    private static float Reach(GameObject thing)
    {
        Renderer[] renderers = thing.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return 0.4f;
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers)
            b.Encapsulate(r.bounds);
        return Mathf.Max(b.extents.x, b.extents.z);
    }

    // The same palms the padlock code counts.
    private static Transform[] PalmsOverCamp(Vector3 camp, float radius)
    {
        GameObject trees = GameObject.Find("CoconutTrees");
        if (trees == null)
            return new Transform[0];
        return trees.transform.Cast<Transform>()
            .Where(t => new Vector2(t.position.x - camp.x, t.position.z - camp.z).magnitude <= radius)
            .ToArray();
    }

    private static int PadlockMiddle()
    {
        var crate = Object.FindFirstObjectByType<PadlockCrate>();
        if (crate == null)
            return -1;
        SerializedProperty code = new SerializedObject(crate).FindProperty("code");
        return code != null && code.arraySize > 1 ? code.GetArrayElementAtIndex(1).intValue : -1;
    }

    private static AnimatorController Controller()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        AnimationClip idle = AssetDatabase.LoadAllAssetsAtPath(IdlePath).OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));

        AnimatorControllerLayer[] layers = controller.layers;
        layers[0].iKPass = true;
        AnimatorStateMachine machine = layers[0].stateMachine;
        foreach (ChildAnimatorState s in machine.states.ToArray())
            machine.RemoveState(s.state);
        AnimatorState state = machine.AddState("Idle");
        state.motion = idle;
        machine.defaultState = state;
        controller.layers = layers;
        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static Material GhostMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (m == null)
        {
            m = new Material(Shader.Find("LastSignal/Ghost"));
            AssetDatabase.CreateAsset(m, MaterialPath);
        }
        m.shader = Shader.Find("LastSignal/Ghost");
        m.SetColor("_Color", new Color(0.55f, 0.85f, 1.1f));
        m.SetFloat("_Fade", 1f);
        m.SetFloat("_Body", 0.18f);
        EditorUtility.SetDirty(m);
        return m;
    }
}
