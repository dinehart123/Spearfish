using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// The marketplace screen, opened with [E] at the steering wheel (or the engine on the wooden boats) by BoatDock.
/// The game freezes behind it, the cursor is free and mouse look, movement and weapons are off until you close it
/// (Close button, [E] or [Esc]). Three tabs:
///   Sell Fish  - what every fish on your belt is worth; Sell all.
///   Equipment  - everything you can buy (PlayerGear's items, belts, the boat beacon), with a readout of your stats on the right.
///   Skills     - the skill tree: you earn a skill token with every level (levels come from eating fish).
/// Your money is only ever shown here. Built from code with the same style as the menus (MenuUI); nothing to set up in the scene.
/// </summary>
public class Marketplace : MonoBehaviour
{
    public static Marketplace Instance { get; private set; }
    /// <summary>True while the screen is showing (the game is frozen).</summary>
    public static bool IsOpen { get; private set; }
    /// <summary>The frame the screen last closed on: lets [E] close it without BoatDock opening it again right away.</summary>
    public static int ClosedFrame { get; private set; } = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; IsOpen = false; ClosedFrame = -1; }

    /// <summary>tab: 0 Sell Fish, 1 Equipment, 2 Skills (the marketplace at the wheel); 3 Refrigerate, 4 Cooking (the cooler screen, a separate screen with only those two tabs).</summary>
    public static void Open(GameObject player, int tab = 0)
    {
        if (IsOpen || player == null) return;
        if (Instance == null) Instance = new GameObject("Marketplace").AddComponent<Marketplace>();
        Instance.startTab = tab;
        Instance.Show(player);
    }

    public static void Close()
    {
        if (IsOpen && Instance != null) Instance.Hide();
    }

    static readonly string[] TabNames = { "Sell Fish", "Equipment", "Skills", "Refrigerate", "Cooking" };
    static readonly PlayerGear.Slot[] SlotOrder =
    {
        PlayerGear.Slot.Face, PlayerGear.Slot.Suit, PlayerGear.Slot.Fins, PlayerGear.Slot.Weights,
        PlayerGear.Slot.Tank, PlayerGear.Slot.Cooling, PlayerGear.Slot.Kitchen, PlayerGear.Slot.Weapon, PlayerGear.Slot.Ammo
    };
    static string SlotTitle(PlayerGear.Slot s)
    {
        switch (s)
        {
            case PlayerGear.Slot.Face: return "FACE";
            case PlayerGear.Slot.Light: return "LIGHT";
            case PlayerGear.Slot.Suit: return "WETSUITS";
            case PlayerGear.Slot.Fins: return "FINS";
            case PlayerGear.Slot.Weights: return "WEIGHTS";
            case PlayerGear.Slot.Tank: return "SCUBA TANKS";
            case PlayerGear.Slot.Cooling: return "COOLING (boat cooler)";
            case PlayerGear.Slot.Kitchen: return "KITCHEN (more experience from eating)";
            case PlayerGear.Slot.Weapon: return "WEAPONS";
            default: return "SPEARGUN AMMO";
        }
    }

    // the player
    GameObject player;
    PlayerMovement movement; PlayerLook look; WeaponAttacks attacks; WeaponHolder holder;
    FishBag bag; PlayerWallet wallet; PlayerGear gear; PlayerStats stats; BoatWaypoint waypoint;
    PlayerSkills skills; BoatPing ping; BoatManager boats; BoatFuel fuel; BoatCooler cooler;
    int startTab;
    bool movementWas, lookWas, attacksWas, holderWas;
    int openedFrame;

    // the screen
    GameObject root;
    Text moneyText, statusText, statsText, sellTotal, tipText;
    Button sellAllButton, expressButton;
    Text expressLabel, expressInfo;
    readonly List<GameObject> pages = new List<GameObject>();
    readonly List<Text> tabLabels = new List<Text>();
    RectTransform sellContent, gearContent, skillContent, coolerContent, cookContent;
    Text coolerInfo, titleText;
    readonly List<RectTransform> tabRects = new List<RectTransform>();
    Text skillInfo, skillStats;
    RectTransform skillBarFill;
    int tab;

    struct Entry
    {
        public bool header;
        public string title, desc, price, button;
        public bool enabled, affordable;
        public UnityEngine.Events.UnityAction action;
    }

    // ---------- opening and closing ----------

    void Show(GameObject p)
    {
        player = p;
        movement = p.GetComponent<PlayerMovement>();
        look = p.GetComponent<PlayerLook>(); if (look == null) look = FindAnyObjectByType<PlayerLook>();
        attacks = p.GetComponent<WeaponAttacks>();
        holder = p.GetComponent<WeaponHolder>();
        bag = p.GetComponent<FishBag>();
        wallet = p.GetComponent<PlayerWallet>();
        gear = p.GetComponent<PlayerGear>();
        stats = p.GetComponent<PlayerStats>();
        waypoint = p.GetComponent<BoatWaypoint>();
        skills = p.GetComponent<PlayerSkills>();
        ping = p.GetComponent<BoatPing>();
        boats = FindAnyObjectByType<BoatManager>();
        fuel = p.GetComponent<BoatFuel>();
        cooler = p.GetComponent<BoatCooler>();

        if (root == null) BuildUI();
        EnsureEventSystem();

        movementWas = movement != null && movement.enabled; if (movement != null) movement.enabled = false;
        lookWas = look != null && look.enabled; if (look != null) look.enabled = false;
        attacksWas = attacks != null && attacks.enabled; if (attacks != null) attacks.enabled = false;
        holderWas = holder != null && holder.enabled; if (holder != null) holder.enabled = false;

        IsOpen = true;
        openedFrame = Time.frameCount;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (bag != null) bag.Message += Say;
        if (wallet != null) wallet.Changed += OnMoneyChanged;
        if (gear != null) gear.Changed += RefreshAll;
        if (skills != null) skills.Changed += RefreshAll;
        if (ping != null) ping.Changed += RefreshAll;
        if (fuel != null) fuel.Changed += RefreshAll;
        if (cooler != null) cooler.Changed += RefreshAll;

        statusText.text = "";
        root.SetActive(true);
        bool coolerScreen = startTab >= 3;
        LayoutTabs(coolerScreen);
        titleText.text = coolerScreen ? "COOLER" : "MARKETPLACE";
        moneyText.gameObject.SetActive(!coolerScreen);   // money is only shown at the marketplace
        ShowTab(startTab);
        Rebuild();
    }

    void Hide()
    {
        if (bag != null) bag.Message -= Say;
        if (wallet != null) wallet.Changed -= OnMoneyChanged;
        if (gear != null) gear.Changed -= RefreshAll;
        if (skills != null) skills.Changed -= RefreshAll;
        if (ping != null) ping.Changed -= RefreshAll;
        if (fuel != null) fuel.Changed -= RefreshAll;
        if (cooler != null) cooler.Changed -= RefreshAll;

        IsOpen = false;
        ClosedFrame = Time.frameCount;
        root.SetActive(false);
        Time.timeScale = 1f;
        if (movement != null) movement.enabled = movementWas;
        if (look != null) look.enabled = lookWas;
        if (attacks != null) attacks.enabled = attacksWas;
        if (holder != null) holder.enabled = holderWas;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        if (!IsOpen) return;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        var kb = Keyboard.current;
        if (kb != null && kb.eKey.wasPressedThisFrame && Time.frameCount != openedFrame) Hide();   // [Esc] is handled by GameMenu
    }

    void OnDisable()
    {
        if (IsOpen) { IsOpen = false; Time.timeScale = 1f; }
    }

    static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }

    // ---------- building the screen ----------

    void BuildUI()
    {
        var canvas = new GameObject("Marketplace Canvas", typeof(RectTransform)).AddComponent<Canvas>();
        canvas.transform.SetParent(transform, false);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 450;
        var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvas.gameObject.AddComponent<GraphicRaycaster>();
        root = canvas.gameObject;

        MenuUI.Fill(MenuUI.Image(root.transform, "Dim", MenuUI.Dim).rectTransform);
        var box = MenuUI.Image(root.transform, "Box", MenuUI.Panel);
        MenuUI.Centre(box.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(1820f, 1030f));
        var b = box.transform;

        titleText = MenuUI.Text(b, "MARKETPLACE", 52, TextAnchor.MiddleLeft, MenuUI.Gold, FontStyle.Bold);
        MenuUI.Place(titleText.rectTransform, new Vector2(0f, 1f), new Vector2(0.6f, 1f), new Vector2(40f, -92f), new Vector2(0f, -20f));
        moneyText = MenuUI.Text(b, "$0", 46, TextAnchor.MiddleRight, MenuUI.Gold, FontStyle.Bold);
        MenuUI.Place(moneyText.rectTransform, new Vector2(0.6f, 1f), new Vector2(1f, 1f), new Vector2(0f, -92f), new Vector2(-40f, -20f));

        var pageRoot = MenuUI.Place(MenuUI.Rect(b, "Pages"), Vector2.zero, Vector2.one, new Vector2(40f, 110f), new Vector2(-40f, -170f));
        for (int i = 0; i < TabNames.Length; i++)
        {
            int index = i;
            var tabButton = MenuUI.Button(b, TabNames[i], 28, () => ShowTab(index), out Text label);
            MenuUI.Place((RectTransform)tabButton.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f + i * 235f, -152f), new Vector2(260f + i * 235f, -102f));
            tabLabels.Add(label);
            tabRects.Add((RectTransform)tabButton.transform);
            pages.Add(MenuUI.Fill(MenuUI.Rect(pageRoot, TabNames[i] + " Page")).gameObject);
        }
        BuildSellPage(pages[0].transform);
        BuildEquipmentPage(pages[1].transform);
        BuildSkillsPage(pages[2].transform);
        BuildCoolerPage(pages[3].transform);
        BuildCookPage(pages[4].transform);

        statusText = MenuUI.Text(b, "", 26, TextAnchor.MiddleLeft, Color.white);
        MenuUI.Place(statusText.rectTransform, Vector2.zero, new Vector2(0.72f, 0f), new Vector2(40f, 30f), new Vector2(0f, 92f));
        var close = MenuUI.Button(b, "Close  [E]", 28, Hide);
        MenuUI.Place((RectTransform)close.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-270f, 30f), new Vector2(-40f, 90f));

        root.SetActive(false);
    }

    void BuildSellPage(Transform page)
    {
        var scroll = MakeScroll(page, out sellContent);
        MenuUI.Place(scroll, Vector2.zero, new Vector2(0.66f, 1f), Vector2.zero, Vector2.zero);

        sellTotal = MenuUI.Text(page, "", 40, TextAnchor.MiddleCenter, MenuUI.Gold, FontStyle.Bold);
        MenuUI.Place(sellTotal.rectTransform, new Vector2(0.69f, 0.55f), new Vector2(1f, 0.75f), Vector2.zero, Vector2.zero);
        sellAllButton = MenuUI.Button(page, "Sell all", 34, SellAll);
        MenuUI.Place((RectTransform)sellAllButton.transform, new Vector2(0.72f, 0.38f), new Vector2(0.97f, 0.50f), Vector2.zero, Vector2.zero);
        expressButton = MenuUI.Button(page, "Expedited sell", 28, ExpressSell, out expressLabel);
        MenuUI.Place((RectTransform)expressButton.transform, new Vector2(0.72f, 0.23f), new Vector2(0.97f, 0.35f), Vector2.zero, Vector2.zero);
        expressInfo = MenuUI.Text(page, "", 20, TextAnchor.UpperCenter, new Color(1f, 1f, 1f, 0.7f));
        MenuUI.Place(expressInfo.rectTransform, new Vector2(0.69f, 0.07f), new Vector2(1f, 0.22f), Vector2.zero, Vector2.zero);
        tipText = MenuUI.Text(page, "Fish are only worth money once you sell them here.", 18, TextAnchor.UpperCenter, new Color(1f, 1f, 1f, 0.45f));
        MenuUI.Place(tipText.rectTransform, new Vector2(0.69f, 0f), new Vector2(1f, 0.07f), Vector2.zero, Vector2.zero);
    }

    void BuildEquipmentPage(Transform page)
    {
        var scroll = MakeScroll(page, out gearContent);
        MenuUI.Place(scroll, Vector2.zero, new Vector2(0.67f, 1f), Vector2.zero, Vector2.zero);

        var panel = MenuUI.Image(page, "Stats Panel", new Color(0f, 0f, 0f, 0.25f));
        MenuUI.Place(panel.rectTransform, new Vector2(0.69f, 0f), Vector2.one, Vector2.zero, Vector2.zero);
        statsText = MenuUI.Text(panel.transform, "", 24, TextAnchor.UpperLeft, Color.white);
        MenuUI.Place(statsText.rectTransform, Vector2.zero, Vector2.one, new Vector2(20f, 16f), new Vector2(-16f, -16f));
    }

    void BuildSkillsPage(Transform page)
    {
        var scroll = MakeScroll(page, out skillContent);
        MenuUI.Place(scroll, Vector2.zero, new Vector2(0.67f, 1f), Vector2.zero, Vector2.zero);

        var panel = MenuUI.Image(page, "Skill Panel", new Color(0f, 0f, 0f, 0.25f));
        MenuUI.Place(panel.rectTransform, new Vector2(0.69f, 0f), Vector2.one, Vector2.zero, Vector2.zero);
        skillInfo = MenuUI.Text(panel.transform, "", 30, TextAnchor.UpperLeft, Color.white);
        MenuUI.Place(skillInfo.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -160f), new Vector2(-16f, -16f));
        var barBg = MenuUI.Image(panel.transform, "XP Bar", new Color(0f, 0f, 0f, 0.5f));
        MenuUI.Place(barBg.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -192f), new Vector2(-20f, -166f));
        var fill = MenuUI.Image(barBg.transform, "Fill", new Color(0.4f, 0.9f, 0.5f, 0.95f));
        skillBarFill = fill.rectTransform;
        MenuUI.Place(skillBarFill, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
        skillStats = MenuUI.Text(panel.transform, "", 22, TextAnchor.UpperLeft, Color.white);
        MenuUI.Place(skillStats.rectTransform, Vector2.zero, Vector2.one, new Vector2(20f, 16f), new Vector2(-16f, -210f));
    }

    void BuildCoolerPage(Transform page)
    {
        var scroll = MakeScroll(page, out coolerContent);
        MenuUI.Place(scroll, Vector2.zero, new Vector2(0.67f, 1f), Vector2.zero, Vector2.zero);
        var panel = MenuUI.Image(page, "Cooler Panel", new Color(0f, 0f, 0f, 0.25f));
        MenuUI.Place(panel.rectTransform, new Vector2(0.69f, 0f), Vector2.one, Vector2.zero, Vector2.zero);
        coolerInfo = MenuUI.Text(panel.transform, "", 24, TextAnchor.UpperLeft, Color.white);
        MenuUI.Place(coolerInfo.rectTransform, Vector2.zero, Vector2.one, new Vector2(20f, 16f), new Vector2(-16f, -16f));
    }

    void BuildCookPage(Transform page)
    {
        var scroll = MakeScroll(page, out cookContent);
        MenuUI.Place(scroll, Vector2.zero, new Vector2(0.67f, 1f), Vector2.zero, Vector2.zero);
        var panel = MenuUI.Image(page, "Cooking Panel", new Color(0f, 0f, 0f, 0.25f));
        MenuUI.Place(panel.rectTransform, new Vector2(0.69f, 0f), Vector2.one, Vector2.zero, Vector2.zero);
        cookInfo = MenuUI.Text(panel.transform, "", 24, TextAnchor.UpperLeft, Color.white);
        MenuUI.Place(cookInfo.rectTransform, Vector2.zero, Vector2.one, new Vector2(20f, 16f), new Vector2(-16f, -16f));
    }
    Text cookInfo;

    // Cooking: pick which fish to cook, from your belt and from the cooler.
    void BuildCookRows()
    {
        if (cookContent == null || bag == null) return;
        var entries = new List<Entry>();
        var skills1 = skills;
        float mult = skills1 != null ? skills1.cookedXpMultiplier : 1.6f;
        int pct = Mathf.RoundToInt((mult - 1f) * 100f);
        var all = new List<KeyValuePair<FishBag.Catch, string>>();
        foreach (var c in bag.Catches) if (!c.towed) all.Add(new KeyValuePair<FishBag.Catch, string>(c, "on your belt"));
        if (cooler != null) foreach (var c in cooler.Stored) if (!c.towed) all.Add(new KeyValuePair<FishBag.Catch, string>(c, "in the cooler"));
        entries.Add(new Entry { header = true, title = "CHOOSE A FISH TO COOK" });
        if (all.Count == 0) entries.Add(new Entry { title = "No fish", desc = "Catch something first.", button = "", enabled = false });
        foreach (var kv in all)
        {
            var fish = kv.Key;
            var e = new Entry { title = fish.species + "   " + CatchHud.Kg(fish.kg), desc = kv.Value + (fish.cooked ? "" : "   Eating it gives +" + pct + "% experience") };
            if (fish.cooked) { e.button = "Cooked"; e.enabled = false; }
            else { e.button = "Cook"; e.enabled = true; e.action = () => { fish.cooked = true; Say("Cooked the " + fish.species + "."); RefreshAll(); }; }
            entries.Add(e);
        }
        DrawEntries(cookContent, entries);
        if (cookInfo != null)
            cookInfo.text = "<b>COOKING</b>\n\nA cooked fish gives <color=#ffd75e>+" + pct + "%</color> experience when you eat it.\n\nEat fish from your belt: open it with [Tab], pick a fish and press [F]. Fish in the cooler have to come out first.\n\nKitchen gear from the marketplace (sauce, rice cooker, grill) adds more on top of this.";
    }

    void BuildCoolerRows()
    {
        if (coolerContent == null || bag == null) return;
        var entries = new List<Entry>();
        if (cooler == null || !cooler.HasCooler)
        {
            entries.Add(new Entry { title = "This boat has no cooler", desc = "The Scout, Speed and Fishing boats have one: it keeps your fish fresh.", button = "", enabled = false });
        }
        else
        {
            entries.Add(new Entry { header = true, title = "ON YOUR BELT  (" + bag.BeltUsed + " / " + bag.BeltSlots + ")" });
            bool any = false;
            foreach (var c in bag.Catches)
            {
                if (c.towed) continue;
                any = true;
                var fish = c;
                bool room = cooler.StoredKg + fish.kg <= cooler.CapacityKg + 0.001f;
                entries.Add(new Entry
                {
                    title = fish.species + "   " + CatchHud.Kg(fish.kg),
                    desc = Mathf.RoundToInt(fish.freshness * 100f) + "% fresh" + (room ? "" : "   <color=#ff8a80>No room in the cooler.</color>"),
                    button = "Store", enabled = room,
                    action = () => { cooler.Store(fish); RefreshAll(); }
                });
            }
            if (!any) entries.Add(new Entry { title = "Nothing on your belt", desc = "", button = "", enabled = false });

            entries.Add(new Entry { header = true, title = "IN THE COOLER  (" + cooler.StoredKg.ToString("0.0") + " / " + cooler.CapacityKg.ToString("0") + " kg)" });
            if (cooler.Count == 0) entries.Add(new Entry { title = "Empty", desc = "", button = "", enabled = false });
            foreach (var c in cooler.Stored)
            {
                var fish = c;
                entries.Add(new Entry
                {
                    title = fish.species + "   " + CatchHud.Kg(fish.kg),
                    desc = Mathf.RoundToInt(fish.freshness * 100f) + "% fresh" + (fish.towed ? "   Too big to carry: sell it." : ""),
                    button = "Take", enabled = !bag.BeltFull && !fish.towed,
                    action = () => { cooler.Take(fish); RefreshAll(); }
                });
            }
        }
        if (cooler != null && cooler.BigSlots > 0)
        {
            entries.Add(new Entry { header = true, title = "BIG FISH STORAGE  (" + cooler.BigStored.Count + " / " + cooler.BigSlots + ")" });
            if (cooler.BigStored.Count == 0) entries.Add(new Entry { title = "Empty", desc = "Tow big fish here with [T] (manta rays, sunfish, sharks, swordfish, big tuna).", button = "", enabled = false });
            foreach (var c in cooler.BigStored)
                entries.Add(new Entry { title = c.species + "   " + CatchHud.Kg(c.kg), desc = Mathf.RoundToInt(c.freshness * 100f) + "% fresh   Too big to carry: sell it.", button = "", enabled = false });
        }
        DrawEntries(coolerContent, entries);

        if (coolerInfo != null)
        {
            string s = "<b>THE COOLER</b>\n\n";
            if (cooler != null && cooler.HasCooler)
            {
                s += "Holds  <color=#ffd75e>" + cooler.CapacityKg.ToString("0") + " kg</color>  on this boat\n\n";
                s += "Fish lose value as time passes:\nOn your belt:  <color=#ffd75e>" + (cooler.BeltRate * 100f).ToString("0.0") + "%</color> a minute\n";
                s += "In the cooler:  <color=#ffd75e>" + (cooler.CoolerRate * 100f).ToString("0.0") + "%</color> a minute\n\n";
                s += "Buy cooling upgrades in the Equipment tab to slow it down more.";
            }
            else s += "Upgrade to a Scout, Speed or Fishing boat to get one.";
            coolerInfo.text = s;
        }
    }

    // A scrolling list: rows are placed by hand inside 'content' (top down), the mouse wheel and dragging scroll it.
    static RectTransform MakeScroll(Transform parent, out RectTransform content)
    {
        var rootRect = MenuUI.Rect(parent, "Scroll");
        var bg = rootRect.gameObject.AddComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.22f);
        var scroll = rootRect.gameObject.AddComponent<ScrollRect>();
        var view = MenuUI.Fill(MenuUI.Rect(rootRect, "Viewport"));
        view.gameObject.AddComponent<RectMask2D>();
        content = MenuUI.Rect(view, "Content");
        content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero; content.sizeDelta = new Vector2(0f, 100f);
        scroll.viewport = view; scroll.content = content;
        scroll.horizontal = false; scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;
        return rootRect;
    }

    // ---------- tabs ----------

    // The marketplace has the first three tabs, the cooler screen the last two.
    void LayoutTabs(bool coolerScreen)
    {
        int slot = 0;
        for (int i = 0; i < tabRects.Count; i++)
        {
            bool visible = coolerScreen ? i >= 3 : i < 3;
            tabRects[i].gameObject.SetActive(visible);
            if (!visible) continue;
            MenuUI.Place(tabRects[i], new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f + slot * 235f, -152f), new Vector2(260f + slot * 235f, -102f));
            slot++;
        }
    }

    void ShowTab(int index)
    {
        tab = index;
        for (int i = 0; i < pages.Count; i++)
        {
            pages[i].SetActive(i == index);
            tabLabels[i].color = i == index ? MenuUI.Gold : Color.white;
        }
    }

    // ---------- refreshing what's shown ----------

    // Asks for the lists to be rebuilt (once, at the end of the frame, however many things changed).
    void RefreshAll() { refreshWanted = true; }
    bool refreshWanted;

    void LateUpdate()
    {
        if (IsOpen && refreshWanted) Rebuild();
    }

    void Rebuild()
    {
        refreshWanted = false;
        if (moneyText != null) moneyText.text = "$" + (wallet != null ? wallet.Money : 0);
        BuildSellRows();
        BuildGearRows();   // prices turn red or gold with what you can afford
        BuildSkillRows();
        BuildCoolerRows();
        BuildCookRows();
        if (statsText != null) statsText.text = stats != null ? stats.Summary() : "";
    }

    void OnMoneyChanged(int money) { RefreshAll(); }

    void Say(string text) { if (statusText != null) statusText.text = text; }

    static void Clear(RectTransform content)
    {
        for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);
    }

    // ---------- the Sell tab ----------

    int AllCount => (bag != null ? bag.Count : 0) + (cooler != null ? cooler.Count : 0);
    int AllValue => (bag != null ? bag.TotalValue : 0) + (cooler != null ? cooler.TotalValue : 0);

    void BuildSellRows()
    {
        if (sellContent == null || bag == null) return;
        Clear(sellContent);
        var rows = new List<KeyValuePair<FishBag.Catch, bool>>();
        foreach (var c in bag.Catches) rows.Add(new KeyValuePair<FishBag.Catch, bool>(c, false));
        if (cooler != null) foreach (var c in cooler.Stored) rows.Add(new KeyValuePair<FishBag.Catch, bool>(c, true));
        if (cooler != null) foreach (var c in cooler.BigStored) rows.Add(new KeyValuePair<FishBag.Catch, bool>(c, true));
        float y = 8f, h = 60f;
        if (rows.Count == 0)
        {
            var none = MenuUI.Text(sellContent, "Nothing on your belt or in the cooler to sell.", 28, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.6f));
            MenuUI.Place(none.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -y - h), new Vector2(-20f, -y));
            y += h;
        }
        for (int i = 0; i < rows.Count; i++)
        {
            var c = rows[i].Key;
            bool inCooler = rows[i].Value;
            var row = MenuUI.Image(sellContent, "Fish", new Color(1f, 1f, 1f, i % 2 == 0 ? 0.06f : 0.02f));
            MenuUI.Place(row.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(6f, -y - h), new Vector2(-6f, -y));
            string hurt = c.penalty >= 0.01f ? "  <size=20><color=#ff8a80>-" + Mathf.RoundToInt(c.penalty * 100f) + "% damaged</color></size>" : "";
            string stale = c.freshness < 0.98f ? "  <size=20><color=#ffcc66>" + Mathf.RoundToInt(c.freshness * 100f) + "% fresh</color></size>" : "";
            var name = MenuUI.Text(row.transform, (c.towed && !inCooler ? "[rope] " : "") + (inCooler ? "[cooler] " : "") + c.species + hurt + stale, 28, TextAnchor.MiddleLeft, Color.white);
            MenuUI.Place(name.rectTransform, Vector2.zero, new Vector2(0.47f, 1f), new Vector2(16f, 0f), Vector2.zero);
            var kg = MenuUI.Text(row.transform, CatchHud.Kg(c.kg), 26, TextAnchor.MiddleRight, new Color(1f, 1f, 1f, 0.75f));
            MenuUI.Place(kg.rectTransform, new Vector2(0.47f, 0f), new Vector2(0.64f, 1f), Vector2.zero, Vector2.zero);
            var value = MenuUI.Text(row.transform, "$" + Mathf.RoundToInt(c.Worth * SellMult), 30, TextAnchor.MiddleRight, MenuUI.Gold, FontStyle.Bold);
            MenuUI.Place(value.rectTransform, new Vector2(0.64f, 0f), new Vector2(0.82f, 1f), Vector2.zero, new Vector2(-8f, 0f));
            var sellCatch = c; bool sellFromCooler = inCooler;
            var sellOne = MenuUI.Button(row.transform, "Sell", 24, () => SellOne(sellCatch, sellFromCooler));
            MenuUI.Place((RectTransform)sellOne.transform, new Vector2(0.84f, 0.12f), new Vector2(0.99f, 0.88f), Vector2.zero, Vector2.zero);
            y += h + 4f;
        }
        sellContent.sizeDelta = new Vector2(0f, y + 8f);
        if (sellTotal != null) sellTotal.text = "Total  $" + Mathf.RoundToInt(AllValue * SellMult);
        if (sellAllButton != null) sellAllButton.interactable = AllCount > 0;
        RefreshExpress();
    }

    void RefreshExpress()
    {
        if (expressButton == null || fuel == null || bag == null) return;
        var ex = fuel.Current;
        if (ex == null)
        {
            expressButton.interactable = false;
            expressLabel.text = "Expedited sell";
            expressInfo.text = "Expedited sales need a Motor Boat or better.";
            return;
        }
        int total = Mathf.RoundToInt(AllValue * SellMult * (1f + ex.bonus));
        bool gasOk = fuel.Gas + 0.0001f >= ex.gas;
        expressButton.interactable = AllCount > 0 && gasOk;
        expressLabel.text = "Expedited  $" + total;
        expressInfo.text = "+" + Mathf.RoundToInt(ex.bonus * 100f) + "% value, uses " + Mathf.RoundToInt(ex.gas) + " gas (you have " + Mathf.RoundToInt(fuel.Gas) + ")."
                         + (gasOk ? "" : " <color=#ff8a80>Not enough gas.</color>") + "\nEnds the day: a new day starts at " + fuel.wakeHour.ToString("0") + ":00.";
    }

    void ExpressSell()
    {
        if (bag == null || fuel == null || AllCount == 0) { Say("You have nothing to sell."); return; }
        var ex = fuel.Current;
        if (ex == null) { Say("Your boat can't do expedited sales."); return; }
        if (!fuel.TrySpend(ex.gas)) { Say("Not enough gas for an expedited sale (" + Mathf.RoundToInt(ex.gas) + " needed)."); return; }
        int n = AllCount;
        int money = Mathf.RoundToInt((bag.SellAll() + (cooler != null ? cooler.SellAll() : 0)) * SellMult * (1f + ex.bonus));
        if (wallet != null) wallet.Add(money);
        PlaySellSound();
        fuel.StartNewDay();
        Say("Shipped " + n + " fish fast for $" + money + ". A new day begins.");
        RefreshAll();
    }

    void SellOne(FishBag.Catch c, bool inCooler)
    {
        int worth = inCooler ? (cooler != null ? cooler.SellOne(c) : 0) : (bag != null ? bag.Sell(c) : 0);
        if (worth <= 0) return;
        int money = Mathf.RoundToInt(worth * SellMult);
        if (wallet != null) wallet.Add(money);
        Say("Sold the " + c.species + " for $" + money + ".");
        RefreshAll();
    }

    float SellMult => skills != null ? skills.SellMult : 1f;

    void SellAll()
    {
        if (bag == null || AllCount == 0) { Say("You have nothing to sell."); return; }
        int n = AllCount;
        int money = Mathf.RoundToInt((bag.SellAll() + (cooler != null ? cooler.SellAll() : 0)) * SellMult);
        if (wallet != null) wallet.Add(money);
        PlaySellSound();
        if (fuel != null && fuel.normalSellEndsDay) fuel.StartNewDay();
        Say("Sold " + n + " fish for $" + money + ".");
        RefreshAll();
    }

    // ---------- sounds ----------

    AudioSource sfx;
    AudioClip sellSound;

    /// <summary>Coins, once fish have really been sold (Sell all / Expedited). The clip is Assets/Audio/Resources/SellCoins.</summary>
    void PlaySellSound()
    {
        if (sellSound == null) sellSound = Resources.Load<AudioClip>("SellCoins");
        if (sellSound == null) return;
        if (sfx == null) { sfx = gameObject.AddComponent<AudioSource>(); sfx.playOnAwake = false; }
        sfx.PlayOneShot(sellSound, 0.8f);
    }

    // ---------- the Equipment tab ----------

    void BuildGearRows()
    {
        if (gearContent == null || gear == null) return;
        var entries = new List<Entry>();
        int money = wallet != null ? wallet.Money : 0;

        foreach (var slot in SlotOrder)
        {
            bool any = false;
            foreach (var it in gear.items)
            {
                if (it.slot != slot && !(slot == PlayerGear.Slot.Face && it.slot == PlayerGear.Slot.Light)) continue;   // the head lamp sits under Face
                if (!any) { entries.Add(new Entry { header = true, title = SlotTitle(slot) }); any = true; }
                entries.Add(ItemEntry(it, money));
            }
            if (slot == PlayerGear.Slot.Weights) AddBelts(entries, money);   // belts after the weights
        }
        AddBoats(entries, money);
        entries.Add(new Entry { header = true, title = "BOAT RESOURCES" });
        AddGas(entries, money);
        AddPing(entries, money);
        AddBeacon(entries, money);

        DrawEntries(gearContent, entries);
    }

    void DrawEntries(RectTransform content, List<Entry> entries)
    {
        Clear(content);
        float y = 8f;
        foreach (var e in entries)
        {
            float h = e.header ? 52f : RowHeight(e);
            if (e.header)
            {
                var head = MenuUI.Text(content, e.title, 26, TextAnchor.LowerLeft, MenuUI.Gold, FontStyle.Bold);
                MenuUI.Place(head.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -y - h), new Vector2(-20f, -y - 4f));
            }
            else
            {
                var row = MenuUI.Image(content, "Item", new Color(1f, 1f, 1f, 0.06f));
                MenuUI.Place(row.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(6f, -y - h), new Vector2(-6f, -y));
                var text = MenuUI.Text(row.transform, "<b>" + e.title + "</b>\n<size=20><color=#aebbc5>" + e.desc + "</color></size>", 27, TextAnchor.MiddleLeft, Color.white);
                MenuUI.Place(text.rectTransform, Vector2.zero, new Vector2(0.64f, 1f), new Vector2(16f, 0f), Vector2.zero);
                if (!string.IsNullOrEmpty(e.price))
                {
                    var price = MenuUI.Text(row.transform, e.price, 30, TextAnchor.MiddleRight, e.affordable ? MenuUI.Gold : new Color(1f, 0.45f, 0.4f), FontStyle.Bold);
                    MenuUI.Place(price.rectTransform, new Vector2(0.62f, 0f), Vector2.one, Vector2.zero, new Vector2(-218f, 0f));
                }
                var button = MenuUI.Button(row.transform, e.button, 26, e.action, out Text label);
                MenuUI.Place((RectTransform)button.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-206f, -27f), new Vector2(-10f, 27f));
                button.interactable = e.enabled;
                if (!e.enabled) label.color = new Color(1f, 1f, 1f, 0.5f);
                if (e.button == "Equipped" || e.button == "Owned" || e.button == "Current" || e.button == "Maxed" || e.button == "Cooked") label.color = MenuUI.Gold;
            }
            y += h + (e.header ? 0f : 6f);
        }
        content.sizeDelta = new Vector2(0f, y + 8f);
    }

    // Long titles and descriptions wrap, so the row grows with them instead of the text spilling out of the box.
    static int VisibleLength(string s)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        int n = 0; bool tag = false;
        foreach (char c in s) { if (c == '<') tag = true; else if (c == '>') tag = false; else if (!tag) n++; }
        return n;
    }

    static float RowHeight(Entry e)
    {
        int titleLines = Mathf.Max(1, Mathf.CeilToInt(VisibleLength(e.title) / 34f));
        int descLines = Mathf.Max(1, Mathf.CeilToInt(VisibleLength(e.desc) / 52f));
        return Mathf.Max(100f, titleLines * 34f + descLines * 26f + 26f);
    }

    Entry ItemEntry(PlayerGear.Item it, int money)
    {
        bool owned = gear.Owns(it.id);
        string why = gear.WhyNot(it);
        string desc = it.description + (it.weightKg > 0f ? "  (" + it.weightKg.ToString("0.0") + " kg)" : "");
        var e = new Entry { title = it.name, desc = desc, affordable = money >= it.price };
        bool consumable = it.slot == PlayerGear.Slot.Ammo && (it.bolts > 0 || it.lineSpears > 0);

        if (consumable && attacks != null) e.title += "   (you have " + (it.lineSpears > 0 ? attacks.LineSpearCount : attacks.Darts) + ")";

        if (!consumable && owned)
        {
            if (PlayerGear.IsGearSlot(it.slot))
            {
                bool on = gear.IsEquipped(it);
                e.button = on ? "Equipped" : "Equip";
                e.enabled = !on;
                var item = it;
                e.action = () => { gear.Equip(item); Say("Wearing: " + item.name); };
            }
            else { e.button = "Owned"; e.enabled = false; }
            return e;
        }

        e.price = "$" + it.price;
        if (why != null)
        {
            e.button = "Locked"; e.enabled = false;
            e.desc += "   <color=#ff8a80>" + why + "</color>";
            return e;
        }
        e.button = "Buy"; e.enabled = true;
        var buying = it;
        e.action = () => { Say(gear.Buy(buying, wallet)); RefreshAll(); };
        return e;
    }

    void AddBelts(List<Entry> entries, int money)
    {
        if (bag == null || bag.beltTiers.Count < 2) return;
        entries.Add(new Entry { header = true, title = "BELTS" });
        for (int i = 1; i < bag.beltTiers.Count; i++)
        {
            var t = bag.beltTiers[i];
            float cap = gear.beltCapacity != null && i < gear.beltCapacity.Length ? gear.beltCapacity[i] : 0f;
            float kg = gear.beltKg != null && i < gear.beltKg.Length ? gear.beltKg[i] : 0f;
            var e = new Entry
            {
                title = t.name,
                desc = t.slots + " fish slots, carry " + (cap >= 0f ? "+" : "") + cap.ToString("0") + " kg  (" + kg.ToString("0.0") + " kg)",
                price = "$" + t.price,
                affordable = money >= t.price
            };
            if (bag.beltLevel >= i) { e.button = "Owned"; e.enabled = false; e.price = ""; }
            else if (bag.beltLevel == i - 1) { e.button = "Buy"; e.enabled = true; e.action = () => { bag.UpgradeBelt(wallet); RefreshAll(); }; }
            else { e.button = "Locked"; e.enabled = false; e.desc += "   <color=#ff8a80>Buy the " + bag.beltTiers[i - 1].name + " first.</color>"; }
            entries.Add(e);
        }
    }

    void AddBeacon(List<Entry> entries, int money)
    {
        if (waypoint == null) return;
        var cur = waypoint.Current; var next = waypoint.Next;
        if (next == null)
        {
            entries.Add(new Entry { title = "Boat beacon: " + (cur != null ? cur.name : "-"), desc = "The best there is.", button = "Owned", enabled = false });
            return;
        }
        entries.Add(new Entry
        {
            title = "Boat beacon: " + next.name,
            desc = BoatDock.Describe(next) + "  (now: " + (cur != null ? cur.name : "-") + ")",
            price = "$" + next.price,
            affordable = money >= next.price,
            button = "Buy",
            enabled = true,
            action = () => { waypoint.Upgrade(wallet, bag); RefreshAll(); }
        });
    }

    // ---------- boats and the ping ----------

    static string BoatName(BoatManager.BoatTier t) => t == null ? "-" : (t.name == "Wood Boat" ? "Motor Boat" : t.name);

    void AddBoats(List<Entry> entries, int money)
    {
        if (boats == null || boats.tiers.Count == 0) return;
        entries.Add(new Entry { header = true, title = "BOATS" });
        int cur = boats.CurrentIndex;
        for (int i = 0; i < boats.tiers.Count; i++)
        {
            var t = boats.tiers[i];
            if (t == null) continue;
            string d = t.length.ToString("0.#") + " m,  " + t.storageKg.ToString("0") + " kg storage,  range " + t.travelRange.ToString("0") + " m";
            if (t.bigFishSlots > 0) d += ",  " + t.bigFishSlots + " big fish";
            if (t.boatSpeed > 0f) d += ",  " + t.boatSpeed.ToString("0") + " m/s";
            if (ping != null && t.prefab != null && ping.boatPrefabs.Contains(t.prefab.name)) d += ",  works with the ping";
            var e = new Entry { title = BoatName(t), desc = d, affordable = money >= t.price };
            int owned = boats.HighestOwned;
            if (i == cur) { e.button = "Current"; e.enabled = false; }
            else if (i < owned || (i <= owned && i != cur)) { int idx = i; e.button = "Equip"; e.enabled = true; e.action = () => EquipBoat(idx); }
            else if (i == owned + 1) { e.price = "$" + t.price; e.button = "Buy"; e.enabled = true; e.action = BuyBoat; }
            else
            {
                e.price = "$" + t.price; e.button = "Locked"; e.enabled = false;
                e.desc += "   <color=#ff8a80>Buy the " + BoatName(boats.tiers[i - 1]) + " first.</color>";
            }
            entries.Add(e);
        }

    }

    void AddGas(List<Entry> entries, int money)
    {
        if (fuel == null) return;
        bool full = fuel.Capacity01 >= 0.999f;
        entries.Add(new Entry
        {
            title = "Gas   " + Mathf.RoundToInt(fuel.Gas) + " / " + Mathf.RoundToInt(fuel.capacity),
            desc = "The ping and expedited sales burn gas. Each purchase fills " + Mathf.RoundToInt(fuel.buyUnits) + ".",
            price = full ? "" : "$" + fuel.BuyPrice,
            affordable = money >= fuel.BuyPrice,
            button = full ? "Full" : "Buy",
            enabled = !full,
            action = () => { fuel.Buy(wallet); RefreshAll(); }
        });
    }

    void AddPing(List<Entry> entries, int money)
    {
        if (ping != null)
        {
            var p = new Entry
            {
                title = "Boat ping",
                desc = "Press [" + ping.pingKey + "] while swimming and the boat drives to where you are, slowly, and burns gas. Scout, Speed and Fishing boats only.",
                price = "$" + ping.price,
                affordable = money >= ping.price
            };
            if (ping.Owned)
            {
                p.button = "Owned"; p.enabled = false; p.price = "";
                if (!ping.Supported) p.desc += "   <color=#ff8a80>Your boat can't use it yet.</color>";
            }
            else { p.button = "Buy"; p.enabled = true; p.action = () => { ping.Buy(wallet); RefreshAll(); }; }
            entries.Add(p);
        }
    }

    void EquipBoat(int index)
    {
        if (boats == null) return;
        if (!boats.Equip(index)) return;
        Say("You are now using the " + BoatName(boats.Current) + ".");
        RefreshAll();
    }

    void BuyBoat()
    {
        if (boats == null) return;
        var next = boats.Next;
        if (next == null) return;
        if (wallet == null || !wallet.Spend(next.price)) { Say("Not enough money for the " + BoatName(next) + " ($" + next.price + ")."); return; }
        if (!boats.Upgrade()) { wallet.Add(next.price); Say("The boat could not be upgraded."); return; }
        Say("You bought the " + BoatName(boats.Current) + ".");
        RefreshAll();
    }

    // ---------- the Skills tab ----------

    void BuildSkillRows()
    {
        if (skillContent == null || skills == null) return;
        var entries = new List<Entry>();
        string lastCategory = null;
        foreach (var s in skills.skills)
        {
            if (s == null) continue;
            if (s.category != lastCategory) { entries.Add(new Entry { header = true, title = s.category }); lastCategory = s.category; }
            int rank = skills.Rank(s.id);
            string why = skills.WhyNot(s);
            var e = new Entry
            {
                title = s.name + "     " + rank + " / " + s.maxRank,
                desc = "Each rank: " + s.description,
                affordable = skills.Tokens >= s.cost
            };
            if (rank >= s.maxRank) { e.button = "Maxed"; e.enabled = false; }
            else if (why == null)
            {
                e.price = s.cost + (s.cost == 1 ? " token" : " tokens");
                e.button = "Spend"; e.enabled = true;
                var skill = s;
                e.action = () => { if (skills.Spend(skill)) Say(skill.name + " is now rank " + skills.Rank(skill.id) + "."); RefreshAll(); };
            }
            else
            {
                e.price = s.cost + (s.cost == 1 ? " token" : " tokens");
                e.button = "Locked"; e.enabled = false;
                e.desc += "   <color=#ff8a80>" + why + "</color>";
            }
            entries.Add(e);
        }
        DrawEntries(skillContent, entries);

        if (skillInfo != null)
            skillInfo.text = "<b>LEVEL " + skills.Level + "</b>\nExperience  " + Mathf.RoundToInt(skills.Xp) + " / " + Mathf.RoundToInt(skills.XpToNext)
                           + "\nSkill tokens  <color=#ffd75e>" + skills.Tokens + "</color>";
        if (skillBarFill != null)
            skillBarFill.anchorMax = new Vector2(Mathf.Clamp01(skills.Xp / Mathf.Max(1f, skills.XpToNext)), 1f);
        if (skillStats != null)
            skillStats.text = "Eat fish to gain experience: open your belt with [Tab], pick a fish and press [F].\n\n" + (stats != null ? stats.Summary() : "");
    }
}
