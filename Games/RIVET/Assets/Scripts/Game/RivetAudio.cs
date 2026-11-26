using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Rivet.Game
{
    // All sound is synthesized, as in the prototype (spec section 11): no audio files ship. Each effect is the
    // prototype's Web Audio recipe (oscillator tones with exponential pitch slides and decays, band-passed
    // noise hits) rendered once into an AudioClip at startup. The wind ambience and the magnetic hum are
    // generated live. M mutes. Controllers rumble on chain latches, hard landings, falls and power unlocks.
    public class RivetAudio : MonoBehaviour
    {
        const int Rate = 44100;
        internal const string MuteKey = "rivet-muted";

        public enum Wave { Square, Triangle, Sawtooth, Sine }

        readonly Dictionary<string, AudioClip> clips = new();
        AudioSource oneShots, wind;
        AudioLowPassFilter windFilter;
        HumVoice hum;
        AudioSource bedHum, bedWind, bedBubble, bedDrips, bedShots;
        float rumbleUntil;

        public bool Muted { get; private set; }

        public static RivetAudio Create(Transform parent)
        {
            var go = new GameObject("Audio");
            go.transform.SetParent(parent, false);
            var a = go.AddComponent<RivetAudio>();
            a.Build();
            return a;
        }

        void Build()
        {
            if (!FindAnyObjectByType<AudioListener>()) gameObject.AddComponent<AudioListener>();
            oneShots = gameObject.AddComponent<AudioSource>();
            oneShots.playOnAwake = false; oneShots.spatialBlend = 0;

            // ambient wind: soft brown noise through a low-pass whose cutoff sweeps slowly (380 Hz +/- 180)
            var windGo = new GameObject("Wind"); windGo.transform.SetParent(transform, false);
            wind = windGo.AddComponent<AudioSource>();
            wind.clip = WindClip(); wind.loop = true; wind.volume = 0.168f; wind.spatialBlend = 0;
            windFilter = windGo.AddComponent<AudioLowPassFilter>();
            windFilter.cutoffFrequency = 380; windFilter.lowpassResonanceQ = 1;
            wind.Play();

            // magnetic hum: generated live so its pitch and filter can follow the swing
            var humGo = new GameObject("Magnet Hum"); humGo.transform.SetParent(transform, false);
            var humSrc = humGo.AddComponent<AudioSource>(); humSrc.spatialBlend = 0; humSrc.playOnAwake = false;
            hum = humGo.AddComponent<HumVoice>();
            humSrc.Play();

            // warehouse ambient bed (WarehouseBeds): three quiet loops and two one-shot voices, all under the master volume
            AudioSource Loop(string n, AudioClip c) { var g = new GameObject(n); g.transform.SetParent(transform, false); var a = g.AddComponent<AudioSource>(); a.clip = c; a.loop = true; a.volume = 0; a.spatialBlend = 0; a.playOnAwake = false; a.Play(); return a; }
            AudioSource Voice(string n) { var g = new GameObject(n); g.transform.SetParent(transform, false); var a = g.AddComponent<AudioSource>(); a.spatialBlend = 0; a.playOnAwake = false; return a; }
            bedHum = Loop("Bed Hum", BedHumClip()); bedWind = Loop("Bed Wind", BedWindClip()); bedBubble = Loop("Bed Bubbling", BedBubbleClip());
            bedDrips = Voice("Bed Drips"); bedShots = Voice("Bed Shots");

            BuildEffects();
            SetMuted(StartsMuted);
            Debug.Log($"RIVET audio at start: muted={Muted} ignoredStored={PlayerPrefs.GetInt(MuteKey, -1)} slider={GameSettings.Current.MasterVolume} listener.volume={AudioListener.volume} pause={AudioListener.pause} listeners={FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length}");
        }

        // Sound is ON at every launch (Matt, v0.13.2): the M key and the Sound button mute for the session only. An old saved
        // mute (rivet-muted, written by v0.13.1 and earlier) is ignored, so a stray M can never leave the game silent.
        public const bool StartsMuted = false;

        public void ToggleMute() => SetMuted(!Muted);
        void SetMuted(bool m) { Muted = GameSettings.Muted = m; GameSettings.ApplyVolume(); }   // under the Options master volume

        void Update()
        {
            windFilter.cutoffFrequency = 380 + 180 * Mathf.Sin(2 * Mathf.PI * 0.07f * Time.time);
            UpdateBed();
            if (rumbleUntil > 0 && Time.unscaledTime > rumbleUntil) { Gamepad.current?.SetMotorSpeeds(0, 0); rumbleUntil = 0; }
        }

        void OnDisable() { Gamepad.current?.SetMotorSpeeds(0, 0); }

        // ---------------- warehouse ambient bed ----------------
        // Loop ceilings (source volume at weight 1): the clips peak at 0.06-0.09, so the loudest bed layer is about -30 dBFS and
        // the one-shots play at a quarter to a half of their effect volume. The existing wind source runs at 0.168 of a louder clip.
        const float HumCeil = 0.5f, WindCeil = 0.5f, BubbleCeil = 0.45f;
        Bed bed;
        bool bedOn;
        float bedFade, nextDrip, nextCreak, nextClank, nextDistant;
        readonly System.Random bedRng = new(11);

        // Set by the game: the bed only sounds while a level is being played.
        public bool BedOn { get => bedOn; set => bedOn = value; }

        public void SetBed(Bed b)
        {
            bed = b;
            float t = Time.time;
            nextDrip = t + 2 + (float)bedRng.NextDouble() * 4; nextCreak = t + 6 + (float)bedRng.NextDouble() * 8; nextClank = t + 10 + (float)bedRng.NextDouble() * 12; nextDistant = t + 8 + (float)bedRng.NextDouble() * 10;
        }

        float Gap(float weight, float slow, float fast) => Mathf.Lerp(slow, fast, weight) * (0.6f + 0.8f * (float)bedRng.NextDouble());

        void UpdateBed()
        {
            if (bedHum == null) return;
            bedFade = Mathf.MoveTowards(bedFade, bedOn && bed.Any ? 1 : 0, Time.unscaledDeltaTime / 1.5f);
            bedHum.volume = bed.hum * HumCeil * bedFade;
            bedWind.volume = bed.wind * WindCeil * bedFade;
            bedBubble.volume = bed.bubble * BubbleCeil * bedFade;
            if (bedFade < 0.5f) return;
            float t = Time.time;
            if (bed.drip > 0 && t >= nextDrip)
            {
                nextDrip = t + Gap(bed.drip, 16, 4);
                bedDrips.pitch = 0.75f + 0.6f * (float)bedRng.NextDouble(); bedDrips.panStereo = (float)bedRng.NextDouble() * 1.4f - 0.7f;
                bedDrips.PlayOneShot(clips["drip"], 0.45f);
            }
            if (bed.creak > 0 && t >= nextCreak)
            {
                nextCreak = t + Gap(bed.creak, 34, 9);
                bedShots.panStereo = (float)bedRng.NextDouble() * 1.2f - 0.6f;
                bedShots.PlayOneShot(clips[bedRng.NextDouble() < 0.3 ? "cableCreak" : "creak"], 0.3f);
            }
            if (bed.distant > 0 && t >= nextDistant)
            {
                nextDistant = t + Gap(bed.distant, 70, 28);
                bedShots.panStereo = (float)bedRng.NextDouble() * 1.2f - 0.6f;
                bedShots.PlayOneShot(clips["cityDistant"], 0.22f);   // far off, well under the effects
            }
            if (bed.clank > 0 && t >= nextClank)
            {
                nextClank = t + Gap(bed.clank, 40, 12);
                bedShots.panStereo = (float)bedRng.NextDouble() * 1.6f - 0.8f;
                bedShots.PlayOneShot(clips["clank"], 0.25f);
            }
        }

        // Loop clips are 4 s; the hum's frequencies are multiples of 0.25 Hz so its sines close on themselves and it loops seamlessly.
        public static AudioClip BedHumClip()
        {
            int len = Rate * 4; var d = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)Rate, w = 2 * Mathf.PI * t;
                float swell = 0.75f + 0.25f * Mathf.Sin(w * 0.25f);
                d[i] = swell * (0.5f * Mathf.Sin(w * 50f) + 0.3f * Mathf.Sin(w * 100.25f + 0.7f) + 0.12f * Mathf.Sin(w * 150f + 1.9f) + 0.04f * Mathf.Sin(w * 300.5f));
            }
            return LoopClip("BedHum", d, 0.06f, false);
        }

        // soft whistling wind: noise through a band-pass drifting 420-700 Hz, breathing at 0.25 and 0.5 Hz
        public static AudioClip BedWindClip()
        {
            int len = Rate * 4; var d = new float[len]; var r = new System.Random(21);
            var bp = Biquad.BandPass(560, 2.2f);
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)Rate;
                if ((i & 63) == 0) bp.SetBandPass(560 + 140 * Mathf.Sin(2 * Mathf.PI * 0.25f * t), 2.2f);
                float breath = 0.55f + 0.3f * Mathf.Sin(2 * Mathf.PI * 0.25f * t + 1f) + 0.15f * Mathf.Sin(2 * Mathf.PI * 0.5f * t);
                d[i] = bp.Process((float)r.NextDouble() * 2 - 1) * breath;
            }
            return LoopClip("BedWind", d, 0.09f, true);
        }

        // acid bubbling: a low brown rumble with soft bloops (a short rising sine) scattered through the loop
        public static AudioClip BedBubbleClip()
        {
            int len = Rate * 4; var d = new float[len]; var r = new System.Random(33);
            float last = 0;
            for (int i = 0; i < len; i++) { last = (last + 0.02f * ((float)r.NextDouble() * 2 - 1)) / 1.02f; d[i] = last * 1.2f; }
            for (int k = 0; k < 16; k++)
            {
                int at = r.Next(len); float f0 = 150 + 120 * (float)r.NextDouble(), amp = 0.06f + 0.12f * (float)r.NextDouble(); int n = (int)(Rate * (0.05f + 0.05f * (float)r.NextDouble()));
                double ph = 0;
                for (int j = 0; j < n; j++)
                {
                    float u = j / (float)n;
                    ph += (f0 * (1 + 1.6f * u)) / Rate;
                    d[(at + j) % len] += Mathf.Sin(2 * Mathf.PI * (float)ph) * amp * Mathf.Exp(-5 * u) * Mathf.Min(1, j / 40f);
                }
            }
            return LoopClip("BedBubbling", d, 0.09f, true);
        }

        // normalise to a peak, optionally crossfading the ends (noise-based clips) so the loop has no click
        static AudioClip LoopClip(string name, float[] d, float peak, bool crossfade)
        {
            if (crossfade)
            {
                int x = Rate / 5;
                for (int i = 0; i < x; i++) { float a = i / (float)x; d[i] = d[i] * a + d[d.Length - x + i] * (1 - a); }
                Array.Resize(ref d, d.Length - x);
            }
            float m = 0; foreach (var v in d) m = Mathf.Max(m, Mathf.Abs(v));
            float g = m > 0 ? peak / m : 0;
            for (int i = 0; i < d.Length; i++) d[i] *= g;
            var clip = AudioClip.Create(name, d.Length, 1, Rate, false);
            clip.SetData(d, 0);
            return clip;
        }

        // ---------------- playback ----------------
        public void Play(string name, float volumeScale = 1f)
        {
            if (clips.TryGetValue(name, out var c)) oneShots.PlayOneShot(c, volumeScale);
            else Debug.LogWarning($"RIVET: no sound named {name}");
        }

        // Landing thud scales with impact speed (prototype: min(0.35, v / 2200)); the clip is rendered at full 0.35.
        // cuts every one-shot that's playing (a cutscene's hard silence)
        public void StopAll() => oneShots.Stop();

        public void Land(float impact) => Play("land", Mathf.Min(0.35f, impact / 2200f) / 0.35f);

        public void Rumble(float low, float high, float ms)
        {
            var pad = Gamepad.current;
            if (pad == null) return;
            pad.SetMotorSpeeds(low, high);
            rumbleUntil = Time.unscaledTime + ms / 1000f;
        }

        // Hum: on while magnetized or on a chain; pitch and brightness rise with swing speed (0..1).
        public void SetHum(bool on, float swing, bool magnetField) => hum.Set(on, swing, magnetField);

        // ---------------- the prototype's effects ----------------
        void BuildEffects()
        {
            clips["watcherVoice"] = WatcherVoice.Clip();   // the Watcher barks a halt from its window (once per window)
            Add("jump", s => s.Tone(220, 0.16f, Wave.Square, 0.035f, 260));
            Add("land", s => s.Noise(0.12f, 0.35f, 180));
            Add("cell", s => { s.Tone(880, 0.09f, Wave.Triangle, 0.06f); s.Tone(1320, 0.14f, Wave.Triangle, 0.05f, 0, 0.07f); });
            Add("creak", s => { s.Tone(90, 0.5f, Wave.Sawtooth, 0.03f, -40); s.Noise(0.3f, 0.08f, 900); });
            Add("collapse", s => { s.Noise(0.6f, 0.3f, 400); s.Tone(70, 0.6f, Wave.Sawtooth, 0.05f, -35); });
            Add("bonk", s => s.Noise(0.08f, 0.15f, 1200));
            Add("clank", s => { s.Noise(0.1f, 0.12f, 600); s.Tone(140, 0.12f, Wave.Square, 0.02f); });
            Add("die", s => s.Tone(300, 0.5f, Wave.Sawtooth, 0.05f, -250));
            Add("sizzle", s => { s.Noise(0.7f, 0.35f, 3000); s.Tone(180, 0.6f, Wave.Sawtooth, 0.04f, -140); });
            Add("check", s => { s.Tone(523, 0.12f, Wave.Triangle, 0.05f); s.Tone(659, 0.12f, Wave.Triangle, 0.05f, 0, 0.1f); s.Tone(784, 0.25f, Wave.Triangle, 0.05f, 0, 0.2f); });
            Add("magnet", s => { s.Tone(220, 0.3f, Wave.Sine, 0.05f, 420); s.Tone(440, 0.2f, Wave.Triangle, 0.02f, 200); });
            Add("latch", s => { s.Noise(0.08f, 0.2f, 900); s.Tone(160, 0.12f, Wave.Square, 0.03f, -40); s.Tone(880, 0.1f, Wave.Sine, 0.03f); });
            Add("double", s => { s.Tone(330, 0.18f, Wave.Square, 0.035f, 440); s.Tone(660, 0.12f, Wave.Triangle, 0.03f, 300, 0.03f); });
            Add("release", s => s.Tone(330, 0.14f, Wave.Triangle, 0.03f, 180));
            Add("dud", s => { s.Tone(120, 0.12f, Wave.Square, 0.03f, -50); s.Noise(0.08f, 0.06f, 2200); });
            Add("infuse", s =>
            {
                s.Tone(70, 2.3f, Wave.Sawtooth, 0.04f, 520); s.Tone(140, 2.3f, Wave.Triangle, 0.03f, 900);
                var r = new System.Random(9);
                for (int i = 0; i < 8; i++) s.Noise(0.09f, 0.12f, 2500 + (float)r.NextDouble() * 2000, i * 0.26f);
            });
            Add("skill", s => { float[] f = { 392, 523, 659, 784, 1046 }; for (int i = 0; i < f.Length; i++) s.Tone(f[i], 0.35f, Wave.Triangle, 0.06f, 0, i * 0.09f); });
            Add("exitLocked", s => { s.Noise(0.25f, 0.18f, 3200); s.Tone(90, 0.2f, Wave.Sawtooth, 0.04f, -30); });
            Add("exitZap", s =>
            {
                // whoosh: noise through a band-pass sweeping 250 -> 2600 -> 500 Hz, swelling to 0.42 and away
                s.Whoosh(1.3f);
                // opening zap: two falling electrical snaps and a few crackles
                s.Tone(1500, 0.18f, Wave.Sawtooth, 0.05f, -1350); s.Tone(900, 0.12f, Wave.Square, 0.03f, -820, 0.02f);
                float[] dts = { 0, 0.05f, 0.12f, 0.22f, 0.34f };
                for (int k = 0; k < dts.Length; k++) s.Noise(0.04f + k * 0.01f, 0.14f, 5200 + k * 500, dts[k]);
            });
            Add("zapPop", s => { s.Tone(2200, 0.16f, Wave.Sawtooth, 0.05f, -1900); s.Tone(140, 0.22f, Wave.Square, 0.03f, -90); s.Noise(0.12f, 0.28f, 6500); });
            Add("tick", s => s.Tone(660, 0.12f, Wave.Square, 0.05f));
            // charging bay: each orb draining into the meter, and the energy wall dropping when it's full
            Add("drain", s => { s.Tone(740, 0.07f, Wave.Triangle, 0.04f, 260); s.Tone(1480, 0.05f, Wave.Sine, 0.02f, 300, 0.02f); });
            // test powers (sandbox)
            Add("wallJump", s => { s.Noise(0.06f, 0.18f, 1500); s.Tone(260, 0.14f, Wave.Square, 0.035f, 340); });
            Add("glide", s => s.Tone(520, 0.18f, Wave.Sine, 0.03f, 260));                       // the prototype's glideStart
            Add("shieldOn", s => { s.Tone(300, 0.25f, Wave.Sine, 0.05f, 500); s.Tone(900, 0.2f, Wave.Triangle, 0.02f, 300, 0.05f); });
            Add("shieldOff", s => s.Tone(700, 0.18f, Wave.Sine, 0.03f, -450));
            Add("shieldBlock", s => { s.Noise(0.1f, 0.2f, 3500); s.Tone(1200, 0.12f, Wave.Triangle, 0.035f, -500); });
            Add("burst", s => { s.Noise(0.35f, 0.3f, 4200); s.Tone(1800, 0.3f, Wave.Sawtooth, 0.03f, -1500); s.Tone(120, 0.3f, Wave.Square, 0.03f, -60); });
            Add("botDown", s => { s.Tone(600, 0.35f, Wave.Square, 0.03f, -520); s.Noise(0.2f, 0.12f, 2500); });
            Add("botUp", s => s.Tone(200, 0.3f, Wave.Square, 0.025f, 500));
            Add("turret", s => { s.Noise(0.06f, 0.15f, 2000); s.Tone(900, 0.08f, Wave.Square, 0.02f, -500); });
            // Corrupted Robots: a grinding servo whine as it senses energy, a heavy floor smash, a cell cracking
            Add("loaderSense", s => { s.Tone(110, 0.45f, Wave.Sawtooth, 0.03f, 220); s.Noise(0.25f, 0.06f, 1400); });
            Add("loaderSmash", s => { s.Noise(0.55f, 0.4f, 320); s.Tone(52, 0.5f, Wave.Square, 0.06f, -22); s.Noise(0.15f, 0.15f, 2400); });
            Add("megaSpin", s => { s.Tone(80, 1.3f, Wave.Sawtooth, 0.04f, 520); s.Tone(160, 1.3f, Wave.Square, 0.02f, 900); s.Noise(1.2f, 0.12f, 1200, 0.05f); });   // a rising whine as it spins up
            Add("flingerWind", s => { s.Tone(70, 0.9f, Wave.Sawtooth, 0.03f, 90); s.Noise(0.7f, 0.07f, 700, 0.05f); });                      // hydraulics hauling the arm back
            Add("flingerThrow", s => { s.Noise(0.25f, 0.2f, 1500); s.Tone(240, 0.3f, Wave.Sawtooth, 0.04f, -170); s.Noise(0.1f, 0.3f, 350, 0.02f); });   // the whip and the thunk
            Add("orbSmash", s => { s.Tone(1320, 0.22f, Wave.Triangle, 0.04f, -950); s.Noise(0.18f, 0.12f, 4200); });
            // Act Two: Scampers chitter, grab on, get flung and flattened; the ground rumbles and the ruins come down
            Add("scamperWarn", s => { s.Tone(900, 0.09f, Wave.Triangle, 0.03f, -300); s.Tone(620, 0.09f, Wave.Triangle, 0.03f, -200, 0.1f); });   // a reinforcement is about to drop in
            Add("lookoutLock", s => { s.Tone(2400, 0.07f, Wave.Sine, 0.016f, 900); s.Tone(3200, 0.05f, Wave.Sine, 0.012f, 400, 0.08f); });   // the laser sight lighting
            Add("lookoutAlarm", s => { for (int k = 0; k < 4; k++) s.Tone(k % 2 == 0 ? 1200 : 820, 0.16f, Wave.Square, 0.03f, 0, k * 0.17f); s.Noise(0.12f, 0.04f, 4000, 0.02f); });   // a two-tone alarm that calls the pack
            Add("scamperSense", s => { s.Tone(1400, 0.06f, Wave.Square, 0.02f, 600); s.Tone(1700, 0.05f, Wave.Square, 0.018f, -500, 0.07f); s.Noise(0.05f, 0.05f, 5000, 0.03f); });
            Add("scamperLeap", s => { s.Noise(0.07f, 0.08f, 2600); s.Tone(500, 0.1f, Wave.Square, 0.015f, 500); });
            Add("scamperGrab", s => { s.Noise(0.1f, 0.22f, 3000); s.Tone(240, 0.15f, Wave.Square, 0.03f, -80); s.Tone(1900, 0.05f, Wave.Square, 0.02f, -600, 0.05f); });
            Add("scamperThrow", s => { s.Tone(900, 0.2f, Wave.Square, 0.025f, -650); s.Noise(0.12f, 0.12f, 2200); });
            Add("scamperStomp", s => { s.Noise(0.1f, 0.25f, 700); s.Tone(180, 0.12f, Wave.Square, 0.035f, -100); s.Tone(1200, 0.15f, Wave.Square, 0.02f, -1000, 0.04f); });
            Add("overwhelmed", s => { s.Noise(0.6f, 0.3f, 2500); s.Tone(260, 0.6f, Wave.Sawtooth, 0.05f, -220); });
            Add("tremor", s => { s.Noise(2.6f, 0.45f, 90); s.Noise(2.0f, 0.12f, 400, 0.3f); s.Tone(38, 2.6f, Wave.Sine, 0.07f, -6); });
            Add("debrisLoose", s => { s.Noise(0.3f, 0.06f, 1600); s.Tone(80, 0.3f, Wave.Sawtooth, 0.015f, -20); });
            Add("debrisCrash", s => { s.Noise(0.5f, 0.42f, 260); s.Noise(0.25f, 0.18f, 1800, 0.02f); s.Tone(60, 0.35f, Wave.Square, 0.05f, -25); });
            Add("bayOpen", s => { s.Noise(0.45f, 0.22f, 2400); s.Tone(220, 0.5f, Wave.Sawtooth, 0.035f, 660); s.Tone(880, 0.35f, Wave.Triangle, 0.04f, 0, 0.18f); });
            Add("go", s => { s.Tone(990, 0.35f, Wave.Square, 0.05f); s.Tone(1320, 0.3f, Wave.Triangle, 0.04f, 0, 0.05f); });
            Add("win", s => { float[] f = { 523, 659, 784, 1046 }; for (int i = 0; i < f.Length; i++) s.Tone(f[i], 0.3f, Wave.Triangle, 0.06f, 0, i * 0.13f); });
            Add("splash", s => s.Noise(0.5f, 0.15f, 2800));
            // health (2026-10-17): a hit costs a hexagon, the run ends when they're gone; Ground Slam; a robot destroyed
            Add("hurt", s => { s.Noise(0.12f, 0.3f, 1800); s.Tone(420, 0.22f, Wave.Square, 0.04f, -260); s.Tone(180, 0.18f, Wave.Sawtooth, 0.03f, -60, 0.04f); });
            Add("gameOver", s => { s.Tone(392, 0.5f, Wave.Triangle, 0.05f, -40); s.Tone(311, 0.5f, Wave.Triangle, 0.05f, -30, 0.35f); s.Tone(196, 1.2f, Wave.Sawtooth, 0.04f, -120, 0.7f); s.Noise(0.8f, 0.08f, 600, 0.7f); });
            Add("slam", s => s.Tone(700, 0.18f, Wave.Sawtooth, 0.03f, -500));
            Add("slamLand", s => { s.Noise(0.45f, 0.45f, 240); s.Tone(48, 0.45f, Wave.Square, 0.06f, -18); s.Noise(0.2f, 0.2f, 2600, 0.02f); });
            Add("wreck", s => { s.Noise(0.35f, 0.3f, 3200); s.Tone(1100, 0.3f, Wave.Square, 0.03f, -950); s.Tone(90, 0.3f, Wave.Sawtooth, 0.04f, -50, 0.05f); });

            // Deep Storage (spec v1.13 section 21): the Watcher's sentries, hatches and the Watcher itself
            Add("sentrySense", s => { s.Tone(1500, 0.07f, Wave.Square, 0.02f, 700); s.Tone(2200, 0.06f, Wave.Sine, 0.02f, 0, 0.08f); });
            Add("rollerCharge", s => { s.Tone(380, 0.8f, Wave.Sawtooth, 0.025f, 1400); s.Tone(760, 0.8f, Wave.Sine, 0.015f, 2400); });
            Add("rollerFire", s => { s.Noise(0.12f, 0.25f, 4200); s.Tone(1500, 0.16f, Wave.Square, 0.04f, -900); s.Tone(400, 0.12f, Wave.Sawtooth, 0.03f, -250); });
            Add("sparkerLaunch", s => { s.Noise(0.2f, 0.08f, 2400); s.Tone(600, 0.22f, Wave.Sine, 0.02f, 500); });
            Add("sparkerLock", s => { float[] f = { 900, 1100, 1350, 1650, 2000 }; for (int k = 0; k < f.Length; k++) s.Tone(f[k], 0.07f, Wave.Square, 0.02f, 0, k * 0.2f); });
            Add("sparkerDive", s => s.Tone(1800, 0.35f, Wave.Sine, 0.03f, -1200));
            Add("sparkerBurst", s => { s.Noise(0.35f, 0.32f, 3800); s.Tone(1600, 0.3f, Wave.Sawtooth, 0.035f, -1350); s.Tone(110, 0.3f, Wave.Square, 0.03f, -50); var r = new System.Random(3); for (int k = 0; k < 6; k++) s.Noise(0.03f, 0.12f, 6000, 0.05f + (float)r.NextDouble() * 0.3f); });
            Add("hatchBreak", s => { s.Noise(0.6f, 0.45f, 300); s.Tone(70, 0.5f, Wave.Square, 0.05f, -30); s.Tone(540, 0.9f, Wave.Triangle, 0.03f, -60, 0.02f); s.Noise(0.3f, 0.2f, 2600, 0.05f); });
            Add("watcherWakes", s => { s.Tone(45, 2.2f, Wave.Sawtooth, 0.05f, 25); s.Noise(1.6f, 0.15f, 160); for (int k = 0; k < 4; k++) s.Tone(2600 + k * 200, 0.06f, Wave.Sine, 0.02f, 300, 0.6f + k * 0.25f); });
            Add("lashRear", s => { var r = new System.Random(8); for (int k = 0; k < 12; k++) s.Noise(0.03f + (float)r.NextDouble() * 0.03f, 0.08f + k * 0.012f, 5000 + (float)r.NextDouble() * 2000, k * 0.055f); s.Tone(300, 0.7f, Wave.Sawtooth, 0.015f, 500); });
            Add("lashStrike", s => { s.Noise(0.45f, 0.45f, 420); s.Tone(80, 0.4f, Wave.Square, 0.05f, -35); s.Noise(0.6f, 0.2f, 5200, 0.02f); s.Tone(1900, 0.25f, Wave.Sawtooth, 0.02f, -1600, 0.02f); });
            Add("eyeCharge", s => { s.Tone(200, 1.2f, Wave.Sawtooth, 0.03f, 1600); s.Tone(400, 1.2f, Wave.Sine, 0.02f, 2800); s.Noise(1.2f, 0.05f, 3000); });
            Add("eyeFire", s => { s.Tone(160, 3.2f, Wave.Sawtooth, 0.04f, -20); s.Tone(1240, 3.2f, Wave.Square, 0.012f, -60); s.Noise(3.2f, 0.12f, 4500); });
            Add("tentacleHit", s => { s.Noise(0.2f, 0.4f, 900); s.Tone(220, 0.25f, Wave.Square, 0.04f, -140); var r = new System.Random(6); for (int k = 0; k < 6; k++) s.Noise(0.03f, 0.15f, 5500, 0.05f + (float)r.NextDouble() * 0.3f); });
            Add("tentacleSnap", s => { s.Noise(0.12f, 0.4f, 1800); s.Tone(1400, 0.2f, Wave.Square, 0.04f, -1100); s.Tone(60, 0.4f, Wave.Square, 0.05f, -20, 0.03f); s.Noise(0.4f, 0.15f, 6000, 0.05f); });
            Add("watcherOverload", s => { s.Tone(300, 1.4f, Wave.Sawtooth, 0.04f, 2600); s.Tone(600, 1.4f, Wave.Square, 0.015f, 3800); var r = new System.Random(5); for (int k = 0; k < 14; k++) s.Noise(0.04f, 0.14f, 6000, (float)r.NextDouble() * 1.4f); });
            Add("watcherCrash", s => { s.Noise(1.8f, 0.55f, 160); s.Noise(0.8f, 0.3f, 900, 0.05f); s.Tone(38, 1.6f, Wave.Square, 0.06f, -10); s.Tone(420, 1.4f, Wave.Triangle, 0.025f, -80, 0.1f); });
            Add("teleporterOn", s => { s.Tone(110, 2f, Wave.Sine, 0.04f, 220); s.Tone(220, 2f, Wave.Triangle, 0.02f, 440); float[] f = { 523, 784, 1046 }; for (int k = 0; k < f.Length; k++) s.Tone(f[k], 0.4f, Wave.Triangle, 0.04f, 0, 1.2f + k * 0.15f); });
            // "The teleporter" (spec section 22): creaks and a rising hum; the exit zap, louder; the warehouse wind
            Add("tele0", s => { s.Noise(1.4f, 0.12f, 300); s.Tone(70, 2.4f, Wave.Sine, 0.04f, 150, 0.4f); s.Tone(140, 2.4f, Wave.Triangle, 0.02f, 300, 0.4f); s.Tone(520, 0.5f, Wave.Triangle, 0.012f, -60, 0.2f); });
            Add("tele1", s => { s.Whoosh(1.6f); s.Tone(1500, 0.22f, Wave.Sawtooth, 0.06f, -1350); s.Tone(900, 0.15f, Wave.Square, 0.04f, -820, 0.02f); for (int k = 0; k < 7; k++) s.Noise(0.05f, 0.18f, 5200 + k * 400, k * 0.09f); s.Tone(300, 1.0f, Wave.Sine, 0.04f, 2200, 0.3f); });
            Add("tele2", s => { s.Noise(2.4f, 0.08f, 500); s.Tone(1320, 0.3f, Wave.Triangle, 0.03f, 0, 0.1f); s.Tone(1760, 0.4f, Wave.Triangle, 0.03f, 0, 0.25f); for (int k = 0; k < 8; k++) s.Noise(0.03f, 0.1f, 6500, 0.1f + k * 0.07f); });

            // cutscene images: "The stasis beam" (spec section 22) and the prototype's roofSound
            Add("stasis0", s =>
            {
                // the vault's low hum, and the Watcher's lenses chirping slowly, like a heartbeat
                s.Tone(60, 2.8f, Wave.Sine, 0.05f, -4); s.Tone(120, 2.8f, Wave.Triangle, 0.015f, -6);
                for (int k = 0; k < 3; k++) { s.Tone(2400, 0.05f, Wave.Sine, 0.025f, 300, 0.35f + k * 0.95f); s.Tone(2900, 0.05f, Wave.Sine, 0.018f, 200, 0.45f + k * 0.95f); }
            });
            Add("stasis1", s =>
            {
                // the tremor's rumble with the conduits crackling and sparking
                s.Noise(2.6f, 0.45f, 90); s.Noise(1.8f, 0.12f, 400, 0.2f); s.Tone(38, 2.6f, Wave.Sine, 0.07f, -6);
                var r = new System.Random(4);
                for (int k = 0; k < 10; k++) s.Noise(0.03f + (float)r.NextDouble() * 0.05f, 0.14f, 4500 + (float)r.NextDouble() * 2500, 0.2f + (float)r.NextDouble() * 2f);
                s.Tone(900, 1.2f, Wave.Sine, 0.012f, -500, 0.3f);
            });
            Add("stasis2", s =>
            {
                // the beam's whine drops out, then Rivet lands on the dais with a heavy clang (he lands at ~0.85 s)
                s.Tone(1100, 0.4f, Wave.Sine, 0.04f, -700); s.Noise(0.25f, 0.08f, 5000);
                s.Noise(0.5f, 0.42f, 320, 0.85f); s.Tone(150, 0.35f, Wave.Square, 0.04f, -60, 0.85f);
                s.Tone(620, 1.1f, Wave.Triangle, 0.035f, -20, 0.85f); s.Tone(1470, 0.8f, Wave.Sine, 0.015f, -30, 0.86f);
            });
            Add("stasis3", s =>
            {
                // grit trickling down in the dark
                var r = new System.Random(12);
                for (int k = 0; k < 16; k++) s.Noise(0.04f + (float)r.NextDouble() * 0.06f, 0.05f + (float)r.NextDouble() * 0.05f, 2500 + (float)r.NextDouble() * 3500, (float)r.NextDouble() * 2.2f);
                s.Noise(2.4f, 0.05f, 200);
            });
            Add("stasis4", s =>
            {
                // Rivet powering up: a rising hum, then the eye's chime
                s.Tone(80, 1.8f, Wave.Sawtooth, 0.03f, 220); s.Tone(160, 1.8f, Wave.Triangle, 0.02f, 440);
                s.Tone(660, 0.25f, Wave.Triangle, 0.05f, 0, 1.25f); s.Tone(990, 0.5f, Wave.Triangle, 0.05f, 0, 1.4f);
            });
            // "The stasis beam" intro, production pass (intro review): a bespoke layered cue per beat, no reused gameplay sounds
            Add("introVault", s =>
            {
                // the vault's drone, swelling at 0.13 Hz, with the beam's hum and a thin shimmer over it
                s.Drone(48, 10.6f, 0.06f, 0.13f, 0, 1.2f, 0.4f);
                s.Drone(96, 10.6f, 0.022f, 0.13f, 0, 1.2f, 0.4f, 0.5f);
                s.Drone(120, 10.6f, 0.012f, 0.9f, 0, 0.8f, 0.3f, 0.15f, Wave.Triangle);
                s.Drone(240, 10.6f, 0.005f, 0.5f, 0, 0.8f, 0.3f, 0.2f);
                s.Drone(1760, 10.6f, 0.0025f, 0.13f, 0, 2f, 0.4f, 0.8f);
            });
            Add("introServo", s => { s.Sweep(320, 470, 0.5f, Wave.Square, 0.008f, 0, 0.05f, 0.08f); s.Band(0.5f, 0.05f, 1800, 2, 0, 0.05f, 0.1f); s.Noise(0.02f, 0.12f, 3200, 0.48f); });
            Add("introBoom", s => { s.Noise(1.8f, 0.55f, 55); s.Tone(40, 1.8f, Wave.Sine, 0.1f, -8); s.Band(1.4f, 0.12f, 160, 1, 0.04f, 0.05f, 1.2f); });
            Add("introRumble", s =>
            {
                // the rumble, the metal groaning, grit hissing down
                s.Band(2.4f, 0.5f, 80, 0.8f, 0, 0.08f, 1.6f);
                s.Sweep(72, 52, 1.9f, Wave.Sawtooth, 0.013f, 0.1f, 0.3f, 0.6f);
                s.Sweep(141, 117, 1.6f, Wave.Triangle, 0.012f, 0.3f, 0.3f, 0.6f);
                s.Band(2.2f, 0.06f, 6500, 1.5f, 0.15f, 0.35f, 1.0f);
            });
            Add("introHit2", s => { s.Band(1.8f, 0.36f, 90, 0.8f, 0, 0.03f, 1.5f); s.Tone(36, 1.6f, Wave.Sine, 0.06f, -6); s.Partial(233, 1.2f, 0.01f, 3); });
            Add("introAlarm", s => { s.Sweep(600, 600, 0.55f, Wave.Square, 0.013f, 0, 0.06f, 0.2f); s.Sweep(1200, 1200, 0.55f, Wave.Sine, 0.008f, 0, 0.06f, 0.2f); });
            Add("introTear", s =>
            {
                // the hatch bursting and the cable tearing loose
                s.Noise(0.5f, 0.45f, 2200); s.Noise(0.3f, 0.3f, 700, 0.05f); s.Partial(540, 0.7f, 0.03f, 6, 0.01f); s.Partial(1310, 0.4f, 0.012f, 9, 0.01f);
                var r = new System.Random(21);
                for (int k = 0; k < 9; k++) s.Noise(0.015f + (float)r.NextDouble() * 0.03f, 0.22f, 4200 + (float)r.NextDouble() * 3000, 0.05f + (float)r.NextDouble() * 0.45f);
            });
            Add("introWhoosh", s => s.Band(0.42f, 0.32f, 900, 1.2f, 0, 0.18f, 0.22f, u => 300 + 1400 * Mathf.Sin(u * Mathf.PI)));
            Add("introImpact", s =>
            {
                // a layered electrical crack: a snap, a falling zap, a thump, the housing ringing, then crackle
                s.Noise(0.05f, 0.7f, 6500); s.Tone(2600, 0.16f, Wave.Sawtooth, 0.07f, -2300); s.Tone(150, 0.3f, Wave.Square, 0.05f, -100);
                s.Band(0.45f, 0.4f, 1100, 1, 0.01f, 0.01f, 0.4f);
                s.Partial(520, 1.0f, 0.035f, 5, 0.01f); s.Partial(1337, 0.6f, 0.018f, 8, 0.01f); s.Partial(2210, 0.4f, 0.008f, 12, 0.01f);
                var r = new System.Random(3);
                for (int k = 0; k < 12; k++) s.Noise(0.01f + (float)r.NextDouble() * 0.04f, 0.16f + (float)r.NextDouble() * 0.12f, 3800 + (float)r.NextDouble() * 4000, 0.08f + (float)r.NextDouble() * 1.0f);
            });
            Add("introFocus", s => { foreach (float d in new[] { 0f, 0.14f, 0.26f }) { s.Noise(0.01f, 0.12f, 4800, d); s.Tone(1900, 0.03f, Wave.Square, 0.008f, 0, d); } s.Sweep(700, 1100, 0.3f, Wave.Triangle, 0.005f, 0.02f, 0.03f, 0.05f); });
            Add("introBuzz", s =>
            {
                // the beam failing: a short buzz rising in pitch
                s.Sweep(90, 200, 1.15f, Wave.Sawtooth, 0.028f, 0, 0.15f, 0.02f); s.Sweep(180, 410, 1.15f, Wave.Square, 0.009f, 0, 0.2f, 0.02f);
                var r = new System.Random(17);
                for (int k = 0; k < 10; k++) s.Noise(0.02f, 0.12f, 5000 + (float)r.NextDouble() * 2500, 0.1f + (float)r.NextDouble() * 1.0f);
            });
            Add("introDeathPop", s => { s.Sweep(500, 1900, 0.12f, Wave.Sine, 0.05f, 0, 0.01f, 0.005f); s.Noise(0.06f, 0.55f, 2600, 0.11f); s.Tone(90, 0.22f, Wave.Square, 0.05f, -40, 0.11f); });
            Add("introTick", s => { s.Noise(0.015f, 0.3f, 5600); s.Tone(3300, 0.02f, Wave.Sine, 0.02f); });
            Add("introClang", s =>
            {
                // a heavy, hollow steel clang: a low thump under ringing inharmonic partials
                s.Band(0.18f, 0.7f, 120, 0.9f, 0, 0.002f, 0.15f); s.Tone(70, 0.45f, Wave.Sine, 0.13f, -25); s.Noise(0.03f, 0.35f, 3200);
                float[] f = { 180, 311, 467, 742, 1108, 1630 }, v = { 0.055f, 0.04f, 0.028f, 0.017f, 0.011f, 0.006f }, d = { 2.2f, 3f, 4f, 6f, 8f, 11f };
                for (int k = 0; k < f.Length; k++) s.Partial(f[k], 2.0f, v[k], d[k]);
            });
            Add("introHop", s => { s.Noise(0.06f, 0.28f, 900); s.Partial(311, 0.35f, 0.02f, 12); s.Partial(742, 0.25f, 0.01f, 15); });
            Add("introRoll", s =>
            {
                // 0.9 s of rolling grind slowing down, with the rattle of loose parts inside him
                s.Band(0.95f, 0.26f, 260, 1.4f, 0, 0.02f, 0.25f, null, u => 0.6f + 0.4f * Mathf.Sin(2 * Mathf.PI * (9 * u - 3.5f * u * u)));
                s.Band(0.9f, 0.05f, 2400, 2, 0, 0.02f, 0.3f);
                var r = new System.Random(29);
                for (int k = 0; k < 14; k++) { float at = (float)Math.Pow(r.NextDouble(), 1.5) * 0.9f; s.Noise(0.012f, 0.1f + (float)r.NextDouble() * 0.08f, 3000 + (float)r.NextDouble() * 1500, at); }
            });
            Add("introSettle", s => { s.Partial(820, 0.2f, 0.045f, 28); s.Partial(1440, 0.12f, 0.015f, 40); s.Noise(0.02f, 0.18f, 1500); });
            Add("introFloor", s =>
            {
                // the alarm, far off and filtered, grit trickling, the room's low tone
                for (int k = 0; k < 3; k++) s.Sweep(600, 600, 0.45f, Wave.Sine, 0.007f, 0.1f + k * 0.83f, 0.06f, 0.2f);
                var r = new System.Random(12);
                for (int k = 0; k < 14; k++) s.Noise(0.04f + (float)r.NextDouble() * 0.06f, 0.04f + (float)r.NextDouble() * 0.04f, 2500 + (float)r.NextDouble() * 3500, (float)r.NextDouble() * 2.1f);
                s.Band(2.3f, 0.04f, 170, 0.8f, 0, 0.3f, 0.6f);
            });
            Add("introSlide", s => { s.Band(0.35f, 0.06f, 3600, 1.5f, 0, 0.05f, 0.15f); s.Noise(0.04f, 0.09f, 420, 0.36f); });
            Add("introPowerUp", s => { s.Sweep(70, 165, 0.6f, Wave.Sawtooth, 0.018f, 0, 0.12f, 0.06f); s.Sweep(140, 330, 0.6f, Wave.Triangle, 0.012f, 0, 0.12f, 0.06f); });
            Add("introAperture", s => { s.Noise(0.008f, 0.3f, 6200); s.Noise(0.012f, 0.18f, 3500, 0.03f); s.Tone(2600, 0.03f, Wave.Square, 0.006f); s.Sweep(900, 1400, 0.3f, Wave.Triangle, 0.005f, 0.01f, 0.03f, 0.05f); });
            Add("introNote", s => { s.Partial(392, 2.6f, 0.032f, 1.1f, 0, 0.06f); s.Partial(587.3f, 2.6f, 0.016f, 1.3f, 0.02f, 0.08f); s.Partial(784, 2.2f, 0.007f, 1.8f, 0.03f, 0.08f); });
            Add("introChirp", s => { s.Tone(1100, 0.07f, Wave.Triangle, 0.03f, 200); s.Tone(1650, 0.09f, Wave.Triangle, 0.03f, 250, 0.08f); });
            Add("introVaultAmbience", s =>
            {
                // Level 1's vault: a low room drone and air, faded in under the end of the intro (a J-cut)
                s.Drone(55, 4.5f, 0.04f, 0.1f, 0, 0.8f, 1.5f, 0.3f);
                s.Band(4.5f, 0.05f, 300, 0.7f, 0, 0.8f, 1.5f);
                s.Tone(2400, 0.05f, Wave.Sine, 0.01f, 300, 1.6f);
            });
            // the Watcher's descent (cutscene production review)
            Add("descentRumble", s => { s.Drone(32, 6.6f, 0.11f, 0.4f, 0, 0.6f, 1.2f, 0.3f); s.Band(6.4f, 0.12f, 60, 0.7f, 0, 0.8f, 1.2f); });
            Add("descentClank", s => { s.Partial(310, 0.9f, 0.025f, 4, 0.0f); s.Partial(523, 0.7f, 0.014f, 6); s.Noise(0.05f, 0.18f, 900); s.Noise(0.08f, 0.1f, 400, 0.18f); });
            Add("cableGroan", s => { s.Sweep(58, 44, 1.6f, Wave.Sawtooth, 0.022f, 0, 0.2f, 0.5f); s.Sweep(87, 71, 1.4f, Wave.Triangle, 0.015f, 0.1f, 0.2f, 0.5f); s.Band(1.5f, 0.12f, 220, 2, 0, 0.1f, 0.8f, u => 220 - 70 * u); });
            Add("lensChirp", s => { s.Tone(2300, 0.05f, Wave.Sine, 0.03f, 500); s.Noise(0.01f, 0.08f, 5200); });
            Add("irisTwitch", s => { s.Noise(0.02f, 0.18f, 3800); s.Sweep(700, 950, 0.07f, Wave.Square, 0.006f, 0, 0.005f, 0.02f); });
            Add("watcherShriek", s =>
            {
                // rising to its peak about 0.95 s in (the cut back to play), with a magenta electrical flood under it
                s.Sweep(900, 2600, 0.95f, Wave.Sawtooth, 0.05f, 0, 0.6f, 0.05f);
                s.Sweep(1350, 3900, 0.95f, Wave.Square, 0.012f, 0, 0.7f, 0.05f);
                s.Sweep(2600, 1400, 0.55f, Wave.Sawtooth, 0.06f, 0.95f, 0.005f, 0.4f);
                s.Band(1.5f, 0.2f, 3000, 1.2f, 0, 0.5f, 0.5f);
                s.Tone(70, 0.6f, Wave.Sine, 0.12f, -20, 0.95f);
            });
            Add("bossTheme", s =>
            {
                // the boss theme's opening: a low ostinato in D minor, a stab on each bar
                float[] bass = { 73.4f, 73.4f, 87.3f, 73.4f, 77.8f, 73.4f, 65.4f, 73.4f };
                for (int k = 0; k < 16; k++) s.Tone(bass[k % 8], 0.2f, Wave.Sawtooth, 0.04f, 0, k * 0.22f);
                foreach (float at in new[] { 0f, 1.76f }) { s.Partial(293.7f, 1.2f, 0.03f, 2.5f, at); s.Partial(349.2f, 1.2f, 0.02f, 2.5f, at); s.Partial(440f, 1.2f, 0.015f, 2.5f, at); s.Band(0.3f, 0.2f, 120, 0.8f, at, 0.005f, 0.25f); }
            });
            // "The teleporter", production pass
            Add("teleArcs", s => { var r = new System.Random(41); for (int k = 0; k < 14; k++) s.Noise(0.02f + (float)r.NextDouble() * 0.03f, 0.16f, 4000 + (float)r.NextDouble() * 4000, (float)r.NextDouble() * 0.55f); s.Sweep(120, 240, 0.55f, Wave.Sawtooth, 0.02f, 0, 0.05f, 0.02f); });
            Add("teleDepart", s => { s.Whoosh(1.0f); s.Tone(1600, 0.2f, Wave.Sawtooth, 0.06f, -1400); s.Noise(0.08f, 0.5f, 3000); s.Tone(60, 0.5f, Wave.Sine, 0.1f, -20); });
            Add("cableCreak", s => { s.Sweep(180, 140, 0.8f, Wave.Sawtooth, 0.008f, 0, 0.2f, 0.3f); s.Band(0.8f, 0.05f, 900, 3, 0, 0.2f, 0.3f, u => 900 - 300 * u); });
            Add("metalSettle", s => { s.Partial(240, 1.2f, 0.03f, 3); s.Partial(611, 0.9f, 0.014f, 5); s.Noise(0.1f, 0.2f, 500); s.Noise(0.05f, 0.1f, 1500, 0.35f); });
            Add("servoDie", s => { s.Sweep(900, 110, 1.0f, Wave.Square, 0.008f, 0, 0.05f, 0.3f); s.Sweep(1800, 220, 1.0f, Wave.Sine, 0.006f, 0, 0.05f, 0.3f); });
            Add("teleWhoosh", s => { s.Sweep(220, 880, 1.7f, Wave.Sawtooth, 0.02f, 0, 0.3f, 0.2f); s.Band(1.7f, 0.3f, 300, 1.3f, 0, 0.3f, 0.3f, u => 300 * Mathf.Pow(4, u)); s.Sweep(440, 1760, 1.7f, Wave.Sine, 0.012f, 0, 0.3f, 0.2f); });
            Add("teleTop", s => { s.Tone(2400, 0.4f, Wave.Sine, 0.02f, 400); s.Noise(0.3f, 0.08f, 6000); });
            Add("drip", s => { s.Sweep(1400, 2200, 0.06f, Wave.Sine, 0.03f, 0, 0.003f, 0.04f); s.Noise(0.01f, 0.05f, 4000, 0.05f); });
            Add("padCrackle", s => { var r = new System.Random(43); for (int k = 0; k < 10; k++) s.Noise(0.015f + (float)r.NextDouble() * 0.03f, 0.18f, 3500 + (float)r.NextDouble() * 4000, (float)r.NextDouble() * 0.5f); s.Tone(100, 0.5f, Wave.Square, 0.012f, 20); });
            Add("padFlare", s => { s.Sweep(110, 220, 0.6f, Wave.Sawtooth, 0.025f, 0, 0.1f, 0.2f); s.Band(0.6f, 0.12f, 1200, 1, 0, 0.1f, 0.3f); });
            Add("teleStream", s => { s.Band(0.7f, 0.18f, 2000, 1.5f, 0, 0.2f, 0.05f, u => 2000 + 4000 * u); s.Sweep(500, 1500, 0.7f, Wave.Sine, 0.01f, 0, 0.2f, 0.05f); });
            Add("arrivalThump", s => { s.Tone(55, 0.6f, Wave.Sine, 0.16f, -20); s.Band(0.25f, 0.5f, 90, 0.8f, 0, 0.003f, 0.2f); s.Partial(311, 0.4f, 0.015f, 10); });
            Add("steamHiss", s => s.Band(2.2f, 0.12f, 5200, 1.5f, 0, 0.05f, 1.6f));
            Add("warehouseWind", s => { s.Band(3.2f, 0.12f, 380, 0.8f, 0, 1.6f, 0.6f); s.Band(3.2f, 0.05f, 900, 1.2f, 0, 1.8f, 0.6f); });
            // "The beacon" on the roof, production pass
            Add("roofWind", s => { s.Band(16.8f, 0.14f, 340, 0.7f, 0, 0.8f, 1f, u => 340 + 120 * Mathf.Sin(u * 21)); s.Band(16.8f, 0.04f, 1400, 1.5f, 0, 1f, 1f); });
            Add("doorBump", s => { s.Partial(180, 0.6f, 0.04f, 7); s.Partial(437, 0.4f, 0.02f, 9); s.Noise(0.04f, 0.3f, 700); s.Sweep(300, 210, 0.45f, Wave.Sawtooth, 0.01f, 0.05f, 0.05f, 0.2f); s.Noise(0.03f, 0.15f, 1200, 0.38f); });
            Add("gust", s => s.Band(1.4f, 0.22f, 600, 1.0f, 0, 0.25f, 0.8f, u => 500 + 600 * Mathf.Sin(u * Mathf.PI)));
            Add("gravelRoll", s => { s.Band(1.5f, 0.12f, 1800, 1.5f, 0, 0.05f, 0.3f, null, u => 0.6f + 0.4f * Mathf.Sin(u * 75)); var r = new System.Random(47); for (int k = 0; k < 24; k++) s.Noise(0.008f, 0.07f, 3000 + (float)r.NextDouble() * 3000, (float)r.NextDouble() * 1.4f); });
            Add("skid", s => s.Band(0.4f, 0.18f, 2200, 1.2f, 0, 0.01f, 0.3f, u => 2200 - 900 * u));
            Add("cityDistant", s =>
            {
                // far off: two sirens wailing, a building collapsing, fire crackle
                for (int k = 0; k < 2; k++) s.Sweep(600, 900, 1.6f, Wave.Sine, 0.006f, 0.3f + k * 1.6f, 0.5f, 0.6f);
                s.Band(2.2f, 0.18f, 70, 0.8f, 1.8f, 0.3f, 1.6f);
                var r = new System.Random(53); for (int k = 0; k < 30; k++) s.Noise(0.01f, 0.03f + (float)r.NextDouble() * 0.03f, 2500 + (float)r.NextDouble() * 2500, (float)r.NextDouble() * 4f);
            });
            Add("beaconTone", s => { s.Drone(55, 6f, 0.05f, 0.5f, 0, 0.3f, 2f, 0.4f); s.Drone(82.4f, 6f, 0.025f, 0.5f, 0, 0.3f, 2f, 0.4f, Wave.Triangle); s.Noise(0.2f, 0.25f, 200); });
            Add("roofTheme", s =>
            {
                // the first statement of a theme: a rising figure on a soft bell, over a held fifth
                float[] f = { 392, 440, 523.3f, 587.3f, 523.3f, 659.3f };
                float[] at = { 0, 0.35f, 0.7f, 1.05f, 1.6f, 1.95f };
                for (int k = 0; k < f.Length; k++) { s.Partial(f[k], 1.4f, 0.03f, 1.6f, at[k], 0.02f); s.Partial(f[k] * 2, 0.8f, 0.008f, 3f, at[k], 0.02f); }
                s.Drone(196, 3.2f, 0.02f, 0.3f, 0, 0.6f, 1f, 0.2f, Wave.Triangle); s.Drone(293.7f, 3.2f, 0.012f, 0.3f, 0, 0.6f, 1f, 0.2f);
            });
            Add("rollOff", s => { s.Band(1.6f, 0.18f, 900, 1.2f, 0, 0.05f, 0.2f, u => 700 + 900 * u, u => 0.6f + 0.4f * Mathf.Sin(u * 90)); });
            Add("dropWhoosh", s => s.Band(0.6f, 0.3f, 400, 1.2f, 0, 0.1f, 0.3f, u => 400 + 800 * u));
            Add("roof0", s => { s.Noise(1.6f, 0.12f, 300); s.Tone(55, 1.6f, Wave.Sine, 0.03f, -10); });
            Add("roof1", s => { s.Tone(110, 2.2f, Wave.Sine, 0.04f); s.Tone(220, 2.2f, Wave.Triangle, 0.02f, 4); s.Tone(880, 1.4f, Wave.Sine, 0.015f, 40, 0.3f); });
            Add("roof2", s =>
            {
                float[] f = { 660, 880, 1175, 1568 };
                for (int k = 0; k < f.Length; k++) s.Tone(f[k], 0.16f, Wave.Square, 0.035f, 0, 0.9f + k * 0.08f);
                s.Tone(1760, 0.3f, Wave.Triangle, 0.04f, 200, 0.9f + 0.36f);
            });
        }

        void Add(string name, Action<Synth> recipe)
        {
            var s = new Synth();
            recipe(s);
            clips[name] = s.ToClip(name);
        }

        static AudioClip WindClip()
        {
            // prototype: last = (last + 0.02 * white) / 1.02; sample = last * 3.5, 3 s loop
            int len = Rate * 3;
            var d = new float[len];
            var r = new System.Random(1);
            float last = 0;
            for (int i = 0; i < len; i++) { float w = (float)r.NextDouble() * 2 - 1; last = (last + 0.02f * w) / 1.02f; d[i] = last * 3.5f; }
            // crossfade the ends so the loop has no click
            int x = Rate / 10;
            for (int i = 0; i < x; i++) { float a = i / (float)x; d[i] = d[i] * a + d[len - x + i] * (1 - a); }
            Array.Resize(ref d, len - x);
            var clip = AudioClip.Create("Wind", d.Length, 1, Rate, false);
            clip.SetData(d, 0);
            return clip;
        }

        // ---------------- offline synth ----------------
        // Mirrors the prototype's tone() and noiseHit(): sounds are mixed into one buffer, each with its own start delay.
        public class Synth
        {
            float[] buf = new float[Rate / 4];
            readonly System.Random rng = new(7);

            void Ensure(int n) { if (n > buf.Length) Array.Resize(ref buf, Mathf.Max(n, buf.Length * 2)); }
            int used;

            // Oscillator: frequency ramps exponentially to max(30, freq + slide) over dur; gain ramps exponentially to 0.0001.
            public void Tone(float freq, float dur, Wave type, float vol, float slide = 0, float delay = 0)
            {
                int start = (int)(delay * Rate), n = (int)((dur + 0.02f) * Rate);
                Ensure(start + n); used = Mathf.Max(used, start + n);
                float target = slide != 0 ? Mathf.Max(30, freq + slide) : freq;
                double phase = 0;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate, k = Mathf.Min(1, t / dur);
                    float f = freq * Mathf.Pow(target / freq, k);
                    float g = t > dur ? 0 : vol * Mathf.Pow(0.0001f / vol, k);
                    phase += f / Rate; phase -= Math.Floor(phase);
                    float p = (float)phase, v;
                    switch (type)
                    {
                        case Wave.Square: v = p < 0.5f ? 1 : -1; break;
                        case Wave.Triangle: v = 1 - 4 * Mathf.Abs(p - 0.5f); break;
                        case Wave.Sawtooth: v = 2 * p - 1; break;
                        default: v = Mathf.Sin(2 * Mathf.PI * p); break;
                    }
                    buf[start + i] += v * g;
                }
            }

            // White noise fading linearly to silence, through a band-pass (Q 0.8) centred on freq.
            public void Noise(float dur, float vol, float freq, float delay = 0)
            {
                int start = (int)(delay * Rate), n = (int)(dur * Rate);
                Ensure(start + n); used = Mathf.Max(used, start + n);
                var bp = Biquad.BandPass(freq, 0.8f);
                for (int i = 0; i < n; i++)
                {
                    float w = ((float)rng.NextDouble() * 2 - 1) * (1 - i / (float)n);
                    buf[start + i] += bp.Process(w) * vol;
                }
            }

            // A tone gliding from f0 to f1 (exponentially) at a held level, with a short attack and release.
            public void Sweep(float f0, float f1, float dur, Wave type, float vol, float delay = 0, float attack = 0.02f, float release = 0.05f)
            {
                int start = (int)(delay * Rate), n = (int)(dur * Rate);
                Ensure(start + n); used = Mathf.Max(used, start + n);
                double phase = 0;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate, f = f0 * Mathf.Pow(f1 / f0, t / dur);
                    float g = vol * Mathf.Clamp01(t / Mathf.Max(attack, 1e-4f)) * Mathf.Clamp01((dur - t) / Mathf.Max(release, 1e-4f));
                    phase += f / Rate; phase -= Math.Floor(phase);
                    buf[start + i] += Wave01(type, (float)phase) * g;
                }
            }

            // A sine ringing down at 'decay' per second (exp(-decay t)): the partials of struck metal and soft notes.
            public void Partial(float freq, float dur, float vol, float decay, float delay = 0, float attack = 0.002f)
            {
                int start = (int)(delay * Rate), n = (int)(dur * Rate);
                Ensure(start + n); used = Mathf.Max(used, start + n);
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    float g = vol * Mathf.Exp(-decay * t) * Mathf.Clamp01(t / attack) * Mathf.Clamp01((dur - t) / 0.05f);
                    buf[start + i] += Mathf.Sin(2 * Mathf.PI * freq * t) * g;
                }
            }

            // A held drone whose level swells at swellHz (by 'depth'), faded in and out.
            public void Drone(float freq, float dur, float vol, float swellHz, float delay = 0, float fadeIn = 0.6f, float fadeOut = 0.8f, float depth = 0.4f, Wave type = Wave.Sine)
            {
                int start = (int)(delay * Rate), n = (int)(dur * Rate);
                Ensure(start + n); used = Mathf.Max(used, start + n);
                double phase = 0;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    float swell = 1 - depth * (0.5f - 0.5f * Mathf.Cos(2 * Mathf.PI * swellHz * t));
                    float g = vol * swell * Mathf.Clamp01(t / fadeIn) * Mathf.Clamp01((dur - t) / fadeOut);
                    phase += freq / Rate; phase -= Math.Floor(phase);
                    buf[start + i] += Wave01(type, (float)phase) * g;
                }
            }

            // Band-passed noise with an attack and release; the centre can glide (centre(u), u 0..1 through it) and the
            // level can be modulated (amp(u)).
            public void Band(float dur, float vol, float freq, float q, float delay = 0, float attack = 0.02f, float release = 0.1f, Func<float, float> centre = null, Func<float, float> amp = null)
            {
                int start = (int)(delay * Rate), n = (int)(dur * Rate);
                Ensure(start + n); used = Mathf.Max(used, start + n);
                var bp = Biquad.BandPass(freq, q);
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate, u = t / dur;
                    if (centre != null && (i & 31) == 0) bp.SetBandPass(centre(u), q);
                    float g = vol * Mathf.Clamp01(t / Mathf.Max(attack, 1e-4f)) * Mathf.Clamp01((dur - t) / Mathf.Max(release, 1e-4f)) * (amp != null ? amp(u) : 1);
                    buf[start + i] += bp.Process((float)rng.NextDouble() * 2 - 1) * g;
                }
            }

            static float Wave01(Wave type, float p)
            {
                switch (type)
                {
                    case Wave.Square: return p < 0.5f ? 1 : -1;
                    case Wave.Triangle: return 1 - 4 * Mathf.Abs(p - 0.5f);
                    case Wave.Sawtooth: return 2 * p - 1;
                    default: return Mathf.Sin(2 * Mathf.PI * p);
                }
            }

            // The exit whoosh: band-passed noise whose centre sweeps up then away, with a swell.
            public void Whoosh(float dur)
            {
                int n = (int)(dur * Rate);
                Ensure(n); used = Mathf.Max(used, n);
                var bp = Biquad.BandPass(250, 1.4f);
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    float f = t < 0.75f ? 250 * Mathf.Pow(2600f / 250, t / 0.75f) : 2600 * Mathf.Pow(500f / 2600, Mathf.Min(1, (t - 0.75f) / 0.5f));
                    float g = t < 0.6f ? 0.0001f * Mathf.Pow(0.42f / 0.0001f, t / 0.6f) : 0.42f * Mathf.Pow(0.0001f / 0.42f, Mathf.Min(1, (t - 0.6f) / 0.65f));
                    if ((i & 31) == 0) bp.SetBandPass(f, 1.4f);
                    buf[i] += bp.Process((float)rng.NextDouble() * 2 - 1) * g;
                }
            }

            public AudioClip ToClip(string name)
            {
                var data = new float[Mathf.Max(1, used)];
                Array.Copy(buf, data, data.Length);
                var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
                clip.SetData(data, 0);
                return clip;
            }
        }

        // RBJ biquad (the Web Audio BiquadFilterNode uses the same cookbook formulas).
        public struct Biquad
        {
            float b0, b1, b2, a1, a2, x1, x2, y1, y2;

            public static Biquad BandPass(float f, float q) { var b = new Biquad(); b.SetBandPass(f, q); return b; }
            public static Biquad LowPass(float f, float q) { var b = new Biquad(); b.SetLowPass(f, q); return b; }

            public void SetBandPass(float f, float q)
            {
                float w = 2 * Mathf.PI * Mathf.Clamp(f, 10, Rate * 0.45f) / Rate, alpha = Mathf.Sin(w) / (2 * q), a0 = 1 + alpha;
                b0 = alpha / a0; b1 = 0; b2 = -alpha / a0; a1 = -2 * Mathf.Cos(w) / a0; a2 = (1 - alpha) / a0;
            }

            public void SetLowPass(float f, float q)
            {
                float w = 2 * Mathf.PI * Mathf.Clamp(f, 10, Rate * 0.45f) / Rate, alpha = Mathf.Sin(w) / (2 * q), c = Mathf.Cos(w), a0 = 1 + alpha;
                b0 = (1 - c) / 2 / a0; b1 = (1 - c) / a0; b2 = b0; a1 = -2 * c / a0; a2 = (1 - alpha) / a0;
            }

            public float Process(float x)
            {
                float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                return y;
            }
        }
    }

    // The magnetic hum (prototype updateHum): a 62 Hz sawtooth plus a 124 Hz sine through a resonant low-pass,
    // with a 7 Hz tremolo. While on a chain the pitch rises up to +18 / +36 Hz and the filter opens with swing speed.
    public class HumVoice : MonoBehaviour
    {
        volatile float targetGain, targetF1 = 62, targetF2 = 124, targetCut = 320;
        float gain, f1 = 62, f2 = 124, cut = 320;
        double p1, p2, trem;
        RivetAudio.Biquad lp = RivetAudio.Biquad.LowPass(320, 2);
        int sampleRate;

        void Awake() { sampleRate = AudioSettings.outputSampleRate; }

        public void Set(bool on, float swing, bool magnetField)
        {
            targetGain = on ? 0.05f : 0;
            targetF1 = 62 + 18 * swing; targetF2 = 124 + 36 * swing;
            targetCut = 320 + 500 * swing + (magnetField ? 200 : 0);
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            float dt = 1f / sampleRate;
            // smoothing time constants from the prototype's setTargetAtTime calls
            float kOn = 1 - Mathf.Exp(-dt / (targetGain > gain ? 0.04f : 0.08f)), kF = 1 - Mathf.Exp(-dt / 0.1f);
            for (int i = 0; i < data.Length; i += channels)
            {
                gain += (targetGain - gain) * kOn;
                f1 += (targetF1 - f1) * kF; f2 += (targetF2 - f2) * kF; cut += (targetCut - cut) * kF;
                if ((i & 63) == 0) lp.SetLowPass(cut * 44100f / sampleRate, 2);
                p1 += f1 * dt; p1 -= Math.Floor(p1);
                p2 += f2 * dt; p2 -= Math.Floor(p2);
                trem += 7 * dt; trem -= Math.Floor(trem);
                float saw = 2 * (float)p1 - 1, sine = Mathf.Sin(2 * Mathf.PI * (float)p2);
                float v = lp.Process(saw + sine) * (1 + 0.25f * Mathf.Sin(2 * Mathf.PI * (float)trem)) * gain;
                for (int c = 0; c < channels; c++) data[i + c] = v;
            }
        }
    }
}
