using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Game
{
    // Keeps the level's surfaces matte (Matt's review of v0.2.7): lights should wash diffusely across floors, walls,
    // crates, catwalks and props, not leave sharp mirror-like highlights of every lamp, orb and beacon. Every lit
    // material in the level (except on Rivet himself, whose steel is meant to shine) gets a matte copy: smoothness
    // capped low, so any highlight spreads wide and faint, and metalness capped, so metal is mostly diffuse-lit instead
    // of reflecting. Emission, textures and colours are untouched.
    public static class SurfaceMatte
    {
        public const float MaxSmoothness = 0.12f, MaxMetallic = 0.3f;

        static readonly Dictionary<Material, Material> matte = new();

        public static void Apply(Transform levelRoot, Transform exclude)
        {
            foreach (var r in levelRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (exclude && r.transform.IsChildOf(exclude)) continue;
                if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = Matte(mats[i]);
                    if (m != mats[i]) { mats[i] = m; changed = true; }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        static Material Matte(Material m)
        {
            if (!m || !m.shader || m.shader.name != "Universal Render Pipeline/Lit") return m;
            // (a cached copy can have been destroyed with the previous level, so check it's still alive)
            if (matte.TryGetValue(m, out var done) && done) return done;
            if (m.name.EndsWith(" (matte)")) return m;   // already a matte copy
            if (matte.Count > 512) Prune();
            bool shiny = m.HasProperty("_Smoothness") && m.GetFloat("_Smoothness") > MaxSmoothness
                      || m.HasProperty("_Metallic") && m.GetFloat("_Metallic") > MaxMetallic;
            if (!shiny) { matte[m] = m; return m; }
            var c = new Material(m) { name = m.name + " (matte)" };
            if (c.HasProperty("_Smoothness")) c.SetFloat("_Smoothness", Mathf.Min(c.GetFloat("_Smoothness"), MaxSmoothness));
            if (c.HasProperty("_Metallic")) c.SetFloat("_Metallic", Mathf.Min(c.GetFloat("_Metallic"), MaxMetallic));
            matte[m] = c;
            return c;
        }

        // drop entries whose materials went away with earlier levels
        static void Prune()
        {
            var dead = new List<Material>();
            foreach (var kv in matte) if (!kv.Key || !kv.Value) dead.Add(kv.Key);
            foreach (var k in dead) matte.Remove(k);
        }
    }
}
