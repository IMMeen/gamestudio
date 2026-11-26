using UnityEngine;

namespace Rivet.Game
{
    // The Watcher always moves as if it hangs from rails and cables (Matt, v0.13.5). In the vault's observation slots it rides a trolley on a
    // visible I-beam rail, three cables running from the trolley down to its shoulders; in the Well it hangs from the winch drums on two
    // cables (WatcherVisuals.WellDressing). The look is the Watcher's own: dark graphite plate, a worn magenta stripe, small bolt heads.
    // This file is the geometry (a rail, a trolley, a set of sagging, swaying cables) and the mechanical motion helpers (an eased slide that
    // overshoots a hair and settles, and a pendulum sway that lags its acceleration). The Blender source is Tools/Blender/build_watcher_rail.py.
    public static class WatcherRail
    {
        public static readonly Color Graphite = new(0.10f, 0.105f, 0.12f), Stripe = new(0.55f, 0.05f, 0.4f);

        public class Rig
        {
            public Transform root, trolley;
            public LineRenderer[] cables;
            public bool vertical;
            public void SetActive(bool on) { root.gameObject.SetActive(on); }
        }

        static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(g.GetComponent<Collider>());
            g.name = name; g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }

        // A rail of `length` through `centre` (local to parent): horizontal, or vertical; an I-beam (web, two flanges), a stripe, bolt heads every 0.5 m,
        // and a trolley that rides it (two wheels, a hook plate). Cables: n of them, hung later with Hang.
        public static Rig Create(Transform parent, Vector3 centre, float length, bool vertical, int cables, Material steel, Material accent, Material cableMat, bool invert = false)
        {
            var r = new Rig { vertical = vertical };
            r.root = new GameObject(vertical ? "Watcher Rail (vertical)" : "Watcher Rail").transform;
            r.root.SetParent(parent, false); r.root.localPosition = centre;
            if (vertical) r.root.localRotation = Quaternion.Euler(0, 0, 90);
            // in rail space the rail runs along X
            Box("Web", r.root, Vector3.zero, new Vector3(length, 0.1f, 0.09f), steel);
            Box("Flange Top", r.root, new Vector3(0, 0.07f, 0), new Vector3(length, 0.03f, 0.24f), steel);
            Box("Flange Bottom", r.root, new Vector3(0, -0.07f, 0), new Vector3(length, 0.03f, 0.24f), steel);
            Box("Stripe", r.root, new Vector3(0, 0.0f, -0.048f), new Vector3(length, 0.035f, 0.004f), accent);
            for (float x = -length / 2 + 0.3f; x < length / 2; x += 0.5f)
            {
                Box("Bolt", r.root, new Vector3(x, 0.09f, 0.09f), new Vector3(0.035f, 0.02f, 0.035f), steel);
                Box("Bolt", r.root, new Vector3(x, 0.09f, -0.09f), new Vector3(0.035f, 0.02f, 0.035f), steel);
            }
            for (float x = -length / 2; x <= length / 2 + 0.01f; x += 2f) Box("Hanger", r.root, new Vector3(x, 0.17f, 0), new Vector3(0.06f, 0.3f, 0.06f), steel);   // up to the ceiling
            r.trolley = new GameObject("Trolley").transform;
            r.trolley.SetParent(r.root, false);
            Box("Trolley Body", r.trolley, new Vector3(0, -0.2f, 0), new Vector3(0.5f, 0.24f, 0.3f), steel);
            Box("Trolley Stripe", r.trolley, new Vector3(0, -0.2f, -0.153f), new Vector3(0.4f, 0.04f, 0.004f), accent);
            foreach (float wx in new[] { -0.17f, 0.17f })
            {
                var w = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.Destroy(w.GetComponent<Collider>());
                w.name = "Trolley Wheel"; w.transform.SetParent(r.trolley, false); w.transform.localPosition = new Vector3(wx, 0.01f, 0);
                w.transform.localScale = new Vector3(0.16f, 0.1f, 0.16f); w.transform.localRotation = Quaternion.Euler(90, 0, 0);
                w.GetComponent<Renderer>().sharedMaterial = steel;
            }
            Box("Hook Plate", r.trolley, new Vector3(0, -0.36f, 0), new Vector3(0.62f, 0.05f, 0.2f), steel);
            if (invert) r.trolley.localScale = new Vector3(1, -1, 1);   // the trolley rides on top of the rail instead of hanging below it
            r.cables = new LineRenderer[cables];
            for (int i = 0; i < cables; i++)
            {
                var go = new GameObject("Watcher Cable"); go.transform.SetParent(parent, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = false; lr.positionCount = 14; lr.sharedMaterial = cableMat;
                lr.numCapVertices = 2; lr.widthMultiplier = 0.07f; lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.cables[i] = lr;
            }
            return r;
        }

        // The trolley along the rail (metres from the rail's centre, in the direction the rail runs: +x for a horizontal one, +y for a vertical one)
        public static void Place(Rig r, float along) { r.trolley.localPosition = new Vector3(along, 0, 0); }

        // Cable i from the trolley's hook plate to a point on the rig (both in the parent's space). slack 0 = taut, 1 = a visible sag; sway
        // swings the middle sideways, so a hanging machine's cables move with it.
        public static void Hang(Rig r, int i, Vector3 from, Vector3 to, float slack, float time, float sway) => Hang(r.cables[i], i, from, to, slack, time, sway);

        // A bare cable (the Well's winch cables): a dark sheathed line, 14 points
        public static LineRenderer MakeCable(Transform parent, Material m, float width = 0.06f)
        {
            var go = new GameObject("Watcher Cable"); go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false; lr.positionCount = 14; lr.sharedMaterial = m; lr.numCapVertices = 2; lr.widthMultiplier = width;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return lr;
        }

        public static void Hang(LineRenderer lr, int i, Vector3 from, Vector3 to, float slack, float time, float sway)
        {
            int n = lr.positionCount;
            Vector3 dir = to - from; float len = dir.magnitude;
            for (int k = 0; k < n; k++)
            {
                float u = k / (n - 1f), bell = 4 * u * (1 - u);
                var p = Vector3.Lerp(from, to, u);
                p.y -= slack * 0.35f * bell * Mathf.Min(1, len / 2f);
                p.x += sway * bell * Mathf.Sin(time * 1.9f + i * 1.3f + u * 2.5f) * Mathf.Max(0.15f, slack) * 0.5f;
                lr.SetPosition(k, p);
            }
        }

        // --- the motion: eased, overshooting a hair at each stop, with a pendulum sway ---

        // Position along a slide from a to b over [t0, t1]: ease in-out (smootherstep), then settle: a damped bounce of `bounce` metres after arrival
        public static float Slide(float t, float t0, float t1, float a, float b, float bounce = 0.12f)
        {
            if (t <= t0) return a;
            float k = Mathf.Clamp01((t - t0) / (t1 - t0));
            float e = k * k * k * (k * (k * 6 - 15) + 10);
            float x = Mathf.Lerp(a, b, e);
            if (t > t1) { float s = t - t1; x += Mathf.Sign(b - a) * bounce * Mathf.Exp(-s * 5.5f) * Mathf.Sin(s * 17f); }
            return x;
        }

        // A hanging body's swing: a spring that is pushed by the trolley's acceleration. Call every frame with the trolley's velocity along the rail.
        public struct Pendulum
        {
            public float angle, angVel, prevV;
            public float Step(float dt, float v)
            {
                if (dt <= 0) return angle;
                float acc = (v - prevV) / dt; prevV = v;
                const float k = 38f, damp = 3.2f;   // about a 1 s period, lightly damped: a few swings
                angVel += (-k * angle - damp * angVel - acc * 1.6f) * dt;
                angle = Mathf.Clamp(angle + angVel * dt, -9f, 9f);
                return angle;
            }
        }
    }
}
