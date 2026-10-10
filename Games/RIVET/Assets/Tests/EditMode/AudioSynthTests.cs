using NUnit.Framework;
using Rivet.Game;
using UnityEngine;

namespace Rivet.Tests
{
    // The synth must match the prototype's Web Audio recipes closely enough that loudness and length carry over.
    public class AudioSynthTests
    {
        static float[] Render(System.Action<RivetAudio.Synth> recipe, out AudioClip clip)
        {
            var s = new RivetAudio.Synth();
            recipe(s);
            clip = s.ToClip("test");
            var d = new float[clip.samples];
            clip.GetData(d, 0);
            return d;
        }

        [Test]
        public void Tone_StartsAtItsVolume_AndDecaysToSilence()
        {
            var d = Render(s => s.Tone(220, 0.16f, RivetAudio.Wave.Square, 0.035f, 260), out var clip);
            Assert.That(clip.length, Is.EqualTo(0.18f).Within(0.01f), "duration plus the prototype's 20 ms stop margin");
            float early = 0, late = 0;
            for (int i = 0; i < 200; i++) early = Mathf.Max(early, Mathf.Abs(d[i]));
            for (int i = d.Length - 1200; i < d.Length; i++) late = Mathf.Max(late, Mathf.Abs(d[i]));
            Assert.That(early, Is.EqualTo(0.035f).Within(0.002f));
            Assert.Less(late, 0.001f);
        }

        [Test]
        public void Delays_PlaceLayersLaterInTheClip()
        {
            var d = Render(s => s.Tone(880, 0.1f, RivetAudio.Wave.Sine, 0.05f, 0, 0.5f), out var clip);
            Assert.That(clip.length, Is.EqualTo(0.62f).Within(0.01f));
            float before = 0; for (int i = 0; i < 44100 * 0.49f; i++) before = Mathf.Max(before, Mathf.Abs(d[i]));
            Assert.AreEqual(0f, before, "nothing before the delay");
        }

        [Test]
        public void NoiseHit_IsBandLimitedAndQuieterThanItsGain()
        {
            var d = Render(s => s.Noise(0.12f, 0.35f, 180), out _);
            float peak = 0; foreach (var v in d) peak = Mathf.Max(peak, Mathf.Abs(v));
            Assert.Greater(peak, 0.005f);
            Assert.Less(peak, 0.35f, "a band-pass at 180 Hz removes most of the white noise energy");
        }
    }
}
