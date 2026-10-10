using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Rivet.Game
{
    // Challenge records (spec section 9), kept on this device: best time, a recording of the best run (the ghost),
    // and a top-ten board per challenge, all keyed by the challenge id. Saved as JSON in the persistent data folder.
    // The prototype's shared online board isn't available outside claude.ai, so this is its "Top ten on this device".
    public class ChallengeRecords
    {
        [Serializable] public class Entry { public string initials; public float time; }
        [Serializable] public class Ghost { public float t; public List<float> s = new(); } // x, y, angle*100, chain index at 30 Hz
        [Serializable]
        class Record
        {
            public string id; public float best = -1;
            public Ghost ghost;
            public List<Entry> board = new();
        }
        [Serializable] class Store { public string initials = "AAA"; public List<Record> records = new(); }

        public const int GhostHz = 30;
        const string FileName = "rivet-challenges-v1.json";

        readonly string path;
        Store store = new();

        public ChallengeRecords(string folder = null)
        {
            path = Path.Combine(folder ?? Application.persistentDataPath, FileName);
            try { if (File.Exists(path)) store = JsonUtility.FromJson<Store>(File.ReadAllText(path)) ?? new Store(); }
            catch (Exception e) { Debug.LogWarning($"RIVET: couldn't read challenge records ({e.Message}); starting fresh"); store = new Store(); }
        }

        void Save()
        {
            try { File.WriteAllText(path, JsonUtility.ToJson(store)); }
            catch (Exception e) { Debug.LogWarning($"RIVET: couldn't save challenge records: {e.Message}"); }
        }

        Record Get(string id)
        {
            var r = store.records.Find(x => x.id == id);
            if (r == null) { r = new Record { id = id }; store.records.Add(r); }
            return r;
        }

        public float? Best(string id) { var r = store.records.Find(x => x.id == id); return r != null && r.best >= 0 ? r.best : null; }
        public Ghost GhostFor(string id) { var r = store.records.Find(x => x.id == id); return r?.ghost != null && r.ghost.s.Count >= 8 ? r.ghost : null; }
        public IReadOnlyList<Entry> Board(string id) => Get(id).board;
        public string LastInitials => string.IsNullOrEmpty(store.initials) ? "AAA" : store.initials;

        // Records a finished run. Returns (newBest, previousBest). The ghost is saved on the first finish and
        // replaced by every new best; a best set before ghosts existed gets the next finished run.
        public (bool newBest, float? previous) Finish(string id, float time, List<float> ghostSamples)
        {
            var r = Get(id);
            float? prev = r.best >= 0 ? r.best : null;
            bool best = prev == null || time < prev.Value;
            if (best) r.best = time;
            if (ghostSamples != null && ghostSamples.Count > 0 && (best || r.ghost == null))
                r.ghost = new Ghost { t = time, s = new List<float>(ghostSamples) };
            Save();
            return (best, prev);
        }

        // Only a time that ranks in the current top ten earns the initials prompt.
        public bool Qualifies(string id, float time)
        {
            var b = Get(id).board;
            return b.Count < 10 || time < b[9].time;
        }

        public void AddToBoard(string id, string initials, float time)
        {
            store.initials = initials;
            var b = Get(id).board;
            b.Add(new Entry { initials = initials, time = time });
            b.Sort((x, y) => x.time.CompareTo(y.time));
            if (b.Count > 10) b.RemoveRange(10, b.Count - 10);
            Save();
        }
    }
}
