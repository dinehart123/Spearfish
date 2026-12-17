using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// On-screen catch info. Nothing is shown by default, to keep the game realistic:
///   - a short pop-up for each catch (species only) and other messages,
///   - [Tab] opens the inventory: your belt slots (filled and empty) and the weight against your carry capacity.
///     [Up]/[Down] to pick a fish, [X] to drop it (frees a slot and sheds its weight). No prices are shown here.
/// Money and what your fish are worth are only shown at the marketplace (BoatDock).
/// Uses the same dark-box style as the weapon prompts. Added to the player automatically by the FishBag.
/// </summary>
public class CatchHud : MonoBehaviour
{
    [Tooltip("Seconds a pop-up stays on screen")]
    public float popupTime = 3f;

    FishBag bag;
    BoatDock dock;
    PlayerGear gear;
    PlayerSkills skills;
    readonly List<(string text, float time)> popups = new List<(string, float)>();
    bool listOpen;
    int selected;

    public bool ListOpen => listOpen;

    void Awake()
    {
        bag = GetComponent<FishBag>();
        dock = GetComponent<BoatDock>();
    }

    void OnEnable()
    {
        if (bag == null) return;
        bag.CatchAdded += OnCatch;
        bag.Message += Popup;
    }

    void OnDisable()
    {
        if (bag == null) return;
        bag.CatchAdded -= OnCatch;
        bag.Message -= Popup;
    }

    // Species only: no weight and no price on the pop-up.
    void OnCatch(FishBag.Catch c) => Popup((c.towed ? "Towing: " : "Caught: ") + c.species);

    public static string Kg(float kg) => kg < 1f ? (kg * 1000f).ToString("0") + " g" : kg.ToString("0.0") + " kg";

    bool MarketOpen()
    {
        if (dock == null) dock = GetComponent<BoatDock>();
        return dock != null && dock.MarketplaceOpen;
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null || bag == null || GameMenu.IsOpen) return;
        if (MarketOpen()) { listOpen = false; return; }   // the marketplace has its own screen
        if (kb.tabKey.wasPressedThisFrame && GameSettings.ShowCatchPanel) { listOpen = !listOpen; selected = 0; }
        if (!listOpen) return;

        int n = bag.Catches.Count;
        if (n == 0) { selected = 0; return; }
        if (kb.downArrowKey.wasPressedThisFrame) selected = (selected + 1) % n;
        if (kb.upArrowKey.wasPressedThisFrame) selected = (selected - 1 + n) % n;
        selected = Mathf.Clamp(selected, 0, n - 1);
        if (kb.xKey.wasPressedThisFrame) bag.Drop(bag.Catches[selected]);
        if (kb.fKey.wasPressedThisFrame)
        {
            if (skills == null) skills = GetComponent<PlayerSkills>();
            if (skills != null) skills.Eat(bag.Catches[selected]);
        }
    }

    public void Popup(string text)
    {
        if (MarketOpen()) return;   // the marketplace shows its own messages
        popups.Add((text, Time.time));
        if (popups.Count > 3) popups.RemoveAt(0);
    }

    void OnGUI()
    {
        if (bag == null || GameMenu.IsOpen || Marketplace.IsOpen) return;

        // Pop-ups, newest at the bottom, fading out.
        popups.RemoveAll(p => Time.time - p.time > popupTime);
        for (int i = 0; GameSettings.ShowCatchPopups && i < popups.Count; i++)
        {
            float age = Time.time - popups[i].time;
            float alpha = Mathf.Clamp01((popupTime - age) / 0.6f);
            Box(popups[i].text, new Vector2(0.5f, 0.16f + i * 0.045f), 0.026f, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, alpha), alpha);
        }

        if (listOpen) DrawInventory();
    }

    // The inventory, top left: one line per belt slot (the selected fish highlighted), then the weight.
    void DrawInventory()
    {
        float x = 0.02f, y = 0.22f, step = 0.038f;
        Box("BELT  (" + bag.BeltUsed + " / " + bag.BeltSlots + ")      [Up/Down] pick   [X] drop   [F] eat   [Tab] close", new Vector2(x, y), 0.02f, TextAnchor.MiddleLeft, Color.white, 1f, true);
        var list = bag.Catches;
        int row = 1;
        for (int i = 0; i < list.Count; i++, row++)
        {
            var c = list[i];
            bool sel = i == selected;
            string line = (sel ? "> " : "   ") + (c.towed ? "[rope] " : "") + c.species + (c.cooked ? " (cooked)" : "") + "   " + Kg(c.kg);
            Box(line, new Vector2(x, y + step * row), 0.02f, TextAnchor.MiddleLeft, sel ? new Color(1f, 0.88f, 0.35f) : Color.white, sel ? 1.4f : 1f, true);
        }
        for (int e = bag.BeltUsed; e < bag.BeltSlots; e++, row++)
            Box("   empty", new Vector2(x, y + step * row), 0.02f, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.45f), 0.7f, true);

        // Weight (fish and gear) against your carry capacity.
        var stats = PlayerStats.Instance;
        float carried = stats != null ? stats.TotalKg : bag.CarriedKg;
        float cap = stats != null ? stats.CarryCapacity : Mathf.Max(0.01f, bag.carryCapacity);
        float load = carried / cap;
        Color barCol = load > 1f ? new Color(1f, 0.3f, 0.25f) : load > 0.75f ? new Color(1f, 0.65f, 0.2f) : new Color(0.4f, 0.9f, 0.5f);
        string weight = "Weight: " + carried.ToString("0.0") + " / " + cap.ToString("0") + " kg" + (load > 1f ? "   OVERLOADED" : "");
        var r = Box(weight, new Vector2(x, y + step * (row + 0.4f)), 0.02f, TextAnchor.MiddleLeft, barCol, 1f, true);
        var bar = new Rect(r.x, r.yMax + 2f, r.width, 6f);
        var old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.45f); GUI.DrawTexture(bar, Texture2D.whiteTexture);
        GUI.color = barCol; GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(load), bar.height), Texture2D.whiteTexture);
        GUI.color = old;

        // Your air, and the weights if you are wearing them.
        float below = bar.yMax + 8f;
        if (stats != null)
        {
            float air = stats.OxygenFraction;
            Color airCol = air < 0.25f ? new Color(1f, 0.3f, 0.25f) : air < 0.5f ? new Color(1f, 0.65f, 0.2f) : new Color(0.55f, 0.85f, 1f);
            var ra = Box("Air: " + Mathf.RoundToInt(air * 100f) + "%", new Vector2(x, below / Screen.height), 0.02f, TextAnchor.MiddleLeft, airCol, 1f, true);
            below = ra.yMax + 4f;
        }
        if (gear == null) gear = GetComponent<PlayerGear>();
        if (gear != null && gear.WeightsEquipped)
            Box("[G] drop your diving weights", new Vector2(x, below / Screen.height), 0.017f, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.7f), 0.7f, true);
    }

    /// <summary>Width (pixels) of the box that Box() draws for this text.</summary>
    public static float Width(string text, float size)
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(Screen.height * size), fontStyle = FontStyle.Bold, richText = true };
        return style.CalcSize(new GUIContent(text)).x + 28f;
    }

    /// <summary>A label on a dark box. 'at' is the box centre (x) / top (y) as a share of the screen; left = 'at.x' is the left edge.</summary>
    public static Rect Box(string text, Vector2 at, float size, TextAnchor align, Color col, float alpha = 1f, bool leftEdge = false)
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(Screen.height * size), alignment = align, fontStyle = FontStyle.Bold, richText = true };
        var sz = style.CalcSize(new GUIContent(text));
        float x = leftEdge ? Screen.width * at.x : Screen.width * at.x - sz.x * 0.5f - 14f;
        var r = new Rect(x, Screen.height * at.y, sz.x + 28f, sz.y + 10f);
        var old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.45f * alpha); GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = col; GUI.Label(r, text, style);
        GUI.color = old;
        return r;
    }
}
