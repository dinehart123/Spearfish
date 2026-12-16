using UnityEditor;

/// <summary>
/// Spearfish > Menu > Skip Title Screen In Editor: when ticked, pressing Play in the editor goes straight into the game
/// (handy while testing). Only affects your own editor; built games always show the title screen.
/// </summary>
public static class MenuOptions
{
    const string Item = "Spearfish/Menu/Skip Title Screen In Editor";

    [MenuItem(Item)]
    static void Toggle()
    {
        bool on = !EditorPrefs.GetBool(GameMenu.SkipTitlePref, false);
        EditorPrefs.SetBool(GameMenu.SkipTitlePref, on);
        Menu.SetChecked(Item, on);
    }

    [MenuItem(Item, true)]
    static bool Validate()
    {
        Menu.SetChecked(Item, EditorPrefs.GetBool(GameMenu.SkipTitlePref, false));
        return true;
    }
}
