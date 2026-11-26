using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Rivet.Sim
{
    // The editable "document" form of a level (spec section 13), field for field the prototype's v2 document, so
    // text exported from the browser editor imports here and vice versa. Every element the editor knows about lives
    // in one of these lists; items are classes so the editor can hold on to a selection.
    public class LevelDoc
    {
        public class Pt { public float x, y; }
        public class Poly { public List<Vector2> pts = new(); }
        public class RectItem { public float x, y, w, h; }
        public class RampItem { public float x, w, h, y = 460; public int dir = 1; }
        public class Span { public float x0, x1, y; }
        public class Gantry { public float x, y, w; public bool c; }
        public class LiftItem { public float x, w, y0, y1, T = 5, ph; }
        public class ChainItem { public float x, len, ay = ChainDef.DefaultAnchorY; }
        public class SignItem { public float x, y; public string text = "NEW SIGN"; public bool after; public string padText = ""; }
        public class Beam { public float x; public bool b; }
        public class Bay { public float x0, x1, top, floor; public string grants = "jump"; public int cost = 6; }
        public class Powers { public bool jump = true, magnet, @double, wallJump, glide, shield, burst; }
        // the sandbox's threats (not in the browser prototype; it ignores these lists)
        public class ZapperItem { public float x, yTop, yBottom = 460, period, onFrac = 0.5f, phase; }
        public class TurretItem { public float x, y, interval = 1.4f, speed = 420, range = 700, phase; public int dir = -1; }
        public class BotItem { public float x0, y0, x1, y1, speed = 90, phase; }
        public class LoaderItem { public float x, y = 460, x0, x1, phase; public int dir = 1; public bool mega; }
        // Act Two (the city streets)
        public class ScamperItem { public float x, y = 460, x0, x1, phase; public int kind; public bool reserve; }
        public class VehicleItem { public string kind = "car"; public float x, y = 460, rot; public bool flip, thrown; }
        public class DebrisItem { public float x0, x1, top = 80; }

        public int v = 2;
        public string name = "", id = "";
        public float xMax = 2000;
        public bool vertical;
        public float roof = 30;
        public float? camMin;
        public string backdrop = "warehouse";
        public string requires = "";
        public bool noJump;
        public Powers powers;   // null for built-in levels: their powers come from earlier levels' bays

        public List<Poly> polys = new();
        public List<RectItem> ground = new();
        public List<RampItem> ramps = new();
        public List<RectItem> crates = new();
        public List<Span> pits = new();
        public List<Span> toxic = new();
        public List<Gantry> catwalks = new();
        public List<LiftItem> elevators = new();
        public List<ChainItem> chains = new();
        public List<Pt> cells = new(), barrels = new(), lamps = new(), checkpoints = new();
        public List<SignItem> signs = new();
        public List<Beam> skylights = new();
        public Pt exit = new() { x = 0, y = 460 };
        public Bay cubby;
        public List<ZapperItem> zappers = new();
        public List<TurretItem> turrets = new();
        public List<BotItem> bots = new();
        public List<LoaderItem> loaders = new();
        public List<LoaderItem> flingers = new();
        public List<ScamperItem> scampers = new();
        public List<VehicleItem> vehicles = new();
        public List<DebrisItem> debris = new();
        public List<Pt> fires = new();
        public float tremorPeriod, tremorLength = 3, tremorPhase, tremorFromX = -99999;
        public bool scampersDrop;

        // ---------------- level <-> document ----------------
        public static LevelDoc FromLevel(LevelDef L)
        {
            var d = new LevelDoc
            {
                name = L.name, id = L.id ?? "", xMax = L.xMax, vertical = L.vertical, roof = L.roof,
                camMin = L.camMin == -40 ? null : L.camMin,
                backdrop = L.backdrop ?? (L.vertical ? "tower" : "warehouse"),
                requires = L.requires ?? "", noJump = L.noJump,
                scampersDrop = L.scampersDrop, tremorPeriod = L.tremorPeriod, tremorLength = L.tremorLength, tremorPhase = L.tremorPhase, tremorFromX = L.tremorFromX,
                powers = L.fixedPowers ? new Powers { jump = L.powerJump, magnet = L.powerMagnet, @double = L.powerDouble,
                    wallJump = L.powerWallJump, glide = L.powerGlide, shield = L.powerShield, burst = L.powerBurst } : null,
            };
            foreach (var p in L.polys) d.polys.Add(new Poly { pts = new List<Vector2>(p) });
            foreach (var r in L.ramps) d.ramps.Add(new RampItem { x = r.x0, w = r.x1 - r.x0, h = r.h, y = r.b, dir = r.dir });
            foreach (var c in L.crates) d.crates.Add(new RectItem { x = c.x, y = c.y, w = c.width, h = c.height });
            foreach (var p in L.pits) d.pits.Add(new Span { x0 = p.x, x1 = p.y, y = p.z == 0 ? 460 : p.z });
            foreach (var t in L.toxic) d.toxic.Add(new Span { x0 = t.x, x1 = t.y, y = t.z });
            foreach (var c in L.catwalks) d.catwalks.Add(new Gantry { x = c.x, y = c.y, w = c.w, c = c.rotting });
            foreach (var e in L.lifts) d.elevators.Add(new LiftItem { x = e.x, w = e.w, y0 = e.y0, y1 = e.y1, T = e.T, ph = e.ph });
            foreach (var c in L.chains) d.chains.Add(new ChainItem { x = c.x, len = c.len, ay = c.ay });
            foreach (var p in L.cells) d.cells.Add(new Pt { x = p.x, y = p.y });
            foreach (var p in L.barrels) d.barrels.Add(new Pt { x = p.x, y = p.y });
            foreach (var p in L.lamps) d.lamps.Add(new Pt { x = p.x, y = p.y });
            foreach (var s in L.signs) d.signs.Add(new SignItem { x = s.x, y = s.y, text = s.text, after = s.afterCharging, padText = s.padText ?? "" });
            foreach (var s in L.skylights) d.skylights.Add(new Beam { x = s.x, b = s.y != 0 });
            foreach (var c in L.checkpoints) d.checkpoints.Add(new Pt { x = c.x, y = c.y });
            d.exit = new Pt { x = L.exit.x, y = L.exit.y };
            if (L.cubby != null) d.cubby = new Bay { x0 = L.cubby.x0, x1 = L.cubby.x1, top = L.cubby.top, floor = L.cubby.floor, grants = L.cubby.grants, cost = L.cubby.cost };
            foreach (var z in L.zappers) d.zappers.Add(new ZapperItem { x = z.x, yTop = z.yTop, yBottom = z.yBottom, period = z.period, onFrac = z.onFrac, phase = z.phase });
            foreach (var t in L.turrets) d.turrets.Add(new TurretItem { x = t.x, y = t.y, dir = t.dir, interval = t.interval, speed = t.speed, range = t.range, phase = t.phase });
            foreach (var b in L.bots) d.bots.Add(new BotItem { x0 = b.A.x, y0 = b.A.y, x1 = b.B.x, y1 = b.B.y, speed = b.speed, phase = b.phase });
            foreach (var l in L.loaders) d.loaders.Add(new LoaderItem { x = l.x, y = l.y, x0 = l.x0, x1 = l.x1, dir = l.dir, phase = l.phase, mega = l.mega });
            foreach (var l in L.flingers) d.flingers.Add(new LoaderItem { x = l.x, y = l.y, x0 = l.x0, x1 = l.x1, dir = l.dir, phase = l.phase });
            foreach (var s in L.scampers) d.scampers.Add(new ScamperItem { x = s.x, y = s.y, x0 = s.x0, x1 = s.x1, phase = s.phase, kind = s.kind, reserve = s.reserve });
            foreach (var v in L.vehicles) d.vehicles.Add(new VehicleItem { kind = v.kind, x = v.x, y = v.y, flip = v.flip, rot = v.rot, thrown = v.thrown });
            foreach (var z in L.debris) d.debris.Add(new DebrisItem { x0 = z.x0, x1 = z.x1, top = z.top });
            foreach (var p in L.fires) d.fires.Add(new Pt { x = p.x, y = p.y });
            return d;
        }

        public LevelDef ToLevel()
        {
            var L = new LevelDef
            {
                name = name, id = string.IsNullOrEmpty(id) ? null : id, xMax = xMax, vertical = vertical, roof = roof,
                camMin = camMin ?? -40, backdrop = backdrop,
                requires = string.IsNullOrEmpty(requires) ? null : requires,
                noJump = powers != null ? !powers.jump : noJump,
                scampersDrop = scampersDrop, tremorPeriod = tremorPeriod, tremorLength = tremorLength, tremorPhase = tremorPhase, tremorFromX = tremorFromX,
            };
            if (powers != null)
            {
                L.fixedPowers = true; L.powerJump = powers.jump; L.powerMagnet = powers.magnet; L.powerDouble = powers.@double;
                L.powerWallJump = powers.wallJump; L.powerGlide = powers.glide; L.powerShield = powers.shield; L.powerBurst = powers.burst;
            }
            foreach (var p in polys) L.polys.Add(p.pts.ToArray());
            foreach (var g in ground) L.polys.Add(new[] { new Vector2(g.x, g.y + g.h), new Vector2(g.x, g.y), new Vector2(g.x + g.w, g.y), new Vector2(g.x + g.w, g.y + g.h) });
            foreach (var r in ramps) L.ramps.Add(new Ramp(r.x, r.x + r.w, r.h, r.y, r.dir));
            foreach (var c in crates) L.crates.Add(new Rect(c.x, c.y, c.w, c.h));
            foreach (var p in pits) L.pits.Add(new Vector3(p.x0, p.x1, p.y));
            foreach (var t in toxic) L.toxic.Add(new Vector3(t.x0, t.x1, t.y));
            foreach (var c in catwalks) L.catwalks.Add(new CatwalkDef(c.x, c.y, c.w, c.c));
            foreach (var e in elevators) L.lifts.Add(new LiftDef(e.x, e.w, e.y0, e.y1, e.T, e.ph));
            foreach (var c in chains) L.chains.Add(new ChainDef(c.x, c.len, c.ay));
            foreach (var p in cells) L.cells.Add(new Vector2(p.x, p.y));
            foreach (var p in barrels) L.barrels.Add(new Vector2(p.x, p.y));
            foreach (var p in lamps) L.lamps.Add(new Vector2(p.x, p.y));
            foreach (var s in signs) L.signs.Add(new Sign(s.x, s.y, s.text, s.after, string.IsNullOrEmpty(s.padText) ? null : s.padText));
            foreach (var s in skylights) L.skylights.Add(new Vector2Int((int)s.x, s.b ? 1 : 0));
            foreach (var c in checkpoints) L.checkpoints.Add(new Vector2(c.x, c.y));
            if (L.checkpoints.Count == 0) L.checkpoints.Add(new Vector2(60, 460));
            L.exit = new Vector2(exit.x, exit.y);
            if (cubby != null) L.cubby = new Cubby { x0 = cubby.x0, x1 = cubby.x1, top = cubby.top, floor = cubby.floor, grants = cubby.grants, cost = cubby.cost };
            foreach (var z in zappers) L.zappers.Add(new ZapperDef(z.x, z.yTop, z.yBottom, z.period, z.onFrac, z.phase));
            foreach (var t in turrets) L.turrets.Add(new TurretDef(t.x, t.y, t.dir < 0 ? -1 : 1, t.interval, t.speed, t.range, t.phase));
            foreach (var b in bots) L.bots.Add(new BotDef(b.x0, b.y0, b.x1, b.y1, b.speed, b.phase));
            foreach (var l in loaders) L.loaders.Add(new LoaderDef(l.x, l.y, Mathf.Min(l.x0, l.x1), Mathf.Max(l.x0, l.x1), l.dir < 0 ? -1 : 1, l.phase, l.mega));
            foreach (var l in flingers) L.flingers.Add(new FlingerDef(l.x, l.y, Mathf.Min(l.x0, l.x1), Mathf.Max(l.x0, l.x1), l.dir < 0 ? -1 : 1, l.phase));
            foreach (var s in scampers) L.scampers.Add(new ScamperDef(s.x, s.y, Mathf.Min(s.x0, s.x1), Mathf.Max(s.x0, s.x1), s.phase, s.kind, s.reserve));
            foreach (var v in vehicles) L.vehicles.Add(new VehicleDef(v.kind, v.x, v.y, v.flip, v.rot, v.thrown));
            foreach (var z in debris) L.debris.Add(new DebrisDef(Mathf.Min(z.x0, z.x1), Mathf.Max(z.x0, z.x1), z.top));
            foreach (var p in fires) L.fires.Add(new Vector2(p.x, p.y));
            return L;
        }

        // ---------------- new levels (prototype newLevelDoc) ----------------
        public static LevelDoc NewLevel(string name, bool vertical, float size, string backdrop, Powers powers)
        {
            const float FB = Levels.FB;
            var d = new LevelDoc { name = name, backdrop = backdrop, powers = powers, vertical = vertical };
            if (!vertical)
            {
                float xm = Mathf.Round(size / 10) * 10; d.xMax = xm;
                d.ground.Add(new RectItem { x = -300, y = -300, w = 240, h = FB + 300 });
                d.ground.Add(new RectItem { x = -60, y = 460, w = xm - 20, h = FB - 460 });
                d.ground.Add(new RectItem { x = xm - 80, y = -300, w = 300, h = FB + 300 });
                d.checkpoints.Add(new Pt { x = 60, y = 460 });
                d.exit = new Pt { x = xm - 260, y = 460 };
                for (float x = 180; x < xm - 200; x += 600) d.skylights.Add(new Beam { x = x, b = ((int)(x / 600)) % 2 == 1 });
                d.signs.Add(new SignItem { x = 160, y = 330, text = name.ToUpperInvariant() });
            }
            else
            {
                float roof = 460 - Mathf.Round(size / 10) * 10; d.roof = roof; d.xMax = 1180;
                d.ground.Add(new RectItem { x = -300, y = roof - 400, w = 240, h = FB - roof + 400 });
                d.ground.Add(new RectItem { x = -60, y = 460, w = 1160, h = FB - 460 });
                d.ground.Add(new RectItem { x = 1100, y = roof - 400, w = 300, h = FB - roof + 400 });
                d.ground.Add(new RectItem { x = 800, y = roof + 200, w = 300, h = 20 });
                d.checkpoints.Add(new Pt { x = 60, y = 460 });
                d.exit = new Pt { x = 940, y = roof + 200 };
                d.skylights.Add(new Beam { x = 100, b = true }); d.skylights.Add(new Beam { x = 480 }); d.skylights.Add(new Beam { x = 860, b = true });
            }
            return d;
        }

        // Cuts a gap [x0, x1] out of Ground blocks whose top is at floor height y (prototype cutGround).
        public bool CutGround(float x0, float x1, float y)
        {
            var output = new List<RectItem>(); bool cut = false;
            foreach (var g in ground)
            {
                if (g.x < x1 && g.x + g.w > x0 && g.y <= y + 5 && g.y + g.h > y)
                {
                    cut = true;
                    if (x0 > g.x) output.Add(new RectItem { x = g.x, y = g.y, w = x0 - g.x, h = g.h });
                    if (g.x + g.w > x1) output.Add(new RectItem { x = x1, y = g.y, w = g.x + g.w - x1, h = g.h });
                }
                else output.Add(g);
            }
            ground = output;
            return cut;
        }

        // ---------------- JSON (the prototype's export format) ----------------
        public string ToJson() => MiniJson.Write(ToObject());

        public LevelDoc Clone() => FromJson(ToJson());

        Dictionary<string, object> ToObject()
        {
            List<object> L<T>(List<T> items, Func<T, object> f) { var o = new List<object>(); foreach (var i in items) o.Add(f(i)); return o; }
            Dictionary<string, object> Pt(Pt p) => new() { ["x"] = p.x, ["y"] = p.y };
            return new Dictionary<string, object>
            {
                ["v"] = 2, ["name"] = name, ["id"] = id ?? "", ["xMax"] = xMax, ["vertical"] = vertical, ["roof"] = roof,
                ["camMin"] = camMin.HasValue ? (object)camMin.Value : null, ["backdrop"] = backdrop, ["requires"] = requires ?? "", ["noJump"] = noJump,
                ["powers"] = powers == null ? null : new Dictionary<string, object> { ["jump"] = powers.jump, ["magnet"] = powers.magnet, ["double"] = powers.@double,
                    ["wallJump"] = powers.wallJump, ["glide"] = powers.glide, ["shield"] = powers.shield, ["burst"] = powers.burst },
                ["polys"] = L(polys, p => new Dictionary<string, object> { ["pts"] = L(p.pts, q => new List<object> { q.x, q.y }) }),
                ["ground"] = L(ground, g => new Dictionary<string, object> { ["x"] = g.x, ["y"] = g.y, ["w"] = g.w, ["h"] = g.h }),
                ["ramps"] = L(ramps, r => new Dictionary<string, object> { ["x"] = r.x, ["w"] = r.w, ["h"] = r.h, ["y"] = r.y, ["dir"] = r.dir }),
                ["crates"] = L(crates, c => new Dictionary<string, object> { ["x"] = c.x, ["y"] = c.y, ["w"] = c.w, ["h"] = c.h }),
                ["pits"] = L(pits, p => new Dictionary<string, object> { ["x0"] = p.x0, ["x1"] = p.x1, ["y"] = p.y }),
                ["toxic"] = L(toxic, p => new Dictionary<string, object> { ["x0"] = p.x0, ["x1"] = p.x1, ["y"] = p.y }),
                ["catwalks"] = L(catwalks, c => new Dictionary<string, object> { ["x"] = c.x, ["y"] = c.y, ["w"] = c.w, ["c"] = c.c }),
                ["elevators"] = L(elevators, e => new Dictionary<string, object> { ["x"] = e.x, ["w"] = e.w, ["y0"] = e.y0, ["y1"] = e.y1, ["T"] = e.T, ["ph"] = e.ph }),
                ["chains"] = L(chains, c => new Dictionary<string, object> { ["x"] = c.x, ["len"] = c.len, ["ay"] = c.ay }),
                ["cells"] = L(cells, p => Pt(p)), ["barrels"] = L(barrels, p => Pt(p)), ["lamps"] = L(lamps, p => Pt(p)),
                ["signs"] = L(signs, s => new Dictionary<string, object> { ["x"] = s.x, ["y"] = s.y, ["text"] = s.text, ["after"] = s.after, ["padText"] = s.padText ?? "" }),
                ["skylights"] = L(skylights, s => new Dictionary<string, object> { ["x"] = s.x, ["b"] = s.b }),
                ["checkpoints"] = L(checkpoints, p => Pt(p)),
                ["exit"] = Pt(exit),
                ["cubby"] = cubby == null ? null : new Dictionary<string, object> { ["x0"] = cubby.x0, ["x1"] = cubby.x1, ["top"] = cubby.top, ["floor"] = cubby.floor, ["grants"] = cubby.grants, ["cost"] = cubby.cost },
                ["zappers"] = L(zappers, z => new Dictionary<string, object> { ["x"] = z.x, ["yTop"] = z.yTop, ["yBottom"] = z.yBottom, ["period"] = z.period, ["onFrac"] = z.onFrac, ["phase"] = z.phase }),
                ["turrets"] = L(turrets, t => new Dictionary<string, object> { ["x"] = t.x, ["y"] = t.y, ["dir"] = t.dir, ["interval"] = t.interval, ["speed"] = t.speed, ["range"] = t.range, ["phase"] = t.phase }),
                ["bots"] = L(bots, b => new Dictionary<string, object> { ["x0"] = b.x0, ["y0"] = b.y0, ["x1"] = b.x1, ["y1"] = b.y1, ["speed"] = b.speed, ["phase"] = b.phase }),
                ["loaders"] = L(loaders, l => new Dictionary<string, object> { ["x"] = l.x, ["y"] = l.y, ["x0"] = l.x0, ["x1"] = l.x1, ["dir"] = l.dir, ["phase"] = l.phase, ["mega"] = l.mega }),
                ["flingers"] = L(flingers, l => new Dictionary<string, object> { ["x"] = l.x, ["y"] = l.y, ["x0"] = l.x0, ["x1"] = l.x1, ["dir"] = l.dir, ["phase"] = l.phase }),
                ["scampers"] = L(scampers, c => new Dictionary<string, object> { ["x"] = c.x, ["y"] = c.y, ["x0"] = c.x0, ["x1"] = c.x1, ["phase"] = c.phase, ["kind"] = c.kind, ["reserve"] = c.reserve }),
                ["vehicles"] = L(vehicles, v => new Dictionary<string, object> { ["kind"] = v.kind, ["x"] = v.x, ["y"] = v.y, ["flip"] = v.flip, ["rot"] = v.rot, ["thrown"] = v.thrown }),
                ["debris"] = L(debris, z => new Dictionary<string, object> { ["x0"] = z.x0, ["x1"] = z.x1, ["top"] = z.top }),
                ["fires"] = L(fires, p => Pt(p)),
                ["scampersDrop"] = scampersDrop, ["tremorPeriod"] = tremorPeriod, ["tremorLength"] = tremorLength, ["tremorPhase"] = tremorPhase, ["tremorFromX"] = tremorFromX,
            };
        }

        // Missing fields fall back to an empty document's values (prototype: Object.assign(emptyDoc(), raw)).
        public static LevelDoc FromJson(string json)
        {
            if (MiniJson.Parse(json) is not Dictionary<string, object> o) throw new FormatException("Not a level document");
            return FromObject(o);
        }

        internal static LevelDoc FromObject(Dictionary<string, object> o)
        {
            float F(Dictionary<string, object> d, string k, float def = 0) => d != null && d.TryGetValue(k, out var v) && v is double x ? (float)x : def;
            bool B(Dictionary<string, object> d, string k) => d != null && d.TryGetValue(k, out var v) && v is bool x && x;
            string S(Dictionary<string, object> d, string k, string def = "") => d != null && d.TryGetValue(k, out var v) && v is string x ? x : def;
            List<Dictionary<string, object>> Objs(string k)
            {
                var r = new List<Dictionary<string, object>>();
                if (o.TryGetValue(k, out var v) && v is List<object> list) foreach (var e in list) if (e is Dictionary<string, object> dd) r.Add(dd);
                return r;
            }

            var d = new LevelDoc
            {
                name = S(o, "name"), id = S(o, "id"), xMax = F(o, "xMax", 2000), vertical = B(o, "vertical"), roof = F(o, "roof", 30),
                camMin = o.TryGetValue("camMin", out var cm) && cm is double cmv ? (float)cmv : null,
                backdrop = S(o, "backdrop", "warehouse"), requires = S(o, "requires"), noJump = B(o, "noJump"),
                scampersDrop = B(o, "scampersDrop"), tremorPeriod = F(o, "tremorPeriod"), tremorLength = F(o, "tremorLength", 3), tremorPhase = F(o, "tremorPhase"), tremorFromX = F(o, "tremorFromX", -99999),
            };
            if (o.TryGetValue("powers", out var pw) && pw is Dictionary<string, object> pd)
                d.powers = new Powers { jump = B(pd, "jump"), magnet = B(pd, "magnet"), @double = B(pd, "double"),
                    wallJump = B(pd, "wallJump"), glide = B(pd, "glide"), shield = B(pd, "shield"), burst = B(pd, "burst") };
            foreach (var p in Objs("polys"))
            {
                var poly = new Poly();
                if (p.TryGetValue("pts", out var pts) && pts is List<object> pl)
                    foreach (var q in pl) if (q is List<object> xy && xy.Count >= 2) poly.pts.Add(new Vector2(Convert.ToSingle(xy[0], CultureInfo.InvariantCulture), Convert.ToSingle(xy[1], CultureInfo.InvariantCulture)));
                d.polys.Add(poly);
            }
            foreach (var g in Objs("ground")) d.ground.Add(new RectItem { x = F(g, "x"), y = F(g, "y"), w = F(g, "w"), h = F(g, "h") });
            foreach (var r in Objs("ramps")) d.ramps.Add(new RampItem { x = F(r, "x"), w = F(r, "w"), h = F(r, "h"), y = F(r, "y", 460), dir = (int)F(r, "dir", 1) });
            foreach (var c in Objs("crates")) d.crates.Add(new RectItem { x = F(c, "x"), y = F(c, "y"), w = F(c, "w"), h = F(c, "h") });
            foreach (var p in Objs("pits")) d.pits.Add(new Span { x0 = F(p, "x0"), x1 = F(p, "x1"), y = F(p, "y", 460) });
            foreach (var p in Objs("toxic")) d.toxic.Add(new Span { x0 = F(p, "x0"), x1 = F(p, "x1"), y = F(p, "y", RivetSim.TOX) });
            foreach (var c in Objs("catwalks")) d.catwalks.Add(new Gantry { x = F(c, "x"), y = F(c, "y"), w = F(c, "w"), c = B(c, "c") });
            foreach (var e in Objs("elevators")) d.elevators.Add(new LiftItem { x = F(e, "x"), w = F(e, "w"), y0 = F(e, "y0"), y1 = F(e, "y1"), T = F(e, "T", 5), ph = F(e, "ph") });
            foreach (var c in Objs("chains")) d.chains.Add(new ChainItem { x = F(c, "x"), len = F(c, "len", 250), ay = F(c, "ay", ChainDef.DefaultAnchorY) });
            foreach (var p in Objs("cells")) d.cells.Add(new Pt { x = F(p, "x"), y = F(p, "y") });
            foreach (var p in Objs("barrels")) d.barrels.Add(new Pt { x = F(p, "x"), y = F(p, "y") });
            foreach (var p in Objs("lamps")) d.lamps.Add(new Pt { x = F(p, "x"), y = F(p, "y") });
            foreach (var s in Objs("signs")) d.signs.Add(new SignItem { x = F(s, "x"), y = F(s, "y"), text = S(s, "text"), after = B(s, "after"), padText = S(s, "padText") });
            foreach (var s in Objs("skylights")) d.skylights.Add(new Beam { x = F(s, "x"), b = B(s, "b") });
            foreach (var p in Objs("checkpoints")) d.checkpoints.Add(new Pt { x = F(p, "x"), y = F(p, "y") });
            if (o.TryGetValue("exit", out var ex) && ex is Dictionary<string, object> exd) d.exit = new Pt { x = F(exd, "x"), y = F(exd, "y", 460) };
            if (o.TryGetValue("cubby", out var cb) && cb is Dictionary<string, object> cbd)
                d.cubby = new Bay { x0 = F(cbd, "x0"), x1 = F(cbd, "x1"), top = F(cbd, "top"), floor = F(cbd, "floor"), grants = S(cbd, "grants", "jump"), cost = (int)F(cbd, "cost", 6) };
            foreach (var z in Objs("zappers")) d.zappers.Add(new ZapperItem { x = F(z, "x"), yTop = F(z, "yTop"), yBottom = F(z, "yBottom", 460), period = F(z, "period"), onFrac = F(z, "onFrac", 0.5f), phase = F(z, "phase") });
            foreach (var t in Objs("turrets")) d.turrets.Add(new TurretItem { x = F(t, "x"), y = F(t, "y"), dir = (int)F(t, "dir", -1), interval = F(t, "interval", 1.4f), speed = F(t, "speed", 420), range = F(t, "range", 700), phase = F(t, "phase") });
            foreach (var b in Objs("bots")) d.bots.Add(new BotItem { x0 = F(b, "x0"), y0 = F(b, "y0"), x1 = F(b, "x1"), y1 = F(b, "y1"), speed = F(b, "speed", 90), phase = F(b, "phase") });
            foreach (var l in Objs("loaders")) d.loaders.Add(new LoaderItem { x = F(l, "x"), y = F(l, "y", 460), x0 = F(l, "x0"), x1 = F(l, "x1"), dir = (int)F(l, "dir", 1), phase = F(l, "phase"), mega = B(l, "mega") });
            foreach (var l in Objs("flingers")) d.flingers.Add(new LoaderItem { x = F(l, "x"), y = F(l, "y", 460), x0 = F(l, "x0"), x1 = F(l, "x1"), dir = (int)F(l, "dir", 1), phase = F(l, "phase") });
            foreach (var c in Objs("scampers")) d.scampers.Add(new ScamperItem { x = F(c, "x"), y = F(c, "y", 460), x0 = F(c, "x0"), x1 = F(c, "x1"), phase = F(c, "phase"), kind = (int)F(c, "kind"), reserve = B(c, "reserve") });
            foreach (var v in Objs("vehicles")) d.vehicles.Add(new VehicleItem { kind = S(v, "kind", "car"), x = F(v, "x"), y = F(v, "y", 460), flip = B(v, "flip"), rot = F(v, "rot"), thrown = B(v, "thrown") });
            foreach (var z in Objs("debris")) d.debris.Add(new DebrisItem { x0 = F(z, "x0"), x1 = F(z, "x1"), top = F(z, "top", 80) });
            foreach (var p in Objs("fires")) d.fires.Add(new Pt { x = F(p, "x"), y = F(p, "y") });
            if (d.checkpoints.Count == 0) d.checkpoints.Add(new Pt { x = 60, y = 460 });
            return d;
        }
    }
}
