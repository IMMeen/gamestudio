using System.Collections.Generic;
using Rivet.Sim;
using TMPro;
using UnityEngine;

namespace Rivet.Game
{
    // Level signs (spec section 10, "Signs"): stencilled TextMeshPro SDF text painted on a dark steel plate with a
    // hazard-stripe top edge and bolted corners, so each sign reads as a warning panel in the room rather than a
    // floating label. Lines that sit under each other (a sign written as two Sign entries) share one plate; every line
    // keeps its level position, so layouts are unchanged. As in the prototype, a sign's text starts at its x (left
    // aligned, vertically centred on y). Text is sized for a cap height of at least 28 px at 1280x720.
    public static class SignPlates
    {
        public const float SignZ = 0.75f;            // depth of the text (behind the play plane, in front of the backdrop)
        // 28 px of a 720 px screen = 21 game px at the play plane; at SignZ the perspective shrinks it by about 7%,
        // so 0.226 units lands on 28 px. The stencil face is wide, so signs are condensed to 90% width: the levels were
        // laid out for the prototype's smaller 22 px text, and this keeps the longer signs clear of nearby walls.
        const float CapHeight = 0.226f, Condense = 0.9f;
        const float Pad = 0.18f;                     // 24 screen px of padding round the text
        const float Stripe = 0.05f;                  // 6 screen px hazard band along the top
        public static readonly Color TextColor = new(0.9f, 0.8f, 0.5f);
        static readonly Color AfterColor = new(1f, 0.66f, 0.24f);      // signs that appear once a power is online
        static readonly Color PlateColor = new(0.102f, 0.11f, 0.122f); // #1A1C1F

        static Material plateMat, stripeMat, boltMat, lipMat;

        // Builds every sign of the level under a "Signs" root. Signs flagged "after charging" are grouped under objects
        // named "Sign (after charging)" and start hidden (RivetGame reveals them when the bay's power comes online).
        // maxRight (game px): plates that would run past it slide left to end there (the shafts' start view ends at x 820,
        // and a sign that runs under the height meter can't be read)
        public static GameObject Build(IReadOnlyList<Sign> signs, Transform parent, float maxRight = float.MaxValue)
        {
            var root = new GameObject("Signs");
            root.transform.SetParent(parent, false);
            foreach (var group in Group(signs))
            {
                bool after = group[0].afterCharging;
                var go = new GameObject(after ? "Sign (after charging)" : "Sign");
                go.transform.SetParent(root.transform, false);
                BuildPlate(go.transform, group, maxRight);
                if (after) go.SetActive(false);
            }
            return root;
        }

        // Consecutive lines close under each other (same x within 120 px, next line within 70 px) share a plate.
        static List<List<Sign>> Group(IReadOnlyList<Sign> signs)
        {
            var groups = new List<List<Sign>>();
            foreach (var s in signs)
            {
                var g = groups.Find(g => g[0].afterCharging == s.afterCharging && Mathf.Abs(g[0].x - s.x) <= 120 &&
                                         s.y - g[^1].y > 0 && s.y - g[^1].y <= 70);
                if (g != null) g.Add(s); else groups.Add(new List<Sign> { s });
            }
            return groups;
        }

        static void BuildPlate(Transform holder, List<Sign> lines, float maxRight)
        {
            // text first, so the plate can be fitted round it
            var min = new Vector2(float.MaxValue, float.MaxValue); var max = new Vector2(float.MinValue, float.MinValue);
            foreach (var s in lines)
            {
                var tm = Text(holder, s.text, RivetSpace.ToWorld(s.x, s.y, SignZ), CapHeight, s.afterCharging ? AfterColor : TextColor, leftAligned: true);
                tm.transform.localScale = new Vector3(Condense, 1, 1);
                tm.ForceMeshUpdate();
                var b = tm.textBounds; var k = new Vector2(Condense, 1);
                var c = (Vector2)tm.transform.localPosition + Vector2.Scale(b.center, k); var e = Vector2.Scale(b.extents, k);
                min = Vector2.Min(min, c - e); max = Vector2.Max(max, c + e);
            }
            min -= new Vector2(Pad, Pad); max += new Vector2(Pad, Pad + Stripe);
            float over = max.x - maxRight / RivetSpace.PxPerUnit;
            if (over > 0)
            {
                foreach (Transform t in holder) t.localPosition -= new Vector3(over, 0, 0);
                min.x -= over; max.x -= over;
            }
            var size = max - min; var mid = (min + max) / 2;

            // the plate: a thin steel slab just behind the text
            var plate = Box("Plate", holder, new Vector3(mid.x, mid.y, SignZ + 0.035f), new Vector3(size.x, size.y, 0.04f), PlateMat());
            // hazard band across the top edge, faintly emissive so the sign finds the eye in the dark
            var stripe = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(stripe.GetComponent<Collider>());
            stripe.name = "Hazard Stripe"; stripe.transform.SetParent(holder, false);
            stripe.transform.localPosition = new Vector3(mid.x, max.y - Stripe / 2, SignZ + 0.012f);
            stripe.transform.localScale = new Vector3(size.x, Stripe, 1);
            var sr = stripe.GetComponent<Renderer>(); sr.sharedMaterial = StripeMat();
            var block = new MaterialPropertyBlock();
            block.SetVector("_BaseMap_ST", new Vector4(size.x / 0.14f, 1, 0, 0)); // one black/yellow pair per 14 cm
            sr.SetPropertyBlock(block);
            // a dim amber lip along the bottom edge, like paint catching a work light
            Box("Lip", holder, new Vector3(mid.x, min.y + 0.006f, SignZ + 0.012f), new Vector3(size.x - 0.04f, 0.012f, 0.004f), LipMat());
            // bolts in the corners
            float bx = size.x / 2 - 0.05f, by = size.y / 2 - 0.05f - Stripe / 2;
            foreach (var (dx, dy) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
            {
                var bolt = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(bolt.GetComponent<Collider>());
                bolt.name = "Bolt"; bolt.transform.SetParent(holder, false);
                bolt.transform.localPosition = new Vector3(mid.x + dx * bx, mid.y - Stripe / 2 + dy * by, SignZ + 0.01f);
                bolt.transform.localScale = new Vector3(0.026f, 0.026f, 0.012f);
                bolt.GetComponent<Renderer>().sharedMaterial = BoltMat();
            }
            plate.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // A stencilled world-space TextMeshPro label with the given cap height (world units), centred on `pos`
        // (or starting at it, when leftAligned).
        public static TextMeshPro Text(Transform parent, string text, Vector3 pos, float capHeight, Color color, bool leftAligned = false)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var tm = go.AddComponent<TextMeshPro>();
            if (RivetUI.DisplayFont) tm.font = RivetUI.DisplayFont;
            tm.fontSize = FontSizeFor(tm.font, capHeight);
            // the stencil face has ◄ ► but not ◀ ▶ (which would fall back to boxes)
            tm.text = text.Replace('◀', '◄').Replace('▶', '►'); tm.color = color;
            tm.alignment = leftAligned ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Midline;
            tm.textWrappingMode = TextWrappingModes.NoWrap;
            tm.rectTransform.pivot = new Vector2(leftAligned ? 0 : 0.5f, 0.5f);
            tm.rectTransform.sizeDelta = new Vector2(20, 2);
            return tm;
        }

        // TextMeshPro (3D) draws pointSize at 0.1 world units per em; scale that so the cap line lands on capHeight.
        static float FontSizeFor(TMP_FontAsset font, float capHeight)
        {
            if (!font) return capHeight * 14f;
            var fi = font.faceInfo;
            float capFrac = fi.capLine > 0 ? fi.capLine / fi.pointSize : 0.7f;
            return capHeight / (capFrac * 0.1f);
        }

        static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = name; go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");

        static Material PlateMat()
        {
            if (plateMat) return plateMat;
            plateMat = new Material(Lit) { name = "Sign Plate", color = PlateColor };
            plateMat.SetFloat("_Metallic", 0.55f); plateMat.SetFloat("_Smoothness", 0.35f);
            return plateMat;
        }

        static Material StripeMat()
        {
            if (stripeMat) return stripeMat;
            var tex = HazardTexture();
            stripeMat = new Material(Lit) { name = "Sign Hazard Stripe", color = Color.white };
            stripeMat.SetTexture("_BaseMap", tex); stripeMat.SetFloat("_Smoothness", 0.25f);
            stripeMat.EnableKeyword("_EMISSION");
            stripeMat.SetTexture("_EmissionMap", tex); stripeMat.SetColor("_EmissionColor", new Color(0.55f, 0.42f, 0.08f));
            return stripeMat;
        }

        static Material BoltMat()
        {
            if (boltMat) return boltMat;
            boltMat = new Material(Lit) { name = "Sign Bolt", color = new Color(0.42f, 0.42f, 0.44f) };
            boltMat.SetFloat("_Metallic", 0.9f); boltMat.SetFloat("_Smoothness", 0.6f);
            return boltMat;
        }

        static Material LipMat()
        {
            if (lipMat) return lipMat;
            lipMat = new Material(Lit) { name = "Sign Lip", color = new Color(0.3f, 0.22f, 0.1f) };
            lipMat.EnableKeyword("_EMISSION"); lipMat.SetColor("_EmissionColor", new Color(0.35f, 0.22f, 0.06f));
            return lipMat;
        }

        // Diagonal black and yellow hazard stripes, one pair per texture width, tiling horizontally.
        static Texture2D hazard;
        public static Texture2D HazardTexture()
        {
            if (hazard) return hazard;
            const int w = 64, h = 16;
            hazard = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "Hazard Stripes", anisoLevel = 4 };
            var yellow = new Color(0.86f, 0.66f, 0.1f); var black = new Color(0.05f, 0.05f, 0.05f);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + y * 2f) / w; // 2:1 diagonal
                    px[y * w + x] = (u - Mathf.Floor(u)) < 0.5f ? yellow : black;
                }
            hazard.SetPixels(px); hazard.Apply();
            return hazard;
        }
    }
}
