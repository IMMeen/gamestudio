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
        public List<Vector2> pits = new();        // (x0, x1)
        public List<Rect> crates = new();         // x, y(top), w, h
        public Cubby cubby;
        public List<Sign> signs = new();
        public List<Vector2> cells = new();       // orbs
        public List<Vector2> checkpoints = new();
        public Vector2 exit;
        public List<Vector2Int> skylights = new(); // (x, broken 0/1)
        public List<Vector2> lamps = new();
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
