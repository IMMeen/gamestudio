using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Game
{
    // The intro's shot list and event times, out of code so they can be tuned in the Inspector
    // (Resources/RivetIntro/IntroTimeline.asset; menu RIVET/Create Intro Timeline writes it from Default()).
    // Cutscenes reads every time from here: the cuts, each shot's camera keys and every named cue.
    // Camera keys are in the intro set's local space. A shot's anchor says what its keys are relative to:
    //   Set       position and look as given
    //   Rivet     position as given; look = Rivet's position (lagged by lookLag seconds) + key.look
    //   FaceAxis  key.position = (sideways, height, distance) along the axis from the floor spot toward the camera;
    //             look = floor spot + key.look
    [CreateAssetMenu(menuName = "RIVET/Intro Timeline", fileName = "IntroTimeline")]
    public class IntroTimeline : ScriptableObject
    {
        public enum Ease { Linear, Smoother, Out, In, SmootherLate }
        public enum Anchor { Set, Rivet, FaceAxis }

        [Serializable]
        public struct CameraKey
        {
            public float time;
            public Vector3 position, look;
            public float fov;
            [Tooltip("How the move into this key eases")] public Ease ease;
            public CameraKey(float time, Vector3 position, Vector3 look, float fov, Ease ease = Ease.Smoother)
            { this.time = time; this.position = position; this.look = look; this.fov = fov; this.ease = ease; }
        }

        [Serializable]
        public class Shot
        {
            public string name;
            public float start;
            public Anchor anchor;
            [Tooltip("Rivet anchor: how far the look-at trails him (s)")] public float lookLag;
            [Tooltip("Depth-of-field focus: 0 = on Rivet, otherwise metres from the camera")] public float focus;
            [Tooltip("Lens focal length for depth of field (mm)")] public float focalLength = 50;
            public float aperture = 2.8f;
            public CameraKey[] keys;
        }

        [Serializable]
        public struct Cue
        {
            public string name;
            public float time;
            public Cue(string name, float time) { this.name = name; this.time = time; }
        }

        public float length = 18.4f;
        public Shot[] shots;
        public Cue[] cues;

        Dictionary<string, float> lookup;

        // a cue's time (throws on a missing name, so a typo shows at once)
        public float this[string cue]
        {
            get
            {
                if (lookup == null || lookup.Count != cues.Length) { lookup = new Dictionary<string, float>(); foreach (var c in cues) lookup[c.name] = c.time; }
                if (!lookup.TryGetValue(cue, out var t)) throw new KeyException(cue);
                return t;
            }
        }

        public class KeyException : Exception { public KeyException(string cue) : base($"IntroTimeline has no cue named {cue}") { } }

        public void OnValidate() => lookup = null;

        public int ShotAt(float t)
        {
            int s = 0;
            for (int i = 0; i < shots.Length; i++) if (t >= shots[i].start) s = i;
            return s;
        }

        // the cut times between shots, in order (the insert counts as a shot)
        public float[] Cuts()
        {
            var c = new float[shots.Length + 1];
            for (int i = 0; i < shots.Length; i++) c[i] = shots[i].start;
            c[shots.Length] = length;
            return c;
        }

        public static float Apply(Ease e, float x)
        {
            x = Mathf.Clamp01(x);
            switch (e)
            {
                case Ease.Linear: return x;
                case Ease.Out: return 1 - (1 - x) * (1 - x) * (1 - x);
                case Ease.In: return x * x * x;
                case Ease.SmootherLate: x = Mathf.Pow(x, 1.6f); return x * x * x * (x * (x * 6 - 15) + 10);   // slow start, the move weighted late
                default: return x * x * x * (x * (x * 6 - 15) + 10);
            }
        }

        // camera at time t within a shot: position, look and fov in the shot's anchor space
        public static void Sample(Shot shot, float t, out Vector3 pos, out Vector3 look, out float fov)
        {
            var k = shot.keys;
            if (t <= k[0].time || k.Length == 1) { pos = k[0].position; look = k[0].look; fov = k[0].fov; return; }
            for (int i = 1; i < k.Length; i++)
                if (t < k[i].time)
                {
                    float u = Apply(k[i].ease, (t - k[i - 1].time) / Mathf.Max(1e-4f, k[i].time - k[i - 1].time));
                    pos = Vector3.LerpUnclamped(k[i - 1].position, k[i].position, u);
                    look = Vector3.LerpUnclamped(k[i - 1].look, k[i].look, u);
                    fov = Mathf.LerpUnclamped(k[i - 1].fov, k[i].fov, u);
                    return;
                }
            var last = k[k.Length - 1];
            pos = last.position; look = last.look; fov = last.fov;
        }

        static readonly Dictionary<string, IntroTimeline> cached = new();

        // the tuned asset if there is one, else the defaults below
        public static IntroTimeline Load() => Load("IntroTimeline", Default);

        // another cutscene's timeline (Resources/RivetIntro/<name>.asset), the same class: its cues and cuts
        public static IntroTimeline Load(string name, Func<IntroTimeline> defaults)
        {
            if (cached.TryGetValue(name, out var tl) && tl) return tl;
            tl = Resources.Load<IntroTimeline>("RivetIntro/" + name);
            if (!tl) tl = defaults();
            return cached[name] = tl;
        }

        static IntroTimeline Cues(string name, float length, (string, float)[] shots, (string, float)[] cues)
        {
            var tl = CreateInstance<IntroTimeline>();
            tl.name = name + " (defaults)"; tl.length = length;
            tl.shots = System.Array.ConvertAll(shots, s => new Shot { name = s.Item1, start = s.Item2, keys = new[] { new CameraKey(s.Item2, Vector3.zero, Vector3.forward, 40) } });
            tl.cues = System.Array.ConvertAll(cues, c => new Cue(c.Item1, c.Item2));
            return tl;
        }

        // "The teleporter" (cutscene production review): cameras are worked out in code from the set; the cuts and
        // every event time are here
        public static IntroTimeline TeleporterDefault() => Cues("TeleporterTimeline", 12.6f,
            new[] { ("1 Departure", 0f), ("1b Last lens", 2.6f), ("1c Wreck", 3.8f), ("2 Up", 4.6f), ("3 Arrival", 6.8f) },
            new[] { ("arcs", 0.05f), ("stretch", 0.35f), ("flash", 0.6f), ("lensFlicker", 2.6f), ("lensDead", 3.5f), ("streak", 4.6f), ("whip", 6.1f),
                    ("topFlash", 6.6f), ("padFlicker", 7.8f), ("padRing", 8.2f), ("padFlare", 8.3f), ("stream", 8.6f), ("assemble", 9.0f),
                    ("drop", 9.4f), ("eyeBlue", 9.8f), ("lookLeft", 10.0f), ("lookRight", 10.7f), ("lookUp", 11.3f), ("antenna", 11.7f), ("wind", 11.8f) });

        // "The beacon" on the rooftop (cutscene production review)
        public static IntroTimeline RooftopDefault() => Cues("RooftopTimeline", 16.8f,
            new[] { ("1 Out onto the roof", 0f), ("2 The city", 3.2f), ("3 The beacon", 7.4f), ("4 His eye", 10.8f), ("5 He goes", 14.6f) },
            new[] { ("doorBump", 0.25f), ("threshold", 0.9f), ("roll", 1.2f), ("skid", 2.7f), ("scanFire", 4.2f), ("scanTower", 5.2f), ("scanDark", 6.2f),
                    ("beacon", 7.7f), ("antennaFlick", 7.95f), ("turn", 8.35f), ("rim", 10.8f), ("aperture", 11.4f), ("blink", 11.6f), ("green", 12.1f),
                    ("rack", 12.2f), ("anticipation", 14.6f), ("go", 14.8f), ("drop", 16.3f) });

        // The intro production review's shot list (Art Director + 3D Modeler, approved by Matt 2026-10-30):
        // cuts at 0, 4.8, 7.0, 9.8, 12.8, 15.0, then Level 1 rolls out at 18.4; a 0.4 s insert of a lens at 8.6.
        public static IntroTimeline Default()
        {
            var tl = CreateInstance<IntroTimeline>();
            tl.name = "IntroTimeline (defaults)";
            tl.length = 18.4f;
            static Vector3 v(float x, float y, float z) => new(x, y, z);
            tl.shots = new[]
            {
                new Shot { name = "1 Reveal", start = 0f, anchor = Anchor.Set, focalLength = 85, aperture = 2.8f, keys = new[]
                {
                    new CameraKey(0f, v(0, 3.8f, -9.0f), v(0, 1.15f, 0), 32),
                    new CameraKey(4.4f, v(0, 1.08f, -3.5f), v(0, 1.12f, 0.2f), 40, Ease.SmootherLate),
                } },
                new Shot { name = "2 Tremor", start = 4.8f, anchor = Anchor.Set, focalLength = 50, aperture = 4, keys = new[]
                {
                    new CameraKey(4.8f, v(1.55f, 0.95f, -2.5f), v(-0.55f, 1.45f, 0.9f), 36),
                    new CameraKey(7.0f, v(1.45f, 0.92f, -2.62f), v(-0.55f, 1.42f, 0.9f), 35, Ease.Linear),
                } },
                // the cable: holds on the hatch as it drops, follows the swing, whips onto the impact at 8.0
                new Shot { name = "3 Cable", start = 7.0f, anchor = Anchor.Set, focalLength = 50, aperture = 2.8f, focus = 2.6f, keys = new[]
                {
                    new CameraKey(7.0f, v(1.85f, 1.05f, -2.75f), v(1.55f, 2.75f, -0.62f), 40),
                    new CameraKey(7.3f, v(1.85f, 1.05f, -2.75f), v(1.45f, 2.35f, -0.62f), 40, Ease.Out),
                    new CameraKey(7.75f, v(1.82f, 1.05f, -2.78f), v(1.15f, 2.35f, -0.55f), 40, Ease.Smoother),
                    new CameraKey(8.0f, v(1.75f, 1.02f, -2.85f), v(0.66f, 2.55f, -0.45f), 40, Ease.Out),
                    new CameraKey(8.6f, v(1.72f, 1.0f, -2.9f), v(0.45f, 2.1f, -0.3f), 41, Ease.Smoother),
                } },
                new Shot { name = "3b Lens insert", start = 8.6f, anchor = Anchor.Set, focalLength = 100, aperture = 2, focus = 0.7f, keys = new[]
                {
                    new CameraKey(8.6f, v(-0.98f, 2.0f, 0.3f), v(-1.35f, 2.05f, 0.9f), 28),
                    new CameraKey(9.0f, v(-1.0f, 2.0f, 0.32f), v(-1.35f, 2.05f, 0.9f), 27, Ease.Linear),
                } },
                new Shot { name = "3c Beam failing", start = 9.0f, anchor = Anchor.Set, focalLength = 50, aperture = 2.8f, keys = new[]
                {
                    new CameraKey(9.0f, v(1.6f, 1.0f, -2.75f), v(0.15f, 1.6f, -0.1f), 40),
                    new CameraKey(9.8f, v(1.55f, 1.0f, -2.8f), v(0.12f, 1.55f, -0.1f), 40, Ease.Linear),
                } },
                // the drop: the look-at trails him by 0.08 s
                new Shot { name = "4 Beam fails", start = 9.8f, anchor = Anchor.Rivet, lookLag = 0.08f, focalLength = 50, aperture = 2.8f, keys = new[]
                {
                    new CameraKey(9.8f, v(-0.25f, 0.95f, -3.45f), v(0, -0.02f, 0.25f), 40),
                    new CameraKey(12.8f, v(-0.2f, 0.9f, -3.5f), v(0, -0.02f, 0.2f), 40, Ease.Smoother),
                } },
                new Shot { name = "5 Floor", start = 12.8f, anchor = Anchor.FaceAxis, focalLength = 75, aperture = 2.8f, keys = new[]
                {
                    new CameraKey(12.8f, v(0, 0.3f, 2.7f), v(0, 0.08f, 0), 30),
                    new CameraKey(15.0f, v(0, 0.3f, 2.62f), v(0, 0.08f, 0), 30, Ease.Linear),
                } },
                // the axial cut in on the same line: his pose is unchanged; a slow push 1.2 -> 1.05, easing out
                new Shot { name = "6 Eye wakes", start = 15.0f, anchor = Anchor.FaceAxis, focalLength = 100, aperture = 2.8f, keys = new[]
                {
                    new CameraKey(15.0f, v(0, 0.24f, 1.2f), v(0, 0.04f, 0), 22),
                    new CameraKey(18.4f, v(0, 0.24f, 1.05f), v(0, 0.04f, 0), 22, Ease.Out),
                } },
            };
            tl.cues = new[]
            {
                new Cue("vaultBed", 0.01f),
                new Cue("lensTurn", 2.6f),            // the nearest lens housing turns 12 degrees toward him over 0.5 s
                new Cue("boomFlash", 4.6f),           // a warm flash through the far fog; the sound 0.2 s later, then the shake
                new Cue("boomSound", 4.8f),
                new Cue("shake1", 4.85f),
                new Cue("crack", 4.9f),               // the wall crack runs across the panels over 0.6 s
                new Cue("panelTilt", 5.3f),
                new Cue("shake2", 5.85f),             // the smaller second hit, with the alarm's first tone under it
                new Cue("alarm", 5.85f),
                new Cue("cableDrop", 7.05f),
                new Cue("impact", 8.0f),              // the cable slaps the housing: the electrical crack, sparks, flash
                new Cue("buzz", 9.0f),                // a short buzz rising in pitch as the beam fails
                new Cue("beamDeath", 10.15f),         // a 0.12 s surge to full, then 0.6 s of silence and dark
                new Cue("rise", 10.6f),               // anticipation: he rises 2 cm over 0.15 s, the lids twitch
                new Cue("drop", 10.75f),
                new Cue("clumpSlide", 13.3f),
                new Cue("sparkLand", 13.9f),
                new Cue("rackFocus", 14.5f),
                new Cue("reflection", 15.0f),
                new Cue("blip1", 15.4f),
                new Cue("blip2", 15.8f),
                new Cue("eyeCatch", 16.3f),
                new Cue("lookLeft", 16.9f),
                new Cue("lookRight", 17.5f),
                new Cue("jCut", 17.6f),               // the vault ambience of Level 1 comes in under the last 0.8 s
            };
            return tl;
        }
    }
}
