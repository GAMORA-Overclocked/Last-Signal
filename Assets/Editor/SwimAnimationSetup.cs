using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Imports the Mixamo swim clips as Humanoid and adds a Swim state to the player's Animator:
/// treading water when still, swimming strokes when moving. Safe to run again.
/// </summary>
public static class SwimAnimationSetup
{
    private const string Folder = "Assets/Animations";
    private const string TreadPath = Folder + "/Treading Water.fbx";
    private const string SwimPath = Folder + "/Swimming.fbx";
    private const string ControllerPath = Folder + "/PlayerAnimator.controller";

    private const string SwimmingParameter = "Swimming";
    private const string BlendParameter = "BlendSpeed";
    private const string StateName = "Swim";

    // BlendSpeed at which the swim stroke fully replaces treading water. Matches the controller's swimSpeed.
    private const float StrokeSpeed = 2f;
    private const float TransitionTime = 0.3f;

    [MenuItem("Tools/Last Signal/Set Up Swim Animations")]
    public static void SetUp()
    {
        AnimationClip tread = ImportClip(TreadPath, "Treading Water");
        AnimationClip swim = ImportClip(SwimPath, "Swimming");
        if (tread == null || swim == null)
        {
            EditorUtility.DisplayDialog("Swim Animations", $"Put Treading Water.fbx and Swimming.fbx in {Folder} first.", "OK");
            return;
        }

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (!controller.parameters.Any(p => p.name == SwimmingParameter))
            controller.AddParameter(SwimmingParameter, AnimatorControllerParameterType.Bool);

        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState locomotion = machine.defaultState;

        // Rebuild from scratch on every run.
        foreach (ChildAnimatorState child in machine.states.Where(s => s.state.name == StateName).ToArray())
            machine.RemoveState(child.state);

        var tree = new BlendTree
        {
            name = StateName,
            blendType = BlendTreeType.Simple1D,
            blendParameter = BlendParameter,
            useAutomaticThresholds = false,
            hideFlags = HideFlags.HideInHierarchy,
        };
        AssetDatabase.AddObjectToAsset(tree, controller);
        tree.AddChild(tread, 0f);
        tree.AddChild(swim, StrokeSpeed);

        AnimatorState state = machine.AddState(StateName, new Vector3(300f, -120f, 0f));
        state.motion = tree;

        AnimatorStateTransition enter = machine.AddAnyStateTransition(state);
        enter.AddCondition(AnimatorConditionMode.If, 0f, SwimmingParameter);
        enter.hasExitTime = false;
        enter.duration = TransitionTime;
        enter.canTransitionToSelf = false;

        AnimatorStateTransition leave = state.AddTransition(locomotion);
        leave.AddCondition(AnimatorConditionMode.IfNot, 0f, SwimmingParameter);
        leave.hasExitTime = false;
        leave.duration = TransitionTime;

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("Swim Animations: added the Swim state to PlayerAnimator.");
    }

    private static AnimationClip ImportClip(string path, string clipName)
    {
        if (!(AssetImporter.GetAtPath(path) is ModelImporter importer))
            return null;

        importer.animationType = ModelImporterAnimationType.Human;

        // The clips are downloaded with skin, so the file's own T-pose builds a correct avatar.
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        // Clear any bone mapping left from an earlier import so Unity maps the bones again.
        HumanDescription description = importer.humanDescription;
        description.human = new HumanBone[0];
        description.skeleton = new SkeletonBone[0];
        importer.humanDescription = description;
        importer.importAnimation = true;
        importer.materialImportMode = ModelImporterMaterialImportMode.None; // Only the motion is used.

        // The character controller owns position and rotation, so bake the root into the pose.
        ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
        foreach (ModelImporterClipAnimation clip in clips)
        {
            clip.name = clipName;
            clip.loopTime = true;
            clip.lockRootRotation = true;
            clip.keepOriginalOrientation = true;
            clip.lockRootHeightY = true;
            clip.keepOriginalPositionY = true;
            clip.lockRootPositionXZ = true;
            clip.keepOriginalPositionXZ = true;
        }

        importer.clipAnimations = clips;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
    }
}
