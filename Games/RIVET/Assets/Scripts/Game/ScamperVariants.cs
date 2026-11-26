using Rivet.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rivet.Game
{
    // The Lookout and the Climber (concepts approved 2026-11-09, Docs/Scamper_*_Concept): both are the Scamper's own rig and body
    // re-proportioned the way the concept sheets were made (bone lengths) and dressed with accessories, so they share its clips; the extra
    // poses (Lookout: scan, laser-target, alarm; Climber: climb reach) are layered on those clips after they play, from the sim's state.
    // Lookout: legs 1.55x, neck 1.9x, a clean head; the eye lens swaps to a laser sight that tracks Rivet (a thin red beam and dot,
    // harmless) and rings pulse off its head when it sounds the alarm. Climber: arms 1.3x, legs 0.85x, grapple hooks on both hands and a
    // coil of cord with a hook on its back.
    public partial class ScamperVisuals
    {
        class Var
        {
            public int kind;
            public Transform head, neck, chest, spine, armL, armR, handL, handR, legL, legR, footL, footR, lens;
            public LineRenderer beam; public Transform dot; public LineRenderer[] rings;
            public Material laserMat, hookMat, ropeMat;
            public float lift, laser, alarm; public bool measured;
        }

        const float LookoutLegs = 1.55f, LookoutNeck = 1.9f, ClimberArms = 1.3f, ClimberLegs = 0.85f;
        static readonly Color LaserRed = new(1f, 0.05f, 0.03f), AlarmAmber = new(1f, 0.62f, 0.15f);

        void SetupVariant(View v, int kind)
        {
            if (kind == 0 || !v.model) return;
            var r = new Var { kind = kind };
            Transform B(string n) => Find(v.model, n);
            r.head = B("Head"); r.neck = B("Neck"); r.chest = B("Chest"); r.spine = B("Spine");
            r.armL = B("UpperArm.L"); r.armR = B("UpperArm.R"); r.handL = B("Hand.L"); r.handR = B("Hand.R");
            r.legL = B("UpperLeg.L"); r.legR = B("UpperLeg.R"); r.footL = B("Foot.L"); r.footR = B("Foot.R");
            if (!r.head || !r.chest) return;
            r.hookMat = Lit(new Color(0.3f, 0.3f, 0.32f), 0.4f, 0.9f);
            r.ropeMat = Lit(new Color(0.2f, 0.13f, 0.09f), 0.1f, 0f);
            if (kind == ScamperDef.Lookout)
            {
                // the laser sight: a red lens disc over the eye, a thin beam to Rivet with a dot where it lands
                r.laserMat = LevelEffects.Additive(); r.laserMat.SetColor("_BaseColor", LaserRed); var ringMat = LevelEffects.Additive();
                var lens = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(lens.GetComponent<Collider>());
                lens.name = "Laser Lens"; r.lens = lens.transform; r.lens.SetParent(r.head, false);
                r.lens.localPosition = new Vector3(0f, 0.014f, 0.08f); r.lens.localScale = new Vector3(0.04f, 0.002f, 0.04f);
                r.lens.localRotation = Quaternion.Euler(90, 0, 0);
                var lm = Lit(LaserRed, 0.9f, 0f); lm.EnableKeyword("_EMISSION"); lm.SetColor("_EmissionColor", LaserRed * 3f);
                lens.GetComponent<Renderer>().sharedMaterial = lm;
                lens.SetActive(false);
                var bg = new GameObject("Laser Beam"); bg.transform.SetParent(v.root, false);
                r.beam = bg.AddComponent<LineRenderer>(); r.beam.useWorldSpace = true; r.beam.positionCount = 2; r.beam.widthMultiplier = 0.012f;
                r.beam.sharedMaterial = r.laserMat; r.beam.startColor = r.beam.endColor = LaserRed; r.beam.shadowCastingMode = ShadowCastingMode.Off; r.beam.enabled = false;
                var dotG = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(dotG.GetComponent<Collider>());
                dotG.name = "Laser Dot"; r.dot = dotG.transform; r.dot.SetParent(v.root, false); r.dot.localScale = Vector3.one * 0.05f;
                var dr = dotG.GetComponent<Renderer>(); dr.sharedMaterial = new Material(r.laserMat); dr.shadowCastingMode = ShadowCastingMode.Off; dotG.SetActive(false);
                // alarm rings: three amber circles that expand from the head
                r.rings = new LineRenderer[3];
                for (int k = 0; k < 3; k++)
                {
                    var g = new GameObject("Alarm Ring"); g.transform.SetParent(v.root, false);
                    var lr = g.AddComponent<LineRenderer>(); lr.loop = true; lr.useWorldSpace = false; lr.positionCount = 40; lr.widthMultiplier = 0.06f;
                    lr.sharedMaterial = ringMat; lr.shadowCastingMode = ShadowCastingMode.Off; lr.enabled = false;
                    var pts = new Vector3[40]; for (int j = 0; j < 40; j++) { float a = j / 40f * Mathf.PI * 2; pts[j] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); }
                    lr.SetPositions(pts); r.rings[k] = lr;
                }
            }
            else
            {
                // grapple hooks on both hands (a curved claw with a barb) and a coil of cord with a hook on the back
                foreach (var hand in new[] { r.handL, r.handR })
                {
                    if (!hand) continue;
                    var hook = MeshObj("Grapple Hook", HookMesh(0.055f, 0.012f), r.hookMat); hook.SetParent(hand, false); hook.localPosition = Vector3.zero;
                    var barb = MeshObj("Barb", ConeMesh(0.016f, 0.05f), r.hookMat); barb.SetParent(hand, false); barb.localPosition = new Vector3(0, 0, 0.03f);
                }
                var coil = new GameObject("Rope Coil").transform; coil.SetParent(r.chest, false); coil.localPosition = new Vector3(0, 0.0f, 0.1f);
                for (int k = 0; k < 5; k++)
                {
                    var ring = MeshObj("Coil", TorusMesh(0.075f, 0.014f), r.ropeMat); ring.SetParent(coil, false); ring.localPosition = new Vector3(0, k * 0.012f - 0.024f, 0);
                }
                var hk = MeshObj("Back Hook", HookMesh(0.035f, 0.008f), r.hookMat); hk.SetParent(coil, false); hk.localPosition = new Vector3(0.09f, -0.09f, 0);
            }
            if (kind == ScamperDef.Lookout) v.model.localScale = Vector3.one * 1.2f;   // the concept stands 0.78 u: legs and neck stretched, a touch larger overall
            v.vr = r;
        }

        static Transform MeshObj(string name, Mesh m, Material mat)
        {
            var g = new GameObject(name); g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.On;
            return g.transform;
        }

        static Mesh Build(string name, System.Collections.Generic.List<Vector3> vs, System.Collections.Generic.List<int> ts)
        {
            var m = new Mesh { name = name }; m.SetVertices(vs); m.SetTriangles(ts, 0); m.RecalculateNormals(); return m;
        }

        // a torus in the XZ plane
        static Mesh TorusMesh(float R, float r, int seg = 20, int side = 7)
        {
            var vs = new System.Collections.Generic.List<Vector3>(); var ts = new System.Collections.Generic.List<int>();
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < side; j++)
                {
                    float a = i / (float)seg * Mathf.PI * 2, b = j / (float)side * Mathf.PI * 2;
                    vs.Add(new Vector3((R + r * Mathf.Cos(b)) * Mathf.Cos(a), r * Mathf.Sin(b), (R + r * Mathf.Cos(b)) * Mathf.Sin(a)));
                }
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < side; j++)
                {
                    int a = i * side + j, b = ((i + 1) % seg) * side + j, c = ((i + 1) % seg) * side + (j + 1) % side, d = i * side + (j + 1) % side;
                    ts.AddRange(new[] { a, b, c, a, c, d });
                }
            return Build("Torus", vs, ts);
        }

        // a tube bent through about 190 degrees in the YZ plane: a grapple hook
        static Mesh HookMesh(float R, float r, int seg = 14, int side = 6)
        {
            var vs = new System.Collections.Generic.List<Vector3>(); var ts = new System.Collections.Generic.List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.Lerp(-30, 160, i / (float)seg) * Mathf.Deg2Rad;
                var c = new Vector3(0, R * Mathf.Sin(a), -R * Mathf.Cos(a) + R); var n = new Vector3(0, Mathf.Sin(a), -Mathf.Cos(a));
                float taper = Mathf.Lerp(1f, 0.35f, i / (float)seg);
                for (int j = 0; j < side; j++) { float b = j / (float)side * Mathf.PI * 2; vs.Add(c + (n * Mathf.Cos(b) + Vector3.right * Mathf.Sin(b)) * r * taper); }
            }
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < side; j++)
                {
                    int a = i * side + j, b = (i + 1) * side + j, c = (i + 1) * side + (j + 1) % side, d = i * side + (j + 1) % side;
                    ts.AddRange(new[] { a, b, c, a, c, d });
                }
            return Build("Hook", vs, ts);
        }

        static Mesh ConeMesh(float r, float len, int side = 8)
        {
            var vs = new System.Collections.Generic.List<Vector3>(); var ts = new System.Collections.Generic.List<int>();
            for (int j = 0; j < side; j++) { float b = j / (float)side * Mathf.PI * 2; vs.Add(new Vector3(Mathf.Cos(b) * r, Mathf.Sin(b) * r, 0)); }
            vs.Add(new Vector3(0, 0, len));
            for (int j = 0; j < side; j++) ts.AddRange(new[] { j, side, (j + 1) % side });
            return Build("Barb", vs, ts);
        }

        // swing a limb so it points along a world direction (the FBX bone axes need not be known), w = how far
        static void PointBone(Transform b, Vector3 dir, float w)
        {
            if (!b || b.childCount == 0) return;
            var cur = (b.GetChild(0).position - b.position);
            if (cur.sqrMagnitude < 1e-8f) return;
            var q = Quaternion.FromToRotation(cur.normalized, dir.normalized);
            b.rotation = Quaternion.Slerp(Quaternion.identity, q, Mathf.Clamp01(w)) * b.rotation;
        }

        // stretch a bone along its own length: the axis its first child sits along (the FBX import may put it on any axis)
        static void Scale(Transform t, float k)
        {
            if (!t) return;
            var p = t.childCount > 0 ? t.GetChild(0).localPosition : Vector3.up;
            var a = new Vector3(Mathf.Abs(p.x), Mathf.Abs(p.y), Mathf.Abs(p.z));
            var sc = Vector3.one;
            if (a.x >= a.y && a.x >= a.z) sc.x = k; else if (a.y >= a.z) sc.y = k; else sc.z = k;
            t.localScale = sc;
        }
        static void Proportion(Var r)
        {
            if (r.kind == ScamperDef.Lookout) { Scale(r.legL, LookoutLegs); Scale(r.legR, LookoutLegs); Scale(r.neck, LookoutNeck); }
            else { Scale(r.armL, ClimberArms); Scale(r.armR, ClimberArms); Scale(r.legL, ClimberLegs); Scale(r.legR, ClimberLegs); }
        }

        // After the clips have posed the body this frame: the body proportions, the extra poses, the laser and the alarm.
        void VariantPost(View v, RivetSim.Scamper c, RivetSim s, float dt, float time, int i)
        {
            var r = v.vr;
            // stand on the floor: the longer (or shorter) legs move the feet, so lift the model by what they moved (measured once)
            if (!r.measured && r.footL && r.footR)
            {
                r.measured = true;
                float f0 = Mathf.Min(r.footL.position.y, r.footR.position.y);
                Proportion(r);
                float f1 = Mathf.Min(r.footL.position.y, r.footR.position.y);
                r.lift = (f0 - f1) / Mathf.Max(0.0001f, v.root.lossyScale.y);
            }
            else Proportion(r);
            v.model.localPosition += Vector3.up * r.lift;
            bool down = c.state is RivetSim.ScamperState.Down or RivetSim.ScamperState.Thrown;

            if (r.kind == ScamperDef.Lookout)
            {
                r.laser = Mathf.MoveTowards(r.laser, c.laser && !down ? 1 : 0, dt * 8);
                bool alarm = c.alarmT > 0 && !down;
                if (alarm && r.alarm < 0.01f) Debug.Log($"VARIANT alarm start lock={c.lock_} t={Time.time}");
                r.alarm = Mathf.MoveTowards(r.alarm, alarm ? 1 : 0, dt * 6);
                if (r.alarm > 0.001f)   // alarm pose: head thrown back, both arms up
                {
                    r.head.rotation = Quaternion.AngleAxis(-22 * r.alarm * (c.dir >= 0 ? 1 : -1), Vector3.forward) * r.head.rotation;   // nose up
                    PointBone(r.armL, new Vector3(-0.35f, 1, 0), r.alarm); PointBone(r.armR, new Vector3(0.35f, 1, 0), r.alarm);
                }
                else if (r.laser < 0.5f && !down) r.head.localRotation = r.head.localRotation * Quaternion.Euler(0, 0, 14 * Mathf.Sin(time * 0.9f + i));   // scanning
                bool on = r.laser > 0.01f;
                r.lens.gameObject.SetActive(on); r.beam.enabled = on; r.dot.gameObject.SetActive(on);
                if (on)
                {
                    var from = r.lens.position;
                    var to = transform.TransformPoint(RivetSpace.ToWorld(s.x, s.y - 4, 0));
                    r.beam.SetPosition(0, from); r.beam.SetPosition(1, to);
                    float locked = Mathf.Clamp01(c.lock_ / RivetSim.LOOKOUT_LOCK);
                    float a = r.laser * Mathf.Lerp(0.5f, 1.6f, locked) * (0.85f + 0.15f * Mathf.Sin(time * 60));   // thin and dim while it locks, then bright
                    var col = LaserRed * a; r.beam.startColor = col; r.beam.endColor = col * 0.8f;
                    r.beam.widthMultiplier = Mathf.Lerp(0.006f, 0.014f, locked);
                    r.dot.position = to + Vector3.back * 0.02f; r.dot.localScale = Vector3.one * Mathf.Lerp(0.03f, 0.06f, locked) * (0.8f + 0.3f * Mathf.Sin(time * 30));
                    r.dot.GetComponent<Renderer>().sharedMaterial.SetColor("_BaseColor", LaserRed * a);
                    foreach (var m in v.eyes) m.SetColor("_EmissionColor", LaserRed * 0.35f);   // the yellow eye dims behind the red lens
                    v.light.color = LaserRed;
                }
                float rt = c.alarmT > 0 ? 1 - c.alarmT / RivetSim.LOOKOUT_ALARM : 1;
                for (int k = 0; k < 3; k++)
                {
                    var ring = r.rings[k]; float ph = Mathf.Clamp01(rt * 1.7f - k * 0.22f);
                    bool show = alarm && ph > 0 && ph < 1;
                    ring.enabled = show;
                    if (!show) continue;
                    ring.transform.position = r.head.position + Vector3.up * 0.02f;
                    ring.transform.localScale = Vector3.one * Mathf.Lerp(0.08f, 0.34f, ph);
                    var col = AlarmAmber * (1.6f * (1 - ph)); ring.startColor = ring.endColor = col;
                }
            }
            else
            {
                // grapple: while it climbs (the high leap) the arms reach up alternately
                bool climbing = c.climbing && c.state == RivetSim.ScamperState.Leap;
                r.alarm = Mathf.MoveTowards(r.alarm, climbing ? 1 : 0, dt * 10);
                float w = r.alarm;
                if (w > 0.001f)
                {
                    float sw = Mathf.Sin(time * 14 + i);
                    float up = c.dir >= 0 ? 1 : -1;
                    PointBone(r.armL, new Vector3(0.45f * up, 1, 0), w * (0.8f + 0.2f * sw)); PointBone(r.armR, new Vector3(0.7f * up, 0.8f, 0), w * (0.8f - 0.2f * sw));
                }
            }
        }
    }
}
