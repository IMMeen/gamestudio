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
        public string requires;      // power needed before the exit unlocks ("jump", "double", "slam", "magnet", "glide"; "watcher": The Watcher destroyed)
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
        public bool underground;                  // the city's Underground look (Phase 2 test, Level 32): a station wall backdrop instead of the skyline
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
        public List<FlingerDef> flingers = new(); // Corrupted Robots: Flingers (tracked rubble throwers)

        // Act Two, The Devastation (outdoor city streets)
        public List<ScamperDef> scampers = new();  // Corrupted Robots: Scampers (small, in packs)
        public bool scampersDrop;                    // they lurk above and drop in as Rivet comes near (Act Two)
        public List<VehicleDef> vehicles = new();  // burnt-out wrecks: solid, climbed over
        public List<DebrisDef> debris = new();     // stretches under ruins where tremors shake chunks loose
        public float tremorPeriod, tremorLength = 3f, tremorPhase; // tremor every period s (0 = none), lasting length s
        public float tremorFromX = -99999;         // no tremors until Rivet first reaches this x; the first one starts there
        public List<Vector2> fires = new();        // long-burning fires (x, ground y): smoke columns and firelight, no harm

        // Act One, Deep Storage (backdrop "vault", spec v1.13 section 21)
        public List<RollerDef> rollers = new();    // sentries: wheeled turrets that fire a magenta beam along the floor
        public List<SparkerDef> sparkers = new();  // sentries: hovering drones that lock on and divebomb
        public List<DockDef> docks = new();        // wall docks that release Sparkers while Rivet is near
        public List<Rect> hatches = new();         // breakable slabs (x, y top, w, h): solid until a Slam lands on one
        public WatcherDef watcher;                 // the act boss (Level 5)
        public List<Vector3> strips = new();       // ceiling strip lights (x, y, state: 0 steady, 1 stuttering, 2 dead)
        public List<Vector2> emergency = new();    // red-orange emergency lamps on the back wall (x, y)
        public List<Vector2> monitors = new();     // large wall screens showing the Watcher's eye (centre x, y), placed by hand
        public List<Vector3> sparks = new();       // live cable ends (x, y, radius): touching one costs a hexagon (Level 1's dangling cable)
        public List<Vector4> glimpses = new();     // the Watcher seen far off through a slot in the back wall: (trigger, centre x, centre y, kind)
                                                   // kind 0 glides past, 1 rises past (backlit), 2 peers down a shaft; trigger is an x (Rivet past it), or for kind 2 a y (Rivet above it)
    }

    // A Roller on flat floor at y, starting at x facing dir, patrolling the strip x0..x1. Pursuing Rivet it may range
    // over chaseX0..chaseX1 (default: the strip), e.g. into a field it can be lured into. It never leaves that range,
    // so keep it on floor without gaps.
    public struct RollerDef
    {
        public float x, y, x0, x1, chaseX0, chaseX1; public int dir;
        public RollerDef(float x, float y, float x0, float x1, int dir = -1, float chaseX0 = float.NaN, float chaseX1 = float.NaN)
        { this.x = x; this.y = y; this.x0 = x0; this.x1 = x1; this.dir = dir; this.chaseX0 = float.IsNaN(chaseX0) ? x0 : chaseX0; this.chaseX1 = float.IsNaN(chaseX1) ? x1 : chaseX1; }
    }

    // A Sparker hovering at height y (its patrol line), starting at x, patrolling x0..x1.
    public struct SparkerDef
    {
        public float x, y, x0, x1;
        public SparkerDef(float x, float y, float x0, float x1) { this.x = x; this.y = y; this.x0 = x0; this.x1 = x1; }
    }

    // A Sparker dock on a wall at (x, y), opening toward dir. While Rivet is within reach it releases a Sparker every
    // interval s, with at most max of its own alive; they patrol x0..x1 at the dock's height.
    public struct DockDef
    {
        public float x, y, x0, x1, interval, reach; public int dir, max;
        public DockDef(float x, float y, int dir, float x0, float x1, float interval = 6, int max = 2, float reach = 700)
        { this.x = x; this.y = y; this.dir = dir; this.x0 = x0; this.x1 = x1; this.interval = interval; this.max = max; this.reach = reach; }
    }

    // The Watcher's arena: floor at y from x0 to x1, the Watcher hanging over cx. Blast shields are crates in the level.
    public class WatcherDef
    {
        public float x0, x1, y = 460, cx;
        public float doorX;                        // the fight starts when Rivet rolls past here
    }

    // A Scamper standing on flat floor at y, starting at x, that keeps to the strip x0..x1 (its pack's patch of street).
    // phase (0..1) staggers its pacing so a pack doesn't move in lockstep.
    public struct ScamperDef
    {
        public float x, y, x0, x1, phase;
        public int kind;   // 0 Scamper, 1 Lookout (stands still, lasers Rivet, calls the pack), 2 Climber (reaches high ledges and wrecks)
        public bool reserve;   // a reinforcement: waits out of sight and drops in, one after another (phase = its order), while Rivet lingers in the strip
        public ScamperDef(float x, float y, float x0, float x1, float phase = 0, int kind = 0, bool reserve = false) { this.x = x; this.y = y; this.x0 = x0; this.x1 = x1; this.phase = phase; this.kind = kind; this.reserve = reserve; }
        public const int Lookout = 1, Climber = 2;
    }

    // A wrecked vehicle standing on the ground at y with its rear end at x (flip: facing left, rear at the right end).
    // Its collision is the side profile of the matching CityProps model (VehicleDef.Profile), so it's climbed like terrain.
    //
    // Thrown wrecks (tremors, explosions, big robots): rot turns the wreck in the screen plane, in degrees, counter-
    // clockwise as seen on screen (Unity's z rotation), after the flip. The collision and the model turn together.
    // - Not thrown (the default): x, y keep their meaning (the unturned footprint runs x .. x + Length on the ground at y)
    //   and the wreck tips about the corner of its base that stays down: rot > 0 lifts its right end about the bottom-left
    //   corner, rot < 0 lifts its left end about the bottom-right corner. Use it for small tilts.
    // - Thrown: the turned wreck is set down so its leftmost point is at x and its lowest point rests on y (the ground,
    //   or the top of another wreck it's piled on). Any angle: 180 is on its roof, +-90 stood on end, 150 or 210 an
    //   upturned wreck leaning on something. A turned wreck sinks Sink px into what it rests on so no seam shows.
    public struct VehicleDef
    {
        public string kind; public float x, y; public bool flip;
        public float rot; public bool thrown;
        public const float Sink = 3;
        public VehicleDef(string kind, float x, float y = 460, bool flip = false, float rot = 0, bool thrown = false)
        { this.kind = kind; this.x = x; this.y = y; this.flip = flip; this.rot = rot; this.thrown = thrown; }

        // A wreck thrown down at any angle: leftmost point at x, lowest point resting on y.
        public static VehicleDef Thrown(string kind, float x, float rot, float y = 460, bool flip = false) => new(kind, x, y, flip, rot, true);

        public bool Turned => rot != 0 || thrown;

        // Side outlines in px (x along the wreck from its rear pivot, height above the ground), measured from the rendered kit v2
        // models (VehicleSilhouette; v0.13.3): the roof line on top, the underside with its wheel arches and tyres below, so Rivet
        // stands on what is seen whichever way up the wreck lies. The bumpers that stick out 8-12 px past the pivot span are left out; the tyres reach 9 px below the
        // ground (they sink in). Regenerate with the editor script Tools/Docs/vehicle_profiles.cs when the kit changes.
        public static Vector2[] Profile(string kind) => kind switch
        {
            "van" => new Vector2[] { new(0f, 243f), new(16f, 258f), new(32f, 262f), new(436f, 262f), new(464f, 254f), new(492f, 235f), new(504f, 222f), new(512f, 229f), new(536f, 218f), new(560f, 181f), new(564f, 167f), new(636f, 131f), new(640f, 119f), new(640f, 43f), new(620f, 42f), new(616f, 29f), new(572f, 28f), new(552f, 1f), new(540f, -5f), new(520f, -9f), new(500f, -5f), new(488f, 1f), new(468f, 28f), new(172f, 28f), new(152f, 1f), new(140f, -5f), new(120f, -9f), new(100f, -5f), new(88f, 1f), new(68f, 28f), new(24f, 29f), new(20f, 42f), new(0f, 43f) },
            "bus" => new Vector2[] { new(0f, 240f), new(12f, 260f), new(24f, 272f), new(36f, 277f), new(936f, 278f), new(952f, 275f), new(972f, 262f), new(992f, 233f), new(1000f, 206f), new(1000f, 43f), new(980f, 45f), new(976f, 29f), new(892f, 28f), new(872f, 6f), new(852f, -5f), new(832f, -9f), new(804f, -4f), new(788f, 6f), new(768f, 28f), new(240f, 28f), new(216f, 2f), new(200f, -6f), new(180f, -9f), new(160f, -6f), new(144f, 2f), new(120f, 28f), new(28f, 28f), new(24f, 29f), new(20f, 45f), new(0f, 44f) },
            _ => new Vector2[] { new(0f, 84f), new(12f, 94f), new(20f, 97f), new(68f, 100f), new(108f, 137f), new(136f, 148f), new(252f, 150f), new(296f, 136f), new(340f, 102f), new(344f, 93f), new(396f, 82f), new(408f, 74f), new(420f, 77f), new(420f, 43f), new(400f, 42f), new(396f, 29f), new(380f, 28f), new(360f, 1f), new(348f, -6f), new(332f, -9f), new(312f, -6f), new(300f, 1f), new(280f, 28f), new(140f, 28f), new(124f, 4f), new(108f, -6f), new(92f, -9f), new(72f, -6f), new(60f, 1f), new(40f, 28f), new(24f, 29f), new(20f, 42f), new(0f, 43f) },   // car
        };
        // The first point of the underside (the outline's top runs left to right until x stops rising)
        public int UnderStart
        {
            get { var p = Profile(kind); for (int i = 1; i < p.Length; i++) if (p[i].x <= p[i - 1].x) return i; return p.Length; }
        }
        public float Length => kind switch { "van" => 640, "bus" => 1000, _ => 420 };   // pivot span: the kit model runs 10 px either side

        // A profile point in the wreck's own frame: u from its left end (after the flip), h up from its base.
        Vector2 Local(Vector2 prof) => new(flip ? Length - prof.x : prof.x, prof.y);

        // Turns a local (u, h) point by rot (counter-clockwise on screen, h up).
        Vector2 Turn(Vector2 p)
        {
            float a = rot * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(p.x * c - p.y * s, p.x * s + p.y * c);
        }

        // The tyre contact a small tilt (rot, not thrown) pivots about, in the wreck's own frame after the flip: the lowest point of the
        // left half of the outline when it lifts its right end (rot > 0), of the right half when it lifts its left end.
        public Vector2 TiltPivot
        {
            get
            {
                var prof = Profile(kind); var best = new Vector2(rot >= 0 ? 0 : Length, 0); float low = float.MaxValue;
                foreach (var q in prof)
                {
                    var l = Local(q);
                    if ((rot >= 0) != (l.x < Length / 2)) continue;
                    if (l.y < low) { low = l.y; best = l; }
                }
                return best;
            }
        }

        // Where the local origin (the left end of the base) lands in level px, for a turned wreck.
        public Vector2 Origin
        {
            get
            {
                if (!Turned) return new Vector2(x, y);
                var prof = Profile(kind);
                float ox, oy;
                if (thrown)
                {
                    float minU = float.MaxValue, minH = float.MaxValue;
                    foreach (var p in prof) { var r = Turn(Local(p)); minU = Mathf.Min(minU, r.x); minH = Mathf.Min(minH, r.y); }
                    ox = x - minU; oy = y + minH;
                }
                else
                {
                    var pivot = TiltPivot;   // the tyre contact that stays on the ground
                    var r = Turn(pivot);
                    ox = x + pivot.x - r.x; oy = y + r.y;
                }
                return new Vector2(ox, oy + Sink);
            }
        }

        // A local (u, h) point in level px (y down).
        public Vector2 ToLevel(Vector2 local)
        {
            if (!Turned) return new Vector2(x + local.x, y - local.y);
            var o = Origin; var r = Turn(local);
            return new Vector2(o.x + r.x, o.y - r.y);
        }

        // The collision polygon in level px (y down). Upright, the base sinks 4 px into the street so no seam shows;
        // turned, the whole wreck sinks Sink px into what it rests on (Origin), so it matches the model exactly.
        public Vector2[] Points
        {
            get
            {
                var prof = Profile(kind);
                var pts = new Vector2[prof.Length];
                int under = Turned ? prof.Length : UnderStart;
                for (int i = 0; i < prof.Length; i++)
                {
                    var q = prof[i];
                    if (i >= under) q.y = -9;   // standing on its wheels: solid down to the tyres' feet, no gap under the body
                    pts[i] = ToLevel(Local(q));
                }
                return pts;
            }
        }

        // The prop model's pose in the level (Unity units, local to the level root): the kit pivots at the rear of the
        // base, so a flipped wreck is mirrored and set at its right end, and a turned one turns about its local origin.
        public (Vector3 pos, Quaternion rot, Vector3 scale) ModelPose(float z = 0)
        {
            var o = Origin;
            var turn = Quaternion.Euler(0, 0, rot);
            var pivot = new Vector3(flip ? Length / RivetSpace.PxPerUnit : 0, 0, 0);
            return (RivetSpace.ToWorld(o.x, o.y, z) + turn * pivot, turn, new Vector3(flip ? -1 : 1, 1, 1));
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
    // Deep Storage's energy fields are faulty zappers: fault (a seed, 0 = none) makes the field drop out at odd moments
    // and flick on for a beat inside its off time, the same way every run.
    public struct ZapperDef
    {
        public float x, yTop, yBottom, period, onFrac, phase; public int fault;
        public bool late;   // dark until the Watcher's last phase (RivetSim.lateFields)
        public ZapperDef(float x, float yTop, float yBottom, float period = 0, float onFrac = 0.5f, float phase = 0, int fault = 0)
        { this.x = x; this.yTop = yTop; this.yBottom = yBottom; this.period = period; this.onFrac = onFrac; this.phase = phase; this.fault = fault; late = false; }

        // A Deep Storage field: on for `on` s, off for `off` s (spec starting values 1.6 / 1.4), offset by phase (0..1).
        public static ZapperDef Field(float x, float yTop, float yBottom, float on = 1.6f, float off = 1.4f, float phase = 0, int fault = 0)
            => new(x, yTop, yBottom, on + off, on / (on + off), phase, fault);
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
        public bool mega;   // the city's Mega Loader mini-boss: 50% larger, with the spin slash (RivetSim.MegaLoader.cs)
        public LoaderDef(float x, float y, float x0, float x1, int dir = 1, float phase = 0, bool mega = false)
        { this.x = x; this.y = y; this.x0 = x0; this.x1 = x1; this.dir = dir; this.phase = phase; this.mega = mega; }
    }

    // A Flinger (Corrupted Robot) on its tracks at floor y, starting at x facing dir, patrolling the flat strip x0..x1.
    public struct FlingerDef
    {
        public float x, y, x0, x1, phase, depth, range; public int dir, perch;
        // depth > 0 (v0.13.2, Matt): the Flinger stands on an element in the BACKGROUND that many world units behind Rivet's lane,
        // at height y, facing the camera. It cannot be reached or hurt; it only lobs rubble at him (see RivetSim.Flingers).
        // perch: what it stands on (0 a ruined roof, 1 a steel gantry); range: how far along the street it sees him (0 = the default).
        public FlingerDef(float x, float y, float x0, float x1, int dir = 1, float phase = 0, float depth = 0, int perch = 0, float range = 0)
        { this.x = x; this.y = y; this.x0 = x0; this.x1 = x1; this.dir = dir; this.phase = phase; this.depth = depth; this.perch = perch; this.range = range; }
        public bool Background => depth > 0;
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
