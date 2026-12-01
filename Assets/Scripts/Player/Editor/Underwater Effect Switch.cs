using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Spearfish > Underwater Effect > Use New / Use Old: switches which underwater look is active in the open scene.
/// The old UnderwaterEffect is never changed or removed, only turned off. Ctrl+Z undoes a switch. Nothing is saved automatically.
/// </summary>
public static class UnderwaterEffectSwitch
{
    [MenuItem("Spearfish/Underwater Effect/Use New (Realistic)")]
    public static void UseNew()
    {
        if (!CheckEditMode()) return;
        var old = Object.FindFirstObjectByType<UnderwaterEffect>(FindObjectsInactive.Include);
        var neu = Object.FindFirstObjectByType<UnderwaterEffectRealistic>(FindObjectsInactive.Include);

        if (neu == null)
        {
            if (old == null) { Fail("Couldn't find the existing UnderwaterEffect in the open scene to copy its settings from."); return; }
            neu = Undo.AddComponent<UnderwaterEffectRealistic>(old.gameObject);
            neu.playerCamera = old.playerCamera;
            neu.underwaterOverlay = old.underwaterOverlay;
            neu.water = old.water;
            neu.waterSurfaceY = old.waterSurfaceY;
            neu.waveSafetyMargin = old.waveSafetyMargin;
            neu.transitionSpeed = old.transitionSpeed;
        }

        if (old != null) { Undo.RecordObject(old, "Use new underwater effect"); old.enabled = false; EditorUtility.SetDirty(old); }
        Undo.RecordObject(neu, "Use new underwater effect");
        neu.enabled = true;
        EditorUtility.SetDirty(neu);
        Done("New (realistic) underwater effect is on. The old one is switched off, not deleted.");
    }

    [MenuItem("Spearfish/Underwater Effect/Use Old")]
    public static void UseOld()
    {
        if (!CheckEditMode()) return;
        var old = Object.FindFirstObjectByType<UnderwaterEffect>(FindObjectsInactive.Include);
        var neu = Object.FindFirstObjectByType<UnderwaterEffectRealistic>(FindObjectsInactive.Include);
        if (old == null) { Fail("Couldn't find the old UnderwaterEffect in the open scene."); return; }

        if (neu != null) { Undo.RecordObject(neu, "Use old underwater effect"); neu.enabled = false; EditorUtility.SetDirty(neu); }
        Undo.RecordObject(old, "Use old underwater effect");
        old.enabled = true;
        EditorUtility.SetDirty(old);
        Done("Old underwater effect is back on. The new one is switched off (its settings are kept).");
    }

    static bool CheckEditMode()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Fail("Exit Play mode first, then try again."); return false; }
        return true;
    }

    static void Done(string msg)
    {
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("UnderwaterEffectSwitch: " + msg);
        EditorUtility.DisplayDialog("Underwater effect", msg + "\n\nThe scene has unsaved changes. Press Ctrl+S to keep it.", "OK");
    }

    static void Fail(string msg)
    {
        Debug.LogError("UnderwaterEffectSwitch: " + msg);
        EditorUtility.DisplayDialog("Underwater effect", msg, "OK");
    }
}
