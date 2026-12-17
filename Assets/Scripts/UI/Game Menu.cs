using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Title screen, pause menu and settings.
///   - Title screen when the game starts: the camera circles the boat over the live ocean. Start / Settings / Quit.
///   - [Esc] while playing: pause menu (the game freezes). Resume / Settings / Quit to Title.
///   - Settings: Controls, Display, Audio, Interface pages (GameSettings saves them).
/// While a menu is open, mouse look, movement and weapons are switched off and the cursor is free.
/// Created automatically in any scene that has a player, so the scene itself doesn't need changing.
/// To skip the title screen while testing in the editor: Spearfish > Menu > Skip Title Screen In Editor.
/// </summary>
[DefaultExecutionOrder(-50)]
public class GameMenu : MonoBehaviour
{
    public static GameMenu Instance { get; private set; }
    /// <summary>True while the title screen, pause menu or settings are showing.</summary>
    public static bool IsOpen => Instance != null && Instance.state != State.Playing;

    public const string SkipTitlePref = "Spearfish.SkipTitleInEditor";

    enum State { Title, Playing, Paused }
    State state = State.Title;
    bool settingsOpen;
    bool tutorialOpen;
    GameObject tutorialPanel;

    PlayerMovement movement;
    PlayerLook look;
    WeaponAttacks attacks;
    WeaponHolder holder;
    BoatManager boat;
    Camera playerCam, menuCam;
    readonly List<Renderer> hiddenPlayer = new List<Renderer>();
    float orbit;

    GameObject titlePanel, pausePanel, settingsPanel;
    readonly List<GameObject> pages = new List<GameObject>();
    readonly List<Text> tabLabels = new List<Text>();
    readonly List<System.Action> refreshers = new List<System.Action>();

    // ---------- Created automatically ----------

    static bool hooked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; hooked = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        if (!hooked) { SceneManager.sceneLoaded += (s, m) => Spawn(); hooked = true; }
        Spawn();
    }

    static void Spawn()
    {
        if (Instance != null) return;
        if (FindAnyObjectByType<PlayerMovement>() == null) return;   // only in scenes with a player
        new GameObject("Game Menu").AddComponent<GameMenu>();
    }

    // ---------- Life cycle ----------

    void Awake()
    {
        Instance = this;
        GameSettings.EnsureLoaded();
        movement = FindAnyObjectByType<PlayerMovement>();
        look = FindAnyObjectByType<PlayerLook>();
        attacks = FindAnyObjectByType<WeaponAttacks>();
        holder = FindAnyObjectByType<WeaponHolder>();
        boat = FindAnyObjectByType<BoatManager>();
        if (movement != null && movement.playerCamera != null) playerCam = movement.playerCamera.GetComponentInChildren<Camera>(true);
        if (playerCam == null) playerCam = Camera.main;

        BuildUI();
        GameSettings.Apply();

        bool skip = false;
#if UNITY_EDITOR
        skip = UnityEditor.EditorPrefs.GetBool(SkipTitlePref, false);
#endif
        if (skip) StartGame(); else ShowTitle();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }

    void Update()
    {
        if (IsOpen) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }

        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame)
        {
            if (tutorialOpen) CloseTutorial();
            else if (settingsOpen) CloseSettings();
            else if (state == State.Playing) { if (Marketplace.IsOpen) Marketplace.Close(); else Pause(); }
            else if (state == State.Paused) Resume();
        }

        if (menuCam != null) OrbitBoat();
    }

    // ---------- States ----------

    void ShowTitle()
    {
        state = State.Title;
        Time.timeScale = 1f;   // the ocean keeps moving behind the title
        SetGameplay(false);
        ShowMenuCamera(true);
        titlePanel.SetActive(true); pausePanel.SetActive(false); settingsPanel.SetActive(false); settingsOpen = false;
        if (tutorialPanel != null) tutorialPanel.SetActive(false);
        tutorialOpen = false;
    }

    public void StartGame()
    {
        state = State.Playing;
        ShowMenuCamera(false);
        titlePanel.SetActive(false); pausePanel.SetActive(false); settingsPanel.SetActive(false); settingsOpen = false;
        Time.timeScale = 1f;
        SetGameplay(true);
    }

    public void Pause()
    {
        state = State.Paused;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        SetGameplay(false);
        pausePanel.SetActive(true);
    }

    public void Resume()
    {
        state = State.Playing;
        pausePanel.SetActive(false); settingsPanel.SetActive(false); settingsOpen = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        SetGameplay(true);
    }

    public void QuitToTitle()
    {
        GameSettings.Save();
        Time.timeScale = 1f;
        AudioListener.pause = false;
        var scene = SceneManager.GetActiveScene();
        // Reloading the scene resets the dive (catch, money and upgrades aren't saved yet) and shows the title again.
        if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
#if UNITY_EDITOR
        else UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#endif
    }

    public void QuitGame()
    {
        GameSettings.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void OpenTutorial()
    {
        tutorialOpen = true;
        tutorialPanel.SetActive(true);
        titlePanel.SetActive(false); pausePanel.SetActive(false);
    }

    void CloseTutorial()
    {
        tutorialOpen = false;
        tutorialPanel.SetActive(false);
        if (state == State.Title) titlePanel.SetActive(true);
        else if (state == State.Paused) pausePanel.SetActive(true);
    }

    void OpenSettings()
    {
        settingsOpen = true;
        settingsPanel.SetActive(true);
        titlePanel.SetActive(false); pausePanel.SetActive(false);
        foreach (var r in refreshers) r();
    }

    void CloseSettings()
    {
        settingsOpen = false;
        settingsPanel.SetActive(false);
        GameSettings.Save();
        if (state == State.Title) titlePanel.SetActive(true);
        else if (state == State.Paused) pausePanel.SetActive(true);
    }

    // Mouse look, movement and weapons only run while playing; menus get a free cursor.
    void SetGameplay(bool on)
    {
        var dock = movement != null ? movement.GetComponent<BoatDock>() : null;
        bool climbing = dock != null && dock.IsClimbing;   // the climb turns movement back on itself when it's done
        if (movement != null && !(on && climbing)) movement.enabled = on;
        if (look != null) look.enabled = on;
        if (attacks != null) attacks.enabled = on;
        if (holder != null) holder.enabled = on;
        Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !on;
    }

    // ---------- Title camera ----------

    void ShowMenuCamera(bool on)
    {
        if (on && menuCam == null && playerCam != null && boat != null)
        {
            menuCam = new GameObject("Menu Camera").AddComponent<Camera>();
            menuCam.CopyFrom(playerCam);
            menuCam.tag = "MainCamera";   // scripts that look for the main camera keep working
            var src = playerCam.GetUniversalAdditionalCameraData();
            var dst = menuCam.GetUniversalAdditionalCameraData();
            dst.renderPostProcessing = src.renderPostProcessing;
            dst.antialiasing = src.antialiasing;
            dst.volumeLayerMask = src.volumeLayerMask;
            playerCam.enabled = false;
            orbit = 200f;
            OrbitBoat();

            // Hide the diver and what's in their hands: from outside, the first-person body has no head.
            hiddenPlayer.Clear();
            if (movement != null)
                foreach (var r in movement.GetComponentsInChildren<Renderer>())
                    if (r.enabled) { r.enabled = false; hiddenPlayer.Add(r); }
        }
        else if (!on && menuCam != null)
        {
            Destroy(menuCam.gameObject);
            menuCam = null;
            if (playerCam != null) playerCam.enabled = true;
            foreach (var r in hiddenPlayer) if (r != null) r.enabled = true;
            hiddenPlayer.Clear();
        }
    }

    // A slow circle around the boat, a little above the water.
    void OrbitBoat()
    {
        if (boat == null) return;
        orbit += Time.unscaledDeltaTime * 3f;
        Vector3 centre = boat.transform.position;
        Vector3 pos = centre + Quaternion.Euler(0f, orbit, 0f) * new Vector3(0f, 0f, -16f) + Vector3.up * 3.5f;
        menuCam.transform.position = pos;
        menuCam.transform.LookAt(centre + Vector3.up * 1.2f);
    }

    // ---------- UI ----------

    void BuildUI()
    {
        var canvas = new GameObject("Menu Canvas", typeof(RectTransform)).AddComponent<Canvas>();
        canvas.transform.SetParent(transform, false);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvas.gameObject.AddComponent<GraphicRaycaster>();
        var root = canvas.transform;

        // Title: a dark band on the left with the name and three buttons.
        titlePanel = MenuUI.Fill(MenuUI.Rect(root, "Title")).gameObject;
        var band = MenuUI.Image(titlePanel.transform, "Band", new Color(0f, 0.03f, 0.06f, 0.6f));
        MenuUI.Place(band.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(720f, 0f));
        var title = MenuUI.Text(titlePanel.transform, "SPEARFISH", 112, TextAnchor.MiddleLeft, MenuUI.Gold, FontStyle.Bold);
        MenuUI.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(120f, -400f), new Vector2(900f, -260f));
        var tagline = MenuUI.Text(titlePanel.transform, "Dive deep. Catch and survive.", 30, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.8f));
        MenuUI.Place(tagline.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(126f, -450f), new Vector2(900f, -400f));
        Column(titlePanel.transform, 0f, new Vector2(126f, -540f), ("Start", StartGame), ("Tutorial", OpenTutorial), ("Settings", OpenSettings), ("Quit", QuitGame));

        // Pause: the game dimmed behind a centred column.
        pausePanel = MenuUI.Fill(MenuUI.Rect(root, "Pause")).gameObject;
        MenuUI.Fill(MenuUI.Image(pausePanel.transform, "Dim", MenuUI.Dim).rectTransform);
        var paused = MenuUI.Text(pausePanel.transform, "PAUSED", 72, TextAnchor.MiddleCenter, MenuUI.Gold, FontStyle.Bold);
        MenuUI.Centre(paused.rectTransform, new Vector2(0.5f, 0.68f), new Vector2(800f, 100f));
        Column(pausePanel.transform, 0.5f, new Vector2(0f, -470f), ("Resume", Resume), ("How to Play", OpenTutorial), ("Settings", OpenSettings), ("Quit to Title", QuitToTitle));

        BuildSettings(root);
        tutorialPanel = TutorialBook.Create(root, CloseTutorial);
    }

    // A column of big buttons, 360 x 64. x = 0 lines its left edge up at 'offset' from the left of the screen;
    // x = 0.5 centres it. 'offset' is in pixels from the top.
    RectTransform Column(Transform parent, float x, Vector2 offset, params (string label, UnityEngine.Events.UnityAction action)[] buttons)
    {
        var col = MenuUI.Rect(parent, "Buttons");
        col.anchorMin = col.anchorMax = new Vector2(x, 1f);
        col.pivot = new Vector2(x, 1f);
        col.anchoredPosition = offset;
        col.sizeDelta = new Vector2(360f, buttons.Length * 80f);
        for (int i = 0; i < buttons.Length; i++)
        {
            var b = MenuUI.Button(col, buttons[i].label, 30, buttons[i].action);
            MenuUI.Place((RectTransform)b.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -i * 80f - 64f), new Vector2(0f, -i * 80f));
        }
        return col;
    }

    void BuildSettings(Transform root)
    {
        settingsPanel = MenuUI.Fill(MenuUI.Rect(root, "Settings")).gameObject;
        MenuUI.Fill(MenuUI.Image(settingsPanel.transform, "Dim", MenuUI.Dim).rectTransform);
        var box = MenuUI.Image(settingsPanel.transform, "Box", MenuUI.Panel);
        MenuUI.Centre(box.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(1080f, 760f));
        var b = box.transform;

        var head = MenuUI.Text(b, "SETTINGS", 48, TextAnchor.MiddleLeft, MenuUI.Gold, FontStyle.Bold);
        MenuUI.Place(head.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(30f, -80f), new Vector2(-30f, -16f));

        string[] tabs = { "Controls", "Display", "Audio", "Interface" };
        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i;
            var tab = MenuUI.Button(b, tabs[i], 26, () => ShowPage(index), out Text label);
            MenuUI.Place((RectTransform)tab.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f + i * 205f, -140f), new Vector2(225f + i * 205f, -92f));
            tabLabels.Add(label);
            var page = MenuUI.Place(MenuUI.Rect(b, tabs[i] + " Page"), Vector2.zero, Vector2.one, new Vector2(0f, 90f), new Vector2(0f, -160f)).gameObject;
            pages.Add(page);
        }
        BuildControls(pages[0].transform);
        BuildDisplay(pages[1].transform);
        BuildAudio(pages[2].transform);
        BuildInterface(pages[3].transform);

        var back = MenuUI.Button(b, "Back", 28, CloseSettings);
        MenuUI.Place((RectTransform)back.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-250f, 24f), new Vector2(-30f, 76f));
        var reset = MenuUI.Button(b, "Reset to defaults", 22, () => { GameSettings.ResetToDefaults(); foreach (var r in refreshers) r(); });
        MenuUI.Place((RectTransform)reset.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 24f), new Vector2(290f, 76f));

        ShowPage(0);
        settingsPanel.SetActive(false);
    }

    void ShowPage(int index)
    {
        for (int i = 0; i < pages.Count; i++)
        {
            pages[i].SetActive(i == index);
            tabLabels[i].color = i == index ? MenuUI.Gold : Color.white;
        }
    }

    static void Changed() { GameSettings.Apply(); GameSettings.Save(); }

    void SliderRow(Transform page, string label, float y, float min, float max, System.Func<float> get, System.Action<float> set, System.Func<float, string> format)
    {
        MenuUI.Row(page, label, y, 56f, out RectTransform c);
        var valueText = MenuUI.Text(c, format(get()), 24, TextAnchor.MiddleRight, MenuUI.Gold, FontStyle.Bold);
        MenuUI.Place(valueText.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-100f, 0f), Vector2.zero);
        var slider = MenuUI.Slider(c, min, max, get(), v => { set(v); valueText.text = format(v); Changed(); });
        MenuUI.Place((RectTransform)slider.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-120f, 0f));
        refreshers.Add(() => { slider.SetValueWithoutNotify(get()); valueText.text = format(get()); });
    }

    void ToggleRow(Transform page, string label, float y, System.Func<bool> get, System.Action<bool> set)
    {
        MenuUI.Row(page, label, y, 56f, out RectTransform c);
        Text t = null;
        var button = MenuUI.Button(c, get() ? "On" : "Off", 24, () => { set(!get()); Changed(); t.text = get() ? "On" : "Off"; t.color = get() ? MenuUI.Gold : Color.white; }, out t);
        MenuUI.Place((RectTransform)button.transform, new Vector2(0f, 0.1f), new Vector2(0f, 0.9f), Vector2.zero, new Vector2(140f, 0f));
        t.color = get() ? MenuUI.Gold : Color.white;
        refreshers.Add(() => { t.text = get() ? "On" : "Off"; t.color = get() ? MenuUI.Gold : Color.white; });
    }

    void CyclerRow(Transform page, string label, float y, System.Func<string> current, System.Action<int> step)
    {
        MenuUI.Row(page, label, y, 56f, out RectTransform c);
        Text value = null;
        value = MenuUI.Cycler(c, current, d => { step(d); Changed(); value.text = current(); });
        refreshers.Add(() => value.text = current());
    }

    void Note(Transform page, string text, float y, float height)
    {
        var t = MenuUI.Text(page, text, 20, TextAnchor.UpperLeft, new Color(1f, 1f, 1f, 0.6f));
        MenuUI.Place(t.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(30f, -y - height), new Vector2(-30f, -y));
    }

    void BuildControls(Transform p)
    {
        SliderRow(p, "Mouse sensitivity", 10f, 0.1f, 3f, () => GameSettings.MouseSensitivity, v => GameSettings.MouseSensitivity = v, v => v.ToString("0.00") + "x");
        SliderRow(p, "Aiming sensitivity (speargun)", 76f, 0.05f, 1f, () => GameSettings.AimSensitivity, v => GameSettings.AimSensitivity = v, v => Mathf.RoundToInt(v * 100f) + "%");
        ToggleRow(p, "Invert mouse up/down", 142f, () => GameSettings.InvertY, v => GameSettings.InvertY = v);

        var head = MenuUI.Text(p, "CONTROLS", 24, TextAnchor.MiddleLeft, MenuUI.Gold, FontStyle.Bold);
        MenuUI.Place(head.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(30f, -250f), new Vector2(-30f, -216f));
        var left = MenuUI.Text(p,
            "W A S D:  swim / walk\nSpace:  swim up / jump\nCtrl:  swim down\nShift:  sprint\nAlt:  free look\nE:  pick up, climb aboard, marketplace, cooler\nT:  tow a big fish you killed; on the boat, haul it into the cooler\nEsc:  pause",
            20, TextAnchor.UpperLeft, Color.white);
        MenuUI.Place(left.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(30f, -480f), new Vector2(0f, -256f));
        var right = MenuUI.Text(p,
            "1 2 3 4 / scroll:  hands, knife, spear, speargun\nLeft click:  poke / slice / punch / shoot\nRight click (hold):  jab, grab, aim\nBoth buttons (hold):  throw the spear\nR:  reload (hold to reel in)\nQ:  switch ammo\nTab:  belt, weight and air (X drops a fish, F eats it)\nG:  drop your diving weights\nP:  ping your boat (Scout, Speed, Fishing)",
            20, TextAnchor.UpperLeft, Color.white);
        MenuUI.Place(right.rectTransform, new Vector2(0.5f, 1f), new Vector2(1f, 1f), new Vector2(0f, -480f), new Vector2(-30f, -256f));
    }

    void BuildDisplay(Transform p)
    {
        CyclerRow(p, "Quality", 10f, () => GameSettings.QualityName(GameSettings.Quality), d =>
        {
            int n = QualitySettings.names.Length;
            if (n == 0) return;
            int cur = GameSettings.Quality >= 0 ? GameSettings.Quality : QualitySettings.GetQualityLevel();
            GameSettings.Quality = (cur + d + n) % n;
        });
        CyclerRow(p, "Window", 76f, () => GameSettings.Fullscreen ? "Fullscreen" : "Windowed", d => GameSettings.Fullscreen = !GameSettings.Fullscreen);
        ToggleRow(p, "VSync", 142f, () => GameSettings.VSync, v => GameSettings.VSync = v);
        CyclerRow(p, "Frame rate cap", 208f, () => GameSettings.FrameRateName(GameSettings.FrameRateCap), d =>
        {
            var o = GameSettings.FrameRateOptions;
            int i = System.Array.IndexOf(o, GameSettings.FrameRateCap);
            GameSettings.FrameRateCap = o[((i < 0 ? 0 : i) + d + o.Length) % o.Length];
        });
        Note(p, "Window mode only changes in a built game, not in the Unity editor. The frame rate cap is used when VSync is off.", 284f, 60f);
    }

    void BuildAudio(Transform p)
    {
        SliderRow(p, "Master volume", 10f, 0f, 1f, () => GameSettings.MasterVolume, v => GameSettings.MasterVolume = v, v => Mathf.RoundToInt(v * 100f) + "%");
    }

    void BuildInterface(Transform p)
    {
        ToggleRow(p, "Inventory screen (Tab)", 10f, () => GameSettings.ShowCatchPanel, v => GameSettings.ShowCatchPanel = v);
        ToggleRow(p, "Catch pop-ups", 76f, () => GameSettings.ShowCatchPopups, v => GameSettings.ShowCatchPopups = v);
        ToggleRow(p, "Boat marker", 142f, () => GameSettings.ShowBoatMarker, v => GameSettings.ShowBoatMarker = v);
    }
}
