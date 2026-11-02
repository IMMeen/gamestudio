using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Game
{
    // Player options (v0.9.4): display resolution, fullscreen or windowed, master volume. One copy is live
    // (GameSettings.Current); the Options menu edits a copy, previews it with Apply and commits it on Keep (v0.9.5). Saved in PlayerPrefs under
    // "rivet.options.*" and applied before the first scene loads. A new option = a field here, a key in Load/Save,
    // and a row in OptionsMenu.Rows.
    public class GameSettings
    {
        public const string Prefix = "rivet.options.";
        const string WidthKey = Prefix + "width", HeightKey = Prefix + "height", FullscreenKey = Prefix + "fullscreen", VolumeKey = Prefix + "volume";

        public int Width, Height;          // 0 = never chosen (keep what the player starts with)
        public bool Fullscreen = true;
        public float MasterVolume = 1;     // slider position 0..1

        public static GameSettings Current { get; private set; } = new();
        // the sound button / M key mutes on top of the master volume (RivetAudio)
        public static bool Muted;

        public GameSettings Copy() => (GameSettings)MemberwiseClone();

        public static GameSettings Load()
        {
            return new GameSettings
            {
                Width = PlayerPrefs.GetInt(WidthKey, 0),
                Height = PlayerPrefs.GetInt(HeightKey, 0),
                Fullscreen = PlayerPrefs.GetInt(FullscreenKey, 1) == 1,
                MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1)),
            };
        }

        public void Save()
        {
            PlayerPrefs.SetInt(WidthKey, Width);
            PlayerPrefs.SetInt(HeightKey, Height);
            PlayerPrefs.SetInt(FullscreenKey, Fullscreen ? 1 : 0);
            PlayerPrefs.SetFloat(VolumeKey, MasterVolume);
            PlayerPrefs.Save();
        }

        public static void DeleteSaved()
        {
            foreach (var k in new[] { WidthKey, HeightKey, FullscreenKey, VolumeKey }) PlayerPrefs.DeleteKey(k);
        }

        // Makes s the live settings, saves them and applies them.
        public static void Commit(GameSettings s)
        {
            Preview(s);
            Current.Save();
        }

        // Makes s the live settings and applies them without saving (the Options menu's "Keep these settings?" wait).
        public static void Preview(GameSettings s)
        {
            Current = s.Copy();
            Current.ApplyDisplay();
            ApplyVolume();
        }

        public bool SameDisplay(GameSettings o) => Width == o.Width && Height == o.Height && Fullscreen == o.Fullscreen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ApplySavedAtStartup()
        {
            Current = Load();
            Muted = PlayerPrefs.GetInt(RivetAudio.MuteKey, 0) == 1;
            Current.ApplyDisplay();
            ApplyVolume();
        }

        // ---------------- display ----------------
        public FullScreenMode Mode => Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;

        public void ApplyDisplay()
        {
            if (Application.isEditor) return;   // the Game view sets the editor's size
            if (Width <= 0 || Height <= 0) { if (Screen.fullScreenMode != Mode) Screen.fullScreenMode = Mode; return; }
            var (w, h) = PickResolution(Width, Height, Resolutions(), (Screen.width, Screen.height));
            Width = w; Height = h;   // a resolution the monitor no longer offers falls back (and the fallback is what's shown)
            Screen.SetResolution(w, h, Mode);
        }

        // The monitor's resolutions, one per width x height (Screen.resolutions repeats each size per refresh rate),
        // smallest first.
        public static List<(int w, int h)> Resolutions() => Dedupe(Screen.resolutions);

        public static List<(int w, int h)> Dedupe(IEnumerable<Resolution> all)
        {
            var list = new List<(int w, int h)>();
            foreach (var r in all) if (!list.Contains((r.width, r.height))) list.Add((r.width, r.height));
            list.Sort((a, b) => a.w != b.w ? a.w.CompareTo(b.w) : a.h.CompareTo(b.h));
            return list;
        }

        // The saved size if the monitor still offers it, else the size the game is running at if offered, else the
        // largest offered. With nothing offered (some drivers report none) the saved size stands.
        public static (int w, int h) PickResolution(int w, int h, List<(int w, int h)> available, (int w, int h) running)
        {
            if (available == null || available.Count == 0) return (w, h);
            if (available.Contains((w, h))) return (w, h);
            if (available.Contains(running)) return running;
            return available[available.Count - 1];
        }

        // ---------------- sound ----------------
        // The slider is perceptual: half way is a quarter of the amplitude (-12 dB), not -6 dB.
        public static float ListenerVolume(float slider, bool muted) => muted ? 0 : slider * slider;

        public static void ApplyVolume() => AudioListener.volume = ListenerVolume(Current.MasterVolume, Muted);
    }
}
