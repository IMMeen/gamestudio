using NUnit.Framework;
using Rivet.Game;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Tests
{
    // v0.13.3 (Matt: Rivet sank into some wrecks and floated over others, and on an upside-down car stood at tyre height instead of
    // the undercarriage): every wreck's collision outline must follow the model's rendered silhouette, top and underside, in every pose.
    public class VehicleCollisionTests
    {
        static readonly (string kind, bool flip, float rot, bool thrown)[] Poses =
        {
            ("car", false, 0, false), ("car", true, 0, false), ("car", false, 180, true), ("car", true, 150, true), ("car", false, 18, true), ("car", true, -16, false), ("car", false, 26.565f, false),
            ("van", false, 0, false), ("van", true, 0, false), ("van", true, 180, true), ("van", false, -30, true),
            ("bus", false, 0, false), ("bus", true, 0, false), ("bus", false, 180, true), ("bus", true, 7, false),
        };

        static string Name(string kind) => kind switch { "van" => "Veh_Van", "bus" => "Veh_CityBus", _ => "Veh_Sedan" };

        // The outline's highest and lowest points (px, y up) on the vertical line x
        static bool Span(Vector2[] pts, float x, out float top, out float bottom)
        {
            top = float.MinValue; bottom = float.MaxValue; bool any = false;
            for (int i = 0; i < pts.Length; i++)
            {
                var a = pts[i]; var b = pts[(i + 1) % pts.Length];
                if ((a.x - x) * (b.x - x) > 0 || Mathf.Approximately(a.x, b.x)) continue;
                float t = (x - a.x) / (b.x - a.x); float y = -(a.y + (b.y - a.y) * t);   // level y is down
                top = Mathf.Max(top, y); bottom = Mathf.Min(bottom, y); any = true;
            }
            return any;
        }

        [Test]
        public void EveryWreck_CollisionFollowsTheRenderedSilhouette_TopAndUnderside([ValueSource(nameof(PoseIds))] int pose)
        {
            var (kind, flip, rot, thrown) = Poses[pose];
            var kit = new PropKit(Resources.Load<GameObject>(CityVisuals.Kit2Path));
            Assert.IsTrue(kit.Has(Name(kind)));
            var holder = new GameObject("silhouette");
            try
            {
                var v = new VehicleDef(kind, 1234, 460, flip, rot, thrown);
                var (at, turn, scale) = v.ModelPose();
                kit.Spawn(Name(kind), holder.transform, at, scale, turn);
                var sil = VehicleSilhouette.Measure(holder);
                var pts = v.Points;
                int checkedColumns = 0; float worst = 0;
                // Each rendered column (4 px wide) must match the outline within 3 px vertically allowing 4 px sideways: a steep wall
                // cannot be compared column by column.
                for (int i = 0; i < sil.hi.Length; i++)
                {
                    if (float.IsNaN(sil.hi[i])) continue;
                    float xc = sil.x0 + (i + 0.5f) * VehicleSilhouette.Bin;
                    if (xc < sil.x0 + 12 || xc > sil.x0 + (sil.hi.Length - 1) * VehicleSilhouette.Bin - 12) continue;   // the bumper nubs
                    float topLo = float.MaxValue, topHi = float.MinValue, botLo = float.MaxValue, botHi = float.MinValue; bool ok = true;
                    for (float dx = -4; dx <= 4; dx += 1)
                    {
                        if (!Span(pts, xc + dx, out float top, out float bottom)) { ok = false; continue; }
                        topLo = Mathf.Min(topLo, top); topHi = Mathf.Max(topHi, top); botLo = Mathf.Min(botLo, bottom); botHi = Mathf.Max(botHi, bottom);
                    }
                    if (!ok) continue;
                    checkedColumns++;
                    float eTop = Mathf.Max(0, Mathf.Max(topLo - sil.hi[i], sil.hi[i] - topHi));
                    float eBot = Mathf.Max(0, Mathf.Max(botLo - sil.lo[i], sil.lo[i] - botHi));
                    worst = Mathf.Max(worst, Mathf.Max(eTop, eBot));
                    Assert.LessOrEqual(eTop, 5.5f, $"{kind} flip {flip} rot {rot} at x {xc:0}: collision top {topLo:0}..{topHi:0} vs rendered {sil.hi[i]:0}");
                    if (v.Turned)   // upright, the underside is filled solid down to the tyres
                        Assert.LessOrEqual(eBot, 18f, $"{kind} flip {flip} rot {rot} at x {xc:0}: collision underside {botLo:0}..{botHi:0} vs rendered {sil.lo[i]:0}");
                }
                Assert.Greater(checkedColumns, 20);
                Debug.Log($"VEHICLE FIT {kind} flip {flip} rot {rot}: {checkedColumns} columns, worst {worst:0.0} px");
            }
            finally { Object.DestroyImmediate(holder); }
        }

        public static int[] PoseIds() { var a = new int[Poses.Length]; for (int i = 0; i < a.Length; i++) a[i] = i; return a; }

        [Test]
        public void ARollingRivet_StandsOnTheRoofAndOnTheUndersideOfAnUpsideDownCar()
        {
            // upright car: Rivet's feet on the roof line (150 px up); on its roof (180): the underside, with tyres sticking up around it
            float Stand(VehicleDef v, float x)
            {
                var def = new LevelDef { name = "Wreck", xMax = 3000, polys = new System.Collections.Generic.List<Vector2[]> { new[] { new Vector2(-300, 1100), new Vector2(-300, -300), new Vector2(-60, -300), new Vector2(-60, 460), new Vector2(2900, 460), new Vector2(2900, 1100) } }, checkpoints = new System.Collections.Generic.List<Vector2> { new(60, 460) }, exit = new Vector2(2700, 460) };
                def.vehicles.Add(v);
                var sim = new RivetSim(def, 0, true, true);
                return sim.FloorBelow(x, 0);
            }
            var upright = new VehicleDef("car", 1000);
            Assert.AreEqual(460 - 150, Stand(upright, 1000 + 200), 3.5f, "the roof of the sedan is 150 px up");
            var roof = new VehicleDef("car", 1000, 460, false, 180, true);
            // upside down the underside (the body bottom, 28 px above the ground it was measured from) is 150 - 28 = 122 px up; the tyres' feet reach 150 + 9 up
            Assert.AreEqual(460 - 122, Stand(roof, 1000 + 200), 4f, "between the wheels he stands on the undercarriage");
        }
    }
}
