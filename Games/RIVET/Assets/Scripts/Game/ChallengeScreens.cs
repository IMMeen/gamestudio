using System;
using System.Collections.Generic;
using Rivet.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Rivet.Game
{
    // Challenge Mode screens (spec section 9): the challenge list, the 3-2-1 countdown, the on-screen timer,
    // and the results overlay with the top-ten board and the three-letter initials prompt.
    public class ChallengeScreens : MonoBehaviour
    {
        public struct ListEntry { public string name, blurb; public float? best; public bool ghostReady; }

        public event Action<int> Pick;
        public event Action Back, Retry, ToList, ToTitle;
        public event Action<string> InitialsSaved;
        public event Action InitialsSkipped;
        public RivetAudio Audio;

        static readonly Color Amber = new(1f, 0.74f, 0.38f), Cream = new(0.92f, 0.87f, 0.76f), Dim = new(0.62f, 0.58f, 0.52f);
        static readonly Color Green = new(0.45f, 1f, 0.6f), PanelBg = new(0.05f, 0.05f, 0.055f, 0.9f);
        const string Chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

        RectTransform root;
        GameObject listPanel, resultsPanel, timerGroup;
        RectTransform listContent;
        UnityEngine.UI.Button backButton, retryButton;
        TextMeshProUGUI countdownText, timerText, bestText;
        TextMeshProUGUI resTitle, resName, resTime, resCompare, resFalls, boardTitle, boardBody, iniHint;
        GameObject iniRow; readonly TextMeshProUGUI[] slots = new TextMeshProUGUI[3];
        UnityEngine.UI.Button saveButton;
        readonly List<UnityEngine.UI.Button> listButtons = new();

        float countdownLeft = -1, goFlash;
        int lastCount;
        bool entering; char[] ini = { 'A', 'A', 'A' }; int iniPos;

        public bool ResultsOpen => resultsPanel.activeSelf;
        public bool ListOpen => listPanel.activeSelf;
        public bool EnteringInitials => entering;
        public bool CountingDown => countdownLeft > 0;

        public static ChallengeScreens Create(Transform parent)
        {
            var go = new GameObject("Challenge UI");
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<ChallengeScreens>();
            c.Build();
            return c;
        }

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 12;
            var scaler = gameObject.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960, 540); scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            root = (RectTransform)transform;

            // ---- challenge list ----
            listPanel = new GameObject("Challenges", typeof(RectTransform));
            var lp = (RectTransform)listPanel.transform; lp.SetParent(root, false); RivetUI.Stretch(lp);
            RivetUI.Stretch(RivetUI.Img("Wash", lp, new Color(0, 0, 0, 0.55f)).rectTransform);
            var panel = RivetUI.Img("Panel", lp, PanelBg).rectTransform;
            RivetUI.Anchor(panel, new Vector2(0.5f, 0.5f), new Vector2(560, 360));
            listContent = Vertical(panel, 8, new RectOffset(28, 28, 18, 18));
            RivetUI.Label(listContent, "CHALLENGES", 40, Amber, FontStyles.Bold, 50).characterSpacing = 10;
            RivetUI.Label(listContent, "Time trials. Fixed powers, no orbs, your own records.", 13, Dim, FontStyles.Normal, 20);
            listPanel.SetActive(false);

            // ---- countdown + timer (part of the play screen) ----
            countdownText = RivetUI.Label(root, "", 120, Amber, FontStyles.Bold, 160);
            RivetUI.Anchor(countdownText.rectTransform, new Vector2(0.5f, 0.55f), new Vector2(600, 180));
            countdownText.gameObject.SetActive(false);

            timerGroup = new GameObject("Timer", typeof(RectTransform));
            var tg = (RectTransform)timerGroup.transform; tg.SetParent(root, false);
            tg.anchorMin = tg.anchorMax = tg.pivot = new Vector2(1, 1); tg.anchoredPosition = new Vector2(-12, -38); tg.sizeDelta = new Vector2(180, 52);
            timerText = RivetUI.Label(tg, "00:00.00", 28, Green, FontStyles.Bold, 32);
            RivetUI.Corner(timerText.rectTransform, new Vector2(1, 1), Vector2.zero, new Vector2(180, 32));
            timerText.alignment = TextAlignmentOptions.TopRight;
            bestText = RivetUI.Label(tg, "", 12, Dim, FontStyles.Normal, 18);
            RivetUI.Corner(bestText.rectTransform, new Vector2(1, 1), new Vector2(0, -32), new Vector2(180, 18));
            bestText.alignment = TextAlignmentOptions.TopRight;
            timerGroup.SetActive(false);

            // ---- results ----
            resultsPanel = new GameObject("Results", typeof(RectTransform));
            var rp = (RectTransform)resultsPanel.transform; rp.SetParent(root, false); RivetUI.Stretch(rp);
            RivetUI.Stretch(RivetUI.Img("Wash", rp, new Color(0, 0, 0, 0.45f)).rectTransform);
            var rpanel = RivetUI.Img("Panel", rp, PanelBg).rectTransform;
            RivetUI.Anchor(rpanel, new Vector2(0.5f, 0.5f), new Vector2(460, 500));
            var v = Vertical(rpanel, 4, new RectOffset(24, 24, 14, 14));
            resTitle = RivetUI.Label(v, "FINISHED", 38, Amber, FontStyles.Bold, 44); resTitle.characterSpacing = 8;
            resName = RivetUI.Label(v, "", 14, Dim, FontStyles.Normal, 20);
            resTime = RivetUI.Label(v, "", 40, Green, FontStyles.Bold, 46);
            resCompare = RivetUI.Label(v, "", 14, Cream, FontStyles.Normal, 20);
            resFalls = RivetUI.Label(v, "", 13, Dim, FontStyles.Normal, 18);
            boardTitle = RivetUI.Label(v, "", 13, Amber, FontStyles.Normal, 20);

            iniRow = new GameObject("Initials", typeof(RectTransform));
            var ir = (RectTransform)iniRow.transform; ir.SetParent(v, false); RivetUI.Layout(iniRow, 54);
            var hl = iniRow.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hl.childAlignment = TextAnchor.MiddleCenter; hl.spacing = 10; hl.childControlWidth = false; hl.childControlHeight = false; hl.childForceExpandWidth = false;
            for (int i = 0; i < 3; i++)
            {
                var box = RivetUI.Img("Slot", ir, new Color(0.13f, 0.13f, 0.14f));
                box.rectTransform.sizeDelta = new Vector2(44, 52);
                slots[i] = RivetUI.Label(box.transform, "A", 34, Cream, FontStyles.Bold, 52);
                RivetUI.Stretch(slots[i].rectTransform);
            }
            iniHint = RivetUI.Label(v, "Type letters, or Up/Down to change and Left/Right to move. Enter or (A) saves, Esc or (B) skips.", 11, Dim, FontStyles.Normal, 30);
            saveButton = RivetUI.MakeButton(v, "Save", 15, 28, SaveInitials);

            boardBody = RivetUI.Label(v, "", 13, Cream, FontStyles.Normal, 170);
            boardBody.alignment = TextAlignmentOptions.Top;

            retryButton = RivetUI.MakeButton(v, "Try again", 16, 30, () => Retry?.Invoke());
            RivetUI.MakeButton(v, "Challenges", 13, 24, () => ToList?.Invoke());
            RivetUI.MakeButton(v, "Title", 13, 24, () => ToTitle?.Invoke());
            resultsPanel.SetActive(false);
        }

        static RectTransform Vertical(RectTransform parent, float spacing, RectOffset pad)
        {
            var go = new GameObject("Content", typeof(RectTransform));
            var rt = (RectTransform)go.transform; rt.SetParent(parent, false); RivetUI.Stretch(rt);
            var vl = go.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vl.spacing = spacing; vl.padding = pad; vl.childAlignment = TextAnchor.UpperCenter;
            vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            return rt;
        }

        // ---------------- list ----------------
        public void ShowList(IReadOnlyList<ListEntry> entries)
        {
            HideAll();
            foreach (var b in listButtons) Destroy(b.gameObject);
            listButtons.Clear();
            if (backButton) Destroy(backButton.gameObject);
            for (int i = 0; i < entries.Count; i++)
            {
                int idx = i; var e = entries[i];
                string best = e.best.HasValue ? $"Best <b>{Challenges.Clock(e.best.Value)}</b>{(e.ghostReady ? "  ·  ghost ready" : "")}" : "No time yet";
                var b = RivetUI.MakeButton(listContent, $"<size=17>{e.name}</size>\n<size=11>{e.blurb}</size>\n<size=11><color=#9fe6b0>{best}</color></size>", 14, 76, () => Pick?.Invoke(idx));
                listButtons.Add(b);
            }
            backButton = RivetUI.MakeButton(listContent, "Back", 14, 28, () => Back?.Invoke());
            listPanel.SetActive(true);
            Select(listButtons.Count > 0 ? listButtons[0] : backButton);
        }

        public void HideAll()
        {
            listPanel.SetActive(false); resultsPanel.SetActive(false);
            timerGroup.SetActive(false); countdownText.gameObject.SetActive(false);
            countdownLeft = -1; StopInitials();
        }

        // ---------------- play ----------------
        public void StartRun(float? best)
        {
            HideAll();
            timerGroup.SetActive(true);
            bestText.text = best.HasValue ? "BEST " + Challenges.Clock(best.Value) : "";
            timerText.text = Challenges.Clock(0);
            countdownLeft = 3; lastCount = 4; goFlash = 0;
            countdownText.gameObject.SetActive(true);
        }

        public void SetClock(float t) => timerText.text = Challenges.Clock(t);

        // Advances the 3-2-1-Go! countdown; returns true once "Go!" has been reached.
        public bool TickCountdown(float dt)
        {
            if (countdownLeft <= 0) return true;
            countdownLeft -= dt;
            int n = Mathf.CeilToInt(countdownLeft);
            if (countdownLeft <= 0)
            {
                Audio?.Play("go");
                goFlash = 0.8f;
                return true;
            }
            if (n != lastCount) { lastCount = n; Audio?.Play("tick"); }
            // each digit starts big and shrinks
            float k = countdownLeft - Mathf.Floor(countdownLeft);
            countdownText.text = n.ToString();
            countdownText.color = Amber;
            countdownText.rectTransform.localScale = Vector3.one * (0.8f + 0.7f * k);
            return false;
        }

        // ---------------- results ----------------
        public void ShowResults(string name, float time, bool newBest, float? previous, int falls,
                                IReadOnlyList<ChallengeRecords.Entry> board, bool qualifies, string lastInitials)
        {
            timerGroup.SetActive(false); countdownText.gameObject.SetActive(false);
            resTitle.text = newBest && previous.HasValue ? "NEW BEST" : "FINISHED";
            resTitle.color = newBest ? Green : Amber;
            resName.text = name;
            resTime.text = Challenges.Clock(time);
            if (previous.HasValue)
            {
                float d = time - previous.Value;
                resCompare.text = d < 0 ? $"{-d:0.00} s faster" : $"+{d:0.00} s";
            }
            else resCompare.text = "First finish";
            resFalls.text = falls == 1 ? "1 fall" : $"{falls} falls";
            resultsPanel.SetActive(true);

            if (qualifies)
            {
                boardTitle.text = "Top ten on this device: you made the board! Enter your initials.";
                var s = (lastInitials ?? "AAA").ToUpperInvariant().PadRight(3, 'A');
                ini = new[] { Clean(s[0]), Clean(s[1]), Clean(s[2]) }; iniPos = 0;
                StartInitials();
                boardBody.text = "";
            }
            else
            {
                StopInitials();
                ShowBoard(board, null, 0);
                Select(retryButton);
            }
        }

        static char Clean(char c) => Chars.IndexOf(c) >= 0 ? c : 'A';

        public void ShowBoard(IReadOnlyList<ChallengeRecords.Entry> board, string highlightInitials, float highlightTime)
        {
            boardTitle.text = "Top ten on this device";
            if (board.Count == 0) { boardBody.text = "<color=#9e968a>No times yet. Be the first.</color>"; return; }
            var sb = new System.Text.StringBuilder();
            bool marked = false;
            for (int i = 0; i < board.Count; i++)
            {
                var e = board[i];
                bool me = !marked && highlightInitials != null && e.initials == highlightInitials && Mathf.Abs(e.time - highlightTime) < 1e-4f;
                if (me) marked = true;
                string row = $"{i + 1,2}.   {e.initials}   {Challenges.Clock(e.time)}";
                sb.AppendLine(me ? $"<color=#ffbd61>{row}</color>" : row);
            }
            boardBody.text = sb.ToString();
        }

        void StartInitials()
        {
            entering = true;
            iniRow.SetActive(true); iniHint.gameObject.SetActive(true); saveButton.gameObject.SetActive(true);
            boardBody.gameObject.SetActive(false); // the table comes back once the initials are saved or skipped
            if (EventSystem.current) { EventSystem.current.SetSelectedGameObject(null); EventSystem.current.sendNavigationEvents = false; }
            foreach (var d in InputSystem.devices) if (d is Keyboard k) { k.onTextInput -= OnText; k.onTextInput += OnText; }
            DrawInitials();
        }

        void StopInitials()
        {
            entering = false;
            if (iniRow) { iniRow.SetActive(false); iniHint.gameObject.SetActive(false); saveButton.gameObject.SetActive(false); boardBody.gameObject.SetActive(true); }
            foreach (var d in InputSystem.devices) if (d is Keyboard k) k.onTextInput -= OnText;
            if (EventSystem.current) EventSystem.current.sendNavigationEvents = true;
        }

        void OnDestroy() { foreach (var d in InputSystem.devices) if (d is Keyboard k) k.onTextInput -= OnText; }

        void OnText(char c)
        {
            if (!entering) return;
            c = char.ToUpperInvariant(c);
            if (Chars.IndexOf(c) < 0) return;
            ini[iniPos] = c; iniPos = Mathf.Min(2, iniPos + 1);
            Audio?.Play("tick", 0.6f);
            DrawInitials();
        }

        void DrawInitials()
        {
            for (int i = 0; i < 3; i++)
            {
                slots[i].text = ini[i].ToString();
                slots[i].color = i == iniPos ? Amber : Cream;
                slots[i].transform.parent.GetComponent<UnityEngine.UI.Image>().color = i == iniPos ? new Color(0.35f, 0.24f, 0.08f) : new Color(0.13f, 0.13f, 0.14f);
            }
        }

        void Cycle(int d)
        {
            int k = (Chars.IndexOf(ini[iniPos]) + d + Chars.Length) % Chars.Length;
            ini[iniPos] = Chars[k];
            Audio?.Play("tick", 0.5f);
            DrawInitials();
        }

        void SaveInitials()
        {
            if (!entering) return;
            string s = new string(ini);
            StopInitials();
            Audio?.Play("check");
            InitialsSaved?.Invoke(s);
            Select(retryButton);
        }

        void SkipInitials()
        {
            if (!entering) return;
            StopInitials();
            InitialsSkipped?.Invoke();
            Select(retryButton);
        }

        void Select(UnityEngine.UI.Selectable s)
        {
            if (!s || !EventSystem.current) return;
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(s.gameObject);
        }

        // ---------------- per frame ----------------
        void Update()
        {
            float dt = Time.deltaTime;
            if (goFlash > 0)
            {
                goFlash -= dt;
                float k = 1 - goFlash / 0.8f;
                countdownText.text = "Go!"; countdownText.color = new Color(Green.r, Green.g, Green.b, 1 - k);
                countdownText.rectTransform.localScale = Vector3.one * (1 + k * 0.8f);
                if (goFlash <= 0) countdownText.gameObject.SetActive(false);
            }

            if (entering)
            {
                bool up = false, down = false, left = false, right = false, ok = false, skip = false;
                foreach (var d in InputSystem.devices)
                    if (d is Keyboard k)
                    {
                        up |= k.upArrowKey.wasPressedThisFrame; down |= k.downArrowKey.wasPressedThisFrame;
                        left |= k.leftArrowKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame;
                        right |= k.rightArrowKey.wasPressedThisFrame || k.tabKey.wasPressedThisFrame;
                        ok |= k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame;
                        skip |= k.escapeKey.wasPressedThisFrame;
                    }
                var pad = Gamepad.current;
                if (pad != null)
                {
                    up |= pad.dpad.up.wasPressedThisFrame; down |= pad.dpad.down.wasPressedThisFrame;
                    left |= pad.dpad.left.wasPressedThisFrame; right |= pad.dpad.right.wasPressedThisFrame;
                    ok |= pad.buttonSouth.wasPressedThisFrame; skip |= pad.buttonEast.wasPressedThisFrame;
                }
                if (up) Cycle(1); if (down) Cycle(-1);
                if (left) { iniPos = Mathf.Max(0, iniPos - 1); DrawInitials(); }
                if (right) { iniPos = Mathf.Min(2, iniPos + 1); DrawInitials(); }
                if (ok) SaveInitials(); else if (skip) SkipInitials();
                return;
            }

            if ((ResultsOpen || ListOpen) && EventSystem.current && EventSystem.current.currentSelectedGameObject)
            {
                // Space chooses too (Enter and pad A come from the input module)
                bool space = false;
                foreach (var d in InputSystem.devices) if (d is Keyboard k) space |= k.spaceKey.wasPressedThisFrame;
                if (space) { ExecuteEvents.Execute(EventSystem.current.currentSelectedGameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler); return; }
            }
            if (ListOpen && EventSystem.current && !EventSystem.current.currentSelectedGameObject)
                Select(listButtons.Count > 0 ? listButtons[0] : backButton);

            if (ResultsOpen)
            {
                // any key that isn't for moving around the buttons retries
                foreach (var d in InputSystem.devices)
                    if (d is Keyboard k && k.anyKey.wasPressedThisFrame)
                    {
                        bool nav = k.upArrowKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame
                            || k.wKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame
                            || k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame || k.tabKey.wasPressedThisFrame || k.mKey.wasPressedThisFrame;
                        if (!nav) { Retry?.Invoke(); return; }
                    }
            }
        }
    }
}
