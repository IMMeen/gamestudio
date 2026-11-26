using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace Rivet.Game
{
    // All runtime UI (spec section 12), built in code: title screen with level select and controls,
    // level-complete panel, "To be continued" screen, and the in-game HUD (level name, orb wallet,
    // banners, height meter, fade). Menus work with mouse, keyboard (arrows/WASD, Enter/Space) and controller.
    [DefaultExecutionOrder(-2000)]
    public class RivetUI : MonoBehaviour
    {
        // reference resolution matches the prototype's 960 x 540 logical canvas
        const float RefW = 960, RefH = 540;

        internal static readonly Color Amber = new(1f, 0.74f, 0.38f);
        internal static readonly Color Cream = new(0.92f, 0.87f, 0.76f);
        internal static readonly Color Dim = new(0.62f, 0.58f, 0.52f);
        static readonly Color PanelBg = new(0.05f, 0.05f, 0.055f, 0.88f);
        static readonly Color ButtonBg = new(0.13f, 0.13f, 0.14f, 0.95f);
        static readonly Color ButtonHot = new(0.5f, 0.33f, 0.1f, 1f);
        static readonly Color Green = new(0.45f, 1f, 0.6f);
        static readonly Color Red = new(1f, 0.38f, 0.32f);

        public event Action StartGame, Next, Title, Rooftop, MuteClicked, ChallengeMode, EditMode, CustomLevels, Sandbox, ResumeCheckpoint, RestartLevel;
        UnityEngine.UI.Button customButton, editButton;
        TextMeshProUGUI soundLabel; GameObject soundButton;
        // No text on screen during play (Matt, v0.8.7): no level name, banners, notes or hints; the shafts' height meter,
        // the health hexagons and (since v0.9.1) the orb count under them stay. Menus keep their text.
        public static readonly bool NoText = true;

        internal static TMP_FontAsset DisplayFont, BodyFont;

        // Dynamic TMP font assets built from the imported TTFs (Assets/Art/Fonts).
        public static void SetFonts(Font display, Font body)
        {
            if (display && !DisplayFont) DisplayFont = TMP_FontAsset.CreateFontAsset(display);
            if (body && !BodyFont) BodyFont = TMP_FontAsset.CreateFontAsset(body);
        }
        public event Action<int> SelectLevel;

        RectTransform root;
        GameObject titlePanel, clearedPanel, endPanel, hud, controlsBlock;
        TMPro.TextMeshProUGUI endSub, endTitle; UnityEngine.UI.Image portalFlash; float portalT = -1;
        TextMeshProUGUI controlsToggleLabel;
        UnityEngine.UI.Button startButton, nextButton, endButton, quitButton;
        TextMeshProUGUI clearedName, clearedStats, nextLabel;
        TextMeshProUGUI levelName, wallet, jumpOffline, bannerBig, bannerSmall, walletNote;
        RectTransform walletGroup;
        UnityEngine.UI.Image fadeImage;
        float walletPulse, bannerTime, noteTime;

        RectTransform meter, meterMarker;
        readonly List<UnityEngine.UI.Image> meterTicks = new();

        InputSystemUIInputModule module;
        bool padAwake, reenableModule;

        public bool MenuOpen => titlePanel.activeSelf || options.Active || clearedPanel.activeSelf || endPanel.activeSelf || (gameOverPanel.activeSelf && gameOverT >= GameOverDelay);
        public HealthHud Health { get; private set; }

        public static RivetUI Create(Transform parent, int levelCount, Func<int, string> levelName)
        {
            var go = new GameObject("UI");
            go.transform.SetParent(parent, false);
            var ui = go.AddComponent<RivetUI>();
            ui.Build(levelCount, levelName);
            return ui;
        }

        // ---------------- building ----------------
        void Build(int levelCount, Func<int, string> nameOf)
        {
            EnsureEventSystem();

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            ConfigureScaler(gameObject.AddComponent<UnityEngine.UI.CanvasScaler>(), new Vector2(RefW, RefH));
            gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            root = (RectTransform)transform;

            BuildHud();
            BuildTitle(levelCount, nameOf);
            BuildCleared();
            BuildEnd();
            BuildGameOver();
            options = OptionsMenu.Create(root);
            options.Closed += () => { titlePanel.SetActive(true); Select(optionsButton); };

            // Sound button, top right (M toggles too)
            var sound = MakeButton(root, "Sound: on (M)", 11, 22, () => MuteClicked?.Invoke());
            var srt = (RectTransform)sound.transform;
            srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(1, 1); srt.anchoredPosition = new Vector2(-12, -10); srt.sizeDelta = new Vector2(110, 22);
            sound.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            soundLabel = sound.GetComponentInChildren<TextMeshProUGUI>(); soundButton = sound.gameObject;

            // fade covers everything, never blocks clicks
            fadeImage = Img("Fade", root, Color.black);
            Stretch(fadeImage.rectTransform);
            fadeImage.raycastTarget = false;
        }

        // Every canvas scales with the screen in Expand mode (v0.9.4): the whole reference canvas always fits and the
        // extra space goes to the longer side. With match 0.5 a 21:9 screen (3840 x 1600) left the 960 x 540 canvas only
        // 465 tall, so the 520-tall title panel was cut off top and bottom (and a 5:4 screen cut the width the same way).
        internal static void ConfigureScaler(UnityEngine.UI.CanvasScaler scaler, Vector2 reference)
        {
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = reference;
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;
        }

        void EnsureEventSystem()
        {
            var es = FindAnyObjectByType<EventSystem>();
            if (!es) es = new GameObject("EventSystem").AddComponent<EventSystem>();
            module = es.GetComponent<InputSystemUIInputModule>();
            if (!module)
            {
                foreach (var old in es.GetComponents<BaseInputModule>()) Destroy(old);
                module = es.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }

        void BuildTitle(int levelCount, Func<int, string> nameOf)
        {
            titlePanel = new GameObject("TitleScreen", typeof(RectTransform));
            var tp = (RectTransform)titlePanel.transform; tp.SetParent(root, false); Stretch(tp);
            // dark wash over the level running behind the title
            var wash = Img("Wash", tp, new Color(0, 0, 0, 0.55f)); Stretch(wash.rectTransform);

            var panel = SteelPanel("Panel", tp);
            Anchor(panel, new Vector2(0.5f, 0.5f), new Vector2(940, 520));   // 940 wide since the city's fifteen levels (2026-11-09): fourteen levels a row, three rows for 41 levels and the Sandbox
            TitleBox = panel;
            var v = Vertical(panel, 6, new RectOffset(28, 28, 18, 18));

            Label(v, "RIVET", 72, Amber, FontStyles.Bold, 76).characterSpacing = 18;
            Label(v, "DEEP STORAGE  ·  THE WAREHOUSE  ·  THE CITY", 15, Dim, FontStyles.Normal, 22).characterSpacing = 6;
            Spacer(v, 6);
            startButton = MakeButton(v, "Start the game", 18, 34, () => StartGame?.Invoke());
            challengeButton = MakeButton(v, "Challenge mode", 15, 28, () => ChallengeMode?.Invoke());
            // appears once the rooftop scene has been seen (spec section 8)
            rooftopButton = MakeButton(v, "Rooftop scene", 15, 28, () => Rooftop?.Invoke());
            rooftopButton.gameObject.SetActive(false);
            Spacer(v, 4);
            Label(v, "PICK A LEVEL", 13, Dim, FontStyles.Normal, 18).characterSpacing = 4;

            var grid = new GameObject("Levels", typeof(RectTransform)).GetComponent<RectTransform>();
            grid.SetParent(v, false);
            var gl = grid.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            // fourteen across: Levels 1-41 (Deep Storage, the warehouse, the city), then the Sandbox (every power)
            gl.cellSize = new Vector2(60, 46); gl.spacing = new Vector2(4, 4);
            gl.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = GridCols;
            gl.childAlignment = TextAnchor.UpperCenter;
            int rows = (levelCount + 1 + GridCols - 1) / GridCols;
            Layout(grid.gameObject, rows * 46 + (rows - 1) * 4);
            var levelButtons = new List<UnityEngine.UI.Button>();
            for (int i = 0; i < levelCount; i++)
            {
                int idx = i;
                var b = MakeButton(grid, $"<size=17><b>{i + 1}</b></size>\n<size=9>{nameOf(i).Replace("The ", "")}</size>", 12, 46, () => SelectLevel?.Invoke(idx));
                b.GetComponentInChildren<TextMeshProUGUI>().lineSpacing = -18;
                levelButtons.Add(b);
            }
            sandboxButton = MakeButton(grid, "<size=17><b>S</b></size>\n<size=9>Sandbox</size>", 12, 46, () => Sandbox?.Invoke());
            sandboxButton.GetComponentInChildren<TextMeshProUGUI>().lineSpacing = -18;
            levelButtons.Add(sandboxButton);

            Spacer(v, 4);
            var toggle = MakeButton(v, "Controls  ▼", 14, 26, ToggleControls);
            titleLevels = levelButtons; titleControls = toggle;
            // Custom levels (once any exist) and the hidden Edit button (Shift + I + O)
            var extras = new GameObject("Extras", typeof(RectTransform)).GetComponent<RectTransform>();
            extras.SetParent(v, false); Layout(extras.gameObject, 26);
            extras.GetComponent<UnityEngine.UI.LayoutElement>().flexibleHeight = 0; // keep the row button-high
            var eh = extras.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            eh.spacing = 6; eh.childControlWidth = true; eh.childControlHeight = true; eh.childForceExpandWidth = true;
            customButton = MakeButton(extras, "Custom levels", 14, 26, () => CustomLevels?.Invoke());
            editButton = MakeButton(extras, "Edit", 14, 26, () => EditMode?.Invoke());
            optionsButton = MakeButton(extras, "Options", 14, 26, ShowOptions);
            quitButton = MakeButton(extras, "Quit", 14, 26, QuitGame);
            customButton.gameObject.SetActive(false); editButton.gameObject.SetActive(false);
            WireTitleNavigation(levelButtons, toggle);
            controlsToggleLabel = toggle.GetComponentInChildren<TextMeshProUGUI>();
            var block = Label(v,
                "Roll  ← → / A D / left stick        Jump  Space / ↑ / W / (A)  (hold for higher)\n" +
                "Magnetize in mid-air  X / Shift / (X)        Climb a chain  ↑ ↓        Let go  Space / (A)\n" +
                "Restart from checkpoint  R / Back        Title  Esc / Start        Pick a level  1-9, 0\n" +
                "Static burst  F / (Y)        Ground slam  jump, then F / (Y) in mid-air\n" +
                "Sandbox only:  Wall jump  jump at a wall        Glide  G / RT        Shield  C / LT",
                11, Cream, FontStyles.Normal, 84);
            block.alignment = TextAlignmentOptions.Center;
            controlsBlock = block.gameObject;
            controlsBlock.SetActive(false);
            Label(v, "Menus: arrows / WASD / stick, Enter / Space / (A) to choose", 10, Dim, FontStyles.Italic, 16);
            Label(v, $"Build v{Application.version}", 9, Dim, FontStyles.Normal, 12); // so testers can say which build they played
        }

        const int GridCols = 14;   // 41 levels and the Sandbox in three rows (Deep Storage alone fills the first and half the second)

        // Explicit navigation so the stick/arrows move predictably: Start, then the 7-wide level grid, then Controls.
        void WireTitleNavigation(List<UnityEngine.UI.Button> levels, UnityEngine.UI.Button controls)
        {
            const int cols = GridCols;
            int rows = (levels.Count + cols - 1) / cols;
            UnityEngine.UI.Selectable At(int r, int c) => levels[Mathf.Min(levels.Count - 1, r * cols + Mathf.Clamp(c, 0, cols - 1))];
            for (int i = 0; i < levels.Count; i++)
            {
                int r = i / cols, c = i % cols;
                var nav = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.Explicit, wrapAround = false };
                nav.selectOnUp = r == 0 ? startButton : At(r - 1, c);
                nav.selectOnDown = r == rows - 1 ? controls : At(r + 1, c);
                nav.selectOnLeft = c > 0 ? levels[i - 1] : null;
                nav.selectOnRight = c < cols - 1 && i + 1 < levels.Count ? levels[i + 1] : null;
                levels[i].navigation = nav;
            }
            // vertical chain above the grid: Start, Challenge mode, then Rooftop scene when it's unlocked
            bool roof = rooftopButton.gameObject.activeSelf;
            UnityEngine.UI.Selectable aboveGrid = roof ? rooftopButton : challengeButton;
            for (int c = 0; c < cols && c < levels.Count; c++)
            {
                var nav = levels[c].navigation; nav.selectOnUp = aboveGrid; levels[c].navigation = nav;
            }
            UnityEngine.UI.Navigation Nav(UnityEngine.UI.Selectable up, UnityEngine.UI.Selectable down) =>
                new() { mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down };
            startButton.navigation = Nav(quitButton, challengeButton);
            var belowModes = roof ? (UnityEngine.UI.Selectable)rooftopButton : levels[0];
            challengeButton.navigation = Nav(startButton, belowModes);
            rooftopButton.navigation = Nav(challengeButton, levels[0]);
            // the bottom row: Custom levels and Edit (once unlocked), then Options and Quit; down from any of them wraps to Start
            var row = new List<UnityEngine.UI.Selectable>();
            foreach (var b in new[] { customButton, editButton, optionsButton, quitButton }) if (b && b.gameObject.activeSelf) row.Add(b);
            controls.navigation = Nav(At(rows - 1, 0), row[0]);
            for (int i = 0; i < row.Count; i++)
                row[i].navigation = new UnityEngine.UI.Navigation
                {
                    mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnUp = controls, selectOnDown = startButton,
                    selectOnLeft = i > 0 ? row[i - 1] : null, selectOnRight = i < row.Count - 1 ? row[i + 1] : null,
                };
        }

        OptionsMenu options;
        UnityEngine.UI.Button optionsButton;
        public OptionsMenu Options => options;
        public UnityEngine.UI.Button OptionsButton => optionsButton;
        public UnityEngine.UI.Button QuitButton => quitButton;
        public RectTransform TitleBox { get; private set; }

        public void ShowOptions()
        {
            titlePanel.SetActive(false);
            options.Open();
        }

        static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void SetEditUnlocked(bool on)
        {
            if (editButton.gameObject.activeSelf == on) return;
            editButton.gameObject.SetActive(on);
            WireTitleNavigation(titleLevels, titleControls);
        }

        public void SetCustomAvailable(bool on)
        {
            if (customButton.gameObject.activeSelf == on) return;
            customButton.gameObject.SetActive(on);
            WireTitleNavigation(titleLevels, titleControls);
        }

        List<UnityEngine.UI.Button> titleLevels; UnityEngine.UI.Button titleControls, rooftopButton, challengeButton, sandboxButton;

        public void ShowWallet(bool show) => walletGroup.gameObject.SetActive(show);   // challenges hold no orbs

        public void SetRooftopAvailable(bool available)
        {
            rooftopButton.gameObject.SetActive(available);
            WireTitleNavigation(titleLevels, titleControls);
        }

        void BuildCleared()
        {
            clearedPanel = new GameObject("LevelComplete", typeof(RectTransform));
            var cp = (RectTransform)clearedPanel.transform; cp.SetParent(root, false); Stretch(cp);
            var panel = SteelPanel("Panel", cp);
            Anchor(panel, new Vector2(0.5f, 0.5f), new Vector2(380, 270));
            clearedBox = panel;
            var v = Vertical(panel, 6, new RectOffset(24, 24, 16, 16));
            Label(v, "CLEARED", 40, Green, FontStyles.Bold, 46).characterSpacing = 10;
            clearedName = Label(v, "", 15, Dim, FontStyles.Normal, 22);
            clearedStats = Label(v, "", 15, Cream, FontStyles.Normal, 96);
            clearedStats.alignment = TextAlignmentOptions.Center;
            nextButton = MakeButton(v, "Next level", 17, 32, () => Next?.Invoke());
            nextLabel = nextButton.GetComponentInChildren<TextMeshProUGUI>();
            var title = MakeButton(v, "Title", 14, 26, () => Title?.Invoke());
            nextButton.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnDown = title, selectOnUp = title };
            title.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnUp = nextButton, selectOnDown = nextButton };
            clearedPanel.SetActive(false);
        }

        void BuildEnd()
        {
            endPanel = new GameObject("ToBeContinued", typeof(RectTransform));
            var ep = (RectTransform)endPanel.transform; ep.SetParent(root, false); Stretch(ep);
            Stretch(Img("Black", ep, new Color(0, 0, 0, 0.94f)).rectTransform);
            var v = Vertical(ep, 10, new RectOffset(0, 0, 170, 0));
            endTitle = Label(v, "TO BE CONTINUED", 46, Amber, FontStyles.Bold, 56); endTitle.characterSpacing = 14;
            endSub = Label(v, "End of Act 1", 16, Dim, FontStyles.Normal, 24);
            portalFlash = Img("Portal Flash", ep, new Color(0.6f, 1f, 0.75f, 0)); Stretch(portalFlash.rectTransform); portalFlash.raycastTarget = false; portalFlash.transform.SetAsFirstSibling();
            var holder = new GameObject("ButtonRow", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(v, false); Layout(holder.gameObject, 40);
            var hl = holder.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hl.childAlignment = TextAnchor.MiddleCenter; hl.childControlWidth = false; hl.childForceExpandWidth = false;
            endButton = MakeButton(holder, "Back to title", 16, 34, () => Title?.Invoke());
            ((RectTransform)endButton.transform).sizeDelta = new Vector2(220, 34);
            endPanel.SetActive(false);
        }

        // Game over (Matt, 2026-10-17): the screen dims, then a menu asks whether to resume from the last checkpoint
        // (with the hexagons Rivet had when he reached it), restart the level, or go back to the main menu.
        GameObject gameOverPanel;
        UnityEngine.UI.Image gameOverDim;
        RectTransform gameOverBox;
        UnityEngine.UI.Button resumeButton, restartButton, menuButton;
        TextMeshProUGUI gameOverNote;
        float gameOverT;
        const float GameOverDelay = 0.9f, GameOverDim = 0.7f;

        void BuildGameOver()
        {
            gameOverPanel = new GameObject("GameOver", typeof(RectTransform));
            var gp = (RectTransform)gameOverPanel.transform; gp.SetParent(root, false); Stretch(gp);
            gameOverDim = Img("Dim", gp, new Color(0, 0, 0, 0)); Stretch(gameOverDim.rectTransform);
            gameOverDim.raycastTarget = true;   // the level behind can't be clicked
            var panel = SteelPanel("Panel", gp);
            Anchor(panel, new Vector2(0.5f, 0.5f), new Vector2(400, 236));
            gameOverBox = panel;
            var v = Vertical(panel, 6, new RectOffset(24, 24, 18, 16));
            Label(v, "POWER LOST", 40, Red, FontStyles.Bold, 46).characterSpacing = 10;
            gameOverNote = Label(v, "", 14, Dim, FontStyles.Normal, 40);
            resumeButton = MakeButton(v, "Resume from checkpoint", 17, 32, () => ResumeCheckpoint?.Invoke());
            restartButton = MakeButton(v, "Restart level", 15, 28, () => RestartLevel?.Invoke());
            menuButton = MakeButton(v, "Main menu", 15, 28, () => Title?.Invoke());
            UnityEngine.UI.Navigation Nav(UnityEngine.UI.Selectable up, UnityEngine.UI.Selectable down) =>
                new() { mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down };
            resumeButton.navigation = Nav(menuButton, restartButton);
            restartButton.navigation = Nav(resumeButton, menuButton);
            menuButton.navigation = Nav(restartButton, resumeButton);
            gameOverPanel.SetActive(false);
        }

        // hexagonsAtCheckpoint: what resuming gives back, shown under the title.
        bool gameOverResume = true;
        public void ShowGameOver(float hexagonsAtCheckpoint, bool canResume = true)
        {
            gameOverResume = canResume;
            resumeButton.gameObject.SetActive(canResume);
            static UnityEngine.UI.Navigation N(UnityEngine.UI.Selectable up, UnityEngine.UI.Selectable down) => new() { mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down };
            restartButton.navigation = N(canResume ? resumeButton : menuButton, menuButton);
            menuButton.navigation = N(restartButton, canResume ? resumeButton : restartButton);
            clearedPanel.SetActive(false);
            gameOverPanel.SetActive(true);
            gameOverT = 0;
            gameOverBox.gameObject.SetActive(false);
            gameOverDim.color = new Color(0, 0, 0, 0);
            float h = Mathf.Round(hexagonsAtCheckpoint * 10) / 10;
            string hx = h == Mathf.Floor(h) ? $"{h:0}" : $"{h:0.0}";
            gameOverNote.text = canResume ? $"Rivet is out of energy.\nThe checkpoint gives him back {hx} hexagon{(h == 1 ? "" : "s")}."
                                          : "Rivet is out of energy.\nHe starts the level again with every hexagon.";
            EventSystem.current?.SetSelectedGameObject(null);
        }

        public void HideGameOver() => gameOverPanel.SetActive(false);

        void UpdateGameOver(float dt)
        {
            if (!gameOverPanel.activeSelf) return;
            bool wasShown = gameOverT >= GameOverDelay;
            gameOverT += dt;
            gameOverDim.color = new Color(0, 0, 0, GameOverDim * Mathf.SmoothStep(0, 1, Mathf.Clamp01(gameOverT / GameOverDelay)));
            if (!wasShown && gameOverT >= GameOverDelay)
            {
                gameOverBox.gameObject.SetActive(true);
                gameOverPopT = 0;
                Select(gameOverResume ? resumeButton : restartButton);
            }
            gameOverPopT = Mathf.Min(1, gameOverPopT + dt / 0.15f);
            gameOverBox.localScale = Vector3.one * Overshoot(gameOverPopT);
        }
        float gameOverPopT = 1;

        void BuildHud()
        {
            hud = new GameObject("HUD", typeof(RectTransform));
            var h = (RectTransform)hud.transform; h.SetParent(root, false); Stretch(h);

            levelName = Label(h, "", 15, Cream, FontStyles.Normal, 22);
            Corner(levelName.rectTransform, new Vector2(0, 1), new Vector2(16, -45), new Vector2(520, 22));
            levelName.alignment = TextAlignmentOptions.TopLeft;

            walletGroup = new GameObject("Wallet", typeof(RectTransform)).GetComponent<RectTransform>();
            walletGroup.SetParent(h, false);
            Corner(walletGroup, new Vector2(0, 1), WalletUnderHealth, new Vector2(160, 24));
            // the wallet sits on a small steel plate (art review item 14)
            var plate = Img("Plate", walletGroup, new Color(0.11f, 0.115f, 0.125f, 0.82f));
            plate.sprite = PlateSprite(); plate.type = UnityEngine.UI.Image.Type.Simple;
            Corner(plate.rectTransform, new Vector2(0, 0.5f), new Vector2(-6, 0), new Vector2(86, 28));
            plate.rectTransform.pivot = new Vector2(0, 0.5f);
            var edge = HazardStrip(plate.rectTransform, 3); edge.rectTransform.anchoredPosition = Vector2.zero;
            var icon = Img("OrbIcon", walletGroup, new Color(0.5f, 0.9f, 1f));
            icon.sprite = HexSprite();
            Corner(icon.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(18, 16));
            icon.rectTransform.pivot = new Vector2(0, 0.5f);
            wallet = Label(walletGroup, "0", 18, Cream, FontStyles.Bold, 24);
            Corner(wallet.rectTransform, new Vector2(0, 0.5f), new Vector2(26, 0), new Vector2(120, 24));
            wallet.rectTransform.pivot = new Vector2(0, 0.5f);
            wallet.alignment = TextAlignmentOptions.Left;

            jumpOffline = Label(h, "Jump: offline", 13, Red, FontStyles.Normal, 20);
            Corner(jumpOffline.rectTransform, new Vector2(0, 1), new Vector2(36, -99), new Vector2(200, 20));
            jumpOffline.alignment = TextAlignmentOptions.TopLeft;
            // a warning triangle in front of it
            var warn = Img("Warning", jumpOffline.rectTransform, Red);
            warn.sprite = TriangleSprite();
            Corner(warn.rectTransform, new Vector2(0, 1), new Vector2(-20, 1), new Vector2(15, 13));

            walletNote = Label(h, "", 12, Amber, FontStyles.Italic, 18);
            Corner(walletNote.rectTransform, new Vector2(0, 1), new Vector2(16, -115), new Vector2(360, 18));
            walletNote.alignment = TextAlignmentOptions.TopLeft;

            bannerBig = Label(h, "", 30, Amber, FontStyles.Bold, 40);
            Corner(bannerBig.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -120), new Vector2(900, 40));
            bannerBig.characterSpacing = 6;
            bannerSmall = Label(h, "", 14, Cream, FontStyles.Normal, 22);
            Corner(bannerSmall.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -160), new Vector2(900, 22));

            // height meter for shafts (right edge)
            meter = Img("HeightMeter", h, new Color(1, 1, 1, 0.22f)).rectTransform;
            meter.anchorMin = new Vector2(1, 0); meter.anchorMax = new Vector2(1, 1);
            meter.pivot = new Vector2(0.5f, 0.5f);
            meter.offsetMin = new Vector2(-24, 70); meter.offsetMax = new Vector2(-20, -90);
            meterMarker = Img("You", meter, new Color(1f, 0.6f, 0.25f)).rectTransform;
            meterMarker.sizeDelta = new Vector2(11, 11);
            meterMarker.anchorMin = meterMarker.anchorMax = new Vector2(0.5f, 0);
            var goal = Img("Exit", meter, Green).rectTransform;
            goal.anchorMin = goal.anchorMax = new Vector2(0.5f, 1); goal.sizeDelta = new Vector2(15, 4);
            meter.gameObject.SetActive(false);

            // Rivet's health hexagons, top left above everything else, and the bosses' red ones (HealthHud)
            Health = HealthHud.Create(h);
            if (NoText) foreach (var g in new Component[] { levelName, walletNote, bannerBig, bannerSmall, jumpOffline }) g.gameObject.SetActive(false);
        }

        // The orb wallet sits under the health hexagons, its orb icon in line with them (Matt, v0.9.1).
        public static readonly Vector2 WalletUnderHealth = new(16, -48);
        public RectTransform Wallet => walletGroup;
        public string WalletText => wallet.text;

        // ---------------- public API ----------------
        public void ShowTitle()
        {
            options.gameObject.SetActive(false);
            titlePanel.SetActive(true); clearedPanel.SetActive(false); endPanel.SetActive(false); gameOverPanel.SetActive(false);
            hud.SetActive(false);
            Select(startButton);
        }

        public void HideAll()
        {
            options.gameObject.SetActive(false);
            titlePanel.SetActive(false); clearedPanel.SetActive(false); endPanel.SetActive(false); gameOverPanel.SetActive(false);
            hud.SetActive(false);
            EventSystem.current?.SetSelectedGameObject(null);
        }

        public void ShowGame()
        {
            options.gameObject.SetActive(false);
            titlePanel.SetActive(false); clearedPanel.SetActive(false); endPanel.SetActive(false); gameOverPanel.SetActive(false);
            hud.SetActive(true);
            Health.ResetFeedback();
            EventSystem.current?.SetSelectedGameObject(null);
        }

        public void ShowCleared(string levelTitle, float time, int collected, int total, int carried, int falls, bool last, float target = 0)
        {
            clearedName.text = levelTitle;
            clearedStats.text = $"Time  <b>{time:0.00} s</b>\nOrbs collected  <b>{collected} / {total}</b>\nOrbs carried  <b>{carried}</b>\nFalls  <b>{falls}</b>" + (target > 0 ? $"\nTarget  <b>{target:0} s</b>  " + (time <= target ? "<color=#8CFFB4>beaten</color>" : "<color=#9AA0A6>not yet</color>") : "");
            nextLabel.text = last ? "Continue" : "Next level";
            clearedPanel.SetActive(true);
            popT = 0; // lands with a quick overshoot
            Select(nextButton);
        }

        // The ending (Matt via the project thread): Rivet leaves the city through the portal. A flash of the portal's green washes the
        // screen and fades into the black "to be continued" card.
        public void ShowPortalEnding()
        {
            ShowToBeContinued();
            endTitle.gameObject.SetActive(false); endSub.gameObject.SetActive(false);   // no text on screen (Matt): just the flash fading to black
            portalT = 0; portalFlash.color = new Color(0.6f, 1f, 0.75f, 1);
        }

        public void ShowToBeContinued()
        {
            endSub.text = "End of Act 1"; endTitle.gameObject.SetActive(true); endSub.gameObject.SetActive(true); portalT = -1; if (portalFlash) portalFlash.color = new Color(0.6f, 1f, 0.75f, 0);
            titlePanel.SetActive(false); clearedPanel.SetActive(false); endPanel.SetActive(true);
            hud.SetActive(false);
            Select(endButton);
        }

        public void SetLevel(string title, bool vertical, IReadOnlyList<float> checkpointFractions)
        {
            levelName.text = title;
            meter.gameObject.SetActive(vertical);
            foreach (var t in meterTicks) Destroy(t.gameObject);
            meterTicks.Clear();
            if (!vertical) return;
            foreach (var f in checkpointFractions)
            {
                var tick = Img("Checkpoint", meter, new Color(1, 1, 1, 0.4f));
                tick.rectTransform.anchorMin = tick.rectTransform.anchorMax = new Vector2(0.5f, f);
                tick.rectTransform.sizeDelta = new Vector2(14, 3);
                meterTicks.Add(tick);
            }
        }

        public void UpdateHud(int orbs, bool jumpOff, float heightFraction, IReadOnlyList<bool> checkpointsActive)
        {
            wallet.text = orbs.ToString();
            jumpOffline.gameObject.SetActive(jumpOff && !NoText);
            if (meter.gameObject.activeSelf)
            {
                meterMarker.anchorMin = meterMarker.anchorMax = new Vector2(0.5f, Mathf.Clamp01(heightFraction));
                for (int i = 0; i < meterTicks.Count && i < checkpointsActive.Count; i++)
                    meterTicks[i].color = checkpointsActive[i] ? Amber : new Color(1, 1, 1, 0.4f);
            }
        }

        public void PulseWallet() => walletPulse = 0.35f;

        // A collected orb's spark flies from where it was (screen pixels) to the wallet icon, easing in over 0.35 s,
        // and the wallet pulses when it lands.
        readonly List<(RectTransform rt, Vector2 from, float t)> flights = new();
        public void FlyToWallet(Vector3 screen)
        {
            if (!hud.activeSelf || !walletGroup.gameObject.activeInHierarchy) { PulseWallet(); return; }
            var img = Img("Orb Spark", hud.transform, new Color(0.6f, 0.95f, 1f));
            img.sprite = HexSprite();
            img.rectTransform.sizeDelta = new Vector2(14, 12);
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)hud.transform, screen, null, out var local);
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            img.rectTransform.anchoredPosition = local;
            flights.Add((img.rectTransform, local, 0));
        }

        void UpdateFlights(float dt)
        {
            if (flights.Count == 0) return;
            var icon = walletGroup.Find("OrbIcon") as RectTransform;
            var corners = new Vector3[4]; icon.GetWorldCorners(corners);
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)hud.transform, (corners[0] + corners[2]) / 2, null, out var target);
            for (int i = flights.Count - 1; i >= 0; i--)
            {
                var (rt, from, t) = flights[i];
                t += dt / 0.35f;
                if (t >= 1 || !rt) { if (rt) Destroy(rt.gameObject); flights.RemoveAt(i); PulseWallet(); continue; }
                float k = t * t * t; // ease in: lifts off gently, then snaps into the wallet
                var arc = new Vector2(0, Mathf.Sin(t * Mathf.PI) * 40);
                rt.anchoredPosition = Vector2.Lerp(from, target, k) + arc;
                rt.localScale = Vector3.one * Mathf.Lerp(1.3f, 0.7f, k);
                flights[i] = (rt, from, t);
            }
        }

        public void SetMuted(bool muted) => soundLabel.text = muted ? "Sound: off (M)" : "Sound: on (M)";

        public void Banner(string big, string small, float seconds, Color? color = null)
        {
            bannerBig.text = big; bannerSmall.text = small ?? "";
            bannerBig.color = color ?? Amber;
            bannerTime = seconds;
            bannerPopT = string.IsNullOrEmpty(big) ? 1 : 0;
        }

        public void WalletNote(string text, float seconds) { walletNote.text = text; noteTime = seconds; }

        public float Fade { set => fadeImage.color = new Color(0, 0, 0, Mathf.Clamp01(value)); }

        // ---------------- per frame ----------------
        void Update()
        {
            if (portalT >= 0 && endPanel.activeSelf) { portalT += Time.unscaledDeltaTime; portalFlash.color = new Color(0.6f, 1f, 0.75f, Mathf.Clamp01(1 - (portalT - 0.4f) / 2.6f)); if (portalT > 3.2f) portalT = -1; }
            if (reenableModule) { module.enabled = true; reenableModule = false; }
            if (NoText) soundButton.SetActive(MenuOpen);   // only on the menus; M still toggles the sound in play

            // The first press that wakes a controller is ignored so it can't pick a menu item (spec section 3).
            var pad = Gamepad.current;
            if (pad != null && !padAwake && MenuOpen && AnyPadButton(pad))
            {
                padAwake = true;
                module.enabled = false; reenableModule = true;
                if (!EventSystem.current.currentSelectedGameObject) SelectFirstVisible();
                return;
            }
            if (pad != null && AnyPadButton(pad)) padAwake = true;

            // keep something highlighted while a menu is up (a background click or focus change can clear it)
            if (MenuOpen && EventSystem.current && !EventSystem.current.currentSelectedGameObject) SelectFirstVisible();

            // Space also activates the highlighted button (Enter and pad A come from the input module).
            bool space = false;
            foreach (var d in InputSystem.devices) // any keyboard, not just the last used
                if (d is Keyboard k) space |= k.spaceKey.wasPressedThisFrame;
            if (MenuOpen)
            {
                if (space && EventSystem.current.currentSelectedGameObject)
                    ExecuteEvents.Execute(EventSystem.current.currentSelectedGameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
            }

            float dt = Time.deltaTime; // capped by Unity, so a stalled frame can't skip a whole banner
            // scale-in with overshoot (0.15 s) for the CLEARED panel and banners, so they land with their sound
            popT = Mathf.Min(1, popT + dt / 0.15f); bannerPopT = Mathf.Min(1, bannerPopT + dt / 0.15f);
            if (clearedBox) clearedBox.localScale = Vector3.one * Overshoot(popT);
            bannerBig.rectTransform.localScale = Vector3.one * Overshoot(bannerPopT);
            UpdateFlights(dt);
            UpdateGameOver(dt);
            walletPulse = Mathf.Max(0, walletPulse - dt);
            walletGroup.localScale = Vector3.one * (1 + walletPulse * 0.8f);
            bannerTime = Mathf.Max(0, bannerTime - dt);
            float a = Mathf.Clamp01(bannerTime / 0.4f);
            bannerBig.alpha = a; bannerSmall.alpha = a;
            noteTime = Mathf.Max(0, noteTime - dt);
            walletNote.alpha = Mathf.Clamp01(noteTime / 0.4f);
        }

        RectTransform clearedBox;
        float popT = 1, bannerPopT = 1;

        // 0 -> 1 with a small overshoot past 1 near the end
        static float Overshoot(float t)
        {
            if (t >= 1) return 1;
            const float s = 2.2f; t -= 1;
            return 1 + t * t * ((s + 1) * t + s);
        }

        // A dark brushed-steel panel with a hazard-stripe header bar (menus, level select, CLEARED).
        internal static RectTransform SteelPanel(string name, Transform parent)
        {
            var img = Img(name, parent, new Color(0.13f, 0.135f, 0.145f, 0.94f));
            img.sprite = PlateSprite();
            var header = HazardStrip(img.rectTransform, 6);
            header.rectTransform.anchoredPosition = Vector2.zero;
            return img.rectTransform;
        }

        // A hazard-stripe bar along the top edge of a rect.
        static UnityEngine.UI.RawImage HazardStrip(RectTransform parent, float height)
        {
            var go = new GameObject("Hazard Stripe", typeof(RectTransform), typeof(UnityEngine.UI.RawImage));
            go.transform.SetParent(parent, false);
            var ri = go.GetComponent<UnityEngine.UI.RawImage>();
            ri.texture = SignPlates.HazardTexture(); ri.raycastTarget = false;
            var rt = ri.rectTransform;
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 1); rt.sizeDelta = new Vector2(0, height);
            ri.uvRect = new Rect(0, 0, 40, 1); // stripes repeat along the bar
            ri.color = new Color(1, 1, 1, 0.9f);
            return ri;
        }

        // brushed steel: fine horizontal streaks and a faint vignette, multiplied by the panel colour
        static Sprite plateSprite;
        static Sprite PlateSprite()
        {
            if (plateSprite) return plateSprite;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var rng = new System.Random(3);
            var rows = new float[n]; for (int y = 0; y < n; y++) rows[y] = (float)rng.NextDouble();
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = x / (n - 1f) * 2 - 1, v = y / (n - 1f) * 2 - 1;
                    float streak = 0.9f + 0.1f * rows[y] + 0.04f * Mathf.Sin(x * 0.7f + rows[(y + 7) % n] * 9);
                    float vig = 1 - 0.18f * (u * u + v * v) * 0.5f;
                    float c = Mathf.Clamp01(streak * vig);
                    px[y * n + x] = new Color(c, c, c, 1);
                }
            tex.SetPixels(px); tex.Apply();
            return plateSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        static Sprite triSprite;
        static Sprite TriangleSprite()
        {
            if (triSprite) return triSprite;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n;           // apex at the top
                    bool inside = v > 0.06f && Mathf.Abs(u - 0.5f) < (0.94f - v) * 0.55f;
                    bool bang = Mathf.Abs(u - 0.5f) < 0.05f && ((v > 0.32f && v < 0.68f) || (v > 0.16f && v < 0.25f));
                    px[y * n + x] = inside && !bang ? Color.white : new Color(1, 1, 1, 0);
                }
            tex.SetPixels(px); tex.Apply();
            return triSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        static bool AnyPadButton(Gamepad pad) =>
            pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame ||
            pad.buttonNorth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame || pad.dpad.up.wasPressedThisFrame ||
            pad.dpad.down.wasPressedThisFrame || pad.dpad.left.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame;

        void ToggleControls()
        {
            bool open = !controlsBlock.activeSelf;
            controlsBlock.SetActive(open);
            controlsToggleLabel.text = open ? "Controls  ▲" : "Controls  ▼";
        }

        void Select(UnityEngine.UI.Selectable s)
        {
            if (!s) return;
            EventSystem.current?.SetSelectedGameObject(null);
            EventSystem.current?.SetSelectedGameObject(s.gameObject);
        }

        void SelectFirstVisible()
        {
            if (options.Active) options.SelectFirst();
            else if (titlePanel.activeSelf) Select(startButton);
            else if (clearedPanel.activeSelf) Select(nextButton);
            else if (endPanel.activeSelf) Select(endButton);
            else if (gameOverPanel.activeSelf && gameOverT >= GameOverDelay) Select(gameOverResume ? resumeButton : restartButton);
        }

        // ---------------- helpers ----------------
        internal static UnityEngine.UI.Image Img(string name, Transform parent, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.color = c; img.raycastTarget = false;
            return img;
        }

        internal static void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }

        internal static void Anchor(RectTransform rt, Vector2 at, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = at; rt.anchoredPosition = Vector2.zero; rt.sizeDelta = size;
        }

        internal static void Corner(RectTransform rt, Vector2 at, Vector2 offset, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = at; rt.anchoredPosition = offset; rt.sizeDelta = size;
        }

        internal static RectTransform Vertical(RectTransform parent, float spacing, RectOffset padding)
        {
            var go = new GameObject("Content", typeof(RectTransform));
            var rt = (RectTransform)go.transform; rt.SetParent(parent, false); Stretch(rt);
            var vl = go.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vl.spacing = spacing; vl.padding = padding; vl.childAlignment = TextAnchor.UpperCenter;
            vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            return rt;
        }

        internal static void Layout(GameObject go, float height)
        {
            var le = go.GetComponent<UnityEngine.UI.LayoutElement>() ?? go.AddComponent<UnityEngine.UI.LayoutElement>();
            le.preferredHeight = height; le.minHeight = height;
        }

        static void Spacer(Transform parent, float h)
        {
            var go = new GameObject("Spacer", typeof(RectTransform)); go.transform.SetParent(parent, false); Layout(go, h);
        }

        internal static TextMeshProUGUI Label(Transform parent, string text, float size, Color color, FontStyles style, float height)
        {
            var go = new GameObject("Label", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            // bold text uses the stencil display face (spec section 10), everything else the typewriter face
            bool display = (style & FontStyles.Bold) != 0 && DisplayFont;
            if (display) { t.font = DisplayFont; style &= ~FontStyles.Bold; }
            else if (BodyFont) t.font = BodyFont;
            t.text = text; t.fontSize = size; t.color = color; t.fontStyle = style;
            t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            Layout(go, height);
            return t;
        }

        internal static UnityEngine.UI.Button MakeButton(Transform parent, string text, float size, float height, Action onClick)
        {
            var bg = Img("Button", parent, Color.white);
            bg.raycastTarget = true;
            var b = bg.gameObject.AddComponent<UnityEngine.UI.Button>();
            b.colors = ButtonColors();
            if (onClick != null) b.onClick.AddListener(() => onClick());
            Layout(bg.gameObject, height);
            var label = Label(bg.transform, text, size, Cream, FontStyles.Normal, height);
            Stretch(label.rectTransform);
            return b;
        }

        internal static UnityEngine.UI.ColorBlock ButtonColors()
        {
            var colors = UnityEngine.UI.ColorBlock.defaultColorBlock;
            colors.normalColor = ButtonBg; colors.highlightedColor = ButtonHot; colors.selectedColor = ButtonHot;
            colors.pressedColor = new Color(0.75f, 0.5f, 0.18f); colors.disabledColor = new Color(0.1f, 0.1f, 0.1f, 0.6f);
            colors.fadeDuration = 0.06f;
            return colors;
        }

        static Sprite hexSprite;
        static Sprite HexSprite()
        {
            if (hexSprite) return hexSprite;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    // flat-top hexagon with a soft edge
                    float u = (x + 0.5f) / n * 2 - 1, v = (y + 0.5f) / n * 2 - 1;
                    float ax = Mathf.Abs(u), ay = Mathf.Abs(v) * 1.1547f;
                    float d = Mathf.Max(ay, (ax + ay * 0.5f));
                    float a = Mathf.Clamp01((0.95f - d) * 20);
                    float core = d < 0.55f ? 1 : 0.75f;
                    px[y * n + x] = new Color(core, core, core, a);
                }
            tex.SetPixels(px); tex.Apply();
            return hexSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }
    }
}
