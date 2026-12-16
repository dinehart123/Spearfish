using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Small helpers that build the menu's UI (Unity UI: Canvas, Button, Slider...) from code, in one consistent style:
/// dark panels, white text, gold highlights. Used by GameMenu; nothing here needs a prefab or a scene object.
/// </summary>
public static class MenuUI
{
    public static readonly Color Gold = new Color(1f, 0.85f, 0.35f, 1f);
    public static readonly Color Panel = new Color(0.03f, 0.06f, 0.09f, 0.88f);
    public static readonly Color ButtonIdle = new Color(1f, 1f, 1f, 0.10f);
    public static readonly Color ButtonHover = new Color(1f, 0.85f, 0.35f, 0.30f);
    public static readonly Color Dim = new Color(0f, 0.02f, 0.04f, 0.55f);

    static Font font;
    public static Font Font => font != null ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

    public static RectTransform Rect(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    /// <summary>Anchors a rect: anchorMin/Max as shares of the parent, then an offset box in pixels.</summary>
    public static RectTransform Place(RectTransform r, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        r.anchorMin = anchorMin; r.anchorMax = anchorMax; r.offsetMin = offsetMin; r.offsetMax = offsetMax;
        return r;
    }

    public static RectTransform Fill(RectTransform r) => Place(r, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

    /// <summary>A rect of a fixed size, centred on a point given as a share of the parent.</summary>
    public static RectTransform Centre(RectTransform r, Vector2 at, Vector2 size)
    {
        r.anchorMin = r.anchorMax = at; r.pivot = new Vector2(0.5f, 0.5f);
        r.sizeDelta = size; r.anchoredPosition = Vector2.zero;
        return r;
    }

    public static Image Image(Transform parent, string name, Color c)
    {
        var r = Rect(parent, name);
        var img = r.gameObject.AddComponent<Image>();
        img.color = c;
        return img;
    }

    public static Text Text(Transform parent, string text, int size, TextAnchor align, Color c, FontStyle style = FontStyle.Normal)
    {
        var r = Rect(parent, "Text");
        var t = r.gameObject.AddComponent<Text>();
        t.font = Font; t.text = text; t.fontSize = size; t.alignment = align; t.color = c; t.fontStyle = style;
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    public static Button Button(Transform parent, string label, int size, UnityAction onClick, out Text text)
    {
        var img = Image(parent, label + " Button", ButtonIdle);
        var b = img.gameObject.AddComponent<Button>();
        var colors = b.colors;
        // These multiply the faint white button colour: hovering turns it gold and more solid.
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.85f, 0.35f, 3f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color(1f, 0.85f, 0.35f, 5f);
        colors.colorMultiplier = 1f;
        b.colors = colors;
        b.targetGraphic = img;
        if (onClick != null) b.onClick.AddListener(onClick);
        text = Text(img.transform, label, size, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
        Fill(text.rectTransform);
        return b;
    }

    public static Button Button(Transform parent, string label, int size, UnityAction onClick) => Button(parent, label, size, onClick, out _);

    /// <summary>A horizontal slider (background, gold fill, white handle).</summary>
    public static Slider Slider(Transform parent, float min, float max, float value, UnityAction<float> onChange)
    {
        var root = Rect(parent, "Slider");
        var s = root.gameObject.AddComponent<Slider>();

        var bg = Image(root, "Background", new Color(1f, 1f, 1f, 0.15f));
        Place(bg.rectTransform, new Vector2(0f, 0.35f), new Vector2(1f, 0.65f), Vector2.zero, Vector2.zero);

        var fillArea = Place(Rect(root, "Fill Area"), new Vector2(0f, 0.35f), new Vector2(1f, 0.65f), new Vector2(0f, 0f), new Vector2(0f, 0f));
        var fill = Image(fillArea, "Fill", Gold);
        Fill(fill.rectTransform);

        var handleArea = Place(Rect(root, "Handle Slide Area"), Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, 0f));
        var handle = Image(handleArea, "Handle", Color.white);
        handle.rectTransform.sizeDelta = new Vector2(16f, 0f);

        s.fillRect = fill.rectTransform;
        s.handleRect = handle.rectTransform;
        s.targetGraphic = handle;
        s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
        s.minValue = min; s.maxValue = max; s.value = value;
        if (onChange != null) s.onValueChanged.AddListener(onChange);
        return s;
    }

    /// <summary>One settings line: a label on the left, and a box on the right to put the control in.</summary>
    public static RectTransform Row(Transform parent, string label, float y, float height, out RectTransform control)
    {
        var row = Rect(parent, label + " Row");
        Place(row, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(30f, -y - height), new Vector2(-30f, -y));
        var t = Text(row, label, 24, TextAnchor.MiddleLeft, Color.white);
        Place(t.rectTransform, Vector2.zero, new Vector2(0.45f, 1f), Vector2.zero, Vector2.zero);
        control = Place(Rect(row, "Control"), new Vector2(0.47f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
        return row;
    }

    /// <summary>A value with ‹ and › buttons to step through a list of choices.</summary>
    public static Text Cycler(Transform parent, Func<string> current, Action<int> step)
    {
        var prev = Button(parent, "<", 26, () => step(-1));
        Place((RectTransform)prev.transform, new Vector2(0f, 0.1f), new Vector2(0f, 0.9f), Vector2.zero, new Vector2(48f, 0f));
        var next = Button(parent, ">", 26, () => step(1));
        Place((RectTransform)next.transform, new Vector2(1f, 0.1f), new Vector2(1f, 0.9f), new Vector2(-48f, 0f), Vector2.zero);
        var t = Text(parent, current(), 24, TextAnchor.MiddleCenter, Gold, FontStyle.Bold);
        Place(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(56f, 0f), new Vector2(-56f, 0f));
        return t;
    }
}
