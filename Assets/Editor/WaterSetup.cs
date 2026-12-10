using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Turns the scene's Ocean into swimmable water.</summary>
public static class WaterSetup
{
    [MenuItem("Tools/Last Signal/Make Ocean Swimmable")]
    private static void MakeOceanSwimmable()
    {
        GameObject ocean = GameObject.Find("Ocean");
        if (ocean == null)
        {
            EditorUtility.DisplayDialog("Water", "No GameObject named Ocean in the open scene.", "OK");
            return;
        }

        if (ocean.GetComponent<WaterVolume>() == null)
            Undo.AddComponent<WaterVolume>(ocean);

        EditorSceneManager.MarkSceneDirty(ocean.scene);
        Selection.activeGameObject = ocean;
        Debug.Log($"Water: Ocean is swimmable. Surface at y = {ocean.transform.position.y:F2}.");
    }
}
