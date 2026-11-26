using System;
using System.Collections.Generic;
using Rivet.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Rivet.Game
{
    // What the editor needs from the game: show a document's level, place the camera, playtest, leave.
    public interface IEditorHost
    {
        void EditorShow(LevelDef def);
        RivetSim EditorSim { get; }
        Camera EditorCamera { get; }
        void EditorCamera2D(float camX, float camY);
        void EditorLighting(bool full);
        void EditorPlaytest(LevelDef def);
        void EditorExit();
    }

    // The hidden level editor (spec section 13), a port of the prototype's: tool palette (left), selection or level
    // settings (right), toolbar and status bar. Select (V) to pick, drag to move, drag edges or a chain's hook to
    // resize; arrows nudge (Shift = 10 px); Delete removes; Ctrl+Z undoes up to 100 steps. Snap to a 10 px grid (G),
    // drop objects onto the floor below (F), full lighting or in-game darkness (L), Playtest (P; Esc returns).
    public partial class LevelEditor : MonoBehaviour
    {
        // ---------------- the element types (prototype ED_TYPES) ----------------
        public enum Shape { Rect, Ramp, Span, W, Lift, Chain, Beam, Exit, Bay, Sign, Poly, Pt, Thing }   // Thing: the sandbox's threats
        public enum PropKind { Bool, Num, Text, Select }
        public class Prop
        {
            public readonly string key, label; public readonly PropKind kind; public readonly (object val, string label)[] options;
            public Prop(string key, string label, PropKind kind, (object val, string label)[] options = null) { this.key = key; this.label = label; this.kind = kind; this.options = options; }
        }
        public class ToolType
        {
            public readonly string id, label, group, key, hint; public readonly Color color; public readonly Shape shape; public readonly bool floor; public readonly Prop[] props;
            public ToolType(string id, string label, string group, Color color, Shape shape, string key, string hint, bool floor = false, Prop[] props = null)
            { this.id = id; this.label = label; this.group = group; this.color = color; this.shape = shape; this.key = key; this.hint = hint; this.floor = floor; this.props = props; }
        }

        static readonly (object, string)[] Skills = { ("jump", "Jump"), ("magnet", "Magnetism"), ("double", "Double jump"), ("hexagon6", "Sixth hexagon"), ("glide5", "Glide 5 s") };
        static Color C(int r, int g, int b) => new(r / 255f, g / 255f, b / 255f);

        public static readonly ToolType[] Types =
        {
            new("ground", "Ground", "Terrain", C(205,205,195), Shape.Rect, "1", "Drag to draw concrete: floors, walls, ledges and pillars. Click for a 300px floor block."),
            new("ramp", "Ramp", "Terrain", C(170,185,205), Shape.Ramp, "2", "Drag to size a fallen-panel ramp, or click to drop one on the floor.",
                props: new[] { new Prop("dir", "Direction", PropKind.Select, new (object, string)[] { (1, "Rises to the right"), (-1, "Rises to the left") }) }),
            new("pit", "Pit", "Terrain", C(150,150,170), Shape.Span, "3", "Drag across a floor to cut a bottomless pit into it."),
            new("acid", "Acid pit", "Terrain", C(140,255,70), Shape.Span, "4", "Drag across a gap to fill it with acid. The drag height sets the surface.",
                props: new[] { new Prop("y", "Surface Y", PropKind.Num) }),
            new("gantry", "Gantry", "Platforms", C(160,220,150), Shape.W, "N", "Click to place a gantry. Drag its ends to resize. Rotting ones collapse.",
                props: new[] { new Prop("c", "Rotting", PropKind.Bool) }),
            new("lift", "Lift", "Platforms", C(255,190,90), Shape.Lift, "5", "Click to place a freight lift. Set where it travels in the panel.",
                props: new[] { new Prop("y0", "Start height (Y)", PropKind.Num), new Prop("y1", "End height (Y)", PropKind.Num), new Prop("T", "Round trip (seconds)", PropKind.Num), new Prop("ph", "Timing offset (0-1)", PropKind.Num) }),
            new("chain", "Chain", "Platforms", C(170,150,255), Shape.Chain, "6", "Click where the chain hangs from. Drag its hook to change the length.",
                props: new[] { new Prop("len", "Length", PropKind.Num) }),
            new("crate", "Crate", "Objects", C(205,155,105), Shape.Rect, "7", "Click to drop a crate on the floor, or drag to size one. Crates are solid."),
            new("barrel", "Barrel", "Objects", C(255,210,90), Shape.Pt, "B", "Click to place a barrel. It settles onto the floor below.", floor: true),
            new("sign", "Wall sign", "Objects", C(200,212,188), Shape.Sign, "8", "Click to paint a sign on the wall. Edit its text in the panel.",
                props: new[] { new Prop("text", "Text", PropKind.Text), new Prop("padText", "Text for controller players", PropKind.Text), new Prop("after", "Only after charging", PropKind.Bool) }),
            new("orb", "Orb", "Pickups", C(120,220,255), Shape.Pt, "C", "Click to place an orb."),
            new("lamp", "Hanging lamp", "Lights", C(255,180,120), Shape.Pt, "9", "Click to hang a flickering lamp."),
            new("beam", "Light beam", "Lights", C(215,230,205), Shape.Beam, "0", "Click to open a skylight in the roof. Its beam slants down through the level.",
                props: new[] { new Prop("b", "Broken glass (brighter)", PropKind.Bool) }),
            new("start", "Player start", "Flow", C(242,163,58), Shape.Pt, "S", "Click to move where Rivet starts.", floor: true),
            new("checkpoint", "Checkpoint", "Flow", C(255,197,107), Shape.Pt, "K", "Click to place a checkpoint lantern.", floor: true),
            new("exit", "Exit", "Flow", C(90,255,150), Shape.Exit, "E", "Click to move the exit field.", floor: true),
            new("bay", "Charging bay", "Flow", C(150,230,255), Shape.Bay, "H", "Click to place the charging bay (one per level).",
                props: new[] { new Prop("grants", "Grants", PropKind.Select, Skills), new Prop("cost", "Cost (orbs)", PropKind.Num) }),
            new("loader", "Heavy Loader", "Threats", C(235,185,60), Shape.Thing, "R", "Click a floor to place a Heavy Loader (Corrupted Robot). Set the strip it wanders in the panel; keep it on flat floor.", floor: true,
                props: new[] { new Prop("x0", "Wanders from (X)", PropKind.Num), new Prop("x1", "Wanders to (X)", PropKind.Num),
                    new Prop("dir", "Starts facing", PropKind.Select, new (object, string)[] { (1, "Right"), (-1, "Left") }), new Prop("phase", "Timing offset (0-1)", PropKind.Num) }),
            new("bot", "Patrol bot", "Threats", C(255,95,80), Shape.Thing, "U", "Click to place a crawler on the floor. Set where it patrols to; the same X with a different Y makes a hovering drone.", floor: true,
                props: new[] { new Prop("x1", "Patrols to (X)", PropKind.Num), new Prop("y1", "Patrols to (Y)", PropKind.Num), new Prop("speed", "Speed (px/s)", PropKind.Num), new Prop("phase", "Timing offset (0-1)", PropKind.Num) }),
            new("zapper", "Zapper", "Threats", C(150,210,255), Shape.Thing, "Z", "Click to place a zapper arc from the floor up. Period 0 keeps it always on.",
                props: new[] { new Prop("yTop", "Top (Y)", PropKind.Num), new Prop("period", "Cycle (seconds, 0 = always on)", PropKind.Num), new Prop("onFrac", "Fraction of the cycle on (0-1)", PropKind.Num), new Prop("phase", "Timing offset (0-1)", PropKind.Num) }),
            new("turret", "Turret", "Threats", C(255,140,90), Shape.Thing, "Y", "Click to mount a turret on a wall. It fires bolts the way it faces.",
                props: new[] { new Prop("dir", "Fires", PropKind.Select, new (object, string)[] { (-1, "Left"), (1, "Right") }), new Prop("interval", "Seconds between shots", PropKind.Num),
                    new Prop("speed", "Bolt speed (px/s)", PropKind.Num), new Prop("range", "Range (px)", PropKind.Num), new Prop("phase", "Timing offset (0-1)", PropKind.Num) }),
            new("terrain", "Shaped terrain", null, C(150,150,150), Shape.Poly, null, null),
        };
        static readonly string[] PickOrder = { "terrain", "ground", "beam", "pit", "acid", "ramp", "crate", "lift", "gantry", "chain", "bay", "exit", "checkpoint", "barrel", "lamp", "sign", "zapper", "turret", "bot", "loader", "orb" };
        static readonly string[] DragTools = { "ground", "crate", "ramp", "pit", "acid" };
        public static ToolType T(string id) => Array.Find(Types, t => t.id == id);

        public struct Sel { public string t; public object o; public bool Valid => o != null; }

        // ---------------- state ----------------
        IEditorHost host;
        LevelStore store;
        LevelDoc doc;
        int builtin = -1, custom = -1;
        string tool = "select";
        Sel sel, hover;
        bool snap = true, lit = true, floorSnap = true;
        readonly List<string> undo = new();
        float camX = -100, camY;

        class Drag { public Sel item; public char edge; public Vector2 start; public object orig; public bool moved; }
        Drag drag;
        Vector2? panStart; float panCamX, panCamY;
        Vector2? placeA, placeB;

        public bool Active { get; private set; }
        const float FB = Levels.FB, W = 960, H = 540;
        float Roof => doc.vertical ? doc.roof : 30;

        public static LevelEditor Create(Transform parent, IEditorHost host, LevelStore store)
        {
            var go = new GameObject("Level Editor");
            go.transform.SetParent(parent, false);
            var e = go.AddComponent<LevelEditor>();
            e.host = host; e.store = store;
            e.BuildUI();
            RenderPipelineManager.endCameraRendering += e.DrawOverlay;
            return e;
        }

        void OnDestroy() { RenderPipelineManager.endCameraRendering -= DrawOverlay; }

        // ---------------- entering / leaving ----------------
        public void Enter(int builtinIndex, int customIndex, bool keepCam = false)
        {
            builtin = builtinIndex; custom = customIndex;
            doc = custom >= 0 ? store.Custom[custom].Clone() : store.DocFor(builtin);
            Active = true;
            sel = default; hover = default; drag = null; panStart = null; placeA = null; undo.Clear();
            // a very high camera ceiling (the Sandbox's shafts) would open the view on empty roof, so start level with the floor
            if (!keepCam) { camX = -100; camY = doc.vertical ? 40 : doc.camMin is float cm && cm < -200 ? -40 : (doc.camMin ?? -40); }
            HidePickers();
            ui.SetActive(true);
            Rebuild();
            RefreshAll();
        }

        public void Leave() { Active = false; ui.SetActive(false); HidePickers(); }

        void Rebuild()
        {
            host.EditorShow(doc.ToLevel());
            host.EditorLighting(lit);
        }

        bool IsCustom => custom >= 0;

        void Commit()
        {
            if (IsCustom) store.SetCustom(custom, doc); else store.SetEdit(builtin, doc);
            Rebuild();
            RefreshAll();
        }

        void PushUndo() { undo.Add(doc.ToJson()); if (undo.Count > 100) undo.RemoveAt(0); }

        void Undo()
        {
            if (undo.Count == 0) { Status("Nothing to undo."); return; }
            doc = LevelDoc.FromJson(undo[^1]); undo.RemoveAt(undo.Count - 1);
            sel = default; Commit();
        }

        void Playtest()
        {
            if (undo.Count > 0) Commit();
            Leave();
            host.EditorPlaytest(doc.ToLevel());
        }

        public void ReturnFromPlaytest() => Enter(builtin, custom, keepCam: true);

        // ---------------- geometry of items ----------------
        float Snap(float v) => snap ? Mathf.Round(v / 10) * 10 : Mathf.Round(v);

        System.Collections.IList ListOf(string t) => t switch
        {
            "ground" => doc.ground, "ramp" => doc.ramps, "pit" => doc.pits, "acid" => doc.toxic, "gantry" => doc.catwalks,
            "lift" => doc.elevators, "chain" => doc.chains, "crate" => doc.crates, "barrel" => doc.barrels, "sign" => doc.signs,
            "orb" => doc.cells, "lamp" => doc.lamps, "beam" => doc.skylights, "checkpoint" => doc.checkpoints, "terrain" => doc.polys,
            "loader" => doc.loaders, "bot" => doc.bots, "zapper" => doc.zappers, "turret" => doc.turrets,
            _ => null,
        };

        IEnumerable<object> ItemsOf(string t)
        {
            if (t == "start") yield break;
            if (t == "exit") { if (doc.exit != null) yield return doc.exit; yield break; }
            if (t == "bay") { if (doc.cubby != null) yield return doc.cubby; yield break; }
            foreach (var o in ListOf(t)) yield return o;
        }

        // x, y (top), w, h in game px
        Rect BoxOf(string t, object o)
        {
            switch (T(t).shape)
            {
                case Shape.Rect: { var r = (LevelDoc.RectItem)o; return new Rect(r.x, r.y, r.w, r.h); }
                case Shape.Ramp: { var r = (LevelDoc.RampItem)o; return new Rect(r.x, r.y - r.h, r.w, r.h); }
                case Shape.Span: { var s = (LevelDoc.Span)o; return new Rect(s.x0, s.y - 6, s.x1 - s.x0, 28); }
                case Shape.W: { var g = (LevelDoc.Gantry)o; return new Rect(g.x, g.y - 28, g.w, 48); }
                case Shape.Lift: { var e = (LevelDoc.LiftItem)o; float a = Mathf.Min(e.y0, e.y1), b = Mathf.Max(e.y0, e.y1); return new Rect(e.x, a - 46, e.w, b - a + 64); }
                case Shape.Chain: { var c = (LevelDoc.ChainItem)o; return new Rect(c.x - 14, c.ay - 10, 28, c.len + 30); }
                case Shape.Beam: { var b = (LevelDoc.Beam)o; return new Rect(b.x, Roof - 90, 110, 150); }
                case Shape.Exit: { var p = (LevelDoc.Pt)o; return new Rect(p.x - 12, p.y - 132, 96, 134); }
                case Shape.Bay: { var b = (LevelDoc.Bay)o; return new Rect(b.x0, b.top, b.x1 - b.x0, b.floor - b.top); }
                case Shape.Sign: { var s = (LevelDoc.SignItem)o; return new Rect(s.x - 4, s.y - 15, (s.text?.Length ?? 0) * 13 + 8, 30); }
                case Shape.Thing:
                    switch (o)
                    {
                        case LevelDoc.LoaderItem l: return new Rect(l.x - RivetSim.LOADER_HW, l.y - 145, RivetSim.LOADER_HW * 2, 145);
                        case LevelDoc.BotItem b: return Rect.MinMaxRect(Mathf.Min(b.x0, b.x1) - 16, Mathf.Min(b.y0, b.y1) - 16, Mathf.Max(b.x0, b.x1) + 16, Mathf.Max(b.y0, b.y1) + 16);
                        case LevelDoc.ZapperItem z: return new Rect(z.x - 12, z.yTop, 24, Mathf.Max(20, z.yBottom - z.yTop));
                        case LevelDoc.TurretItem tu: return new Rect(tu.x - 16, tu.y - 16, 32, 32);
                    }
                    return default;
                case Shape.Poly:
                {
                    float a = 1e9f, b = 1e9f, c = -1e9f, e = -1e9f;
                    foreach (var q in ((LevelDoc.Poly)o).pts) { a = Mathf.Min(a, q.x); b = Mathf.Min(b, q.y); c = Mathf.Max(c, q.x); e = Mathf.Max(e, Mathf.Min(q.y, FB)); }
                    return new Rect(a, b, c - a, e - b);
                }
                default:
                {
                    var p = (LevelDoc.Pt)o;
                    if (t == "barrel") return new Rect(p.x - 17, p.y - 44, 34, 46);
                    if (t == "lamp") return new Rect(p.x - 20, p.y - 4, 40, 30);
                    if (t == "checkpoint") return new Rect(p.x - 14, p.y - 74, 28, 76);
                    return new Rect(p.x - 14, p.y - 14, 28, 28);
                }
            }
        }

        void MoveItem(string t, object o, float dx, float dy)
        {
            switch (T(t).shape)
            {
                case Shape.Span: { var s = (LevelDoc.Span)o; s.x0 += dx; s.x1 += dx; s.y += dy; break; }
                case Shape.Lift: { var e = (LevelDoc.LiftItem)o; e.x += dx; e.y0 += dy; e.y1 += dy; break; }
                case Shape.Chain: { var c = (LevelDoc.ChainItem)o; c.x += dx; c.ay += dy; break; }
                case Shape.Beam: ((LevelDoc.Beam)o).x += dx; break;
                case Shape.Bay: { var b = (LevelDoc.Bay)o; b.x0 += dx; b.x1 += dx; b.top += dy; b.floor += dy; break; }
                case Shape.Poly:
                {
                    var pts = ((LevelDoc.Poly)o).pts;
                    for (int i = 0; i < pts.Count; i++) pts[i] = new Vector2(pts[i].x + dx, pts[i].y < FB - 1 ? pts[i].y + dy : pts[i].y);
                    break;
                }
                case Shape.Rect: { var r = (LevelDoc.RectItem)o; r.x += dx; r.y += dy; break; }
                case Shape.Ramp: { var r = (LevelDoc.RampItem)o; r.x += dx; r.y += dy; break; }
                case Shape.W: { var g = (LevelDoc.Gantry)o; g.x += dx; g.y += dy; break; }
                case Shape.Sign: { var s = (LevelDoc.SignItem)o; s.x += dx; s.y += dy; break; }
                case Shape.Thing:
                    switch (o)
                    {
                        case LevelDoc.LoaderItem l: l.x += dx; l.x0 += dx; l.x1 += dx; l.y += dy; break;
                        case LevelDoc.BotItem b: b.x0 += dx; b.x1 += dx; b.y0 += dy; b.y1 += dy; break;
                        case LevelDoc.ZapperItem z: z.x += dx; z.yTop += dy; z.yBottom += dy; break;
                        case LevelDoc.TurretItem tu: tu.x += dx; tu.y += dy; break;
                    }
                    break;
                default: { var p = (LevelDoc.Pt)o; p.x += dx; p.y += dy; break; }
            }
        }

        static string EdgesOf(Shape s) => s switch { Shape.Rect => "lrtb", Shape.Ramp => "lrt", Shape.Span => "lr", Shape.W => "lr", Shape.Lift => "lr", Shape.Bay => "lr", Shape.Chain => "k", _ => "" };

        char EdgeAt(string t, object o, float wx, float wy)
        {
            string E = EdgesOf(T(t).shape); if (E.Length == 0) return '\0';
            var b = BoxOf(t, o); float m = Mathf.Min(9, b.width * 0.2f, b.height * 0.3f + 3);
            if (E.Contains("k")) { var c = (LevelDoc.ChainItem)o; return Mathf.Abs(wy - (c.ay + c.len)) < 14 ? 'k' : '\0'; }
            if (E.Contains("l") && wx < b.x + m) return 'l';
            if (E.Contains("r") && wx > b.xMax - m) return 'r';
            if (E.Contains("t") && wy < b.y + m) return 't';
            if (E.Contains("b") && wy > b.yMax - m) return 'b';
            return '\0';
        }

        void ResizeItem(string t, object o, object orig, char edge, float wx, float wy)
        {
            var sh = T(t).shape; const float MIN = 20; float X = Snap(wx), Y = Snap(wy);
            if (edge == 'k') { var c = (LevelDoc.ChainItem)o; c.len = Mathf.Max(60, Y - c.ay); return; }
            if (sh == Shape.Span) { var s = (LevelDoc.Span)o; if (edge == 'l') s.x0 = Mathf.Min(s.x1 - MIN * 2, X); else s.x1 = Mathf.Max(s.x0 + MIN * 2, X); return; }
            if (sh == Shape.Bay) { var s = (LevelDoc.Bay)o; if (edge == 'l') s.x0 = Mathf.Min(s.x1 - MIN * 2, X); else s.x1 = Mathf.Max(s.x0 + MIN * 2, X); return; }
            // x / w / y / h live on different classes; read and write through small accessors
            (float x, float y, float w, float h) Get(object q) => q switch
            {
                LevelDoc.RectItem r => (r.x, r.y, r.w, r.h), LevelDoc.RampItem r => (r.x, r.y, r.w, r.h),
                LevelDoc.Gantry g => (g.x, g.y, g.w, 0), LevelDoc.LiftItem e => (e.x, 0, e.w, 0), _ => (0, 0, 0, 0),
            };
            void Set(object q, float x, float y, float w, float h)
            {
                switch (q)
                {
                    case LevelDoc.RectItem r: r.x = x; r.y = y; r.w = w; r.h = h; break;
                    case LevelDoc.RampItem r: r.x = x; r.y = y; r.w = w; r.h = h; break;
                    case LevelDoc.Gantry g: g.x = x; g.w = w; break;
                    case LevelDoc.LiftItem e: e.x = x; e.w = w; break;
                }
            }
            var (ox, oy, ow, oh) = Get(orig);
            var (cx, cy, cw, ch) = Get(o);
            if (edge == 'l') { float r = ox + ow; cx = Mathf.Min(r - MIN * 2, X); cw = r - cx; }
            else if (edge == 'r') cw = Mathf.Max(MIN * 2, X - cx);
            else if (edge == 't') { if (sh == Shape.Ramp) ch = Mathf.Max(10, cy - Y); else { float bt = oy + oh; cy = Mathf.Min(bt - MIN, Y); ch = bt - cy; } }
            else if (edge == 'b') ch = Mathf.Max(MIN, Y - cy);
            Set(o, cx, cy, cw, ch);
        }

        Sel PickAt(float wx, float wy)
        {
            Sel found = default;
            foreach (var t in PickOrder)
                foreach (var o in ItemsOf(t))
                    if (BoxOf(t, o).Contains(new Vector2(wx, wy))) found = new Sel { t = t, o = o }; // later in the order wins
            return found;
        }

        // Highest walkable surface at or just above y, under x (prototype floorBelow).
        float? FloorBelow(float x, float y)
        {
            var sim = host.EditorSim; if (sim == null) return null;
            float? best = null;
            foreach (var s in sim.segs)
            {
                if (s.ax == s.bx) continue;
                float lo = Mathf.Min(s.ax, s.bx), hi = Mathf.Max(s.ax, s.bx);
                if (x < lo || x > hi) continue;
                float t = (x - s.ax) / (s.bx - s.ax), sy = s.ay + (s.by - s.ay) * t;
                if (sy >= y - 30 && sy < FB - 5 && (best == null || sy < best)) best = sy;
            }
            return best;
        }

        float OnFloor(float x, float y) { if (!floorSnap) return Snap(y); var f = FloorBelow(x, y); return f.HasValue ? Mathf.Round(f.Value) : Snap(y); }

        // ---------------- placing ----------------
        void PlaceClick(string t, float wx, float wy)
        {
            float X = Snap(wx), Y = Snap(wy); object o = null;
            switch (t)
            {
                case "orb": o = new LevelDoc.Pt { x = X, y = Y }; break;
                case "barrel": o = new LevelDoc.Pt { x = X, y = OnFloor(X, wy) }; break;
                case "lamp": o = new LevelDoc.Pt { x = X, y = Mathf.Max(Roof + 60, Y) }; break;
                case "sign": o = new LevelDoc.SignItem { x = X, y = Y }; break;
                case "checkpoint": o = new LevelDoc.Pt { x = X, y = OnFloor(X, wy) }; break;
                case "gantry": o = new LevelDoc.Gantry { x = Snap(wx - 80), y = Y, w = 160 }; break;
                case "lift": o = new LevelDoc.LiftItem { x = Snap(wx - 60), w = 120, y0 = Y, y1 = Y + 200, T = 5 }; break;
                case "chain": o = new LevelDoc.ChainItem { x = X, ay = Y, len = 250 }; break;
                case "beam": o = new LevelDoc.Beam { x = Snap(wx - 55) }; break;
                case "loader": { float fl = OnFloor(X, wy); o = new LevelDoc.LoaderItem { x = X, y = fl, x0 = X - 200, x1 = X + 200 }; break; }
                case "bot": { float by = OnFloor(X, wy) - RivetSim.BOT_R; o = new LevelDoc.BotItem { x0 = X, y0 = by, x1 = X + 300, y1 = by }; break; }
                case "zapper": { float fl = OnFloor(X, wy); o = new LevelDoc.ZapperItem { x = X, yTop = Mathf.Min(Y, fl - 120), yBottom = fl }; break; }
                case "turret": o = new LevelDoc.TurretItem { x = X, y = Y }; break;
                case "start":
                    doc.checkpoints[0] = new LevelDoc.Pt { x = X, y = OnFloor(X, wy) };
                    sel = new Sel { t = "checkpoint", o = doc.checkpoints[0] }; return;
                case "exit":
                    doc.exit = new LevelDoc.Pt { x = Snap(wx - 36), y = OnFloor(X, wy) };
                    sel = new Sel { t = "exit", o = doc.exit }; return;
                case "bay":
                {
                    float fl = OnFloor(X, wy);
                    doc.cubby = new LevelDoc.Bay { x0 = Snap(wx - 40), x1 = Snap(wx - 40) + 80, floor = fl, top = fl - 68, grants = doc.cubby?.grants ?? "jump", cost = doc.cubby?.cost ?? 6 };
                    sel = new Sel { t = "bay", o = doc.cubby }; return;
                }
            }
            if (o != null) { ListOf(t).Add(o); sel = new Sel { t = t, o = o }; }
        }

        void PlaceDrag(string t, Vector2 a, Vector2 b)
        {
            bool small = Mathf.Abs(b.x - a.x) < 8 && Mathf.Abs(b.y - a.y) < 8;
            float x0 = Snap(Mathf.Min(a.x, b.x)), x1 = Snap(Mathf.Max(a.x, b.x)), y0 = Snap(Mathf.Min(a.y, b.y)), y1 = Snap(Mathf.Max(a.y, b.y));
            object o = null;
            switch (t)
            {
                case "ground":
                    o = small ? new LevelDoc.RectItem { x = Snap(a.x - 150), y = Snap(a.y), w = 300, h = FB - Snap(a.y) }
                              : new LevelDoc.RectItem { x = x0, y = y0, w = Mathf.Max(20, x1 - x0), h = Mathf.Max(20, y1 - y0) };
                    break;
                case "crate":
                    if (small) { float f = OnFloor(a.x, a.y); o = new LevelDoc.RectItem { x = Snap(a.x - 30), y = f - 60, w = 60, h = 60 }; }
                    else o = new LevelDoc.RectItem { x = x0, y = y0, w = Mathf.Max(20, x1 - x0), h = Mathf.Max(20, y1 - y0) };
                    break;
                case "ramp":
                    if (small) { float f = OnFloor(a.x, a.y); o = new LevelDoc.RampItem { x = Snap(a.x - 80), y = f, w = 160, h = 60, dir = 1 }; }
                    else o = new LevelDoc.RampItem { x = x0, y = y1, w = Mathf.Max(40, x1 - x0), h = Mathf.Max(10, y1 - y0), dir = b.x >= a.x ? 1 : -1 };
                    break;
                case "pit":
                {
                    float xa = small ? Snap(a.x - 70) : x0, xb = small ? xa + 140 : Mathf.Max(x1, x0 + 40);
                    var fy = FloorBelow((xa + xb) / 2, a.y - 20); float y = fy.HasValue ? Mathf.Round(fy.Value) : Snap(a.y);
                    if (!doc.CutGround(xa, xb, y)) Status("No Ground block there to cut. Pits only cut blocks made with the Ground tool.");
                    o = new LevelDoc.Span { x0 = xa, x1 = xb, y = y };
                    break;
                }
                case "acid":
                {
                    float xa = small ? Snap(a.x - 70) : x0, xb = small ? xa + 140 : Mathf.Max(x1, x0 + 40);
                    o = new LevelDoc.Span { x0 = xa, x1 = xb, y = Snap(a.y) };
                    break;
                }
            }
            if (o != null) { ListOf(t).Add(o); sel = new Sel { t = t, o = o }; }
        }

        void DeleteSel()
        {
            if (!sel.Valid) { Status("Select something first."); return; }
            if (sel.t == "exit") { Status("Every level needs an exit. Drag it or use the Exit tool to move it."); return; }
            if (sel.t == "checkpoint" && ReferenceEquals(doc.checkpoints[0], sel.o)) { Status("The player start can be moved but not deleted."); return; }
            PushUndo();
            if (sel.t == "bay") doc.cubby = null; else ListOf(sel.t).Remove(sel.o);
            sel = default; Commit();
        }

        // ---------------- camera ----------------
        void ClampCam() { camX = Mathf.Clamp(camX, -400, doc.xMax - W + 300); camY = Mathf.Clamp(camY, Roof - 260, 560); }

        // Mouse position on the level plane, in game px.
        bool MouseWorld(out Vector2 p)
        {
            p = default;
            var mouse = Mouse.current; var cam = host.EditorCamera;
            if (mouse == null || !cam) return false;
            var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            if (Mathf.Abs(ray.direction.z) < 1e-5f) return false;
            float t = -ray.origin.z / ray.direction.z;
            var w = ray.origin + ray.direction * t;
            p = new Vector2(w.x * RivetSpace.PxPerUnit, -w.y * RivetSpace.PxPerUnit);
            return true;
        }

        static object CloneItem(object o) => o switch
        {
            LevelDoc.RectItem r => new LevelDoc.RectItem { x = r.x, y = r.y, w = r.w, h = r.h },
            LevelDoc.RampItem r => new LevelDoc.RampItem { x = r.x, y = r.y, w = r.w, h = r.h, dir = r.dir },
            LevelDoc.Span s => new LevelDoc.Span { x0 = s.x0, x1 = s.x1, y = s.y },
            LevelDoc.Gantry g => new LevelDoc.Gantry { x = g.x, y = g.y, w = g.w, c = g.c },
            LevelDoc.LiftItem e => new LevelDoc.LiftItem { x = e.x, w = e.w, y0 = e.y0, y1 = e.y1, T = e.T, ph = e.ph },
            LevelDoc.ChainItem c => new LevelDoc.ChainItem { x = c.x, len = c.len, ay = c.ay },
            LevelDoc.SignItem s => new LevelDoc.SignItem { x = s.x, y = s.y, text = s.text, after = s.after, padText = s.padText },
            LevelDoc.Beam b => new LevelDoc.Beam { x = b.x, b = b.b },
            LevelDoc.Bay b => new LevelDoc.Bay { x0 = b.x0, x1 = b.x1, top = b.top, floor = b.floor, grants = b.grants, cost = b.cost },
            LevelDoc.Poly p => new LevelDoc.Poly { pts = new List<Vector2>(p.pts) },
            LevelDoc.Pt p => new LevelDoc.Pt { x = p.x, y = p.y },
            _ => null,
        };

        // copy every field of src onto dst (same type)
        static void CopyInto(object dst, object src)
        {
            foreach (var f in dst.GetType().GetFields())
                f.SetValue(dst, f.FieldType == typeof(List<Vector2>) ? new List<Vector2>((List<Vector2>)f.GetValue(src)) : f.GetValue(src));
        }

        // ---------------- per frame ----------------
        void Update()
        {
            if (!Active) return;
            float dt = Time.deltaTime;
            bool typing = Typing();
            bool modal = ModalOpen;
            var kb = Keyboard.current; var mouse = Mouse.current;

            if (kb != null && !typing) HandleKeys(kb, modal, dt);
            if (!Active) return;
            if (mouse != null && !modal) HandleMouse(mouse);

            ClampCam();
            host.EditorCamera2D(camX, camY);
        }

        bool Typing()
        {
            var go = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            return go && go.GetComponent<TMP_InputField>() is { isFocused: true };
        }

        void HandleKeys(Keyboard kb, bool modal, float dt)
        {
            bool ctrl = kb.ctrlKey.isPressed || kb.leftCommandKey.isPressed, shift = kb.shiftKey.isPressed;
            if (ctrl && kb.zKey.wasPressedThisFrame) { Undo(); return; }
            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (modal) { CloseModal(); return; }
                if (tool != "select") { SetTool("select"); return; }
                if (sel.Valid) { sel = default; RefreshInspector(); Status(); return; }
                Leave(); host.EditorExit(); return;
            }
            if (modal) return;
            if (kb.deleteKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) { DeleteSel(); return; }
            if (kb.vKey.wasPressedThisFrame) { SetTool("select"); return; }
            if (kb.gKey.wasPressedThisFrame) { snap = !snap; RefreshToolbar(); return; }
            if (kb.fKey.wasPressedThisFrame) { floorSnap = !floorSnap; RefreshToolbar(); return; }
            if (kb.lKey.wasPressedThisFrame) { lit = !lit; host.EditorLighting(lit); RefreshToolbar(); return; }
            if (kb.pKey.wasPressedThisFrame) { Playtest(); return; }
            if (kb.tKey.wasPressedThisFrame && sel.Valid && sel.o is LevelDoc.Gantry g) { PushUndo(); g.c = !g.c; Commit(); return; }
            if ((kb.leftBracketKey.wasPressedThisFrame || kb.rightBracketKey.wasPressedThisFrame) && sel.Valid)
            {
                float d = kb.rightBracketKey.wasPressedThisFrame ? 10 : -10;
                if (sel.o is LevelDoc.RectItem r) { PushUndo(); r.w = Mathf.Max(40, r.w + d); Commit(); return; }
                if (sel.o is LevelDoc.Gantry gg) { PushUndo(); gg.w = Mathf.Max(40, gg.w + d); Commit(); return; }
                if (sel.o is LevelDoc.LiftItem l) { PushUndo(); l.w = Mathf.Max(40, l.w + d); Commit(); return; }
            }
            // tool shortcuts (not while Shift+arrows nudge)
            foreach (var ty in Types)
            {
                if (ty.group == null || ty.key == null) continue;
                var k = KeyFor(ty.key);
                if (k != Key.None && kb[k].wasPressedThisFrame && !(shift && ty.key == "S")) { SetTool(ty.id); return; }
            }
            // arrows: nudge the selection, or pan
            int nx = (kb.rightArrowKey.wasPressedThisFrame ? 1 : 0) - (kb.leftArrowKey.wasPressedThisFrame ? 1 : 0);
            int ny = (kb.downArrowKey.wasPressedThisFrame ? 1 : 0) - (kb.upArrowKey.wasPressedThisFrame ? 1 : 0);
            if (sel.Valid && (nx != 0 || ny != 0)) { PushUndo(); float st = shift ? 10 : 1; MoveItem(sel.t, sel.o, nx * st, ny * st); Commit(); return; }
            if (!sel.Valid)
            {
                float sp = 700 * dt;
                if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) camX -= sp;
                if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) camX += sp;
                if (kb.upArrowKey.isPressed || kb.wKey.isPressed) camY -= sp;
                if (kb.downArrowKey.isPressed) camY += sp;
            }
        }

        static Key KeyFor(string k) => k switch
        {
            "0" => Key.Digit0, "1" => Key.Digit1, "2" => Key.Digit2, "3" => Key.Digit3, "4" => Key.Digit4, "5" => Key.Digit5,
            "6" => Key.Digit6, "7" => Key.Digit7, "8" => Key.Digit8, "9" => Key.Digit9,
            _ => Enum.TryParse<Key>(k, out var key) ? key : Key.None,
        };

        void HandleMouse(Mouse mouse)
        {
            bool overUI = EventSystem.current && EventSystem.current.IsPointerOverGameObject();
            bool got = MouseWorld(out var w);
            float scroll = mouse.scroll.ReadValue().y;
            if (!overUI && Mathf.Abs(scroll) > 0.01f)
            {
                var kb = Keyboard.current;
                if (kb != null && kb.shiftKey.isPressed) camY -= scroll * 0.6f; else camX -= scroll * 0.8f;
            }

            if (mouse.leftButton.wasPressedThisFrame && !overUI && got)
            {
                if (tool != "select")
                {
                    if (Array.IndexOf(DragTools, tool) >= 0) { placeA = w; placeB = w; }
                    else { PushUndo(); PlaceClick(tool, w.x, w.y); Commit(); }
                }
                else
                {
                    var hit = PickAt(w.x, w.y);
                    if (hit.Valid)
                    {
                        sel = hit;
                        drag = new Drag { item = hit, edge = EdgeAt(hit.t, hit.o, w.x, w.y), start = w, orig = CloneItem(hit.o) };
                        RefreshInspector(); Status();
                    }
                    else { sel = default; StartPan(mouse); RefreshInspector(); Status(); }
                }
            }
            if ((mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame) && !overUI) StartPan(mouse);

            if (got)
            {
                if (placeA.HasValue) placeB = w;
                else if (drag != null)
                {
                    if (!drag.moved && (w - drag.start).magnitude >= 3) { PushUndo(); drag.moved = true; }
                    if (drag.moved)
                    {
                        if (drag.edge != '\0') ResizeItem(drag.item.t, drag.item.o, drag.orig, drag.edge, w.x, w.y);
                        else
                        {
                            float dx = Snap(w.x - drag.start.x), dy = Snap(w.y - drag.start.y);
                            var cur = CloneItem(drag.orig); MoveItem(drag.item.t, cur, dx, dy); CopyInto(drag.item.o, cur);
                            if (drag.item.t == "lamp") { var p = (LevelDoc.Pt)drag.item.o; p.y = Mathf.Max(Roof + 60, p.y); }
                        }
                    }
                }
                else if (tool == "select" && !overUI) hover = PickAt(w.x, w.y);
            }
            if (panStart.HasValue)
            {
                var cam = host.EditorCamera; var m = mouse.position.ReadValue();
                float pxPerScreen = W / Mathf.Max(1, cam.pixelWidth);
                camX = panCamX - (m.x - panStart.Value.x) * pxPerScreen;
                camY = panCamY + (m.y - panStart.Value.y) * pxPerScreen;
            }

            bool released = mouse.leftButton.wasReleasedThisFrame || mouse.rightButton.wasReleasedThisFrame || mouse.middleButton.wasReleasedThisFrame;
            if (released)
            {
                if (placeA.HasValue && mouse.leftButton.wasReleasedThisFrame) { PushUndo(); PlaceDrag(tool, placeA.Value, placeB.Value); placeA = null; Commit(); }
                if (drag != null && drag.moved)
                {
                    var t = drag.item.t; var ty = T(t);
                    if (ty.floor && floorSnap && drag.item.o is LevelDoc.Pt p) p.y = OnFloor(p.x + (t == "exit" ? 36 : 0), p.y);
                    Commit();
                }
                drag = null; panStart = null;
            }
        }

        void StartPan(Mouse mouse) { panStart = mouse.position.ReadValue(); panCamX = camX; panCamY = camY; }

        void SetTool(string t) { tool = t; placeA = null; RefreshPalette(); Status(); }

        // ---------------- overlay (outlines of every element) ----------------
        static Material lineMat;

        void DrawOverlay(ScriptableRenderContext ctx, Camera cam)
        {
            if (!Active || doc == null || cam != host.EditorCamera) return;
            if (!lineMat)
            {
                // vertex-coloured, alpha-blended lines (Hidden/Internal-Colored can't ship in a player build)
                lineMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { hideFlags = HideFlags.HideAndDontSave };
                lineMat.SetFloat("_Surface", 1); lineMat.SetFloat("_Blend", 0);
                lineMat.SetOverrideTag("RenderType", "Transparent");
                lineMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); lineMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                lineMat.SetFloat("_ZWrite", 0); lineMat.SetFloat("_ZTest", (float)CompareFunction.Always); lineMat.SetFloat("_Cull", 0);
                lineMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            GL.PushMatrix();
            GL.LoadProjectionMatrix(cam.projectionMatrix);
            GL.modelview = cam.worldToCameraMatrix;
            lineMat.SetPass(0);
            GL.Begin(GL.LINES);
            foreach (var t in PickOrder)
            {
                var ty = T(t);
                foreach (var o in ItemsOf(t))
                {
                    bool isSel = sel.Valid && ReferenceEquals(sel.o, o), isHover = hover.Valid && ReferenceEquals(hover.o, o);
                    var col = ty.color; col.a = isSel ? 1 : isHover ? 0.85f : 0.45f;
                    if (isSel) col = Color.Lerp(col, Color.white, 0.5f);
                    var b = BoxOf(t, o);
                    RectLines(b, col);
                    if (isSel) { RectLines(new Rect(b.x - 2, b.y - 2, b.width + 4, b.height + 4), col); Handles(t, b, col); }
                    if (o is LevelDoc.ChainItem c) Line(c.x, c.ay, c.x, c.ay + c.len, col);
                    if (o is LevelDoc.LoaderItem ld) { Line(ld.x0, ld.y - 4, ld.x1, ld.y - 4, col); Line(ld.x0, ld.y - 14, ld.x0, ld.y + 6, col); Line(ld.x1, ld.y - 14, ld.x1, ld.y + 6, col); }
                    if (o is LevelDoc.BotItem bt) Line(bt.x0, bt.y0, bt.x1, bt.y1, col);
                }
            }
            // player start marker
            if (doc.checkpoints.Count > 0) { var s = doc.checkpoints[0]; var sc = T("start").color; RectLines(new Rect(s.x - 18, s.y - 36, 36, 36), sc); }
            // drag-to-place preview
            if (placeA.HasValue && placeB.HasValue)
            {
                var a = placeA.Value; var b = placeB.Value;
                RectLines(Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y)), T(tool).color);
            }
            GL.End();
            GL.PopMatrix();
        }

        static void V(float x, float y) { var w = RivetSpace.ToWorld(x, y, -1.2f); GL.Vertex3(w.x, w.y, w.z); }
        static void Line(float x0, float y0, float x1, float y1, Color c) { GL.Color(c); V(x0, y0); V(x1, y1); }
        static void RectLines(Rect r, Color c)
        {
            Line(r.xMin, r.yMin, r.xMax, r.yMin, c); Line(r.xMax, r.yMin, r.xMax, r.yMax, c);
            Line(r.xMax, r.yMax, r.xMin, r.yMax, c); Line(r.xMin, r.yMax, r.xMin, r.yMin, c);
        }
        void Handles(string t, Rect b, Color c)
        {
            string e = EdgesOf(T(t).shape);
            void H(float x, float y) => RectLines(new Rect(x - 4, y - 4, 8, 8), c);
            if (e.Contains("l")) H(b.xMin, b.center.y);
            if (e.Contains("r")) H(b.xMax, b.center.y);
            if (e.Contains("t")) H(b.center.x, b.yMin);
            if (e.Contains("b")) H(b.center.x, b.yMax);
            if (e.Contains("k")) { var ch = (LevelDoc.ChainItem)sel.o; H(ch.x, ch.ay + ch.len); }
        }
    }
}
