using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// On-screen catch info: a short pop-up for each catch (and other messages, like a sale), and a panel in the bottom-left
/// corner with your belt slots, the weight against your carry capacity, what it's all worth and your money.
/// [Tab] opens the belt list: [Up]/[Down] to pick a fish, [X] to drop it (frees a slot and sheds its weight).
/// Uses the same dark-box style as the weapon prompts. Added to the player automatically by the FishBag.
/// </summary>
public class CatchHud : MonoBehaviour
{
    [Tooltip("Show the corner panel even when you carry nothing")]
    public bool alwaysShowPanel = true;
    [Tooltip("Seconds a pop-up stays on screen")]
    public float popupTime = 3f;

    FishBag bag;
    PlayerWallet wallet;
    readonly List<(string text, float time)> popups = new List<(string, float)>();
    bool listOpen;
    int selected;

    public bool ListOpen => listOpen;

    void Awake()
    {
        bag = GetComponent<FishBag>();
        wallet = GetComponent<PlayerWallet>();
    }

    void OnEnable()
    {
        if (bag == null) return;
        bag.CatchAdded += OnCatch;
        bag.Message += Popup;
        bag.Sold += OnSold;
    }

    void OnDisable()
    {
        if (bag == null) return;
        bag.CatchAdded -= OnCatch;
        bag.Message -= Popup;
        bag.Sold -= OnSold;
    }

    void OnCatch(FishBag.Catch c) => Popup((c.towed ? "Towing: " : "Caught: ") + c.species + "   " + Kg(c.kg) + "   $" + c.value);

    static string Kg(float kg) => kg < 1f ? (kg * 1000f).ToString("0") + " g" : kg.ToString("0.0") + " kg";

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null || bag == null || GameMenu.IsOpen) return;
        if (kb.tabKey.wasPressedThisFrame) { listOpen = !listOpen; selected = 0; }
        if (!listOpen) return;

        int n = bag.Catches.Count;
        if (n == 0) { selected = 0; return; }
        if (kb.downArrowKey.wasPressedThisFrame) selected = (selected + 1) % n;
        if (kb.upArrowKey.wasPressedThisFrame) selected = (selected - 1 + n) % n;
        selected = Mathf.Clamp(selected, 0, n - 1);
        if (kb.xKey.wasPressedThisFrame) bag.Drop(bag.Catches[selected]);
    }

    void OnSold(int n, int money) => Popup("Sold " + n + " fish for $" + money);

    public void Popup(string text)
    {
        popups.Add((text, Time.time));
        if (popups.Count > 3) popups.RemoveAt(0);
    }

    void OnGUI()
    {
        if (bag == null || GameMenu.IsOpen) return;
        if (wallet == null) wallet = GetComponent<PlayerWallet>();

        // Pop-ups, newest at the bottom, fading out.
        popups.RemoveAll(p => Time.time - p.time > popupTime);
        for (int i = 0; GameSettings.ShowCatchPopups && i < popups.Count; i++)
        {
            float age = Time.time - popups[i].time;
            float alpha = Mathf.Clamp01((popupTime - age) / 0.6f);
            Box(popups[i].text, new Vector2(0.5f, 0.16f + i * 0.045f), 0.026f, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, alpha), alpha);
        }

        if (listOpen) DrawList();
        if (!GameSettings.ShowCatchPanel || (!alwaysShowPanel && bag.Count == 0)) return;

        // Corner panel.
        float cap = Mathf.Max(0.01f, bag.carryCapacity);
        float load = bag.CarriedKg / cap;
        Color barCol = load > 1f ? new Color(1f, 0.3f, 0.25f) : load > 0.75f ? new Color(1f, 0.65f, 0.2f) : new Color(0.4f, 0.9f, 0.5f);
        int belt = bag.Count - (bag.IsTowing ? 1 : 0);

        float x = 0.02f, y = 0.80f;
        string beltName = bag.Belt != null ? bag.Belt.name : "Belt";
        string line1 = beltName + ": " + belt + " / " + bag.BeltSlots + (bag.IsTowing ? "  + towing " + bag.Towed.species : "") + "      Worth: $" + bag.TotalValue;
        var r1 = Box(line1, new Vector2(x, y), 0.022f, TextAnchor.MiddleLeft, bag.BeltFull ? new Color(1f, 0.65f, 0.2f) : Color.white, 1f, true);
        string line2 = "Weight: " + bag.CarriedKg.ToString("0.0") + " / " + cap.ToString("0") + " kg" + (load > 1f ? "   OVERLOADED" : "");
        var r2 = Box(line2, new Vector2(x, y + 0.045f), 0.022f, TextAnchor.MiddleLeft, barCol, 1f, true);

        // Weight bar under the text.
        var bar = new Rect(r2.x, r2.yMax + 2f, Mathf.Max(r1.width, r2.width), 6f);
        var old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.45f); GUI.DrawTexture(bar, Texture2D.whiteTexture);
        GUI.color = barCol; GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(load), bar.height), Texture2D.whiteTexture);
        GUI.color = old;

        if (wallet != null)
            Box("$" + wallet.Money, new Vector2(x, y - 0.05f), 0.026f, TextAnchor.MiddleLeft, new Color(1f, 0.88f, 0.35f), 1f, true);
        if (!listOpen) Box("[Tab] Belt", new Vector2(x, y + 0.105f), 0.016f, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.7f), 0.7f, true);
    }

    // The belt list, top left: one line per fish, the selected one highlighted.
    void DrawList()
    {
        float x = 0.02f, y = 0.22f, step = 0.038f;
        Box("BELT  (" + bag.BeltUsed + " / " + bag.BeltSlots + ")      [Up/Down] pick   [X] drop   [Tab] close", new Vector2(x, y), 0.02f, TextAnchor.MiddleLeft, Color.white, 1f, true);
        var list = bag.Catches;
        if (list.Count == 0) { Box("Nothing on your belt yet.", new Vector2(x, y + step), 0.02f, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.7f), 1f, true); return; }
        for (int i = 0; i < list.Count; i++)
        {
            var c = list[i];
            bool sel = i == selected;
            string line = (sel ? "> " : "   ") + (c.towed ? "[rope] " : "") + c.species + "   " + Kg(c.kg) + "   $" + c.value;
            Box(line, new Vector2(x, y + step * (i + 1)), 0.02f, TextAnchor.MiddleLeft, sel ? new Color(1f, 0.88f, 0.35f) : Color.white, sel ? 1.4f : 1f, true);
        }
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
