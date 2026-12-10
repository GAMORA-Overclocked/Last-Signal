using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Adds the menu screens (title, pause) to the open level.</summary>
public static class UISetup
{
    [MenuItem("Tools/Last Signal/Set Up Menus")]
    private static void SetUpMenus()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("UISetup: stop Play mode first.");
            return;
        }

        GameObject root = GameObject.Find("UI");
        if (root == null)
        {
            root = new GameObject("UI");
            Undo.RegisterCreatedObjectUndo(root, "Create UI");
        }

        // Rebuilt each time so the components pick up the current default settings.
        Rebuild<TitleScreen>(root.transform, "Title Screen");
        Rebuild<PauseMenu>(root.transform, "Pause Menu");

        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveScene(root.scene);
        Debug.Log("UISetup: menus ready in " + root.scene.name);
    }

    private static void Rebuild<T>(Transform parent, string name) where T : Component
    {
        T existing = Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);
        if (existing != null)
            Undo.DestroyObjectImmediate(existing.gameObject);

        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        go.transform.SetParent(parent, false);
        go.AddComponent<T>();
    }
}
