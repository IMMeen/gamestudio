using System;
using System.IO;
using UnityEngine;

namespace Rivet.Game
{
    // The Watcher's voice (Matt, v0.13.2): when it appears in a window it barks a deep, angry machine-language command at Rivet
    // (a halt). v0.13.5 (Matt): more commanding and unhinged. A ring-modulated, staccato, shouted machine voice in the spirit of the
    // classic robot-tyrant sound, but much lower, harder, with a big reverb tail. All original synthesis, nothing sampled: a pulse-train
    // source through two formant resonators, a low ring modulator over the whole voice, a hard gate, bit-crush and tanh drive, then a
    // Schroeder reverb. Pure maths, so it can be rendered to a WAV for review (WriteWav).
    //   1 "Commander": clipped, even, shouted halts (about 1.2 s dry).
    //   2 "Overlord": slower and deeper, a very long reverb, each word a hammer blow.
    //   3 "Unhinged": faster, with pitch jumps, stutters and shrieking upward ends. APPROVED by Matt 2026-11-26: the default.
    public static class WatcherVoice
    {
        const int Rate = 44100;
        public const int Default = 3, Variants = 3;   // Matt approved variant 3 (Unhinged), 2026-11-26
        public static string VariantName(int v) => v == 2 ? "Overlord" : v == 3 ? "Unhinged" : "Commander";

        // start s, length s, pitch Hz, F1, F2, consonant (0 none, 1 hiss, 2 click), pitch glide over the word (+ up, - down), stutter repeats
        static float[][] Words(int v) => v == 2 ? new[]
        {
            new[] { 0.00f, 0.50f, 48f, 380f, 780f, 2f, -0.25f, 0f },
            new[] { 0.70f, 0.42f, 44f, 300f, 1500f, 2f, -0.30f, 0f },
            new[] { 1.28f, 0.80f, 52f, 520f, 940f, 1f, -0.35f, 0f },
        } : v == 3 ? new[]
        {
            new[] { 0.00f, 0.13f, 95f, 420f, 1100f, 2f, 0.55f, 2f },
            new[] { 0.34f, 0.17f, 70f, 330f, 1700f, 1f, -0.2f, 1f },
            new[] { 0.62f, 0.12f, 120f, 700f, 1200f, 2f, 0.7f, 3f },
            new[] { 0.98f, 0.22f, 60f, 360f, 760f, 2f, -0.4f, 0f },
            new[] { 1.30f, 0.50f, 88f, 560f, 1500f, 1f, 0.9f, 0f },
        } : new[]
        {
            new[] { 0.00f, 0.20f, 66f, 420f, 860f, 2f, -0.15f, 0f },
            new[] { 0.26f, 0.15f, 58f, 330f, 1650f, 2f, -0.10f, 0f },
            new[] { 0.50f, 0.20f, 62f, 640f, 1080f, 2f, -0.20f, 0f },
            new[] { 0.80f, 0.50f, 54f, 380f, 780f, 1f, -0.35f, 0f },
        };

        public static float[] Samples(int variant = Default, int seed = 5)
        {
            variant = Mathf.Clamp(variant, 1, Variants);
            float ring = variant == 2 ? 26f : variant == 3 ? 52f : 38f;   // the whole-voice ring modulator, Hz
            float wet = variant == 2 ? 0.62f : variant == 3 ? 0.4f : 0.5f, decay = variant == 2 ? 0.93f : variant == 3 ? 0.86f : 0.89f;
            var words = Words(variant);
            float last = 0; foreach (var wd in words) last = Mathf.Max(last, wd[0] + wd[1]);
            int dry = (int)((last + 0.12f) * Rate), tail = (int)((variant == 2 ? 2.6f : 1.8f) * Rate);
            var d = new float[dry + tail];
            var rng = new System.Random(seed + variant);
            foreach (var wd in words)
            {
                int reps = 1 + (int)wd[7];
                for (int rep = 0; rep < reps; rep++)
                {
                    int i0 = (int)((wd[0] + rep * wd[1] * 0.5f) * Rate), n = (int)(wd[1] * (rep == 0 ? 1 : 0.55f) * Rate);
                    float f0 = wd[2] * (1 + (variant == 3 ? (float)(rng.NextDouble() * 0.5 - 0.1) : 0)), f1 = wd[3], f2 = wd[4], glide = wd[6];
                    float r1 = Mathf.Exp(-Mathf.PI * 130f / Rate), c1a = 2 * r1 * Mathf.Cos(2 * Mathf.PI * f1 / Rate), c1b = -r1 * r1;
                    float r2 = Mathf.Exp(-Mathf.PI * 210f / Rate), c2a = 2 * r2 * Mathf.Cos(2 * Mathf.PI * f2 / Rate), c2b = -r2 * r2;
                    float y1a = 0, y1b = 0, y2a = 0, y2b = 0, phase = 0;
                    for (int i = 0; i < n && i0 + i < dry; i++)
                    {
                        float t = i / (float)n;
                        float gate = Mathf.Min(1, i / (0.004f * Rate)) * (t < 0.8f ? 1 : 1 - (t - 0.8f) / 0.2f);   // staccato: hard on, fast off
                        float f = f0 * (1 + glide * t) * (1 + 0.03f * Mathf.Sin(2 * Mathf.PI * 11f * i / Rate));
                        phase += f / Rate; phase -= Mathf.Floor(phase);
                        float pulse = (phase < 0.5f ? phase * 4 - 1 : 3 - phase * 4) * 0.35f + (phase < 0.1f ? 1.2f : 0f);
                        float a = (1 - r1) * pulse + c1a * y1a + c1b * y1b; y1b = y1a; y1a = a;
                        float b = (1 - r2) * pulse + c2a * y2a + c2b * y2b; y2b = y2a; y2a = b;
                        float v = (a * 2.4f + b * 1.3f) * gate;
                        v += wd[5] == 0 ? 0 : (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-i / (wd[5] == 1 ? 0.05f : 0.014f) / Rate) * (wd[5] == 1 ? 0.8f : 1.5f);
                        d[i0 + i] += v;
                    }
                }
            }
            // the ring modulator, then a sub weight under it
            for (int i = 0; i < dry; i++)
            {
                d[i] *= 0.35f + 0.65f * Mathf.Sin(2 * Mathf.PI * ring * i / Rate);
                float t = i / (float)dry;
                d[i] += 0.15f * Mathf.Sin(2 * Mathf.PI * 36f * i / Rate) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t));
            }
            float pk = 0; foreach (var v in d) pk = Mathf.Max(pk, Mathf.Abs(v));
            for (int i = 0; i < d.Length; i++) d[i] /= pk;
            // shouted: bit-crush and hard drive
            float hold = 0;
            for (int i = 0; i < dry; i++)
            {
                if (i % 4 == 0) hold = Mathf.Round(Mathf.Clamp(d[i], -2f, 2f) * 24f) / 24f;
                d[i] = (float)Math.Tanh(hold * 2.2f);
            }
            Reverb(d, wet, decay);
            float m = 0; foreach (var v in d) m = Mathf.Max(m, Mathf.Abs(v));
            for (int i = 0; i < d.Length; i++) d[i] *= 0.9f / m * Mathf.Min(1, (d.Length - i) / (0.25f * Rate));
            return d;
        }

        // Schroeder reverb: four parallel damped combs into two series all-passes, mixed in at `wet` (a big, dark hall)
        static void Reverb(float[] d, float wet, float fb)
        {
            int[] combs = { 1687, 1931, 2203, 2447 };
            var dry = (float[])d.Clone();
            var outp = new float[d.Length];
            foreach (var len in combs)
            {
                var buf = new float[len]; int p = 0; float damp = 0;
                for (int i = 0; i < d.Length; i++)
                {
                    float y = buf[p]; damp = damp * 0.45f + y * 0.55f;   // the feedback loses its highs each pass
                    buf[p] = dry[i] + damp * fb; p = (p + 1) % len;
                    outp[i] += y * 0.28f;
                }
            }
            foreach (var len in new[] { 556, 441 })
            {
                var buf = new float[len]; int p = 0;
                for (int i = 0; i < d.Length; i++)
                {
                    float x = outp[i], y = buf[p] - x * 0.5f; buf[p] = x + buf[p] * 0.5f; p = (p + 1) % len; outp[i] = y;
                }
            }
            for (int i = 0; i < d.Length; i++) d[i] = dry[i] * (1 - wet * 0.5f) + outp[i] * wet * 2.2f;
        }

        public static AudioClip Clip(int variant = Default)
        {
            var d = Samples(variant);
            var c = AudioClip.Create("watcherVoice", d.Length, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        // 16-bit mono WAV for review
        public static void WriteWav(string path, int variant = Default)
        {
            var d = Samples(variant);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using var w = new BinaryWriter(File.Create(path));
            int bytes = d.Length * 2;
            w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + bytes); w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(bytes);
            foreach (var v in d) w.Write((short)(Mathf.Clamp(v, -1f, 1f) * 32767));
        }
    }
}
