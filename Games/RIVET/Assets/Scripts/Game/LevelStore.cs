using System;
using System.Collections.Generic;
using System.IO;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Game
{
    // Saved level edits (spec section 13): edits to built-in levels replace them in play, and custom levels are
    // kept in a list. Both are saved automatically as JSON documents in the persistent data folder.
    public class LevelStore
    {
        const string FileName = "rivet-levels-v1.json";
        readonly string path;
        readonly Dictionary<int, LevelDoc> edits = new();
        public readonly List<LevelDoc> Custom = new();

        public LevelStore(string folder = null)
        {
            path = Path.Combine(folder ?? Application.persistentDataPath, FileName);
            try
            {
                if (!File.Exists(path)) return;
                if (MiniJson.Parse(File.ReadAllText(path)) is not Dictionary<string, object> root) return;
                // before build v0.8.0 (no "layout"), slots 0-13 were the warehouse and city levels and 14 the Sandbox:
                // Deep Storage went in front of them as Levels 1-5, so old edits move up five slots. Layout 2 (builds
                // v0.8.0-v0.9.8) had five Deep Storage levels and the Sandbox in slot 19: since Deep Storage grew to
                // fifteen (layout 3) the warehouse and city edits move up ten more. Deep Storage slots are never saved.
                bool old = !root.ContainsKey("layout");
                int layout = old ? 1 : root["layout"] is double d ? (int)d : root["layout"] is long l ? (int)l : 4;
                if (root.TryGetValue("edits", out var e) && e is Dictionary<string, object> ed)
                    foreach (var kv in ed)
                        if (int.TryParse(kv.Key, out int i) && kv.Value is Dictionary<string, object> doc)
                        {
                            if (layout == 1) i = i == 14 ? Layout3Sandbox : i + Levels.WarehouseStart;
                            else if (layout == 2) i = i == 19 ? Layout3Sandbox : i >= 5 ? i + 10 : -1;
                            // layout 3 had 29 levels (the Burning Blocks at 28, the Sandbox at 29); layout 4 has 41 (Burning Blocks 35, Sandbox 41)
                            if (layout <= 3) i = i == Layout3Sandbox ? SandboxSlot : i == SaveSlots.OldBurningBlocks ? Rivet.Sim.Levels.BurningBlocksLevel : i;
                            if (i >= 0 && i <= SandboxSlot) edits[i] = LevelDoc.FromObject(doc);
                        }
                if (root.TryGetValue("custom", out var c) && c is List<object> cl)
                    foreach (var doc in cl) if (doc is Dictionary<string, object> dd) Custom.Add(LevelDoc.FromObject(dd));
            }
            catch (Exception ex) { Debug.LogWarning($"RIVET: couldn't read saved levels ({ex.Message})"); }
        }

        public void Save()
        {
            try
            {
                // documents are written as JSON text and spliced in, so the file is one readable JSON object
                var sb = new System.Text.StringBuilder("{\"layout\":4,\"edits\":{");
                bool first = true;
                foreach (var kv in edits) { if (!first) sb.Append(','); first = false; sb.Append('"').Append(kv.Key).Append("\":").Append(kv.Value.ToJson()); }
                sb.Append("},\"custom\":[");
                for (int i = 0; i < Custom.Count; i++) { if (i > 0) sb.Append(','); sb.Append(Custom[i].ToJson()); }
                sb.Append("]}");
                File.WriteAllText(path, sb.ToString());
            }
            catch (Exception ex) { Debug.LogWarning($"RIVET: couldn't save levels: {ex.Message}"); }
        }

        // Built-in slots 0-28 are the story levels (Levels.Get); the slot after them is the Sandbox.
        public static int SandboxSlot => Levels.Count;
        const int Layout3Sandbox = 29;
        public static LevelDef Original(int i) => i == SandboxSlot ? Sandbox.Level() : Levels.Get(i);

        public bool IsEdited(int i) => edits.ContainsKey(i);

        // The level to play for built-in slot i: the saved edit if there is one, otherwise the original.
        public LevelDef LevelFor(int i) => edits.TryGetValue(i, out var d) ? d.ToLevel() : Original(i);

        // A working copy of a built-in level's document (the edit if there is one).
        public LevelDoc DocFor(int i) => edits.TryGetValue(i, out var d) ? d.Clone() : LevelDoc.FromLevel(Original(i));

        public void SetEdit(int i, LevelDoc d) { edits[i] = d.Clone(); Save(); }
        public void ResetEdit(int i) { if (edits.Remove(i)) Save(); }
        public void SetCustom(int k, LevelDoc d) { Custom[k] = d.Clone(); Save(); }
        public int AddCustom(LevelDoc d) { Custom.Add(d.Clone()); Save(); return Custom.Count - 1; }
        public void DeleteCustom(int k) { Custom.RemoveAt(k); Save(); }
    }
}
