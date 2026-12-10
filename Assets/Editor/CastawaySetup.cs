using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools/Last Signal/Set Up Castaway: makes the realistic castaway (built with MakeHuman/MPFB,
/// CC0 assets) the player's body. Imports it as a humanoid, builds its URP materials and swaps
/// it in for the prototype model under the Player, keeping the animator controller. Safe to run
/// again. The Sunil echoes keep the old model: he is someone else.
/// </summary>
public static class CastawaySetup
{
    private const string Folder = "Assets/Character/Castaway";
    private const string ModelPath = Folder + "/castaway.fbx";
    private const string TexFolder = Folder + "/Textures";
    private const string MatFolder = Folder + "/Materials";

    [MenuItem("Tools/Last Signal/Set Up Castaway")]
    public static void Run()
    {
        ImportSettings();
        Dictionary<string, Material> mats = BuildMaterials();
        string swapped = Swap(mats);
        // Edits made in code don't mark the scene as changed, and SaveOpenScenes skips unchanged scenes.
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveOpenScenes();
        Debug.Log($"CastawaySetup: {swapped}, scene saved {saved}");
    }

    // ---------- Import ----------

    private static void ImportSettings()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            bool normal = path.Contains("_NRM") || path.Contains("_norm");
            bool alpha = path.Contains("eyebrow") || path.Contains("eyelash") || path.Contains("short02");
            bool changed = false;
            if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; changed = true; }
            if (alpha && !ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
            if (ti.maxTextureSize != 2048) { ti.maxTextureSize = 2048; changed = true; }
            if (changed)
                ti.SaveAndReimport();
        }

        var mi = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        bool dirty = false;
        if (mi.animationType != ModelImporterAnimationType.Human) { mi.animationType = ModelImporterAnimationType.Human; dirty = true; }
        if (mi.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel) { mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; dirty = true; }
        if (mi.importAnimation) { mi.importAnimation = false; dirty = true; }
        if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
        if (mi.importBlendShapes) { mi.importBlendShapes = false; dirty = true; }
        if (dirty)
            mi.SaveAndReimport();

        Avatar avatar = AssetDatabase.LoadAssetAtPath<Avatar>(ModelPath);
        Debug.Log($"CastawaySetup: avatar {(avatar != null ? avatar.name : "none")}, valid {avatar != null && avatar.isValid}, human {avatar != null && avatar.isHuman}");
    }

    // ---------- Materials ----------

    private static Dictionary<string, Material> BuildMaterials()
    {
        if (!AssetDatabase.IsValidFolder(MatFolder))
            AssetDatabase.CreateFolder(Folder, "Materials");

        var mats = new Dictionary<string, Material>
        {
            // A sun-dark Sri Lankan fisherman.
            ["body"] = Make("Castaway_Skin", "body__skin_male_african_middleage.png", "body__skin_male_african_middleage_NRM.png",
                new Color(1.08f, 1.0f, 0.94f), 0.38f),
            // A faded, salt-bleached blue polo.
            ["namuhekam_male_polo_shirt"] = Make("Castaway_Shirt", "namuhekam_male_polo_shirt__Polo_Base_Color.png", null,
                new Color(0.55f, 0.68f, 0.82f), 0.12f),
            ["cortu_cargo_pants"] = Make("Castaway_Trousers", "cortu_cargo_pants__cargo_pants_diff.png", "cortu_cargo_pants__cargo_pants_norm.png",
                new Color(0.92f, 0.86f, 0.74f), 0.1f),
            ["short02"] = Make("Castaway_Hair", "short02__short02_diffuse.png", null,
                new Color(0.16f, 0.13f, 0.11f), 0.3f, alphaClip: 0.4f),
            ["eyebrow001"] = Make("Castaway_Eyebrows", "eyebrow001__eyebrow001.png", null,
                new Color(0.2f, 0.16f, 0.13f), 0.1f, alphaClip: 0.35f),
            ["eyelashes01"] = Make("Castaway_Eyelashes", "eyelashes01__eyelashes01.png", null,
                new Color(0.1f, 0.08f, 0.07f), 0.1f, alphaClip: 0.4f),
            ["low-poly"] = Make("Castaway_Eyes", "low-poly__brown_eye.png", null, new Color(0.78f, 0.8f, 0.84f), 0.85f), // Cools the reddish iris to dark brown.
        };
        AssetDatabase.SaveAssets();
        return mats;
    }

    private static Material Make(string name, string baseMap, string normalMap, Color tint, float smoothness, float alphaClip = -1f)
    {
        string path = $"{MatFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexFolder}/{baseMap}"));
        mat.SetColor("_BaseColor", tint);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", 0f);
        if (normalMap != null)
        {
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexFolder}/{normalMap}"));
            mat.SetFloat("_BumpScale", 1f);
            mat.EnableKeyword("_NORMALMAP");
        }
        else
        {
            mat.SetTexture("_BumpMap", null);
            mat.DisableKeyword("_NORMALMAP");
        }

        bool clip = alphaClip >= 0f;
        mat.SetFloat("_AlphaClip", clip ? 1f : 0f);
        mat.SetFloat("_Cutoff", clip ? alphaClip : 0.5f);
        if (clip) mat.EnableKeyword("_ALPHATEST_ON"); else mat.DisableKeyword("_ALPHATEST_ON");
        // Hair and lash cards are single planes, seen from both sides.
        mat.SetFloat("_Cull", clip ? 0f : 2f);
        mat.renderQueue = clip ? (int)UnityEngine.Rendering.RenderQueue.AlphaTest : -1;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ---------- Swap ----------

    private static string Swap(Dictionary<string, Material> mats)
    {
        var player = Object.FindAnyObjectByType<ThirdPersonController>();
        if (player == null)
            return "no player in the open scene";

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        Avatar avatar = AssetDatabase.LoadAssetAtPath<Avatar>(ModelPath);

        // The model currently under the player (the prototype, or the castaway from an earlier run).
        Animator old = null;
        foreach (Transform child in player.transform)
            if (child.TryGetComponent(out Animator a)) { old = a; break; }

        GameObject model;
        if (old != null && PrefabUtility.GetCorrespondingObjectFromSource(old.gameObject) == prefab)
            model = old.gameObject; // Already swapped: refresh it.
        else
        {
            model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, player.transform);
            model.name = "Castaway";
            if (old != null)
            {
                model.transform.localPosition = old.transform.localPosition;
                model.transform.localRotation = old.transform.localRotation;
            }
        }

        var anim = model.GetComponent<Animator>();
        if (anim == null)
            anim = model.AddComponent<Animator>();
        if (old != null && old != anim)
        {
            anim.runtimeAnimatorController = old.runtimeAnimatorController;
            anim.applyRootMotion = old.applyRootMotion;
            anim.cullingMode = old.cullingMode;
            anim.updateMode = old.updateMode;
        }
        anim.avatar = avatar;

        int assigned = 0;
        foreach (SkinnedMeshRenderer smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            string part = smr.name.Contains(".") ? smr.name.Substring(smr.name.IndexOf('.') + 1) : smr.name;
            if (mats.TryGetValue(part, out Material m))
            {
                smr.sharedMaterial = m;
                assigned++;
            }
            else
                Debug.LogWarning($"CastawaySetup: no material for {smr.name}");
            smr.updateWhenOffscreen = false;
        }

        // Point the animation driver at the new Animator.
        foreach (var driver in player.GetComponentsInChildren<ThirdPersonAnimation>(true))
        {
            var so = new SerializedObject(driver);
            so.FindProperty("animator").objectReferenceValue = anim;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        string oldName = "none";
        if (old != null && old != anim)
        {
            oldName = old.name;
            Object.DestroyImmediate(old.gameObject);
        }

        Renderer[] rs = model.GetComponentsInChildren<Renderer>();
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return $"player body is now {model.name} ({assigned} materials, replaced {oldName}), height {b.size.y:0.00} m, " +
               $"avatar valid {avatar != null && avatar.isValid}";
    }
}
