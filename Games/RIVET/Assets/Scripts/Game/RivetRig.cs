using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Game
{
    // Rivet as a character in the cutscenes (intro production review): the body and the core are driven separately.
    //  root       his centre: position, and the whole droid's drift (yaw/roll while he hangs)
    //  squash     a world-aligned pivot at his base: squash on contact scales the body only, never the core
    //  body       Rivet_Body: tumbles and rolls (BodyRotation, relative to root; its holder under the squash pivot stays level)
    //  core       Rivet_Core: lags the body on a spring (stiffness 120, damping 14) and settles upright, or turned to
    //             CoreTarget (a look); dragged a little by the body's spin
    //  lids       Rivet_LidTop/LidBottom from one LidOpen 0..1 (0 closed, 1 open; 1.05 overshoots)
    //  antenna    Rivet_Antenna: a one-bone spring (6 Hz, damping ratio 0.25) excited by his acceleration
    //  aperture   Rivet_Aperture0-5: Aperture 0 closed over the lens, 1 open (the exported pose)
    // Dust (RivetDust) is a shader on his materials: settled where his surfaces faced up in storage.
    public class RivetRig
    {
        public const float Radius = 0.18f;
        public Transform root, squash, body, core, lidTop, lidBottom, antenna, studs, chips;   // studs: the eight hex rivets round the faceplate (v0.13.5: their own mesh)
        public Quaternion BodyRotation = Quaternion.identity, CoreTarget = Quaternion.identity;
        public float LidOpen = 1, Aperture = 1;
        public Vector2 AntennaBias;   // a steady lean (degrees: x pitch, y roll), e.g. bent by the wind
        public readonly List<Material> dustMats = new();
        public Material coreMat, antennaMat;

        readonly Transform[] blades = new Transform[6];
        readonly Quaternion[] bladeBase = new Quaternion[6];
        readonly Vector3[] bladeTilt = new Vector3[6];
        Vector3 lensAxis = Vector3.back;
        float tiltSign = -1;
        const float ApertureTilt = 19f, ApertureSpin = 30f;   // build_rivet.py APERTURE_TILT / APERTURE_SPIN

        Quaternion coreRot = Quaternion.identity, prevBody = Quaternion.identity, lidTopBase, lidBottomBase, antennaBase;
        Vector3 coreOmega, prevAntennaPos, prevAntennaVel;
        Vector2 ant, antVel;   // antenna angles (x: pitch about core X, y: roll about core Z), degrees
        float squashT = -1;
        bool primed;

        public const float CoreStiffness = 120, CoreDamping = 14, CoreDrag = 5;
        public const float AntennaHz = 6, AntennaZeta = 0.25f, AntennaGain = 240;   // deg per (m/s) of sudden change: ~25 deg on the clang

        // The shiny studs round the faceplate clash with the faceplate animation in the intro's close-up (Matt, v0.13.5): the cutscene's Rivet hides them. The game's Rivet keeps them.
        public void HideStuds() { if (studs) studs.gameObject.SetActive(false); if (chips) chips.gameObject.SetActive(false); }   // v0.13.7: also the bare-steel chips on the hazard band round his middle (Rivet_Chips)

        public static RivetRig Build(Transform parent, GameObject model, Vector3 localPos)
        {
            var rig = new RivetRig();
            rig.root = new GameObject("Rivet").transform;
            rig.root.SetParent(parent, false); rig.root.localPosition = localPos;
            if (!model) return rig;
            var m = Object.Instantiate(model, rig.root, false);
            m.name = "Rivet Model";
            rig.squash = new GameObject("Squash Pivot").transform;
            rig.squash.SetParent(rig.root, false); rig.squash.localPosition = new Vector3(0, -Radius, 0);
            var bodyHolder = new GameObject("Body Holder").transform;
            bodyHolder.SetParent(rig.squash, false); bodyHolder.localPosition = new Vector3(0, Radius, 0);
            rig.body = m.transform.Find("Rivet_Body");
            rig.core = m.transform.Find("Rivet_Core");
            rig.chips = rig.body ? rig.body.Find("Rivet_Chips") : null;
            if (rig.body) rig.body.SetParent(bodyHolder, false);
            if (rig.core)
            {
                rig.studs = rig.core.Find("Rivet_Studs");
                rig.lidTop = rig.core.Find("Rivet_LidTop"); rig.lidBottom = rig.core.Find("Rivet_LidBottom");
                rig.antenna = rig.core.Find("Rivet_Antenna");
                if (rig.lidTop) rig.lidTopBase = rig.lidTop.localRotation;
                if (rig.lidBottom) rig.lidBottomBase = rig.lidBottom.localRotation;
                if (rig.antenna) rig.antennaBase = rig.antenna.localRotation;
                var sum = Vector3.zero;
                for (int k = 0; k < 6; k++)
                {
                    rig.blades[k] = rig.core.Find("Rivet_Aperture" + k);
                    if (!rig.blades[k]) continue;
                    rig.bladeBase[k] = rig.blades[k].localRotation;
                    sum += rig.blades[k].GetComponent<MeshFilter>().sharedMesh.bounds.center;
                }
                if (sum.sqrMagnitude > 1e-8f) rig.lensAxis = sum.normalized;
                // each blade swings back in about the tangent through its centre (sign: the way that brings it to the axis)
                for (int k = 0; k < 6; k++)
                {
                    if (!rig.blades[k]) continue;
                    var c = rig.blades[k].GetComponent<MeshFilter>().sharedMesh.bounds.center;
                    var radial = (c - rig.lensAxis * Vector3.Dot(c, rig.lensAxis)).normalized;
                    rig.bladeTilt[k] = Vector3.Cross(rig.lensAxis, radial);
                    if (k == 0) rig.tiltSign = Vector3.Angle(Quaternion.AngleAxis(-ApertureTilt, rig.bladeTilt[k]) * c, rig.lensAxis) < Vector3.Angle(c, rig.lensAxis) ? -1 : 1;
                }
            }
            return rig;
        }

        public Vector3 LensAxis => lensAxis;

        public void Contact() => squashT = 0;                         // squash this frame
        public void KickCore(Vector3 angularVelocity) => coreOmega += angularVelocity;   // rad/s, root space
        public void FlickAntenna(float pitchDegPerSec) => antVel.x += pitchDegPerSec;

        // settle everything to the current targets (after a cut or at the start)
        public void Snap()
        {
            coreRot = CoreTarget; coreOmega = Vector3.zero; prevBody = BodyRotation;
            ant = antVel = Vector2.zero; primed = false;
            Apply();
        }

        public void Tick(float dt)
        {
            if (!root) return;
            dt = Mathf.Max(dt, 1e-4f);
            // ---- core spring: toward its target, dragged a little by the body's spin ----
            var dq = BodyRotation * Quaternion.Inverse(prevBody);
            dq.ToAngleAxis(out float bAng, out var bAxis);
            if (bAng > 180) bAng -= 360;
            var bodyOmega = float.IsInfinity(bAxis.x) || float.IsNaN(bAxis.x) ? Vector3.zero : bAxis * (bAng * Mathf.Deg2Rad / dt);
            prevBody = BodyRotation;
            var err = CoreTarget * Quaternion.Inverse(coreRot);
            err.ToAngleAxis(out float eAng, out var eAxis);
            if (eAng > 180) eAng -= 360;
            var e = float.IsInfinity(eAxis.x) || float.IsNaN(eAxis.x) ? Vector3.zero : eAxis * (eAng * Mathf.Deg2Rad);
            int steps = Mathf.CeilToInt(dt / 0.004f); float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                coreOmega += (CoreStiffness * e - CoreDamping * coreOmega + CoreDrag * (bodyOmega - coreOmega)) * h;
                float w = coreOmega.magnitude;
                if (w > 1e-5f) { var step = Quaternion.AngleAxis(w * h * Mathf.Rad2Deg, coreOmega / w); coreRot = step * coreRot; e -= coreOmega * h; }
            }
            // ---- antenna: driven by the sudden change in its base's velocity ----
            if (antenna)
            {
                var pos = antenna.position;
                if (!primed) { prevAntennaPos = pos; prevAntennaVel = Vector3.zero; primed = true; }
                var vel = (pos - prevAntennaPos) / dt;
                var dv = core.InverseTransformDirection(vel - prevAntennaVel);
                prevAntennaPos = pos; prevAntennaVel = vel;
                if (dv.magnitude < 40) antVel += new Vector2(-dv.z, dv.x + 0.6f * dv.y) * AntennaGain;   // the bent rod also droops on a vertical jolt
                float wn = AntennaHz * Mathf.PI * 2;
                for (int i = 0; i < steps; i++)
                {
                    antVel += (-wn * wn * ant - 2 * AntennaZeta * wn * antVel) * h;
                    ant += antVel * h;
                }
                ant = Vector2.ClampMagnitude(ant, 38);
            }
            // ---- squash: 1.12 x 0.85 x 1.12 for 2 frames, back through 0.95 x 1.06 over 4 frames, settled by 120 ms ----
            if (squashT >= 0) squashT += dt;
            Apply();
        }

        public static Vector3 SquashAt(float s)
        {
            if (s < 0) return Vector3.one;
            if (s < 2 / 60f) return new Vector3(1.12f, 0.85f, 1.12f);
            if (s < 6 / 60f) { float u = (s - 2 / 60f) / (4 / 60f); return Vector3.Lerp(new Vector3(1.12f, 0.85f, 1.12f), new Vector3(0.95f, 1.06f, 0.95f), u); }
            if (s < 0.12f) { float u = (s - 6 / 60f) / (0.12f - 6 / 60f); return Vector3.Lerp(new Vector3(0.95f, 1.06f, 0.95f), Vector3.one, u); }
            return Vector3.one;
        }

        void Apply()
        {
            if (body) body.localRotation = Quaternion.Inverse(root.parent.rotation) * root.rotation * BodyRotation;   // the body's holder stays level with the set
            if (squash) { squash.rotation = root.parent.rotation; squash.localScale = SquashAt(squashT); }
            if (core) core.localRotation = coreRot;
            float lid = Mathf.LerpUnclamped(-10, 0, LidOpen);
            if (lidTop) lidTop.localRotation = lidTopBase * Quaternion.Euler(lid, 0, 0);
            if (lidBottom) lidBottom.localRotation = lidBottomBase * Quaternion.Euler(-lid, 0, 0);
            if (antenna) antenna.localRotation = antennaBase * Quaternion.Euler(ant.x + AntennaBias.x, 0, ant.y + AntennaBias.y);
            float shut = 1 - Mathf.Clamp01(Aperture);
            for (int k = 0; k < 6; k++)
                if (blades[k])
                    blades[k].localRotation = Quaternion.AngleAxis(-ApertureSpin * shut, lensAxis) * Quaternion.AngleAxis(tiltSign * ApertureTilt * shut, bladeTilt[k]) * bladeBase[k];
        }

        public void SetDust(float amount) { foreach (var m in dustMats) if (m) m.SetFloat("_DustAmount", amount); }
        // wipe a patch (object-space direction, angular radius in degrees) where a clump slid off
        public void ClearDust(Vector3 dirObject, float radiusDeg) { foreach (var m in dustMats) if (m) m.SetVector("_DustClear", new Vector4(dirObject.x, dirObject.y, dirObject.z, Mathf.Cos(radiusDeg * Mathf.Deg2Rad))); }
    }

    // Puts Rivet's materials on the dusty shader (Resources/RivetShaders/RivetDusty): instanced copies, so the model's
    // assets are never touched. The glowing eye and the antenna light stay on URP Lit.
    public static class RivetDust
    {
        static Shader shader;

        // dusty: false keeps his own shiny materials (instanced copies still), e.g. the intro since Matt's v0.8.9 notes
        public static List<Material> Apply(Transform model, Quaternion storedRotation, List<Material> into = null, bool dusty = true, System.Action<Material> eye = null, System.Action<Material> status = null)
        {
            into ??= new List<Material>();
            if (!shader) shader = Resources.Load<Shader>("RivetShaders/RivetDusty");
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                // dust settled along world up while he hung in storage, in this part's own space
                var upObj = Quaternion.Inverse(storedRotation * Quaternion.Inverse(model.rotation) * r.transform.rotation) * Vector3.up;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (!mats[i] || !mats[i].name.StartsWith("Rivet_")) continue;   // only his own surfaces (not the magnet ring, lights)
                    var n = mats[i].name;
                    var copy = new Material(mats[i]) { name = n };
                    if (n.StartsWith("Rivet_Core") && !n.Contains("Rim")) { copy.EnableKeyword("_EMISSION"); eye?.Invoke(copy); }
                    else if (n.StartsWith("Rivet_Status")) { copy.EnableKeyword("_EMISSION"); status?.Invoke(copy); }
                    else if (shader && dusty)
                    {
                        copy.shader = shader;
                        copy.SetVector("_DustUp", upObj);
                        // the band and the face must still read
                        float max = n.Contains("Hazard") ? 0.5f : n.Contains("FacePlate") || n.Contains("Bezel") || n.Contains("Aperture") ? 0.45f : 0.85f;
                        copy.SetFloat("_DustMax", max);
                        copy.SetFloat("_DustAmount", 1);
                        copy.SetVector("_DustClear", new Vector4(0, 1, 0, 2));
                        copy.SetFloat("_Wear", 0);   // no scratches or scuffs: he stays shiny (Matt)
                        into.Add(copy);
                    }
                    mats[i] = copy;
                }
                r.sharedMaterials = mats;
            }
            return into;
        }
    }
}
