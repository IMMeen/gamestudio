using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Game
{
    // A game's progress and the three save slots (Matt, 2026-11-04: a new game starts from a clean save state, and the
    // Options menu has three slots to come back to an in-progress game later).
    // The game in progress lives in a handful of PlayerPrefs keys: the story level being played and the wallet it began
    // with, the wallet, the power cards already shown, whether RIVET has seen the Watcher's eye, and whether the rooftop
    // scene has played (it unlocks a title button). A slot is a snapshot of all of them, kept as JSON in its own key.
    // Settings (display, volume, mute), saved editor levels and Challenge records are not progress: nothing here touches them.
    public static class SaveSlots
    {
        public const int Count = 3;
        // Level numbering: layout 4 (2026-11-10) has 41 levels with the Burning Blocks at index 35. Before it (29 levels) the Burning Blocks
        // was index 28, which is now The Storefronts, so progress saved without this key moves from 28 to 35. Slots record their own layout.
        public const string LayoutKey = "rivet-levels-layout-v1";
        public const int Layout = 4, OldBurningBlocks = 28;
        public static int Migrated(int level, int layout) => layout < Layout && level == OldBurningBlocks ? Rivet.Sim.Levels.BurningBlocksLevel : level;
        public const string ProgressKey = "rivet-progress-level-v1", ProgressWalletKey = "rivet-progress-wallet-v1", ProgressHealthKey = "rivet-progress-health-v1", ProgressHexKey = "rivet-progress-hexmax-v1", SlotKey = "rivet-slot-v1-";

        public interface IStore
        {
            string GetString(string k, string d); void SetString(string k, string v);
            int GetInt(string k, int d); void SetInt(string k, int v);
            void Delete(string k); void Save();
        }

        sealed class Prefs : IStore
        {
            public string GetString(string k, string d) => PlayerPrefs.GetString(k, d);
            public void SetString(string k, string v) => PlayerPrefs.SetString(k, v);
            public int GetInt(string k, int d) => PlayerPrefs.GetInt(k, d);
            public void SetInt(string k, int v) => PlayerPrefs.SetInt(k, v);
            public void Delete(string k) => PlayerPrefs.DeleteKey(k);
            public void Save() => PlayerPrefs.Save();
        }

        // tests swap in a dictionary so they never touch the real save
        public sealed class MemoryStore : IStore
        {
            public readonly Dictionary<string, object> data = new();
            public string GetString(string k, string d) => data.TryGetValue(k, out var v) ? (string)v : d;
            public void SetString(string k, string v) => data[k] = v;
            public int GetInt(string k, int d) => data.TryGetValue(k, out var v) ? (int)v : d;
            public void SetInt(string k, int v) => data[k] = v;
            public void Delete(string k) => data.Remove(k);
            public void Save() { }
        }

        public static IStore Store = new Prefs();

        [Serializable]
        public class Slot
        {
            public int level = -1;        // the story level to resume (0-based); -1 = no game
            public int layout;            // the level numbering it was saved under (0 = before layout 4)
            public int wallet;            // the orbs he had as that level began
            public float health = -1;     // and his hexagons (carried from level to level since v0.10.3; -1 = full)
            public float hexMax = -1;     // how many he has (the fourth comes from Level 12's free bay; -1 = the level's)
            public string seen = "";      // the power cards already shown (PowerTutorial's comma list)
            public int eyeSeen, rooftop;  // RIVET has seen the Watcher's eye (Level 1's monitor); the rooftop scene has played
            public string savedAt = "";   // local time, "yyyy-MM-dd HH:mm"
        }

        // the game in progress
        public static Slot Current() => new Slot
        {
            level = Migrated(Store.GetInt(ProgressKey, -1), Store.GetInt(LayoutKey, 0)), layout = Layout,
            wallet = Store.GetInt(ProgressWalletKey, 0),
            health = Store.GetInt(ProgressHealthKey, -100) / 100f,
            hexMax = Store.GetInt(ProgressHexKey, -1),
            seen = Store.GetString(PowerTutorial.PrefsKey, ""),
            eyeSeen = Store.GetInt(RivetGame.EyeSeenKey, 0),
            rooftop = Store.GetInt(RivetGame.RooftopKey, 0),
        };

        public static bool InProgress => Store.GetInt(ProgressKey, -1) >= 0;

        // a story level begins: it's where the game would be resumed, with the wallet it began with
        public static void SetProgress(int level, int wallet, float health = -1, float hexMax = -1)
        {
            Store.SetInt(ProgressHexKey, hexMax > 0 ? Mathf.RoundToInt(hexMax) : -1);
            Store.SetInt(ProgressKey, level); Store.SetInt(ProgressWalletKey, wallet); Store.SetInt(LayoutKey, Layout);
            Store.SetInt(ProgressHealthKey, health > 0 ? Mathf.RoundToInt(health * 100) : -100); Store.Save();
        }

        // "Start the game": everything a previous game left behind is wiped (the slots stay as they were)
        public static void WipeCurrent()
        {
            foreach (var k in new[] { ProgressKey, ProgressWalletKey, ProgressHealthKey, ProgressHexKey, RivetGame.WalletKey, PowerTutorial.PrefsKey, RivetGame.EyeSeenKey, RivetGame.RooftopKey, LayoutKey })
                Store.Delete(k);
            Store.Save();
        }

        // loading a slot makes it the game in progress
        public static void Restore(Slot s)
        {
            WipeCurrent();
            Store.SetInt(ProgressKey, Migrated(s.level, s.layout)); Store.SetInt(ProgressWalletKey, s.wallet); Store.SetInt(LayoutKey, Layout);
            Store.SetInt(ProgressHealthKey, s.health > 0 ? Mathf.RoundToInt(s.health * 100) : -100);
            Store.SetInt(ProgressHexKey, s.hexMax > 0 ? Mathf.RoundToInt(s.hexMax) : -1);
            Store.SetInt(RivetGame.WalletKey, s.wallet);
            if (!string.IsNullOrEmpty(s.seen)) Store.SetString(PowerTutorial.PrefsKey, s.seen);
            if (s.eyeSeen != 0) Store.SetInt(RivetGame.EyeSeenKey, 1);
            if (s.rooftop != 0) Store.SetInt(RivetGame.RooftopKey, 1);
            Store.Save();
        }

        public static Slot Get(int n)
        {
            var json = Store.GetString(SlotKey + n, "");
            if (string.IsNullOrEmpty(json)) return null;
            try { var s = JsonUtility.FromJson<Slot>(json); if (s != null) { s.level = Migrated(s.level, s.layout); s.layout = Layout; } return s != null && s.level >= 0 ? s : null; }
            catch (Exception) { return null; }
        }

        // the game in progress into slot n (nothing to save before a story level has begun)
        public static bool SaveTo(int n, DateTime now)
        {
            var s = Current();
            if (s.level < 0) return false;
            s.savedAt = now.ToString("yyyy-MM-dd HH:mm");
            Store.SetString(SlotKey + n, JsonUtility.ToJson(s)); Store.Save();
            return true;
        }

        public static string Describe(int n, Func<int, string> levelName)
        {
            var s = Get(n);
            if (s == null) return "Empty";
            string when = DateTime.TryParse(s.savedAt, out var d) ? d.ToString("d MMM HH:mm") : s.savedAt;
            return $"Level {s.level + 1}  {levelName(s.level).Replace("The ", "")}  ·  {s.wallet} orbs  ·  {when}";
        }
    }
}
