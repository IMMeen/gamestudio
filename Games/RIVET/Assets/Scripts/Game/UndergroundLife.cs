using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace Rivet.Game
{
    // The Underground's distant life (Phase 2 test on Level 32, Matt 2026-11-09): small dark Corrupted Robots patrolling the
    // distant platforms painted on the far wall layer: packs of Scampers, a Flinger, a Heavy Loader. They are the real models
    // and their own walking clips, drawn as flat near-black silhouettes (unlit, so the green tubes need not reach them) with
    // their glowing eyes kept, at about half size and on the far layer's depth, so the green haze in front dims them further. Purely
    // decoration: no collision, no sim. Only the groups near the camera are switched on, so it stays cheap.
    public class UndergroundLife : MonoBehaviour
    {
        const float Show = 22f, Size = 0.85f;   // world units either side of the camera; apparent size next to the real robot
        static readonly Color Body = new(0.004f, 0.01f, 0.009f);

        class Actor
        {
            public Transform root; public float a, b, speed, lx, f, cd; public int dir; public float y, z, scale; public bool mirrorFlip;
            public PlayableGraph graph;
        }
        class Group { public Transform root; public float x; public List<Actor> actors = new(); }
        readonly List<Group> groups = new();
        Camera cam; Material silhouette; float size = Size, f = 0.3f;

        public static void Spawn(Transform backdropRoot, float factor, float camDist, List<Vector4> platforms, float size = 0.85f)
        {
            var go = new GameObject("Underground Life");
            go.transform.SetParent(backdropRoot, false);
            var u = go.AddComponent<UndergroundLife>();
            u.size = size; u.Build(factor, camDist, platforms);
        }

        void Build(float factor, float camDist, List<Vector4> platforms)
        {
            cam = Camera.main;
            silhouette = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Body };
            var sc = Resources.Load<ScamperArt>(ScamperArt.ResourcePath);
            var lo = Resources.Load<LoaderArt>(LoaderArt.ResourcePath);
            var fl = Resources.Load<FlingerArt>(FlingerArt.ResourcePath);
            float k = 1f / factor; this.f = factor;
            int n = 0;
            foreach (var p in platforms)
            {
                var g = new Group { root = new GameObject("Patrol Group").transform };
                g.root.SetParent(transform, false);
                var basePos = Backdrop.LayerWorld(factor, camDist, (p.x + p.y) / 2, p.z);
                g.x = basePos.x;
                int kind = n++ % 3;   // Scampers, a Loader, a Flinger, in turn
                if (kind == 0 && sc && sc.Complete)
                {
                    int count = 3;
                    for (int i = 0; i < count; i++)
                        g.actors.Add(Add(g, sc.model, sc.run, factor, camDist, p.x + 15 + i * 26, p.y - 15, p.z, 16 + i * 4, size * 0.9f, i % 2 == 0 ? 1 : -1, false));
                }
                else if (kind == 1 && lo && lo.Complete)
                    g.actors.Add(Add(g, lo.model, lo.wander, factor, camDist, p.x + 50, p.y - 10, p.z, 9, size, 1, false));
                else if (fl && fl.Complete)
                    g.actors.Add(Add(g, fl.model, fl.roll, factor, camDist, p.x + 40, p.y - 20, p.z, 12, size, -1, true));
                g.root.gameObject.SetActive(false);
                groups.Add(g);
            }
        }

        Actor Add(Group g, GameObject model, AnimationClip clip, float factor, float camDist, float a, float b, float y, float speed, float scale, int dir, bool flinger)
        {
            var act = new Actor { a = a, b = b, speed = speed, dir = dir, y = y, scale = scale * (1f / factor), mirrorFlip = flinger, lx = a, f = factor, cd = camDist };
            var inst = Instantiate(model, g.root, false);
            inst.name = model.name + " (far)";
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
                var mats = r.sharedMaterials; var next = new Material[mats.Length];
                for (int i = 0; i < mats.Length; i++)
                {
                    bool eye = mats[i] && (mats[i].name.Contains("Sensor") || mats[i].name.Contains("Spark"));
                    if (eye) { var m = new Material(mats[i]); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(1f, 0.4f, 0.15f) * 4f); m.SetColor("_BaseColor", new Color(1f, 0.35f, 0.15f)); next[i] = m; }
                    else next[i] = silhouette;
                }
                r.sharedMaterials = next;
            }
            var anim = inst.GetComponentInChildren<Animator>(); if (!anim) anim = inst.AddComponent<Animator>();
            anim.applyRootMotion = false;
            AnimationPlayableUtilities.PlayClip(anim, clip, out act.graph);
            act.root = inst.transform;
            act.z = Backdrop.LayerWorld(factor, camDist, a, y).z;
            act.root.localScale = Vector3.one * act.scale;
            act.root.position = Backdrop.LayerWorld(factor, camDist, a, y);
            return act;
        }

        void LateUpdate()
        {
            if (!cam) cam = Camera.main;
            if (!cam) return;
            float cx = cam.transform.position.x;
            foreach (var g in groups)
            {
                bool on = Mathf.Abs(g.x - cx) < Show * (1f / f) * 0.3f + 12f;
                if (g.root.gameObject.activeSelf != on) g.root.gameObject.SetActive(on);
                if (!on) continue;
                foreach (var act in g.actors)
                {
                    act.lx += act.dir * act.speed * Time.deltaTime;
                    if (act.lx > act.b) { act.lx = act.b; act.dir = -1; }
                    if (act.lx < act.a) { act.lx = act.a; act.dir = 1; }
                    act.root.position = Backdrop.LayerWorld(act.f, act.cd, act.lx, act.y);
                    // face the way it walks (profile, a little towards the camera); the Flinger's arm stays on the camera side, mirrored for the left
                    if (act.mirrorFlip) { act.root.rotation = Quaternion.Euler(0, -75, 0); var s = act.root.localScale; act.root.localScale = new Vector3(Mathf.Abs(s.x) * act.dir, s.y, s.z); }
                    else act.root.rotation = Quaternion.Euler(0, -75 * act.dir, 0);
                }
            }
        }

        void OnDestroy()
        {
            foreach (var g in groups) foreach (var a in g.actors) if (a.graph.IsValid()) a.graph.Destroy();
            if (silhouette) Destroy(silhouette);
        }
    }
}
