using Rivet.Sim;
using UnityEngine;

namespace Rivet.Game
{
    // The vertical orb meter on the wall beside a charging bay. Orbs drained from Rivet fill it from the bottom, one
    // notch at a time; when it's full the bay's energy wall drops. Mounted on the terrain's front face (z -0.8) just
    // above the bay's opening, with the cost number beside it.
    public class BayMeter : MonoBehaviour
    {
        const float X = 18, W = 12, Bottom = 14, Height = 92;   // px, relative to the bay's opening (x0) and ceiling (top)
        const float Z = -0.84f;                                    // just proud of the terrain's front face

        Cubby bay;
        Transform fill;
        Material fillMat, glowMat;
        float shown, flash;

        public static BayMeter Build(Transform parent, Cubby cb)
        {
            var go = new GameObject("Bay Meter");
            go.transform.SetParent(parent, false);
            var m = go.AddComponent<BayMeter>();
            m.bay = cb;
            m.Make();
            return m;
        }

        float Left => bay.x0 + X - W / 2;
        float BottomY => bay.top - Bottom;

        void Make()
        {
            // housing: a dark steel channel with a lip, and a glass-dark slot inside it
            var steel = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.2f, 0.21f, 0.23f) };
            steel.SetFloat("_Metallic", 0.3f); steel.SetFloat("_Smoothness", 0.12f);
            Box("Housing", Left - 3, BottomY + 3, W + 6, Height + 6, Z, 0.03f, steel);
            var slot = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(0.02f, 0.025f, 0.03f) };
            Box("Slot", Left, BottomY, W, Height, Z - 0.016f, 0.002f, slot);

            // the fill: unlit yellow so it reads in the dark, growing up from the bottom
            fillMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(1f, 0.8f, 0.2f) };
            fill = Box("Fill", Left + 1.5f, BottomY, W - 3, Height, Z - 0.02f, 0.002f, fillMat).transform;

            // notches: one per orb for small costs, one per five for big ones
            int cost = Mathf.Max(1, bay.cost), step = cost <= 20 ? 1 : 5;
            var notch = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(0.08f, 0.08f, 0.09f) };
            for (int k = step; k < cost; k += step)
                Box("Notch", Left, BottomY - Height * k / cost + 0.6f, W, 1.2f, Z - 0.024f, 0.001f, notch);

            // a soft glow behind the fill that brightens while orbs are flowing in
            glowMat = LevelEffects.Additive();
            var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(g.GetComponent<Collider>());
            g.name = "Meter Glow"; g.transform.SetParent(transform, false);
            g.transform.localPosition = RivetSpace.ToWorld(Left + W / 2, BottomY - Height / 2, Z - 0.03f);
            g.transform.localScale = new Vector3(W * 4 / 100f, (Height + 30) / 100f, 1);
            g.GetComponent<Renderer>().sharedMaterial = glowMat;
            Set(0, false);
        }

        GameObject Box(string name, float x, float yBottom, float w, float h, float z, float depth, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(go.GetComponent<Collider>());
            go.name = name; go.transform.SetParent(transform, false);
            go.transform.localPosition = RivetSpace.ToWorld(x + w / 2, yBottom - h / 2, z);
            go.transform.localScale = new Vector3(w / 100f, h / 100f, depth);
            var r = go.GetComponent<Renderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        // World point at the top of the fill for a given fraction (where incoming orbs aim).
        public Vector3 FillTop(float frac) =>
            transform.TransformPoint(RivetSpace.ToWorld(Left + W / 2, BottomY - Height * Mathf.Clamp01(frac), Z - 0.05f));

        public void Set(float frac, bool draining)
        {
            if (frac > shown + 0.001f) flash = 1;
            shown = Mathf.MoveTowards(shown, frac, Time.deltaTime * 4);   // eases up to each new notch
            flash = Mathf.Max(0, flash - Time.deltaTime * 4);
            float h = Mathf.Max(0.001f, Height * shown);
            fill.localPosition = RivetSpace.ToWorld(Left + W / 2, BottomY - h / 2, Z - 0.02f);
            fill.localScale = new Vector3((W - 3) / 100f, h / 100f, 0.002f);
            fill.gameObject.SetActive(shown > 0.002f);
            var c = Color.Lerp(new Color(1f, 0.78f, 0.2f), Color.white, flash * 0.6f);
            fillMat.color = c;
            float glow = (draining ? 0.35f : 0.1f) * (0.3f + shown) + flash * 0.2f;
            glowMat.SetColor("_BaseColor", new Color(1f, 0.8f, 0.25f, glow));
        }
    }
}
