using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Rivet.Game
{
    // Power tutorial pop-ups (Matt, build v0.9.3): a steel card over the game the first time play begins in Level 1
    // (how to roll) and each time Rivet gains a power (Jump, Double Jump, Ground Slam, Magnetism, Glide, Static Burst).
    // Each shows a picture of Rivet using the power, the controller buttons for it and the keyboard keys beneath. Play
    // is paused while one is open (RivetGame doesn't step the sim); A, Space, Enter or Esc closes it once it has been up
    // for InputLock, so a held or mashed jump can't close it unseen. Each one shows once, ever (PlayerPrefs). These
    // are the one place text shows during play besides the orb count (RivetUI.NoText).
    // A power's card is never lost (v0.9.6, Matt: the Jump card didn't show when he hopped straight onto the exit
    // above the bay): it doesn't open during the exit teleport, and every level start queues the card of each power
    // Rivet owns that hasn't been shown, so one he reached the exit (or quit) before seeing opens in the next level.
    public class PowerTutorial : MonoBehaviour
    {
        public const string PrefsKey = "rivet-tutorials-v1";
        public const float InputLock = 1.2f;   // v0.13.5: was 0.6 s; a player mashing Jump to try the power was closing the card before it could be read
        public const float AtStart = 0.7f, AfterUnlock = 1.1f;   // after the fade-in / the power-online flash

        // the power cards in the order the story grants them, and whether a sim's Rivet has each power
        public static readonly string[] PowerCards = { "jump", "double", "slam", "magnet", "glide", "burst" };
        public static bool Owns(Sim.RivetSim s, string id) => id switch
        {
            "jump" => s.canJump, "double" => s.canDouble, "slam" => s.canSlam, "magnet" => s.canMagnet,
            "glide" => s.canGlide, "burst" => s.canBurst, _ => false,
        };

        public enum Glyph { Pad, Trigger, Stick, DPad, Key, Then, Or }
        public readonly struct Step
        {
            public readonly Glyph glyph; public readonly string label, caption;
            public Step(Glyph g, string label = "", string caption = "") { glyph = g; this.label = label; this.caption = caption; }
        }
        public class Card
        {
            public string id, kicker, title, image, hint;
            public Step[] pad, keys;
        }

        static Step A(string cap = "") => new(Glyph.Pad, "A", cap);
        static Step X(string cap = "") => new(Glyph.Pad, "X", cap);
        static Step Y(string cap = "") => new(Glyph.Pad, "Y", cap);
        static Step K(string k) => new(Glyph.Key, k);   // the pad row carries the captions
        static readonly Step Then = new(Glyph.Then), Or = new(Glyph.Or);

        // The controls are the ones RivetGame.Update reads (spec section 3, v1.17 for the Slam): F / (Y) slams in mid-air
        // once Slam is owned and fires the Static Burst anywhere else.
        public static readonly IReadOnlyDictionary<string, Card> Cards = new Dictionary<string, Card>
        {
            ["move"] = new Card { id = "move", kicker = "CONTROLS", title = "ROLL", image = "move", hint = "Hold a direction to build up speed.",
                pad = new[] { new Step(Glyph.Stick, "L", "left stick"), Or, new Step(Glyph.DPad, "", "d-pad") },
                keys = new[] { K("←"), K("→"), Or, K("A"), K("D") } },
            ["jump"] = new Card { id = "jump", kicker = "NEW POWER", title = "JUMP", image = "jump", hint = "Hold the button for a higher jump.",
                pad = new[] { A() }, keys = new[] { K("Space"), Or, K("↑"), Or, K("W") } },
            ["double"] = new Card { id = "double", kicker = "NEW POWER", title = "DOUBLE JUMP", image = "double", hint = "Jump again in mid-air to go higher.",
                pad = new[] { A(), Then, A("in mid-air") }, keys = new[] { K("Space"), Then, K("Space") } },
            ["magnet"] = new Card { id = "magnet", kicker = "NEW POWER", title = "MAGNETISM", image = "magnet",
                hint = "Jump, then magnetize near a chain to latch on.  ↑ ↓ climb, jump lets go.",
                pad = new[] { A(), Then, X("in mid-air") }, keys = new[] { K("Space"), Then, K("X"), Or, K("Shift") } },
            ["slam"] = new Card { id = "slam", kicker = "NEW POWER", title = "GROUND SLAM", image = "slam",
                hint = "Jump, then slam down: it breaks hatches and crushes sentries.",
                pad = new[] { A(), Then, Y("in mid-air") }, keys = new[] { K("Space"), Then, K("F") } },
            ["glide"] = new Card { id = "glide", kicker = "NEW POWER", title = "GLIDE", image = "glide",
                hint = "After a jump, hold to drift down slowly for up to three seconds.",
                pad = new[] { A(), Then, new Step(Glyph.Trigger, "RT", "hold") }, keys = new[] { K("Space"), Then, K("G") } },
            ["burst"] = new Card { id = "burst", kicker = "NEW POWER", title = "STATIC BURST", image = "burst",
                hint = "Lightning stuns every enemy close around him and shakes off Scampers.",
                pad = new[] { Y("on the ground") }, keys = new[] { K("F") } },
        };

        // Which cards have been seen, as the comma list kept in PlayerPrefs.
        public class Log
        {
            readonly HashSet<string> seen = new();
            public static Log Parse(string s)
            {
                var l = new Log();
                if (!string.IsNullOrEmpty(s)) foreach (var id in s.Split(',')) if (id.Length > 0) l.seen.Add(id.Trim());
                return l;
            }
            public bool Seen(string id) => seen.Contains(id);
            public void Mark(string id) => seen.Add(id);
            public override string ToString() { var l = new List<string>(seen); l.Sort(StringComparer.Ordinal); return string.Join(",", l); }
        }

        Log log;
        bool persist;
        readonly List<(string id, float wait)> queue = new();

        // the card on screen
        RectTransform overlay, box;
        Image dim;
        TextMeshProUGUI kicker, title, hint, footer;
        RawImage picture;
        RectTransform padRow, keyRow;
        float openT, popT;
        public string Showing { get; private set; }
        public string Saved { get; private set; } = "";   // the seen list as last written to the save (when a card is closed)
        public bool Open => Showing != null;
        public bool CanDismiss => Open && openT >= InputLock;

        // Builds the (hidden) card on RivetUI's canvas, under the fade. persist false keeps the seen list in memory only (tests).
        public static PowerTutorial Create(RivetUI ui, bool persist = true)
        {
            var t = ui.gameObject.AddComponent<PowerTutorial>();
            t.persist = persist;
            t.log = Log.Parse(persist ? PlayerPrefs.GetString(PrefsKey, "") : "");
            t.Build((RectTransform)ui.transform);
            return t;
        }

        public bool Seen(string id) => log.Seen(id);

        // Self-test and tests: the seen list lives in memory only (nothing is read from or written to PlayerPrefs) and starts as `seen`.
        public void UseMemoryOnly(string seen)
        {
            persist = false; log = Log.Parse(seen); queue.Clear();
        }

        // Reads the seen list again (a new game wiped it, or a save slot was loaded).
        public void Reload()
        {
            log = Log.Parse(persist ? PlayerPrefs.GetString(PrefsKey, "") : "");
            queue.Clear();
        }

        // Forget every card (they all show again): Shift + R + T on the title, for testing.
        public void ResetSeen()
        {
            log = new Log();
            if (persist) { PlayerPrefs.DeleteKey(PrefsKey); PlayerPrefs.Save(); }
        }

        // Asks for a card to open after wait seconds of play; ignored if it was seen, is queued, or doesn't exist.
        public void Queue(string id, float wait)
        {
            if (!Cards.ContainsKey(id) || log.Seen(id) || Showing == id || queue.Exists(q => q.id == id)) return;
            queue.Add((id, wait));
            Debug.Log($"Power card queued: {id} in {wait:0.0} s");
        }

        public void ClearQueue() => queue.Clear();
        public bool Queued(string id) => queue.Exists(q => q.id == id);

        // As a level's play begins: the queue starts over with Roll in Level 1 and the card of every power Rivet owns
        // that hasn't been shown yet (nothing outside the story: on false).
        public void QueueLevel(bool on, int levelIndex, Sim.RivetSim sim)
        {
            queue.Clear();
            if (!on) return;
            if (levelIndex == 0) Queue("move", AtStart);
            foreach (var id in PowerCards) if (Owns(sim, id)) Queue(id, AtStart);
        }

        // Each frame of play (paused or not). Counts queued cards down and opens the next one due; returns true while a
        // card is on screen, which is when RivetGame holds the sim still. dismiss: a close button went down this frame.
        // hold: nothing may open now (the exit teleport or a bay charging him); a card that falls due waits for it.
        public bool Tick(float dt, bool dismiss, bool hold = false)
        {
            if (Open)
            {
                openT += dt;
                popT = Mathf.Min(1, popT + dt / 0.18f);
                box.localScale = Vector3.one * Overshoot(popT);
                dim.color = new Color(0, 0, 0, 0.62f * Mathf.Clamp01(openT / 0.2f));
                footer.alpha = CanDismiss ? 0.75f + 0.25f * Mathf.Sin(openT * 4) : 0.3f;
                if (dismiss && CanDismiss) Close();
                return Open;
            }
            for (int i = 0; i < queue.Count; i++) queue[i] = (queue[i].id, queue[i].wait - dt);
            if (hold) return false;
            int due = queue.FindIndex(q => q.wait <= 0);
            if (due < 0) return false;
            var id = queue[due].id; queue.RemoveAt(due);
            Show(id);
            return true;
        }

        public void Show(string id)
        {
            var c = Cards[id];
            Showing = id; openT = 0; popT = 0;
            Debug.Log($"Power card opened: {id}");
            log.Mark(id);   // in memory now (it is not queued again); written to the save only when it is closed (v0.13.5: quit or crash with a card open and it shows again)
            kicker.text = c.kicker; title.text = c.title; hint.text = c.hint;
            picture.texture = Picture(c.image);
            Fill(padRow, c.pad, 40);
            Fill(keyRow, c.keys, 26);
            overlay.gameObject.SetActive(true);
            overlay.SetAsLastSibling();
            var fade = overlay.parent.Find("Fade");
            if (fade) fade.SetAsLastSibling();   // the level's fade-in still covers the card
            box.localScale = Vector3.zero;
        }

        public void Close()
        {
            if (Showing != null) Debug.Log($"Power card closed: {Showing} after {openT:0.00} s");
            Saved = log.ToString();
            if (persist) { PlayerPrefs.SetString(PrefsKey, Saved); PlayerPrefs.Save(); }
            Showing = null;
            overlay.gameObject.SetActive(false);
        }

        // ---------------- building ----------------
        static readonly Color Amber = new(1f, 0.74f, 0.38f), Cream = new(0.92f, 0.87f, 0.76f), Dim = new(0.62f, 0.58f, 0.52f);
        static readonly Dictionary<string, Color> PadColors = new()
        {   // the usual face-button colours, so the glyph matches the pad in the player's hands
            ["A"] = new Color(0.36f, 0.74f, 0.27f), ["B"] = new Color(0.86f, 0.27f, 0.22f),
            ["X"] = new Color(0.22f, 0.5f, 0.95f), ["Y"] = new Color(0.96f, 0.76f, 0.18f),
        };
        const float BoxW = 520, BoxH = 452, PicW = 400, PicH = 225;

        void Build(RectTransform root)
        {
            overlay = new GameObject("Power Tutorial", typeof(RectTransform)).GetComponent<RectTransform>();
            overlay.SetParent(root, false); RivetUI.Stretch(overlay);
            dim = RivetUI.Img("Dim", overlay, new Color(0, 0, 0, 0)); RivetUI.Stretch(dim.rectTransform);
            dim.raycastTarget = true;   // the level behind can't be clicked
            box = RivetUI.SteelPanel("Card", overlay);
            RivetUI.Anchor(box, new Vector2(0.5f, 0.5f), new Vector2(BoxW, BoxH));

            float y = -16;
            kicker = Text("Kicker", 11, Dim, FontStyles.Normal, ref y, 16); kicker.characterSpacing = 8;
            title = Text("Title", 30, Amber, FontStyles.Bold, ref y, 38); title.characterSpacing = 10;
            y -= 4;
            // the picture in a thin dark frame with a lit top edge, like a monitor set in the panel
            var frame = RivetUI.Img("Frame", box, new Color(0.03f, 0.03f, 0.035f, 1));
            RivetUI.Corner(frame.rectTransform, new Vector2(0.5f, 1), new Vector2(0, y + 3), new Vector2(PicW + 6, PicH + 6));
            var lip = RivetUI.Img("Lip", frame.rectTransform, new Color(0.45f, 0.47f, 0.5f, 0.8f));
            RivetUI.Corner(lip.rectTransform, new Vector2(0.5f, 0), new Vector2(0, -1), new Vector2(PicW + 6, 1));
            picture = new GameObject("Picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            picture.transform.SetParent(box, false); picture.raycastTarget = false;
            RivetUI.Corner(picture.rectTransform, new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(PicW, PicH));
            y -= PicH + 14;
            padRow = Row("Pad", ref y, 52);
            keyRow = Row("Keys", ref y, 32);
            y -= 2;
            hint = Text("Hint", 13, Cream, FontStyles.Normal, ref y, 20);
            footer = Text("Continue", 12, Dim, FontStyles.Italic, ref y, 18);
            footer.text = "(A) / Space   Continue";
            overlay.gameObject.SetActive(false);
        }

        TextMeshProUGUI Text(string name, float size, Color c, FontStyles style, ref float y, float h)
        {
            var t = RivetUI.Label(box, "", size, c, style, h);
            t.name = name;
            RivetUI.Corner(t.rectTransform, new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(BoxW - 40, h));
            y -= h;
            return t;
        }

        RectTransform Row(string name, ref float y, float h)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(box, false);
            RivetUI.Corner(r, new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(BoxW - 40, h));
            y -= h;
            return r;
        }

        // Lays a row of glyphs out left to right, centred, with captions under the ones that have them.
        static void Fill(RectTransform row, Step[] steps, float size)
        {
            for (int i = row.childCount - 1; i >= 0; i--) DestroyImmediate(row.GetChild(i).gameObject);
            var made = new List<(RectTransform rt, float w)>();
            foreach (var s in steps) made.Add(MakeGlyph(row, s, size));
            const float gap = 8;
            float total = -gap; foreach (var m in made) total += m.w + gap;
            float x = -total / 2;
            foreach (var m in made)
            {
                m.rt.anchorMin = m.rt.anchorMax = new Vector2(0.5f, 1); m.rt.pivot = new Vector2(0, 1);
                m.rt.anchoredPosition = new Vector2(x, 0);
                x += m.w + gap;
            }
        }

        static (RectTransform, float) MakeGlyph(RectTransform row, Step s, float size)
        {
            var holder = new GameObject(s.glyph.ToString(), typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(row, false);
            float w;
            switch (s.glyph)
            {
                case Glyph.Then:
                {   // a small chevron: "and then"
                    w = size * 0.55f;
                    var c = RivetUI.Img("Chevron", holder, Amber); c.sprite = ChevronSprite();
                    Place(c.rectTransform, w, size * 0.3f, size * 0.42f, size);
                    break;
                }
                case Glyph.Or:
                {
                    w = size * 0.4f;
                    var t = RivetUI.Label(holder, "/", size * 0.5f, Dim, FontStyles.Normal, size);
                    Place(t.rectTransform, w, size, w, size);
                    break;
                }
                case Glyph.Pad:
                {   // a round face button in its colour with a dark letter
                    w = size;
                    var b = RivetUI.Img("Button", holder, PadColors.TryGetValue(s.label, out var pc) ? pc : Cream); b.sprite = DiscSprite();
                    Place(b.rectTransform, w, size, size, size);
                    var t = RivetUI.Label(b.rectTransform, s.label, size * 0.55f, new Color(0.06f, 0.06f, 0.07f), FontStyles.Bold, size);
                    RivetUI.Stretch(t.rectTransform);
                    break;
                }
                case Glyph.Trigger:
                {   // a trigger: a rounded tab, wider than tall
                    w = size * 1.35f;
                    var b = RivetUI.Img("Trigger", holder, new Color(0.2f, 0.21f, 0.23f)); b.sprite = KeySprite();
                    b.type = Image.Type.Sliced;
                    Place(b.rectTransform, w, w, size * 0.82f, size);
                    var t = RivetUI.Label(b.rectTransform, s.label, size * 0.4f, Cream, FontStyles.Bold, size);
                    RivetUI.Stretch(t.rectTransform);
                    break;
                }
                case Glyph.Stick:
                {   // the left stick from above: a dark well, the stick cap, and arrows left and right
                    w = size * 1.7f;
                    var well = RivetUI.Img("Well", holder, new Color(0.08f, 0.08f, 0.09f)); well.sprite = DiscSprite();
                    Place(well.rectTransform, w, size, size, size);
                    var cap = RivetUI.Img("Cap", well.rectTransform, new Color(0.3f, 0.31f, 0.34f)); cap.sprite = DiscSprite();
                    RivetUI.Anchor(cap.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(size * 0.62f, size * 0.62f));
                    var t = RivetUI.Label(cap.rectTransform, s.label, size * 0.32f, Cream, FontStyles.Bold, size);
                    RivetUI.Stretch(t.rectTransform);
                    for (int side = -1; side <= 1; side += 2) Arrow(holder, w / 2 + side * size * 0.68f, size / 2, side, size * 0.26f);
                    break;
                }
                case Glyph.DPad:
                {   // a cross with the left and right arms lit
                    w = size;
                    var arm = size * 0.34f;
                    var v = RivetUI.Img("Vertical", holder, new Color(0.17f, 0.17f, 0.19f)); Place(v.rectTransform, w, arm, size, size);
                    var h = RivetUI.Img("Horizontal", holder, new Color(0.36f, 0.37f, 0.4f)); Place(h.rectTransform, w, size, arm, size);
                    for (int side = -1; side <= 1; side += 2) Arrow(holder, w / 2 + side * size * 0.33f, size / 2, side, size * 0.22f);
                    break;
                }
                default:
                {   // a keycap sized to its label
                    w = Mathf.Max(size, size * 0.55f + s.label.Length * size * 0.36f);
                    var b = RivetUI.Img("Key", holder, new Color(0.2f, 0.21f, 0.23f)); b.sprite = KeySprite();
                    b.type = Image.Type.Sliced;
                    Place(b.rectTransform, w, w, size, size);
                    var t = RivetUI.Label(b.rectTransform, s.label, size * 0.5f, Cream, FontStyles.Normal, size);
                    RivetUI.Stretch(t.rectTransform); t.margin = new Vector4(0, 0, 0, size * 0.06f);
                    break;
                }
            }
            if (s.caption.Length > 0)
            {
                var cap = RivetUI.Label(holder, s.caption, 10, Dim, FontStyles.Italic, 12);
                cap.textWrappingMode = TextWrappingModes.NoWrap;
                cap.rectTransform.anchorMin = cap.rectTransform.anchorMax = new Vector2(0.5f, 1);
                cap.rectTransform.pivot = new Vector2(0.5f, 1);
                cap.rectTransform.sizeDelta = new Vector2(120, 12);
                cap.rectTransform.anchoredPosition = new Vector2(0, -size - 1);
            }
            holder.sizeDelta = new Vector2(w, size);
            return (holder, w);
        }

        // centres a w x h rect in a slot slotW x slotH whose top-left is the holder's pivot
        static void Place(RectTransform rt, float slotW, float w, float h, float slotH)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h); rt.anchoredPosition = new Vector2(slotW / 2, -slotH / 2);
        }

        static void Arrow(RectTransform holder, float x, float yDown, int side, float s)
        {
            var a = RivetUI.Img("Arrow", holder, Amber); a.sprite = ChevronSprite();
            a.rectTransform.anchorMin = a.rectTransform.anchorMax = new Vector2(0, 1); a.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            a.rectTransform.sizeDelta = new Vector2(s, s * 1.4f);
            a.rectTransform.anchoredPosition = new Vector2(x, -yDown);
            a.rectTransform.localScale = new Vector3(side, 1, 1);   // the sprite points right
        }

        static readonly Dictionary<string, Texture2D> pictures = new();
        static Texture2D Picture(string name)
        {
            if (pictures.TryGetValue(name, out var t) && t) return t;
            return pictures[name] = Resources.Load<Texture2D>("RivetTutorial/" + name);
        }

        static float Overshoot(float t)
        {
            if (t >= 1) return 1;
            const float s = 2.2f; t -= 1;
            return 1 + t * t * ((s + 1) * t + s);
        }

        // ---------------- sprites ----------------
        static Sprite discSprite, keySprite, chevronSprite;

        // a disc with a soft edge and a faint lit rim at the top, like a moulded button
        static Sprite DiscSprite()
        {
            if (discSprite) return discSprite;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2 - 1, v = (y + 0.5f) / n * 2 - 1, r = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Clamp01((0.97f - r) * 24);
                    float shade = 0.82f + 0.18f * v - (r > 0.8f ? 0.15f * (r - 0.8f) / 0.17f : 0);
                    px[y * n + x] = new Color(shade, shade, shade, a);
                }
            tex.SetPixels(px); tex.Apply();
            return discSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        // a keycap: rounded corners, a lighter top face and a darker lip at the bottom (nine-sliced)
        static Sprite KeySprite()
        {
            if (keySprite) return keySprite;
            const int n = 32; const float rad = 7;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, rad, n - rad), cy = Mathf.Clamp(y + 0.5f, rad, n - rad);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    float a = Mathf.Clamp01((rad - d) * 1.5f);
                    float edge = Mathf.Min(Mathf.Min(x, n - 1 - x), Mathf.Min(y, n - 1 - y));
                    float shade = y < 4 ? 0.55f : edge < 2.5f ? 1.35f : 1f;   // the lip, then a lit bevel round the face
                    px[y * n + x] = new Color(shade / 1.35f, shade / 1.35f, shade / 1.35f, a);
                }
            tex.SetPixels(px); tex.Apply();
            return keySprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(10, 10, 10, 10));
        }

        // a chevron pointing right
        static Sprite ChevronSprite()
        {
            if (chevronSprite) return chevronSprite;
            const int n = 48;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n, v = Mathf.Abs((y + 0.5f) / n - 0.5f) * 2;   // v: 0 on the centre line
                    float d = Mathf.Abs(u - (0.75f - 0.5f * v));                         // distance from the chevron's stroke
                    float a = Mathf.Clamp01((0.16f - d) * 30) * Mathf.Clamp01((0.98f - v) * 20);
                    px[y * n + x] = new Color(1, 1, 1, a);
                }
            tex.SetPixels(px); tex.Apply();
            return chevronSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        // A close button went down this frame: (A), Space, Enter or Esc (Start on a pad).
        public static bool DismissPressed()
        {
            var kb = Keyboard.current; var pad = Gamepad.current;
            return (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
                || (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame))
                || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
        }
    }
}
