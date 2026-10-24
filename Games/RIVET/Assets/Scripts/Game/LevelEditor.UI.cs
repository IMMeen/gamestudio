using System;
using System.Collections.Generic;
using Rivet.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Rivet.Game
{
    // Editor panels: toolbar, tool palette, inspector, status bar, export/import box, and the screens reached from
    // the title (the Edit picker, New level, Import, and the Custom levels list).
    public partial class LevelEditor
    {
        public event Action<int> PlayCustom;
        public event Action Back;

        static readonly Color Bar = new(0.06f, 0.065f, 0.07f, 1f), Btn = new(0.14f, 0.14f, 0.15f, 1f), On = new(0.5f, 0.33f, 0.1f, 1f);
        static readonly Color Ink = new(0.86f, 0.84f, 0.78f), Dim = new(0.6f, 0.58f, 0.54f), Amber = new(1f, 0.74f, 0.38f);

        GameObject ui, pickers, modal;
        RectTransform toolbarRow, palette, inspector, pickerContent;
        TextMeshProUGUI statusText, modalTitle, modalError;
        TMP_InputField modalInput;
        UnityEngine.UI.Button modalPrimary;
        Action modalAction;
        string statusMsg;

        bool ModalOpen => modal && modal.activeSelf;

        void BuildUI()
        {
            var canvasGo = new GameObject("Editor UI", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 15;
            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720); scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            var root = (RectTransform)canvasGo.transform;

            // ---- editing screen ----
            ui = new GameObject("Editing", typeof(RectTransform));
            var u = (RectTransform)ui.transform; u.SetParent(root, false); RivetUI.Stretch(u);

            var top = RivetUI.Img("Toolbar", u, Bar).rectTransform;
            top.anchorMin = new Vector2(0, 1); top.anchorMax = new Vector2(1, 1); top.pivot = new Vector2(0.5f, 1); top.sizeDelta = new Vector2(0, 34); top.anchoredPosition = Vector2.zero;
            top.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;
            toolbarRow = Row(top);

            palette = Panel(u, "Palette", new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), 168, new Vector2(0, -6));
            inspector = Panel(u, "Inspector", new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 0.5f), 240, new Vector2(0, -6));

            var status = RivetUI.Img("Status", u, Bar).rectTransform;
            status.anchorMin = new Vector2(0, 0); status.anchorMax = new Vector2(1, 0); status.pivot = new Vector2(0.5f, 0); status.sizeDelta = new Vector2(0, 26); status.anchoredPosition = Vector2.zero;
            status.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;
            statusText = RivetUI.Label(status, "", 12, Ink, FontStyles.Normal, 26);
            RivetUI.Stretch(statusText.rectTransform); statusText.rectTransform.offsetMin = new Vector2(12, 0);
            statusText.alignment = TextAlignmentOptions.MidlineLeft;

            // ---- export / import box ----
            modal = new GameObject("Modal", typeof(RectTransform));
            var m = (RectTransform)modal.transform; m.SetParent(root, false); RivetUI.Stretch(m);
            var wash = RivetUI.Img("Wash", m, new Color(0, 0, 0, 0.6f)); RivetUI.Stretch(wash.rectTransform); wash.raycastTarget = true;
            var box = RivetUI.Img("Box", m, Bar).rectTransform; RivetUI.Anchor(box, new Vector2(0.5f, 0.5f), new Vector2(720, 420));
            var mv = Column(box, 8, 18);
            modalTitle = RivetUI.Label(mv, "", 26, Amber, FontStyles.Bold, 34);
            modalInput = Input(mv, "", 240, multiline: true);
            modalError = RivetUI.Label(mv, "", 12, new Color(1f, 0.45f, 0.4f), FontStyles.Normal, 18);
            var mrow = Row(Holder(mv, 34));
            modalPrimary = SmallButton(mrow, "OK", () => modalAction?.Invoke(), 160);
            SmallButton(mrow, "Close", CloseModal, 120);
            modal.SetActive(false);

            // ---- screens from the title ----
            pickers = new GameObject("Pickers", typeof(RectTransform));
            var p = (RectTransform)pickers.transform; p.SetParent(root, false); RivetUI.Stretch(p);
            var pw = RivetUI.Img("Wash", p, new Color(0, 0, 0, 0.55f)); RivetUI.Stretch(pw.rectTransform); pw.raycastTarget = true;
            var pbox = RivetUI.Img("Panel", p, new Color(0.05f, 0.05f, 0.055f, 0.94f)).rectTransform;
            RivetUI.Anchor(pbox, new Vector2(0.5f, 0.5f), new Vector2(760, 620));
            pickerContent = Column(pbox, 6, 18);
            pickers.SetActive(false);

            ui.SetActive(false);
        }

        // ---------------- small builders ----------------
        static RectTransform Row(RectTransform parent)
        {
            var go = new GameObject("Row", typeof(RectTransform));
            var rt = (RectTransform)go.transform; rt.SetParent(parent, false); RivetUI.Stretch(rt);
            var hl = go.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hl.spacing = 4; hl.padding = new RectOffset(6, 6, 4, 4); hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childControlWidth = false; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = true;
            return rt;
        }

        static RectTransform Holder(RectTransform parent, float h)
        {
            var go = new GameObject("Holder", typeof(RectTransform)); go.transform.SetParent(parent, false);
            RivetUI.Layout(go, h); return (RectTransform)go.transform;
        }

        static RectTransform Column(RectTransform parent, float spacing, int pad)
        {
            var go = new GameObject("Column", typeof(RectTransform));
            var rt = (RectTransform)go.transform; rt.SetParent(parent, false); RivetUI.Stretch(rt);
            var vl = go.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vl.spacing = spacing; vl.padding = new RectOffset(pad, pad, pad, pad); vl.childAlignment = TextAnchor.UpperCenter;
            vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            return rt;
        }

        static RectTransform Panel(RectTransform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, float width, Vector2 offset)
        {
            var img = RivetUI.Img(name, parent, Bar); img.raycastTarget = true;
            var rt = img.rectTransform;
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
            rt.offsetMin = new Vector2(aMin.x == 0 ? 0 : -width, 26); rt.offsetMax = new Vector2(aMin.x == 0 ? width : 0, -34);
            return Column(rt, 2, 6);
        }

        static UnityEngine.UI.Button SmallButton(RectTransform parent, string text, Action onClick, float width = 0, float height = 24)
        {
            var b = RivetUI.MakeButton(parent, text, 12, height, onClick);
            var le = b.GetComponent<UnityEngine.UI.LayoutElement>();
            if (width > 0) { le.preferredWidth = width; le.minWidth = width; ((RectTransform)b.transform).sizeDelta = new Vector2(width, height); }
            b.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            return b;
        }

        static void SetOn(UnityEngine.UI.Button b, bool on)
        {
            var c = b.colors; c.normalColor = on ? On : Btn; b.colors = c;
        }

        TMP_InputField Input(RectTransform parent, string value, float height, bool multiline = false, Action<string> onEnd = null, bool numeric = false)
        {
            var go = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources());
            go.transform.SetParent(parent, false);
            RivetUI.Layout(go, height);
            go.GetComponent<UnityEngine.UI.Image>().color = new Color(0.02f, 0.025f, 0.03f);
            var f = go.GetComponent<TMP_InputField>();
            foreach (var t in go.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (RivetUI.BodyFont) t.font = RivetUI.BodyFont;
                t.fontSize = multiline ? 11 : 13; t.color = Ink;
            }
            f.lineType = multiline ? TMP_InputField.LineType.MultiLineNewline : TMP_InputField.LineType.SingleLine;
            if (numeric) f.contentType = TMP_InputField.ContentType.DecimalNumber;
            f.text = value;
            if (onEnd != null) f.onEndEdit.AddListener(s => onEnd(s));
            return f;
        }

        void Clear(RectTransform rt) { foreach (Transform c in rt) Destroy(c.gameObject); }

        // ---------------- refresh ----------------
        void RefreshAll() { RefreshToolbar(); RefreshPalette(); RefreshInspector(); Status(); }

        void RefreshToolbar()
        {
            Clear(toolbarRow);
            SmallButton(toolbarRow, "< Exit", () => { Leave(); host.EditorExit(); }, 70);
            var name = RivetUI.Label(toolbarRow, $"{(IsCustom ? "Custom" : builtin == LevelStore.SandboxSlot ? "Sandbox" : "L" + (builtin + 1))}: {(string.IsNullOrEmpty(doc.name) ? "Untitled" : doc.name)}", 13, Amber, FontStyles.Normal, 26);
            name.GetComponent<UnityEngine.UI.LayoutElement>().preferredWidth = 200; ((RectTransform)name.transform).sizeDelta = new Vector2(200, 26);
            name.alignment = TextAlignmentOptions.MidlineLeft;
            SmallButton(toolbarRow, "Undo", Undo, 60);
            SetOn(SmallButton(toolbarRow, "Snap " + (snap ? "on" : "off") + " (G)", () => { snap = !snap; RefreshToolbar(); }, 96), snap);
            SetOn(SmallButton(toolbarRow, "Drop to floor " + (floorSnap ? "on" : "off") + " (F)", () => { floorSnap = !floorSnap; RefreshToolbar(); }, 140), floorSnap);
            SetOn(SmallButton(toolbarRow, "Lighting: " + (lit ? "full" : "in-game") + " (L)", () => { lit = !lit; host.EditorLighting(lit); RefreshToolbar(); }, 140), lit);
            SmallButton(toolbarRow, "Playtest (P)", Playtest, 100);
            if (IsCustom) SmallButton(toolbarRow, deleteArmed ? "Click again to delete" : "Delete level", DeleteLevel, 160);
            else SmallButton(toolbarRow, "Reset level", ResetLevel, 100);
            SmallButton(toolbarRow, "Export", ShowExport, 80);
        }

        void RefreshPalette()
        {
            Clear(palette);
            SetOn(SmallButton(palette, "Select   V", () => SetTool("select"), 0, 20), tool == "select");
            string group = null;
            foreach (var ty in Types)
            {
                if (ty.group == null) continue;
                if (ty.group != group)
                {
                    group = ty.group;
                    var g = RivetUI.Label(palette, group.ToUpperInvariant(), 10, Dim, FontStyles.Normal, 16);
                    g.alignment = TextAlignmentOptions.BottomLeft;
                }
                string hex = ColorUtility.ToHtmlStringRGB(ty.color);
                var id = ty.id;
                var b = SmallButton(palette, $"<color=#{hex}>■</color> {ty.label}   <color=#8a8578>{ty.key}</color>", () => SetTool(id), 0, 20);
                b.GetComponentInChildren<TextMeshProUGUI>().alignment = TextAlignmentOptions.MidlineLeft;
                b.GetComponentInChildren<TextMeshProUGUI>().margin = new Vector4(8, 0, 0, 0);
                SetOn(b, tool == ty.id);
            }
        }

        void RefreshInspector()
        {
            Clear(inspector);
            if (sel.Valid)
            {
                var ty = T(sel.t);
                bool isStart = sel.t == "checkpoint" && doc.checkpoints.Count > 0 && ReferenceEquals(doc.checkpoints[0], sel.o);
                RivetUI.Label(inspector, isStart ? "Player start" : ty.label, 18, ty.color, FontStyles.Bold, 26);
                foreach (var p in ty.props ?? Array.Empty<Prop>()) PropEditor(p);
                var b = BoxOf(sel.t, sel.o);
                RivetUI.Label(inspector, $"x {Mathf.RoundToInt(b.x)}   y {Mathf.RoundToInt(b.y)}   {Mathf.RoundToInt(b.width)} x {Mathf.RoundToInt(b.height)}", 11, Dim, FontStyles.Normal, 18);
                if (sel.t != "exit" && !isStart) SmallButton(inspector, "Delete", DeleteSel, 0, 24);
                if (sel.t == "terrain") RivetUI.Label(inspector, "Built-in shaped terrain can be moved or deleted. Use Ground to add new concrete.", 11, Dim, FontStyles.Normal, 44);
                return;
            }
            RivetUI.Label(inspector, "Level settings", 18, Amber, FontStyles.Bold, 26);
            Field("Name"); Input(inspector, doc.name, 24, onEnd: s => { if (s == doc.name) return; PushUndo(); doc.name = s; Commit(); });
            if (doc.vertical) { Field("Roof height (Y)"); Input(inspector, doc.roof.ToString("0"), 24, onEnd: s => NumSet(s, v => doc.roof = v), numeric: true); }
            else { Field("Level length (px)"); Input(inspector, doc.xMax.ToString("0"), 24, onEnd: s => NumSet(s, v => doc.xMax = v), numeric: true); }
            Cycle("Background", new[] { ("warehouse", "Warehouse"), ("vats", "Warehouse + tanks"), ("tower", "Stacked floors (shaft)") }, doc.backdrop, v => doc.backdrop = v);
            if (!doc.vertical) { Field("Camera ceiling (Y)"); Input(inspector, (doc.camMin ?? -40).ToString("0"), 24, onEnd: s => NumSet(s, v => doc.camMin = v == -40 ? null : v), numeric: true); }
            Cycle("Exit locked until Rivet has", new[] { ("", "Nothing (always open)"), ("jump", "Jump"), ("magnet", "Magnetism"), ("double", "Double jump") }, doc.requires ?? "", v => doc.requires = v);
            if (IsCustom || doc.powers != null)
            {
                RivetUI.Label(inspector, "Rivet starts with", 12, Dim, FontStyles.Normal, 18).alignment = TextAlignmentOptions.BottomLeft;
                doc.powers ??= new LevelDoc.Powers { jump = !doc.noJump };
                Toggle("Jump", doc.powers.jump, v => doc.powers.jump = v);
                Toggle("Magnetism", doc.powers.magnet, v => doc.powers.magnet = v);
                Toggle("Double jump", doc.powers.@double, v => doc.powers.@double = v);
                Toggle("Wall jump", doc.powers.wallJump, v => doc.powers.wallJump = v);
                Toggle("Glide", doc.powers.glide, v => doc.powers.glide = v);
                Toggle("Shield", doc.powers.shield, v => doc.powers.shield = v);
                Toggle("Static burst", doc.powers.burst, v => doc.powers.burst = v);
            }
            RivetUI.Label(inspector, "Pick a tool on the left to add things, or click anything in the level to edit it.", 11, Dim, FontStyles.Normal, 44);
        }

        void Field(string label) { var l = RivetUI.Label(inspector, label, 11, Dim, FontStyles.Normal, 16); l.alignment = TextAlignmentOptions.BottomLeft; }

        void NumSet(string s, Action<float> set)
        {
            if (!float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v)) { RefreshInspector(); return; }
            PushUndo(); set(v); Commit();
        }

        void Toggle(string label, bool value, Action<bool> set)
        {
            var b = SmallButton(inspector, $"{label}: {(value ? "yes" : "no")}", () => { PushUndo(); set(!value); Commit(); }, 0, 24);
            SetOn(b, value);
        }

        void Cycle(string label, (string val, string label)[] options, string current, Action<string> set)
        {
            Field(label);
            int i = Math.Max(0, Array.FindIndex(options, o => o.val == current));
            SmallButton(inspector, options[i].label + "  >", () => { PushUndo(); set(options[(i + 1) % options.Length].val); Commit(); }, 0, 24);
        }

        // One property of the selected element, edited in place (prototype buildInspector).
        void PropEditor(Prop p)
        {
            var o = sel.o; var f = o.GetType().GetField(p.key);
            if (f == null) return;
            object v = f.GetValue(o);
            switch (p.kind)
            {
                case PropKind.Bool:
                    Toggle(p.label, (bool)v, nv => f.SetValue(o, nv));
                    break;
                case PropKind.Select:
                {
                    int i = Math.Max(0, Array.FindIndex(p.options, x => Equals(x.val, v)));
                    Field(p.label);
                    SmallButton(inspector, p.options[i].label + "  >", () =>
                    {
                        PushUndo();
                        var nv = p.options[(i + 1) % p.options.Length].val;
                        f.SetValue(o, Convert.ChangeType(nv, f.FieldType));
                        // picking a power sets the prototype's default price for it
                        if (o is LevelDoc.Bay bay && p.key == "grants") bay.cost = bay.grants switch { "jump" => 6, "magnet" => 20, "double" => 50, _ => bay.cost };
                        Commit();
                    }, 0, 24);
                    break;
                }
                case PropKind.Num:
                    Field(p.label);
                    Input(inspector, Convert.ToSingle(v).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture), 24,
                        onEnd: s => NumSet(s, nv => f.SetValue(o, Convert.ChangeType(nv, f.FieldType))), numeric: true);
                    break;
                default:
                    Field(p.label);
                    Input(inspector, (string)v ?? "", 24, onEnd: s => { if (s == (string)f.GetValue(o)) return; PushUndo(); f.SetValue(o, s); Commit(); });
                    break;
            }
        }

        void Status(string msg = null)
        {
            if (!statusText) return;
            string s = msg ?? "";
            if (s.Length == 0)
            {
                if (tool != "select") s = T(tool).hint + "  Esc returns to Select.";
                else if (sel.Valid) s = "Drag to move. Drag an edge to resize. Arrow keys nudge (Shift = 10px). Delete removes it.";
                else s = "Click anything to select it. Drag empty space, scroll, or use the arrow keys to pan.";
            }
            string saved = IsCustom ? "saved on this computer" : (store.IsEdited(builtin) ? "edits saved on this computer" : "");
            statusText.text = s + (saved.Length > 0 ? "   • " + saved : "");
        }

        // ---------------- level actions ----------------
        bool deleteArmed;

        void ResetLevel()
        {
            if (!store.IsEdited(builtin)) { Status("This level has no edits."); return; }
            PushUndo();
            store.ResetEdit(builtin);
            doc = LevelDoc.FromLevel(LevelStore.Original(builtin)); sel = default;
            Rebuild(); RefreshAll();
            Status("Level reset to its original layout. Undo brings your edits back.");
        }

        void DeleteLevel()
        {
            if (!deleteArmed) { deleteArmed = true; RefreshToolbar(); Status("Deleting a level can’t be undone. Click the button again to confirm."); Invoke(nameof(Disarm), 3f); return; }
            deleteArmed = false;
            store.DeleteCustom(custom);
            Leave();
            ShowPicker();
        }

        void Disarm() { if (deleteArmed) { deleteArmed = false; if (Active) RefreshToolbar(); } }

        void ShowExport()
        {
            modalTitle.text = "EXPORT";
            modalInput.text = doc.ToJson(); modalInput.readOnly = true;
            modalError.text = "Copy this text to share the level, or to bake it into the game.";
            modalPrimary.GetComponentInChildren<TextMeshProUGUI>().text = "Copy";
            modalAction = () => { GUIUtility.systemCopyBuffer = modalInput.text; modalError.text = "Copied to the clipboard."; };
            modal.SetActive(true);
        }

        void ShowImport()
        {
            modalTitle.text = "IMPORT";
            modalInput.readOnly = false; modalInput.text = "";
            modalError.text = "Paste a level exported from the editor (this one or the browser prototype's).";
            modalPrimary.GetComponentInChildren<TextMeshProUGUI>().text = "Import as a new level";
            modalAction = () =>
            {
                try
                {
                    var d = LevelDoc.FromJson(modalInput.text);
                    d.v = 2;
                    int k = store.AddCustom(d);
                    CloseModal();
                    Enter(-1, k);
                }
                catch (Exception) { modalError.text = "That doesn’t look like exported level data."; }
            };
            modal.SetActive(true);
            EventSystem.current?.SetSelectedGameObject(modalInput.gameObject);
        }

        void CloseModal() { modal.SetActive(false); }

        // ---------------- screens from the title ----------------
        void HidePickers() { pickers.SetActive(false); CloseModal(); }

        public void ShowPicker()
        {
            Active = false; ui.SetActive(false);
            pickers.SetActive(true); Clear(pickerContent);
            RivetUI.Label(pickerContent, "EDIT", 40, Amber, FontStyles.Bold, 48).characterSpacing = 10;
            RivetUI.Label(pickerContent, "Choose a level to edit, or build a new one", 13, Dim, FontStyles.Normal, 20);
            int rows = Mathf.CeilToInt((Levels.Count + 1) / 5f);
            var grid = Grid(pickerContent, 5, 132, 44, rows * 48);
            UnityEngine.UI.Button first = null;
            for (int i = 0; i < Levels.Count; i++)
            {
                int idx = i;
                // Deep Storage's sentries, hatches and The Watcher aren't in the editor's documents: built in code only
                bool locked = Levels.IsDeepStorage(i);
                var b = RivetUI.MakeButton(grid, $"<size=14>Level {i + 1}{(locked ? " • built in code" : store.IsEdited(i) ? " • edited" : "")}</size>\n<size=10>{Levels.Get(i).name}</size>", 12, 44, () => Enter(idx, -1));
                b.interactable = !locked;
                if (!locked) first ??= b;
            }
            int sb = LevelStore.SandboxSlot;
            RivetUI.MakeButton(grid, $"<size=14>Sandbox{(store.IsEdited(sb) ? " • edited" : "")}</size>\n<size=10>Every power, every threat</size>", 12, 44, () => Enter(sb, -1));
            if (store.Custom.Count > 0)
            {
                RivetUI.Label(pickerContent, "YOUR LEVELS", 11, Dim, FontStyles.Normal, 18);
                var cg = Grid(pickerContent, 4, 166, 40, Mathf.CeilToInt(store.Custom.Count / 4f) * 44);
                for (int k = 0; k < store.Custom.Count; k++)
                {
                    int kk = k; var d = store.Custom[k];
                    RivetUI.MakeButton(cg, $"<size=13>{(string.IsNullOrEmpty(d.name) ? "Untitled" : d.name)}</size>\n<size=10>{(d.vertical ? "Vertical" : "Horizontal")}</size>", 12, 40, () => Enter(-1, kk));
                }
            }
            var row = Row(Holder(pickerContent, 34)); row.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            SmallButton(row, "New level", ShowNewLevel, 140, 30);
            SmallButton(row, "Import", ShowImport, 120, 30);
            SmallButton(row, "Back", () => { HidePickers(); Back?.Invoke(); }, 120, 30);
            EventSystem.current?.SetSelectedGameObject(first ? first.gameObject : null);
        }

        static RectTransform Grid(RectTransform parent, int cols, float w, float h, float height)
        {
            var go = new GameObject("Grid", typeof(RectTransform)); go.transform.SetParent(parent, false);
            var g = go.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            g.cellSize = new Vector2(w, h); g.spacing = new Vector2(6, 4); g.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount; g.constraintCount = cols;
            g.childAlignment = TextAnchor.UpperCenter;
            RivetUI.Layout(go, height);
            return (RectTransform)go.transform;
        }

        void ShowNewLevel()
        {
            Clear(pickerContent);
            RivetUI.Label(pickerContent, "NEW LEVEL", 36, Amber, FontStyles.Bold, 44).characterSpacing = 8;
            bool vertical = false; string backdrop = "warehouse";
            var powers = new LevelDoc.Powers { jump = true };
            RivetUI.Label(pickerContent, "Name", 12, Dim, FontStyles.Normal, 18);
            var nameIn = Input(pickerContent, $"My level {store.Custom.Count + 1}", 28);
            RivetUI.Label(pickerContent, "Size (px)", 12, Dim, FontStyles.Normal, 18);
            var sizeIn = Input(pickerContent, "4000", 28, numeric: true);
            UnityEngine.UI.Button layoutB = null, backB = null;
            layoutB = SmallButton(pickerContent, "Layout: Horizontal (left to right)", () =>
            {
                vertical = !vertical; backdrop = vertical ? "tower" : "warehouse"; sizeIn.text = vertical ? "2000" : "4000";
                layoutB.GetComponentInChildren<TextMeshProUGUI>().text = vertical ? "Layout: Vertical (climb to the top)" : "Layout: Horizontal (left to right)";
                backB.GetComponentInChildren<TextMeshProUGUI>().text = "Background: " + backdrop;
            }, 0, 28);
            string[] backs = { "warehouse", "vats", "tower" };
            backB = SmallButton(pickerContent, "Background: warehouse", () =>
            {
                backdrop = backs[(Array.IndexOf(backs, backdrop) + 1) % backs.Length];
                backB.GetComponentInChildren<TextMeshProUGUI>().text = "Background: " + backdrop;
            }, 0, 28);
            RivetUI.Label(pickerContent, "Rivet starts with", 12, Dim, FontStyles.Normal, 18);
            void PowerToggle(string label, Func<bool> get, Action<bool> set)
            {
                UnityEngine.UI.Button b = null;
                b = SmallButton(pickerContent, $"{label}: {(get() ? "yes" : "no")}", () => { set(!get()); b.GetComponentInChildren<TextMeshProUGUI>().text = $"{label}: {(get() ? "yes" : "no")}"; SetOn(b, get()); }, 0, 26);
                SetOn(b, get());
            }
            PowerToggle("Jump", () => powers.jump, v => powers.jump = v);
            PowerToggle("Magnetism", () => powers.magnet, v => powers.magnet = v);
            PowerToggle("Double jump", () => powers.@double, v => powers.@double = v);
            var row = Row(Holder(pickerContent, 34)); row.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            SmallButton(row, "Create", () =>
            {
                float size = float.TryParse(sizeIn.text, out var s) ? Mathf.Max(1200, s) : 4000;
                var d = LevelDoc.NewLevel(string.IsNullOrWhiteSpace(nameIn.text) ? "Untitled" : nameIn.text.Trim(), vertical, size, backdrop, powers);
                Enter(-1, store.AddCustom(d));
            }, 140, 30);
            SmallButton(row, "Cancel", ShowPicker, 120, 30);
        }

        // Title > Custom levels: pick one of your levels to play.
        public void ShowCustomList()
        {
            Active = false; ui.SetActive(false);
            pickers.SetActive(true); Clear(pickerContent);
            RivetUI.Label(pickerContent, "CUSTOM LEVELS", 36, Amber, FontStyles.Bold, 44).characterSpacing = 8;
            UnityEngine.UI.Button first = null;
            for (int k = 0; k < store.Custom.Count; k++)
            {
                int kk = k; var d = store.Custom[k];
                var b = RivetUI.MakeButton(pickerContent, $"<size=15>{(string.IsNullOrEmpty(d.name) ? "Untitled" : d.name)}</size>\n<size=10>{(d.vertical ? "Vertical" : "Horizontal")}</size>", 12, 44, () => { HidePickers(); PlayCustom?.Invoke(kk); });
                first ??= b;
            }
            if (store.Custom.Count == 0) RivetUI.Label(pickerContent, "No custom levels yet. Build one in the editor.", 13, Dim, FontStyles.Normal, 22);
            var back = SmallButton(pickerContent, "Back", () => { HidePickers(); Back?.Invoke(); }, 0, 30);
            EventSystem.current?.SetSelectedGameObject((first ? first : back).gameObject);
        }
    }
}
