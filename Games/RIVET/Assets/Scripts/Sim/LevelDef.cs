using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Sim
{
    // Level data in prototype game pixels: x right, y DOWN. 100 px = 1 Unity unit (see RivetSpace).
    public class LevelDef
    {
        public string name;
        public float xMax;
        public bool noJump;          // Rivet starts without the jump
        public string requires;      // power needed before the exit unlocks ("jump", "magnet", "double")
        public float roof = 30f;

        public List<Vector2[]> polys = new();
        public List<Ramp> ramps = new();
        public List<Vector3> pits = new();        // (x0, x1, floor y; 0 = 460). Pits are drawn gaps; the terrain itself has the hole.
        public List<Rect> crates = new();         // x, y(top), w, h
        public Cubby cubby;
        public List<Sign> signs = new();
        public List<Vector2> cells = new();       // orbs
        public List<Vector2> checkpoints = new();
        public Vector2 exit;
        public List<Vector2Int> skylights = new(); // (x, broken 0/1)
        public List<Vector2> lamps = new();
        public List<CatwalkDef> catwalks = new();
        public List<LiftDef> lifts = new();
        public List<Vector3> toxic = new();        // acid pits: (x0, x1, surface y)
        public List<Vector2> barrels = new();
        public string backdrop;                   // null = warehouse, "vats" = chemical tanks
        public List<ChainDef> chains = new();
        public float camMin = -40;                // camera ceiling; acid levels raise it to keep the acid in view
        public bool vertical;                     // shaft levels: climbed from the floor (y 460) up to the roof

        // Challenge courses (spec section 9): fixed starting powers, no orbs, their own records keyed by id.
        public string id;                         // record key; changes whenever a course layout changes
        public string blurb;
        public bool challenge;
        public bool powerJump = true, powerMagnet, powerDouble;
        public bool fixedPowers;                  // custom levels and challenges: start with exactly the powers above

        // Test powers and threats (the sandbox level): granted only where a level sets them
        public bool powerWallJump, powerGlide, powerShield, powerBurst;
        public List<ZapperDef> zappers = new();
        public List<TurretDef> turrets = new();
        public List<BotDef> bots = new();
        public List<LoaderDef> loaders = new();   // Corrupted Robots: Heavy Loaders

        // Act Two, The Devastation (outdoor city streets)
        public List<ScamperDef> scampers = new();  // Corrupted Robots: Scampers (small, in packs)
        public List<VehicleDef> vehicles = new();  // burnt-out wrecks: solid, climbed over
        public List<DebrisDef> debris = new();     // stretches under ruins where tremors shake chunks loose
        public float tremorPeriod, tremorLength = 3f, tremorPhase; // tremor every period s (0 = none), lasting length s
        public float tremorFromX = -99999;         // no tremors until Rivet first reaches this x; the first one starts there
        public List<Vector2> fires = new();        // long-burning fires (x, ground y): smoke columns and firelight, no harm
    }

    // A Scamper standing on flat floor at y, starting at x, that keeps to the strip x0..x1 (its pack's patch of street).
    // phase (0..1) staggers its pacing so a pack doesn't move in lockstep.
    public struct ScamperDef
    {
        public float x, y, x0, x1, phase;
        public ScamperDef(float x, float y, float x0, float x1, float phase = 0) { this.x = x; this.y = y; this.x0 = x0; this.x1 = x1; this.phase = phase; }
    }

    // A wrecked vehicle standing on the ground at y with its rear end at x (flip: facing left, rear at the right end).
    // Its collision is the side profile of the matching CityProps model (VehicleDef.Profile), so it's climbed like terrain.
    public struct VehicleDef
    {
        public string kind; public float x, y; public bool flip;
        public VehicleDef(string kind, float x, float y = 460, bool flip = false) { this.kind = kind; this.x = x; this.y = y; this.flip = flip; }

        // Side profiles in px (x from the rear, height above the ground), matching Tools/Blender/build_city_props.py.
        public static Vector2[] Profile(string kind) => kind switch
        {
            "van" => new Vector2[] { new(0, 0), new(0, 250), new(450, 250), new(450, 190), new(560, 190), new(600, 120), new(640, 110), new(640, 0) },
            "bus" => new Vector2[] { new(0, 0), new(0, 270), new(1000, 270), new(1000, 0) },
            _ => new Vector2[] { new(0, 0), new(0, 80), new(80, 82), new(120, 135), new(250, 135), new(310, 88), new(420, 82), new(420, 0) },   // car
        };
        public float Length => Profile(kind)[^1].x;

        // The collision polygon in level px (y down); the base sinks a little into the street so no seam shows.
        public Vector2[] Points
        {
            get
            {
                var prof = Profile(kind); float L = Length;
                var pts = new Vector2[prof.Length];
                for (int i = 0; i < prof.Length; i++)
                {
                    float px = flip ? L - prof[i].x : prof[i].x;
                    pts[i] = new Vector2(x + px, y - prof[i].y + (prof[i].y == 0 ? 4 : 0));
                }
                return pts;
            }
        }
    }

    // A stretch of street x0..x1 under ruins: during a tremor, chunks shaken loose fall near Rivet from above the view
    // (top is no longer used for that, since v0.6.2: RivetSim.DebrisStart).
    public struct DebrisDef
    {
        public float x0, x1, top;
        public DebrisDef(float x0, float x1, float top = 80) { this.x0 = x0; this.x1 = x1; this.top = top; }
    }

    // A vertical electric arc at x between yTop and yBottom. On for onFrac of each period (s), offset by phase (0..1);
    // period 0 means always on. Deadly unless Rivet's shield is up.
    public struct ZapperDef
    {
        public float x, yTop, yBottom, period, onFrac, phase;
        public ZapperDef(float x, float yTop, float yBottom, float period = 0, float onFrac = 0.5f, float phase = 0)
        { this.x = x; this.yTop = yTop; this.yBottom = yBottom; this.period = period; this.onFrac = onFrac; this.phase = phase; }
    }

    // A wall turret at (x, y) firing bolts in direction dir (-1 left, 1 right) every interval s, at speed px/s, out to range px.
    public struct TurretDef
    {
        public float x, y, interval, speed, range, phase; public int dir;
        public TurretDef(float x, float y, int dir, float interval = 1.4f, float speed = 420, float range = 700, float phase = 0)
        { this.x = x; this.y = y; this.dir = dir; this.interval = interval; this.speed = speed; this.range = range; this.phase = phase; }
    }

    // A patrol bot moving back and forth between A and B (a floor crawler or a hovering drone). Deadly to touch
    // unless shielded; a Static Burst disables it for a few seconds.
    public struct BotDef
    {
        public Vector2 A, B; public float speed, phase;
        public BotDef(float x0, float y0, float x1, float y1, float speed = 90, float phase = 0)
        { A = new Vector2(x0, y0); B = new Vector2(x1, y1); this.speed = speed; this.phase = phase; }
    }

    // A Heavy Loader (Corrupted Robot) standing on the floor at y, starting at x facing dir (+1 right, -1 left),
    // wandering the strip x0..x1 (keep it on flat floor: it never leaves the strip). phase (0..1) staggers its walk/idle rhythm.
    public struct LoaderDef
    {
        public float x, y, x0, x1, phase; public int dir;
        public LoaderDef(float x, float y, float x0, float x1, int dir = 1, float phase = 0)
        { this.x = x; this.y = y; this.x0 = x0; this.x1 = x1; this.dir = dir; this.phase = phase; }
    }

    // Chain hanging from an anchor at (x, ay), length len, ending in a weighted hook.
    public struct ChainDef
    {
        public const float DefaultAnchorY = 70;
        public float x, len, ay;
        public ChainDef(float x, float len, float ay = DefaultAnchorY) { this.x = x; this.len = len; this.ay = ay; }
    }

    public struct CatwalkDef
    {
        public float x, y, w; public bool rotting;
        public CatwalkDef(float x, float y, float w, bool rotting) { this.x = x; this.y = y; this.w = w; this.rotting = rotting; }
    }

    // Freight lift: deck moves between y0 and y1 on a cosine cycle of period T, offset by phase ph (0..1).
    public struct LiftDef
    {
        public float x, w, y0, y1, T, ph;
        public LiftDef(float x, float w, float y0, float y1, float T, float ph = 0) { this.x = x; this.w = w; this.y0 = y0; this.y1 = y1; this.T = T; this.ph = ph; }
    }

    public struct Ramp
    {
        public float x0, x1, h, b; public int dir;
        public Ramp(float x0, float x1, float h, float b = 460f, int dir = 1) { this.x0 = x0; this.x1 = x1; this.h = h; this.b = b; this.dir = dir; }
        public Vector2[] Points => dir > 0
            ? new[] { new Vector2(x0, b), new Vector2(x1, b - h), new Vector2(x1, b) }
            : new[] { new Vector2(x0, b), new Vector2(x0, b - h), new Vector2(x1, b) };
    }

    public class Cubby
    {
        public float x0, x1, top, floor;
        public string grants;
        public int cost;
    }

    public struct Sign
    {
        public float x, y; public string text; public bool afterCharging; public string padText;
        public Sign(float x, float y, string text, bool after = false, string padText = null) { this.x = x; this.y = y; this.text = text; afterCharging = after; this.padText = padText; }
    }

    public static class RivetSpace
    {
        public const float PxPerUnit = 100f;
        public static Vector3 ToWorld(float x, float y, float z = 0f) => new(x / PxPerUnit, -y / PxPerUnit, z);
        public static Vector3 ToWorld(Vector2 p, float z = 0f) => ToWorld(p.x, p.y, z);
    }
}
