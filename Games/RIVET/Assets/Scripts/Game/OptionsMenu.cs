using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Rivet.Game
{
    // The Options menu (v0.9.4), opened from the title. Built from a list of rows (Rows()): a ChoiceRow steps through
    // a list of values (left / right, or click either half), a SliderRow is a bar. To add an option, add a field to
    // GameSettings and a row here. Display changes wait for Apply; the volume is heard and kept as it moves.
    // Back, Esc or (B) leaves without applying. A display change asks "Keep these display settings?" (v0.9.5, Matt):
    // Keep saves it; Revert, Esc / (B) or ten seconds without an answer put the old one back.
    public class OptionsMenu : MonoBehaviour
    {
        public abstract class Row { public string Label; }
        public sealed class ChoiceRow : Row { public Func<IReadOnlyList<string>> Choices; public Func<int> Get; public Action<int> Set; }
        // a save slot (2026-11-04): what it holds, and Save (the game in progress into it) / Load (resume it)
        public sealed class SlotRow : Row { public int Index; }
        public static Func<int, string> SlotText = _ => "Empty";
        public static Func<bool> CanSave = () => false;
        public static Func<int, bool> CanLoad = _ => false;
        public static Func<int, bool> SaveSlot = _ => false;
        public static Action<int> LoadSlot = _ => { };
        public sealed class SliderRow : Row { public int Steps = 20; public Func<float> Get; public Action<float> Set; public Func<float, string> Format; }

        public event Action Closed;
        public GameSettings Pending { get; private set; }
        public bool Active => gameObject.activeSelf;
        public IReadOnlyList<Row> RowList => rows;
        public UnityEngine.UI.Button ApplyButton { get; private set; }
        public UnityEngine.UI.Button BackButton { get; private set; }
        public RectTransform Box { get; private set; }
        public const float ConfirmSeconds = 10;
        public bool Confirming => confirm && confirm.activeSelf;
        public UnityEngine.UI.Button KeepButton { get; private set; }
        public UnityEngine.UI.Button RevertButton { get; private set; }
        GameObject confirm;
        TextMeshProUGUI countdown;
        GameSettings before;
        float confirmT;

        List<(int w, int h)> resolutions = new();
        readonly List<string> resolutionLabels = new();
        List<Row> rows;
        readonly List<Action> refresh = new();
        readonly List<UnityEngine.UI.Selectable> controls = new();

        List<Row> Rows() => new()
        {
            new ChoiceRow
            {
                Label = "Resolution", Choices = () => resolutionLabels,
                Get = () => Mathf.Max(0, resolutions.IndexOf((Pending.Width, Pending.Height))),
                Set = i => (Pending.Width, Pending.Height) = resolutions[i],
            },
            new ChoiceRow
            {
                Label = "Display mode", Choices = () => new[] { "Fullscreen", "Windowed" },
                Get = () => Pending.Fullscreen ? 0 : 1, Set = i => Pending.Fullscreen = i == 0,
            },
            new SliderRow
            {
                Label = "Master volume", Get = () => Pending.MasterVolume, Format = v => $"{Mathf.RoundToInt(v * 100)}%",
                Set = v => { Pending.MasterVolume = GameSettings.Current.MasterVolume = v; GameSettings.ApplyVolume(); },
            },
            new SlotRow { Label = "Save slot 1", Index = 0 },
            new SlotRow { Label = "Save slot 2", Index = 1 },
            new SlotRow { Label = "Save slot 3", Index = 2 },
        };

        public static OptionsMenu Create(RectTransform root)
        {
            var go = new GameObject("OptionsScreen", typeof(RectTransform));
            var rt = (RectTransform)go.transform; rt.SetParent(root, false); RivetUI.Stretch(rt);
            var m = go.AddComponent<OptionsMenu>();
            m.Build(rt);
            go.SetActive(false);
            return m;
        }

        void Build(RectTransform rt)
        {
            Pending = GameSettings.Current.Copy();
            RivetUI.Stretch(RivetUI.Img("Wash", rt, new Color(0, 0, 0, 0.55f)).rectTransform);
            rows = Rows();
            Box = RivetUI.SteelPanel("Panel", rt);
            RivetUI.Anchor(Box, new Vector2(0.5f, 0.5f), new Vector2(680, 150 + rows.Count * 40));
            var v = RivetUI.Vertical(Box, 8, new RectOffset(28, 28, 18, 16));
            RivetUI.Label(v, "OPTIONS", 40, RivetUI.Amber, FontStyles.Bold, 46).characterSpacing = 10;
            foreach (var row in rows) BuildRow(v, row);

            var buttons = new GameObject("Buttons", typeof(RectTransform)).GetComponent<RectTransform>();
            buttons.SetParent(v, false); RivetUI.Layout(buttons.gameObject, 30);
            buttons.GetComponent<UnityEngine.UI.LayoutElement>().flexibleHeight = 0; // keep the row button-high
            var hl = buttons.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hl.spacing = 8; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = true;
            ApplyButton = RivetUI.MakeButton(buttons, "Apply", 15, 30, Apply);
            BackButton = RivetUI.MakeButton(buttons, "Back", 15, 30, Back);
            RivetUI.Label(v, "Left / right to change   ·   Esc / (B) to go back", 10, RivetUI.Dim, FontStyles.Italic, 16);

            // explicit navigation: rows top to bottom, then Apply / Back; down from the buttons wraps to the top
            UnityEngine.UI.Navigation Nav(UnityEngine.UI.Selectable up, UnityEngine.UI.Selectable down) =>
                new() { mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down };
            for (int i = 0; i < controls.Count; i++)
                controls[i].navigation = Nav(i > 0 ? controls[i - 1] : ApplyButton, i < controls.Count - 1 ? controls[i + 1] : ApplyButton);
            var last = controls[controls.Count - 1];
            ApplyButton.navigation = new UnityEngine.UI.Navigation
                { mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnUp = last, selectOnDown = controls[0], selectOnRight = BackButton };
            BackButton.navigation = new UnityEngine.UI.Navigation
                { mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnUp = last, selectOnDown = controls[0], selectOnLeft = ApplyButton };
            BuildConfirm(rt);
        }

        // the "Keep these display settings?" box over the Options menu, in the game-over box's style
        void BuildConfirm(RectTransform rt)
        {
            confirm = new GameObject("Confirm", typeof(RectTransform));
            var cr = (RectTransform)confirm.transform; cr.SetParent(rt, false); RivetUI.Stretch(cr);
            var dim = RivetUI.Img("Dim", cr, new Color(0, 0, 0, 0.6f)); RivetUI.Stretch(dim.rectTransform);
            dim.raycastTarget = true;   // the Options menu behind can't be clicked
            var box = RivetUI.SteelPanel("Panel", cr);
            RivetUI.Anchor(box, new Vector2(0.5f, 0.5f), new Vector2(480, 170));
            var v = RivetUI.Vertical(box, 8, new RectOffset(24, 24, 20, 16));
            RivetUI.Label(v, "KEEP THESE DISPLAY SETTINGS?", 20, RivetUI.Amber, FontStyles.Bold, 30).characterSpacing = 2;
            countdown = RivetUI.Label(v, "", 14, RivetUI.Dim, FontStyles.Normal, 30);
            var buttons = new GameObject("Buttons", typeof(RectTransform)).GetComponent<RectTransform>();
            buttons.SetParent(v, false); RivetUI.Layout(buttons.gameObject, 32);
            buttons.GetComponent<UnityEngine.UI.LayoutElement>().flexibleHeight = 0;
            var hl = buttons.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hl.spacing = 8; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = true;
            KeepButton = RivetUI.MakeButton(buttons, "Keep", 16, 32, Keep);
            RevertButton = RivetUI.MakeButton(buttons, "Revert", 16, 32, Revert);
            KeepButton.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnRight = RevertButton };
            RevertButton.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnLeft = KeepButton };
            confirm.SetActive(false);
        }

        void BuildRow(Transform parent, Row row)
        {
            var line = new GameObject(row.Label, typeof(RectTransform)).GetComponent<RectTransform>();
            line.SetParent(parent, false); RivetUI.Layout(line.gameObject, 32);
            var hl = line.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hl.spacing = 10; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false;
            var label = RivetUI.Label(line, row.Label, 15, RivetUI.Cream, FontStyles.Normal, 32);
            label.alignment = TextAlignmentOptions.Left;
            Width(label.gameObject, 150, 0);

            if (row is ChoiceRow c)
            {
                var bg = RivetUI.Img("Choice", line, Color.white); bg.raycastTarget = true;
                Width(bg.gameObject, 0, 1);
                var cy = bg.gameObject.AddComponent<Cycler>();
                cy.colors = RivetUI.ButtonColors(); cy.targetGraphic = bg;
                var text = RivetUI.Label(bg.transform, "", 15, RivetUI.Cream, FontStyles.Normal, 32); RivetUI.Stretch(text.rectTransform);
                cy.Step = d =>
                {
                    int n = c.Choices().Count; if (n == 0) return;
                    c.Set(((c.Get() + d) % n + n) % n);
                    RefreshAll();
                };
                refresh.Add(() =>
                {
                    var list = c.Choices();
                    text.text = list.Count == 0 ? "-" : $"<color=#9E9485><</color>    {list[Mathf.Clamp(c.Get(), 0, list.Count - 1)]}    <color=#9E9485>></color>";
                });
                controls.Add(cy);
            }
            else if (row is SlotRow sr)
            {
                var info = RivetUI.Label(line, "", 12, RivetUI.Dim, FontStyles.Normal, 32);
                info.alignment = TextAlignmentOptions.Left; Width(info.gameObject, 0, 1);
                var save = RivetUI.MakeButton(line, "Save", 13, 28, () => { if (SaveSlot(sr.Index)) RefreshAll(); });
                var load = RivetUI.MakeButton(line, "Load", 13, 28, () => { if (CanLoad(sr.Index)) LoadSlot(sr.Index); });
                Width(save.gameObject, 64, 0); Width(load.gameObject, 64, 0);
                refresh.Add(() =>
                {
                    info.text = SlotText(sr.Index);
                    save.interactable = CanSave(); load.interactable = CanLoad(sr.Index);
                });
                controls.Add(save); controls.Add(load);
            }
            else if (row is SliderRow s)
            {
                var track = RivetUI.Img("Slider", line, Color.white); track.raycastTarget = true;
                Width(track.gameObject, 0, 1);
                var slider = track.gameObject.AddComponent<UnityEngine.UI.Slider>();
                var fillArea = new GameObject("Fill Area", typeof(RectTransform)).GetComponent<RectTransform>();
                fillArea.SetParent(track.rectTransform, false); RivetUI.Stretch(fillArea);
                fillArea.offsetMin = new Vector2(4, 6); fillArea.offsetMax = new Vector2(-4, -6);
                var fill = RivetUI.Img("Fill", fillArea, RivetUI.Amber);
                fill.rectTransform.sizeDelta = Vector2.zero;
                slider.fillRect = fill.rectTransform;
                slider.targetGraphic = track; slider.colors = RivetUI.ButtonColors();
                slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
                slider.minValue = 0; slider.maxValue = s.Steps; slider.wholeNumbers = true;
                var value = RivetUI.Label(line, "", 15, RivetUI.Cream, FontStyles.Normal, 32);
                Width(value.gameObject, 56, 0); value.alignment = TextAlignmentOptions.Right;
                bool quiet = false;
                slider.onValueChanged.AddListener(x =>
                {
                    if (quiet) return;
                    s.Set(x / s.Steps);
                    value.text = s.Format?.Invoke(x / s.Steps) ?? $"{x / s.Steps:0.00}";
                });
                refresh.Add(() =>
                {
                    quiet = true; slider.value = Mathf.Round(s.Get() * s.Steps); quiet = false;
                    value.text = s.Format?.Invoke(s.Get()) ?? $"{s.Get():0.00}";
                });
                controls.Add(slider);
            }
        }

        static void Width(GameObject go, float preferred, float flexible)
        {
            var le = go.GetComponent<UnityEngine.UI.LayoutElement>() ?? go.AddComponent<UnityEngine.UI.LayoutElement>();
            le.preferredWidth = preferred; le.minWidth = preferred; le.flexibleWidth = flexible;
        }

        void RefreshAll() { foreach (var r in refresh) r(); }

        public void Open()
        {
            Pending = GameSettings.Current.Copy();
            resolutions = GameSettings.Resolutions();
            // the size the game is running at, if it was never chosen (or the monitor doesn't list it)
            if (Pending.Width <= 0 || Pending.Height <= 0) (Pending.Width, Pending.Height) = (Screen.width, Screen.height);
            if (!resolutions.Contains((Pending.Width, Pending.Height)))
            {
                resolutions.Add((Pending.Width, Pending.Height));
                resolutions.Sort((a, b) => a.w != b.w ? a.w.CompareTo(b.w) : a.h.CompareTo(b.h));
            }
            resolutionLabels.Clear();
            foreach (var (w, h) in resolutions) resolutionLabels.Add($"{w} × {h}");
            gameObject.SetActive(true);
            confirm.SetActive(false);
            RefreshAll();
            SelectFirst();
        }

        public void SelectFirst() => Select(Confirming ? KeepButton : controls[0]);

        static void Select(UnityEngine.UI.Selectable s)
        {
            EventSystem.current?.SetSelectedGameObject(null);
            EventSystem.current?.SetSelectedGameObject(s.gameObject);
        }

        // A display change is tried at once but only saved on Keep; anything else is saved straight away.
        public void Apply()
        {
            before = GameSettings.Current.Copy();
            // never chosen: the size the game is running at, so Revert has a size to go back to
            if (before.Width <= 0 || before.Height <= 0) (before.Width, before.Height) = (Screen.width, Screen.height);
            if (Pending.SameDisplay(before))
            {
                GameSettings.Commit(Pending);
                Pending = GameSettings.Current.Copy();
                RefreshAll();
                return;
            }
            GameSettings.Preview(Pending);
            confirmT = ConfirmSeconds;
            confirm.SetActive(true);
            UpdateCountdown();
            Select(KeepButton);
        }

        public void Keep()
        {
            if (!Confirming) return;
            confirm.SetActive(false);
            GameSettings.Commit(Pending);
            Pending = GameSettings.Current.Copy();
            RefreshAll();
            Select(ApplyButton);
        }

        public void Revert()
        {
            if (!Confirming) return;
            confirm.SetActive(false);
            before.MasterVolume = GameSettings.Current.MasterVolume;
            GameSettings.Commit(before);   // the previous display, and the save as it was
            Pending = GameSettings.Current.Copy();
            RefreshAll();
            Select(ApplyButton);
        }

        // ticks the countdown; reverts when it runs out (also called by tests)
        public void TickConfirm(float dt)
        {
            if (!Confirming) return;
            confirmT -= dt;
            if (confirmT <= 0) Revert(); else UpdateCountdown();
        }

        void UpdateCountdown() => countdown.text = $"Going back to the old settings in {Mathf.CeilToInt(confirmT)} s";

        // Unapplied display changes are dropped; the volume was already live, so it is kept.
        public void Back()
        {
            GameSettings.Current.Save();
            Pending = GameSettings.Current.Copy();
            gameObject.SetActive(false);
            Closed?.Invoke();
        }

        void Update()
        {
            bool back = false;
            foreach (var d in InputSystem.devices) // any keyboard, not just the last used
                if (d is Keyboard k) back |= k.escapeKey.wasPressedThisFrame;
            var pad = Gamepad.current;
            if (pad != null) back |= pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame;
            if (Confirming)
            {
                if (back) Revert(); else TickConfirm(Time.unscaledDeltaTime);   // real seconds, whatever the game's time scale
                return;
            }
            if (back) Back();
        }
    }

    // A ChoiceRow's value: left / right (or a click on either half) steps through the choices, Enter / (A) steps on.
    public class Cycler : UnityEngine.UI.Selectable, ISubmitHandler, IPointerClickHandler
    {
        public Action<int> Step;

        public override void OnMove(AxisEventData e)
        {
            if (e.moveDir == MoveDirection.Left) { Step?.Invoke(-1); e.Use(); return; }
            if (e.moveDir == MoveDirection.Right) { Step?.Invoke(1); e.Use(); return; }
            base.OnMove(e);
        }

        public void OnSubmit(BaseEventData e) => Step?.Invoke(1);

        public void OnPointerClick(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.pressEventCamera, out var p);
            Step?.Invoke(p.x < 0 ? -1 : 1);
        }
    }
}
