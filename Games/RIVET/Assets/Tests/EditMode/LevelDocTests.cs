using System.IO;
using NUnit.Framework;
using Rivet.Game;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Tests
{
    public class LevelDocTests
    {
        const float Dt = RivetSim.STEP;

        [Test]
        public void EveryLevel_SurvivesDocumentAndJsonRoundTrips()
        {
            for (int i = 0; i < Levels.Count; i++)
            {
                var a = Levels.Get(i);
                var b = LevelDoc.FromJson(LevelDoc.FromLevel(a).ToJson()).ToLevel();
                var sa = new RivetSim(a, 0); var sb = new RivetSim(b, 0);
                // the Watcher's blast doors move, so they aren't static segments (the document has no Watcher: they come back as crates)
                Assert.AreEqual(sa.segs.Count + (sa.leftGate != null ? 8 : 0), sb.segs.Count, $"Level {i + 1} collision geometry");
                Assert.AreEqual(a.cells.Count, b.cells.Count); Assert.AreEqual(a.chains.Count, b.chains.Count);
                Assert.AreEqual(a.lifts.Count, b.lifts.Count); Assert.AreEqual(a.catwalks.Count, b.catwalks.Count);
                Assert.AreEqual(a.exit, b.exit); Assert.AreEqual(a.requires, b.requires);
                Assert.AreEqual(a.noJump, b.noJump); Assert.AreEqual(a.vertical, b.vertical);
                Assert.AreEqual(a.cubby?.cost, b.cubby?.cost);
                // same simulation: 4 seconds of holding right end in the same place. Deep Storage levels are built in code
                // (the document carries no sentries or hatches, and the editor locks them), so only their geometry is compared.
                if (Levels.IsDeepStorage(i)) continue;
                for (int k = 0; k < 4 / Dt; k++) { sa.Step(Dt, new SimInput { move = 1 }); sb.Step(Dt, new SimInput { move = 1 }); }
                Assert.That(sb.x, Is.EqualTo(sa.x).Within(0.01f), $"Level {i + 1} plays the same after the round trip");
            }
        }

        [Test]
        public void PrototypeExport_Imports()
        {
            // a document as the browser editor's Export writes it (nulls, nested point arrays, ints)
            const string json = "{\"v\":2,\"name\":\"Mine\",\"xMax\":3000,\"vertical\":false,\"roof\":30,\"camMin\":null,\"backdrop\":\"warehouse\",\"requires\":\"\",\"noJump\":false," +
                "\"powers\":{\"jump\":true,\"magnet\":true,\"double\":false},\"polys\":[{\"pts\":[[0,1100],[0,460],[500,460],[500,1100]]}]," +
                "\"ground\":[{\"x\":600,\"y\":460,\"w\":2400,\"h\":640}],\"ramps\":[],\"crates\":[],\"pits\":[],\"toxic\":[{\"x0\":500,\"x1\":600,\"y\":545}]," +
                "\"catwalks\":[],\"elevators\":[],\"chains\":[{\"x\":550,\"len\":250,\"ay\":70}],\"cells\":[{\"x\":550,\"y\":300}],\"barrels\":[],\"lamps\":[]," +
                "\"signs\":[{\"x\":100,\"y\":300,\"text\":\"HI \\u2192\",\"after\":false,\"padText\":\"\"}],\"skylights\":[{\"x\":180,\"b\":true}]," +
                "\"checkpoints\":[{\"x\":60,\"y\":460}],\"exit\":{\"x\":2700,\"y\":460},\"cubby\":null}";
            var d = LevelDoc.FromJson(json);
            Assert.AreEqual("Mine", d.name);
            Assert.IsNull(d.camMin);
            Assert.IsTrue(d.powers.magnet);
            Assert.AreEqual(4, d.polys[0].pts.Count);
            Assert.AreEqual("HI \u2192", d.signs[0].text);
            var L = d.ToLevel();
            Assert.IsTrue(L.fixedPowers && L.powerMagnet && !L.powerDouble);
            Assert.AreEqual(2, L.polys.Count, "shaped terrain plus one ground block");
            Assert.AreEqual(-40, L.camMin);
            Assert.AreEqual(json.Length > 0, LevelDoc.FromJson(d.ToJson()).ToJson() == d.ToJson(), "writes stably");
        }

        [Test]
        public void NewLevel_IsPlayable_AndPitsCutTheGround()
        {
            var d = LevelDoc.NewLevel("Test", false, 3000, "warehouse", new LevelDoc.Powers { jump = true });
            Assert.IsTrue(d.CutGround(1000, 1140, 460), "a pit cuts the floor block");
            Assert.AreEqual(4, d.ground.Count, "the floor splits in two around the gap");
            var sim = new RivetSim(d.ToLevel(), 0);
            for (int k = 0; k < 6 / Dt && sim.deaths == 0; k++) sim.Step(Dt, new SimInput { move = 1 });
            Assert.AreEqual(1, sim.deaths, "rolling right falls into the new pit");
        }

        [Test]
        public void Store_SavesEditsAndCustomLevels()
        {
            string dir = Path.Combine(Path.GetTempPath(), "rivet-test-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var s = new LevelStore(dir);
                var doc = s.DocFor(0); doc.cells.Add(new LevelDoc.Pt { x = 300, y = 400 });
                s.SetEdit(0, doc);
                s.AddCustom(LevelDoc.NewLevel("Custom A", true, 2000, "tower", new LevelDoc.Powers { jump = true, @double = true }));
                var t = new LevelStore(dir);
                Assert.IsTrue(t.IsEdited(0));
                Assert.AreEqual(Levels.Get(0).cells.Count + 1, t.LevelFor(0).cells.Count, "the edit replaces Level 1 in play");
                Assert.AreEqual(1, t.Custom.Count);
                Assert.IsTrue(t.Custom[0].vertical);
                t.ResetEdit(0);
                Assert.AreEqual(Levels.Get(0).cells.Count, new LevelStore(dir).LevelFor(0).cells.Count);
            }
            finally { Directory.Delete(dir, true); }
        }

        // A layout 3 file (builds up to this one: 29 levels) keeps its Burning Blocks edit at index 28 and the Sandbox at 29; with 41 levels
        // they move to 35 and 41, and the Storefronts (28) is not edited.
        [Test]
        public void Store_MovesLayout3EditsToTheFortyOneLevelNumbering()
        {
            string dir = Path.Combine(Path.GetTempPath(), "rivet-test-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var blocks = LevelDoc.FromLevel(Levels.Get(Levels.BurningBlocksLevel)).ToJson();
                var sandbox = LevelDoc.FromLevel(Sandbox.Level()).ToJson();
                File.WriteAllText(Path.Combine(dir, "rivet-levels-v1.json"), "{\"layout\":3,\"edits\":{\"28\":" + blocks + ",\"29\":" + sandbox + "},\"custom\":[]}");
                var s = new LevelStore(dir);
                Assert.IsFalse(s.IsEdited(28), "28 is the Storefronts now");
                Assert.IsTrue(s.IsEdited(Levels.BurningBlocksLevel));
                Assert.IsTrue(s.IsEdited(LevelStore.SandboxSlot));
                Assert.IsFalse(s.IsEdited(29), "29 is the Bus Depot now");
                s.Save();
                var again = new LevelStore(dir);
                Assert.IsTrue(again.IsEdited(Levels.BurningBlocksLevel) && again.IsEdited(LevelStore.SandboxSlot) && !again.IsEdited(28), "saved as layout 4, it isn't moved again");
            }
            finally { Directory.Delete(dir, true); }
        }

        // A file saved by builds v0.8.0-v0.9.8 ("layout":2) had five Deep Storage levels and the Sandbox in slot 19: with
        // fifteen Deep Storage levels its warehouse and city edits move up ten slots.
        [Test]
        public void Store_MovesLayout2EditsUpPastTheTenNewDeepStorageLevels()
        {
            string dir = Path.Combine(Path.GetTempPath(), "rivet-test-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var floor = LevelDoc.FromLevel(Levels.Get(Levels.WarehouseStart)).ToJson();
                var sandbox = LevelDoc.FromLevel(Sandbox.Level()).ToJson();
                File.WriteAllText(Path.Combine(dir, "rivet-levels-v1.json"), "{\"layout\":2,\"edits\":{\"5\":" + floor + ",\"19\":" + sandbox + "},\"custom\":[]}");
                var s = new LevelStore(dir);
                Assert.IsFalse(s.IsEdited(5), "slot 5 is Deep Storage now");
                Assert.IsTrue(s.IsEdited(Levels.WarehouseStart), "the Loading Floor edit, now Level 16");
                Assert.IsTrue(s.IsEdited(LevelStore.SandboxSlot));
                s.Save();
                var again = new LevelStore(dir);
                Assert.IsTrue(again.IsEdited(Levels.WarehouseStart), "saved as layout 3, it isn't moved again");
                Assert.IsTrue(again.IsEdited(LevelStore.SandboxSlot));
            }
            finally { Directory.Delete(dir, true); }
        }

        // A file saved before build v0.8.0 (no "layout") numbered the warehouse from 0 and the Sandbox 14: Deep Storage
        // went in front, so its edits move up five slots.
        [Test]
        public void Store_MovesOldEditsUpPastDeepStorage()
        {
            string dir = Path.Combine(Path.GetTempPath(), "rivet-test-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var floor = LevelDoc.FromLevel(Levels.Get(Levels.WarehouseStart)).ToJson();
                var sandbox = LevelDoc.FromLevel(Sandbox.Level()).ToJson();
                File.WriteAllText(Path.Combine(dir, "rivet-levels-v1.json"), "{\"edits\":{\"0\":" + floor + ",\"14\":" + sandbox + "},\"custom\":[]}");
                var s = new LevelStore(dir);
                Assert.IsFalse(s.IsEdited(0), "Level 1 is Deep Storage now");
                Assert.IsTrue(s.IsEdited(Levels.WarehouseStart), "the old Level 1 edit is the Loading Floor's, Level 6");
                Assert.IsTrue(s.IsEdited(LevelStore.SandboxSlot));
                s.Save();
                var again = new LevelStore(dir);
                Assert.IsTrue(again.IsEdited(Levels.WarehouseStart), "saved in the new layout, it isn't moved again");
                Assert.IsFalse(again.IsEdited(Levels.WarehouseStart + 5));
            }
            finally { Directory.Delete(dir, true); }
        }
    }
}
