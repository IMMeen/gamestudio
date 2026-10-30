using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Game
{
    // ---------- "The teleporter" (spec section 22), production pass ----------
    // Cutscene production review (Art Director + 3D Modeler; every change approved by Matt, 2026-10-30). Times come from
    // Resources/RivetIntro/TeleporterTimeline (IntroTimeline.TeleporterDefault). Two Rivets (RivetRig): the one that
    // leaves from the well's pad and the one that condenses in the warehouse corner.
    //  1 Departure  0.0-2.6  a low two-shot, Rivet on the pad and the wreck behind: arcs leap from the pylons into him,
    //                        he stretches tall, the flash (0.6), and the camera cranes out over the wreck, easing out
    //  1b Last lens 2.6-3.8  the Watcher's eye flickers three times, its iris opens wide, magenta fades to grey; dead
    //  1c Wreck     3.8-4.6  the wreck: torn cables swinging and spitting, buckled plates, a tentacle twitching
    //  2 Up         4.6-6.8  a ribbon of light accelerates up the column, shedding spiralling motes; the camera whips up
    //                        and loses it; a white flash at the top (6.6)
    //  3 Arrival    6.8-12.6 a dead corner, still; the pad wakes in stages; green streams in and he condenses (a dissolve),
    //                        still stretched, drops the last 4 cm with a squash, steams; his eye fades green to blue with
    //                        a blink and his face core looks left, right and up at the skylight
    // Then Level 6 continues the roll-out (RivetGame).
    public partial class Cutscenes
    {
        public static float TeleLength => IntroTimeline.Load("TeleporterTimeline", IntroTimeline.TeleporterDefault).length;
        WatcherVisuals.WatcherRig teleRig;
        RivetRig teleFrom, teleTo;
        Material fromEye, fromStatus, toEye, toStatus;
        Light fromLight, toLight;
        readonly List<LineRenderer> teleArcs = new();
        Mesh streakMesh; Material streakMat; Transform streakT; Light streakLight; ParticleSystem streakMotes;
        ParticleSystem streamIn, steam;
        readonly List<RopeCable> wreckCables = new();
        Vector3[] twitchBase;
        float arcJitterT, twitchNext, twitchT = -1, whipFrom;
        bool teleArrived, ringMade, steamOn;
        Vector3 lastStreakLook;

        void SetupTeleTimeline()
        {
            var t = setRoot.transform;
            tl = IntroTimeline.Load("TeleporterTimeline", IntroTimeline.TeleporterDefault);
            introT = prevIntroT = 0; teleArrived = false; ringMade = false; steamOn = false; twitchT = -1; twitchNext = 1.2f;
            teleArcs.Clear(); wreckCables.Clear();

            // the Rivet who leaves: on the pad, eye green in the field
            teleFrom = RivetRig.Build(t, rivetModel, new Vector3(PadX, 0.24f, 0.3f));
            var fm = RivetDust.Apply(teleFrom.root, teleFrom.root.rotation, null, eye: e => fromEye = e, status: st => fromStatus = st);
            foreach (var m in fm) m.SetFloat("_DustAmount", 0);
            teleFrom.Snap();
            fromLight = AddLight(teleFrom.root, "Core Light", LightType.Point, new Vector3(0, 0, -0.5f), RivetGame.EyeBeacon, 0, 2.5f);
            // the Rivet who arrives: not there yet (fully dissolved)
            teleTo = RivetRig.Build(t, rivetModel, ArrivalOffset + new Vector3(0, 0.26f, 0.3f));
            teleTo.dustMats.Clear();
            RivetDust.Apply(teleTo.root, teleTo.root.rotation, teleTo.dustMats, eye: e => toEye = e, status: st => toStatus = st);
            foreach (var m in teleTo.dustMats) { m.SetFloat("_DustAmount", 0); m.SetFloat("_Dissolve", 1); }
            teleTo.Snap();
            teleTo.root.gameObject.SetActive(false);
            toLight = AddLight(teleTo.root, "Core Light", LightType.Point, new Vector3(0, 0, -0.5f), RivetGame.EyeBeacon, 0, 2.5f);
            UseRivet(teleFrom);
            SetCore(0.9f, RivetGame.EyeBeacon);

            // arcs from each pylon into him: 3-4 jagged lines each
            var arcMatL = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); LevelLighting.SetAdditive(arcMatL);
            foreach (var top in pylonTops)
                for (int k = 0; k < 4; k++)
                {
                    var lr = new GameObject("Arc").AddComponent<LineRenderer>();
                    lr.transform.SetParent(t, false); lr.useWorldSpace = true; lr.positionCount = 9; lr.widthMultiplier = 0.012f;
                    lr.sharedMaterial = arcMatL;
                    var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(new Color(0.85f, 1f, 0.9f), 0), new GradientColorKey(TeleGreen, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.8f, 1) });
                    lr.colorGradient = g;
                    lr.enabled = false;
                    teleArcs.Add(lr);
                }

            // the streak: a 2.5 m tapered ribbon, white at its head and green down its tail, with a light riding it and
            // spiralling motes it sheds
            streakMesh = new Mesh { name = "Streak" }; streakMesh.MarkDynamic();
            streakT = MeshObj(t, "Green Streak", streakMesh, Vector3.zero, streakMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"))).transform;
            LevelLighting.SetAdditive(streakMat); streakMat.SetTexture("_BaseMap", SoftStrip());
            streakT.gameObject.SetActive(false);
            streakLight = AddLight(t, "Streak Light", LightType.Point, new Vector3(PadX, 0.5f, 0.3f), TeleGreen, 0, 3);
            streakMotes = StreakMotes(t);

            // the wreck's damage: torn cables swinging from the ceiling, buckled plates under the mantle, chips, and one
            // tentacle twitching on an irregular beat
            var sheath = Lit(new Color(0.12f, 0.12f, 0.13f), 0.5f, 0.4f); sheath.SetFloat("_Cull", 0);
            var copper = Lit(new Color(0.8f, 0.42f, 0.18f), 0.9f, 0.4f, new Color(1f, 0.45f, 0.1f) * 0.9f); copper.SetFloat("_Cull", 0);
            int seed = 0;
            foreach (var (anchor, len) in new[] { (new Vector3(-1.4f, 5.4f, 0.9f), 2.6f), (new Vector3(-3.6f, 5.4f, 1.7f), 2.1f) })
            {
                var c = RopeCable.Create(t, anchor, len, sheath, copper, "Torn Cable");
                int s = seed++;
                c.sim.force = i => new Vector3(0.9f * Mathf.Sin(Time.time * 1.1f + s * 2) + 0.4f * Mathf.Sin(Time.time * 2.9f + i * 0.3f), 0, 0.3f * Mathf.Sin(Time.time * 0.7f + s)) * (i / (float)RopeSim.Count);
                for (int i = 0; i < RopeSim.Count; i++) c.sim.prev[i] = c.sim.p[i] - new Vector3(1.6f * i / (RopeSim.Count - 1f), 0, 0) * RopeSim.Step;
                wreckCables.Add(c);
            }
            var plate = Lit(new Color(0.2f, 0.21f, 0.23f), 0.5f, 0.3f);
            Shot(Box("Buckled Plate", t, new Vector3(-2.0f, 0.05f, 1.0f), new Vector3(1.0f, 0.05f, 0.9f), plate, new Vector3(9, 4, -7)));
            Shot(Box("Buckled Plate", t, new Vector3(-3.2f, 0.07f, 1.7f), new Vector3(0.9f, 0.05f, 0.9f), plate, new Vector3(-11, 18, 8)));
            var chips = Lit(new Color(0.25f, 0.25f, 0.27f), 0.4f, 0.2f);
            var rng = new System.Random(19);
            for (int k = 0; k < 14; k++)
                Shot(Box("Debris", t, new Vector3(-3.6f + (float)rng.NextDouble() * 3.2f, 0.02f, 0.2f + (float)rng.NextDouble() * 1.8f), Vector3.one * (0.03f + (float)rng.NextDouble() * 0.07f), chips, new Vector3(0, (float)rng.NextDouble() * 360, (float)rng.NextDouble() * 30)));
            twitchBase = WreckTentacle(2);

            // the arrival: green streaming in, steam off his hot shell
            streamIn = StreamIn(t, ArrivalOffset + new Vector3(0, 0.3f, 0.3f));
            steam = Steam(t, ArrivalOffset + new Vector3(0, 0.3f, 0.3f));
            Drip(t, ArrivalOffset + new Vector3(1.3f, 3.2f, 0.9f));

            foreach (var tip in teleRig.tips) foreach (var r in tip.GetComponentsInChildren<Renderer>()) if (r.name == "Spark") r.gameObject.SetActive(false);
            column.gameObject.SetActive(true);
            fade = 0;
            FrameTele(0, 0);
        }

        // the eye, antenna and light SetCore drives
        void UseRivet(RivetRig r)
        {
            bool from = r == teleFrom;
            rivetCore = from ? fromEye : toEye; rivetAntenna = from ? fromStatus : toStatus; rivetLight = from ? fromLight : toLight;
            if (rivetCore) coreBase = rivetCore.HasProperty("_BaseColor") ? rivetCore.GetColor("_BaseColor") : Color.white;
            rivet = r.root;
        }

        // the wreck's tentacle i as BuildTeleSet lays it
        Vector3[] WreckTentacle(int i)
        {
            float[] roots = { -2.1f, -1.3f, -0.5f, 0.5f, 1.3f, 2.1f };
            var t = setRoot.transform;
            var r = t.InverseTransformPoint(teleRig.root.TransformPoint(new Vector3(roots[i] * 0.55f, -1.1f, -0.4f)));
            var tip = new Vector3(r.x + 1.2f + i * 0.35f, 0.1f, -0.3f - i * 0.08f);
            return WatcherVisuals.Curve(r, r + new Vector3(0.4f, -0.5f, 0), tip + new Vector3(-0.6f, 0.4f, 0), tip);
        }

        void FrameTele(float t, float dt)
        {
            Vector3 pos, look; float fov;
            if (t < tl["lensFlicker"])
            {
                // the low two-shot; after the flash the camera cranes out over the wreck, most of the move in the first 1.5 s
                float u = Mathf.Clamp01((t - tl["flash"]) / 2.0f), k = 1 - Mathf.Pow(1 - u, 3.2f);
                pos = Vector3.Lerp(new Vector3(PadX + 0.95f, 0.38f, -1.35f), new Vector3(0.6f, 2.7f, -7.4f), k);
                look = Vector3.Lerp(new Vector3(PadX - 1.5f, 0.55f, 0.7f), new Vector3(-0.6f, 1.0f, 0.9f), k);
                fov = Mathf.Lerp(40, 44, k);
            }
            else if (t < tl.shots[2].start)
            {
                // the last lens, close
                var eye = setRoot.transform.InverseTransformPoint(teleRig.pupil.position);
                float k = (t - tl["lensFlicker"]) / (tl.shots[2].start - tl["lensFlicker"]);
                pos = eye + new Vector3(0.55f, 0.25f, -2.3f + 0.15f * k);
                look = eye + new Vector3(0, 0.1f, 0);
                fov = 32;
            }
            else if (t < tl["streak"])
            {
                float k = (t - tl.shots[2].start) / (tl["streak"] - tl.shots[2].start);
                pos = new Vector3(0.6f - 0.2f * k, 2.6f, -7.3f);
                look = new Vector3(-0.8f, 0.95f, 0.9f);
                fov = 44;
            }
            else if (t < tl.shots[4].start)
            {
                // beside the pad, following the streak up the column; the whip-tilt loses it
                pos = new Vector3(PadX + 0.45f, 0.3f, -2.0f);
                var head = StreakHead(t);
                float whip = t - tl["whip"];
                if (whip < 0) { look = Vector3.Lerp(new Vector3(PadX, 1.0f, 0.3f), head, Mathf.Clamp01((t - tl["streak"]) / 0.4f)); lastStreakLook = look; }
                else
                {
                    var dir = (lastStreakLook - pos).normalized;
                    var right = Vector3.Cross(Vector3.up, dir).normalized;
                    look = pos + Quaternion.AngleAxis(-6 * EaseOut(whip / 0.15f), right) * dir;
                }
                fov = Mathf.Lerp(42, 50, Mathf.Clamp01((t - tl["streak"]) / 1.5f));
            }
            else
            {
                float k = Smoother((t - tl["padFlicker"]) / 4.8f);
                pos = ArrivalOffset + Vector3.Lerp(new Vector3(0.25f, 0.9f, -4.4f), new Vector3(0.2f, 0.75f, -3.6f), k);
                look = ArrivalOffset + new Vector3(0.15f, 0.7f, 0.5f);
                fov = 40;
            }
            cam.fieldOfView = fov;
            cam.transform.position = setRoot.transform.TransformPoint(pos);
            cam.transform.rotation = Quaternion.LookRotation(setRoot.transform.TransformPoint(look) - cam.transform.position)
                                   * Quaternion.Euler(0.15f * Mathf.Sin(t * 4.4f), 0.15f * Mathf.Sin(t * 3.1f + 1), 0);
        }

        // the streak's head: accelerating up the column (ease-in), gone off the top by the whip
        Vector3 StreakHead(float t)
        {
            float u = Mathf.Clamp01((t - tl["streak"]) / 1.6f);
            return new Vector3(PadX, 0.5f + 10f * u * u, 0.3f);
        }

        void AnimateTeleTimeline(float dt)
        {
            prevIntroT = introT; introT += dt;
            float t = introT;
            var root = setRoot.transform;
            TeleSounds();
            float flash = tl["flash"];
            // the flash he leaves in, and the white flash at the top of the column
            float top = tl["topFlash"];
            flashT = t >= flash && t < flash + 0.35f ? 1 - (t - flash) / 0.35f : t > top - 0.15f && t < top + 0.35f ? 1 - Mathf.Abs(t - top) / 0.35f : 0;

            // ---- 1: departure ----
            bool gone = t >= flash;
            teleFrom.root.gameObject.SetActive(!gone);
            if (!gone)
            {
                float st = Mathf.Clamp01((t - tl["stretch"]) / 0.25f);
                teleFrom.root.localScale = new Vector3(1 - 0.15f * st, 1 + 0.6f * EaseOut(st), 1 - 0.15f * st);   // stretched 1.0 -> 1.6 tall
                teleFrom.root.localPosition = new Vector3(PadX, 0.24f + 0.12f * st, 0.3f);
                teleFrom.LidOpen = 1; teleFrom.Aperture = 1;
                teleFrom.Tick(dt);
                SetCore(0.45f + 0.2f * st, RivetGame.EyeBeacon);
                if (rivetLight) rivetLight.intensity *= 0.35f;
            }
            // the arcs: 3-4 per pylon, jagged, re-jittered at 20 Hz
            arcJitterT -= dt;
            bool arcs = t >= tl["arcs"] && t < flash;
            foreach (var lr in teleArcs) lr.enabled = arcs;
            if (arcs && arcJitterT <= 0)
            {
                arcJitterT = 0.05f;
                var me = teleFrom.root.position;
                for (int i = 0; i < teleArcs.Count; i++)
                {
                    var a = pylonTops[i / 4].position + Random.insideUnitSphere * 0.05f; var b = me + Random.insideUnitSphere * 0.12f;
                    var lr = teleArcs[i];
                    for (int k = 0; k < lr.positionCount; k++)
                    {
                        float u = k / (lr.positionCount - 1f);
                        lr.SetPosition(k, Vector3.Lerp(a, b, u) + (k == 0 || k == lr.positionCount - 1 ? Vector3.zero : Random.insideUnitSphere * 0.07f * Mathf.Sin(u * Mathf.PI)));
                    }
                    lr.widthMultiplier = Random.Range(0.006f, 0.016f);
                }
            }
            // the column fades after he's gone; the pad stays live
            float col = t < flash ? 1 : Mathf.Clamp01(1 - (t - flash) / 2.0f);
            column.localPosition = new Vector3(PadX, 2.6f, 0.32f); column.localScale = new Vector3(0.9f * (0.4f + 0.6f * col), 5.2f, 1);
            columnMat.SetColor("_BaseColor", new Color(TeleGreen.r, TeleGreen.g, TeleGreen.b, col));
            float padOn = 0.85f + 0.15f * Mathf.Sin(t * 5);
            padGlow.SetColor("_EmissionColor", TeleGreen * 3f * padOn);
            padLight.intensity = 5 * padOn;
            foreach (var m in pylonEmitters) m.SetColor("_EmissionColor", TeleGreen * 4f * padOn * (arcs && Random.value < 0.5f ? 1.6f : 1));

            // ---- 1b: the Watcher's last lens dies ----
            float lf = tl["lensFlicker"], ld = tl["lensDead"];
            float lens, iris = 0.35f, grey = 0;
            if (t < lf) lens = 0.3f * (Mathf.PerlinNoise(t * 6, 1) > 0.4f ? 1 : 0.4f);
            else if (t < lf + 0.5f) lens = Mathf.Repeat((t - lf) / 0.5f * 3, 1) < 0.45f ? 1.2f : 0.05f;   // three flickers
            else if (t < ld) { float k = (t - lf - 0.5f) / (ld - lf - 0.5f); lens = 0.8f * (1 - k); iris = Mathf.Lerp(0.35f, 1.15f, Smoother(k)); grey = k; }
            else { lens = 0; iris = 1.15f; grey = 1; }
            var eyeCol = Color.Lerp(Magenta, new Color(0.35f, 0.35f, 0.37f), grey);
            teleRig.pupilMat.SetColor("_EmissionColor", eyeCol * 3f * lens);
            teleRig.irisMat.SetColor("_EmissionColor", eyeCol * 1.4f * lens);
            teleRig.pupil.gameObject.SetActive(lens > 0.01f);
            teleRig.iris.localScale = new Vector3(iris, 0.01f, iris);
            teleRig.SetLenses(Magenta * 0.6f * lens);
            if (At(ld - 0.25f)) WreckSmoke(teleRig.pupil.parent, teleRig.pupil.localPosition + new Vector3(0, 0.1f, -0.2f));   // a thin wisp off the dead eye
            teleRig.root.localRotation = Quaternion.Euler(0, 0, -64 + (t < 3f ? Mathf.Sin(t * 23) * 0.6f * Mathf.Exp(-t) : 0));
            teleRig.root.gameObject.SetActive(t < tl["streak"]);
            foreach (var c in wreckCables)
            {
                c.gameObject.SetActive(t < tl["streak"]);
                c.sim.Advance(dt);
                if (t < tl["streak"] && Random.value < dt * 1.6f) SparkBurst(root, c.sim.Tip, 4, 9);
            }
            // the twitching tentacle: irregular jerks with sparks at its joint
            if (twitchBase != null && t < tl["streak"])
            {
                if (t >= twitchNext) { twitchT = 0; twitchNext = t + 0.35f + Mathf.PerlinNoise(t, 7) * 1.3f; SparkBurst(root, twitchBase[10], 5, 10); audioFx?.Play("introTick", 0.4f); }
                float j = 0;
                if (twitchT >= 0) { twitchT += dt; j = twitchT < 0.25f ? Mathf.Sin(twitchT / 0.25f * Mathf.PI) * Mathf.Exp(-twitchT * 6) : 0; if (twitchT > 0.25f) twitchT = -1; }
                var p = new Vector3[twitchBase.Length];
                for (int k = 0; k < p.Length; k++) { float u = k / (p.Length - 1f); p[k] = twitchBase[k] + new Vector3(-0.1f, 0.35f, -0.05f) * j * u * u; }
                WatcherVisuals.Lay(teleRig, 2, p);
            }

            // ---- 2: up ----
            bool up = t >= tl["streak"] && t < tl.shots[4].start;
            streakT.gameObject.SetActive(up);
            if (up)
            {
                var head = StreakHead(t);
                BuildStreak(head);
                streakLight.transform.localPosition = head; streakLight.intensity = 8; streakLight.range = 3;
                streakMotes.transform.localPosition = head;
                var em = streakMotes.emission; em.enabled = head.y < 9;
                columnMat.SetColor("_BaseColor", new Color(TeleGreen.r, TeleGreen.g, TeleGreen.b, 0.5f * Mathf.Clamp01(1 - (t - tl["streak"]) / 2f)));
            }
            else { streakLight.intensity = 0; var em = streakMotes.emission; em.enabled = false; }

            // ---- 3: arrival ----
            if (t >= tl.shots[4].start)
            {
                if (rivet != teleTo.root) UseRivet(teleTo);
                float pf = tl["padFlicker"], pr = tl["padRing"], pfl = tl["padFlare"];
                float flare = t < pf ? 0 : t < pr ? (Mathf.Repeat((t - pf) / (pr - pf) * 3, 1) < 0.35f ? 0.7f : 0) : t < pfl ? 0.25f : t < pfl + 0.3f ? (t - pfl) / 0.3f : Mathf.Max(0.25f, 1 - (t - pfl - 0.3f) * 0.3f);
                arrivalGlow.SetColor("_EmissionColor", TeleGreen * 3.5f * flare);
                arrivalLight.intensity = 6 * flare;
                if (!ringMade && t >= pr) { ringMade = true; PadRing(root, ArrivalOffset + new Vector3(0, 0.05f, 0.3f)); }
                var se = streamIn.emission; se.enabled = t >= tl["stream"] && t < tl["stream"] + 0.6f;
                // he condenses: a dissolve while still stretched tall, then drops the last 4 cm and squashes
                float a0 = tl["assemble"], drop = tl["drop"];
                bool shown = t >= a0;
                teleTo.root.gameObject.SetActive(shown);
                if (shown)
                {
                    float form = Mathf.Clamp01((t - a0) / (drop - a0));
                    foreach (var m in teleTo.dustMats) m.SetFloat("_Dissolve", 1 - form);
                    float tall = 1 + 0.6f * (1 - Smoother(form));
                    float fall = Mathf.Clamp01((t - drop) / 0.12f);
                    teleTo.root.localScale = new Vector3(1 / Mathf.Sqrt(tall), tall, 1 / Mathf.Sqrt(tall));
                    teleTo.root.localPosition = ArrivalOffset + new Vector3(0, 0.26f + 0.04f * (1 - fall * fall) + 0.18f * (tall - 1), 0.3f);
                    if (!teleArrived && t >= drop + 0.12f)
                    {
                        teleArrived = true; teleTo.Contact(); teleTo.KickCore(new Vector3(1.5f, 0, 0));
                        Dust(root, ArrivalOffset + new Vector3(0, 0.02f, 0.3f), 30);
                        SparkBurst(root, ArrivalOffset + new Vector3(0, 0.25f, 0.3f), 12, 20);
                    }
                    if (!steamOn && t >= drop + 0.1f) { steamOn = true; var ste = steam.emission; ste.enabled = true; }
                    if (steamOn && t > drop + 2.2f) { var ste = steam.emission; ste.enabled = false; }
                    // his eye fades green to blue over 0.4 s, with one blink; then the face core looks around (body still)
                    float eb = tl["eyeBlue"];
                    var c = Color.Lerp(RivetGame.EyeBeacon, RivetGame.EyeBlue, Mathf.Clamp01((t - eb) / 0.4f));
                    SetCore(form * (t < eb ? 1.1f : 0.8f), c);
                    if (rivetLight) rivetLight.intensity *= 0.6f;
                    teleTo.LidOpen = t > eb + 0.1f && t < eb + 0.3f ? 1 - Mathf.Sin((t - eb - 0.1f) / 0.2f * Mathf.PI) : 1;
                    teleTo.Aperture = 1;
                    float ll = tl["lookLeft"], lr2 = tl["lookRight"], lu = tl["lookUp"];
                    float yaw = 0, pitch = 0;
                    if (t >= ll && t < lr2) yaw = 30 * Smoother((t - ll) / 0.3f);
                    else if (t >= lr2 && t < lu) yaw = Mathf.Lerp(30, -30, Smoother((t - lr2) / 0.3f));
                    else if (t >= lu) { yaw = -30 * (1 - Smoother((t - lu) / 0.4f)); pitch = 22 * Smoother((t - lu) / 0.4f); }
                    teleTo.CoreTarget = Quaternion.Euler(pitch, yaw, 0);
                    if (At(tl["antenna"])) teleTo.FlickAntenna(-300);
                    teleTo.BodyRotation = Quaternion.identity;
                    teleTo.Tick(dt);
                }
            }
            FrameTele(t, dt);
        }

        void BuildStreak(Vector3 head)
        {
            var view = setRoot.transform.InverseTransformDirection(cam.transform.forward);
            var side = Vector3.Cross(Vector3.up, view).normalized;
            const int n = 12;
            var v = new Vector3[(n + 1) * 2]; var c = new Color[v.Length]; var uv = new Vector2[v.Length]; var tri = new int[n * 6];
            for (int i = 0; i <= n; i++)
            {
                float u = i / (float)n;                                   // 0 at the head, 1 at the tail's end, 2.5 m down
                var p = head + Vector3.down * 2.5f * u;
                float w = 0.11f * (1 - u) * (1 - u) + 0.01f;
                v[i * 2] = p - side * w; v[i * 2 + 1] = p + side * w;
                var col = Color.Lerp(Color.white, TeleGreen, Mathf.Clamp01(u * 2.5f)); col.a = 1 - u;
                c[i * 2] = c[i * 2 + 1] = col;
                uv[i * 2] = new Vector2(0, u); uv[i * 2 + 1] = new Vector2(1, u);
                if (i < n) { int k = i * 6, a = i * 2; tri[k] = a; tri[k + 1] = a + 2; tri[k + 2] = a + 1; tri[k + 3] = a + 1; tri[k + 4] = a + 2; tri[k + 5] = a + 3; }
            }
            streakMesh.Clear(); streakMesh.vertices = v; streakMesh.colors = c; streakMesh.uv = uv; streakMesh.triangles = tri; streakMesh.RecalculateBounds();
            streakMat.SetColor("_BaseColor", new Color(1, 1, 1, 1));
        }

        // soft across, solid along: the streak ribbon's texture
        static Texture2D softStrip;
        static Texture2D SoftStrip()
        {
            if (softStrip) return softStrip;
            softStrip = new Texture2D(32, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 32; x++) { float u = (x + 0.5f) / 32 * 2 - 1; var c = new Color(1, 1, 1, Mathf.Pow(1 - Mathf.Abs(u), 1.5f)); softStrip.SetPixel(x, 0, c); softStrip.SetPixel(x, 1, c); }
            softStrip.Apply();
            return softStrip;
        }

        ParticleSystem StreakMotes(Transform parent)
        {
            var ps = new GameObject("Streak Motes").AddComponent<ParticleSystem>();
            ps.transform.SetParent(parent, false);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.1f); main.startSpeed = 0.05f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f); main.maxParticles = 60; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(0.55f, 1f, 0.65f, 1);
            var em = ps.emission; em.rateOverTime = 0; em.rateOverDistance = 4; em.enabled = false;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.12f; sh.rotation = new Vector3(90, 0, 0);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.orbitalY = 5f; vel.radial = 0.15f;   // spiralling
            vel.x = new ParticleSystem.MinMaxCurve(0, 0); vel.y = new ParticleSystem.MinMaxCurve(0, 0); vel.z = new ParticleSystem.MinMaxCurve(0, 0);
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(TeleGreen, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
            col.color = g;
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); LevelLighting.SetAdditive(m); m.SetTexture("_BaseMap", SoftDot());
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = m;
            ps.Play();
            return ps;
        }

        // green motes streaming in from a 1 m sphere to its centre in 0.6 s
        ParticleSystem StreamIn(Transform parent, Vector3 at)
        {
            var ps = new GameObject("Stream In").AddComponent<ParticleSystem>();
            ps.transform.SetParent(parent, false); ps.transform.localPosition = at;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.startLifetime = 0.6f; main.startSpeed = -1.6f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.01f, 0.025f); main.maxParticles = 300;
            main.startColor = new Color(0.5f, 1f, 0.6f, 1);
            var em = ps.emission; em.rateOverTime = 320; em.enabled = false;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 1f; sh.radiusThickness = 0;
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); LevelLighting.SetAdditive(m); m.SetTexture("_BaseMap", SoftDot());
            var r = ps.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = m; r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.06f; r.lengthScale = 1;
            ps.Play();
            return ps;
        }

        ParticleSystem Steam(Transform parent, Vector3 at)
        {
            var ps = new GameObject("Steam").AddComponent<ParticleSystem>();
            ps.transform.SetParent(parent, false); ps.transform.localPosition = at;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2f); main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.15f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f); main.maxParticles = 80; main.startColor = new Color(0.55f, 0.62f, 0.62f, 0.14f);
            var em = ps.emission; em.rateOverTime = 26; em.enabled = false;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.17f; sh.radiusThickness = 0;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.y = new ParticleSystem.MinMaxCurve(0.15f, 0.3f); vel.x = new ParticleSystem.MinMaxCurve(-0.02f, 0.02f); vel.z = new ParticleSystem.MinMaxCurve(0, 0);
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.5f, 1, 2.2f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(0, 1) });
            col.color = g;
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = LitAlpha();
            ps.Play();
            return ps;
        }

        // a ring of dust and rust flakes kicked off the pad as it wakes
        void PadRing(Transform parent, Vector3 at)
        {
            var go = Shot(new GameObject("Pad Ring")); go.transform.SetParent(parent, false); go.transform.localPosition = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = false; main.duration = 0.1f; main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.4f); main.gravityModifier = 0.15f; main.maxParticles = 120;
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.03f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 0.24f, 0.12f, 0.9f), new Color(0.55f, 0.53f, 0.48f, 0.7f));
            var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0, 90) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.35f; sh.radiusThickness = 0; sh.rotation = new Vector3(90, 0, 0);
            var lim = ps.limitVelocityOverLifetime; lim.enabled = true; lim.limit = 0.1f; lim.dampen = 0.06f;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = LitAlpha();
            ps.Play();
        }

        void Drip(Transform parent, Vector3 at)
        {
            var ps = new GameObject("Drip").AddComponent<ParticleSystem>();
            ps.transform.SetParent(parent, false); ps.transform.localPosition = at;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.startLifetime = 0.9f; main.startSpeed = 0; main.gravityModifier = 0.8f; main.startSize = 0.02f; main.maxParticles = 4;
            main.startColor = new Color(0.7f, 0.8f, 0.9f, 0.8f);
            var em = ps.emission; em.rateOverTime = 0.9f;
            var sh = ps.shape; sh.enabled = false;
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); LevelLighting.SetAdditive(m); m.SetTexture("_BaseMap", SoftDot());
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = m;
            ps.Play();
        }

        void TeleSounds()
        {
            if (!audioFx) return;
            if (AtCue("arcs")) audioFx.Play("teleArcs");
            if (AtCue("flash")) audioFx.Play("teleDepart");
            if (At(1.1f)) audioFx.Play("cableCreak", 0.7f);
            if (At(1.5f)) audioFx.Play("metalSettle");
            if (At(tl["lensFlicker"] + 0.4f)) audioFx.Play("servoDie");
            if (At(3.9f)) audioFx.Play("cableCreak", 0.5f);
            if (AtCue("streak")) audioFx.Play("teleWhoosh");
            if (AtCue("topFlash")) audioFx.Play("teleTop");
            if (At(7.15f)) audioFx.Play("drip");
            if (AtCue("padFlicker")) audioFx.Play("padCrackle");
            if (AtCue("padFlare")) audioFx.Play("padFlare");
            if (AtCue("stream")) audioFx.Play("teleStream");
            if (At(tl["drop"] + 0.12f)) audioFx.Play("arrivalThump");
            if (At(tl["drop"] + 0.15f)) audioFx.Play("steamHiss");
            if (AtCue("wind")) audioFx.Play("warehouseWind");
        }
    }
}
