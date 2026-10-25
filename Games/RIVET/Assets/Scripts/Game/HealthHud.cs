using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rivet.Game
{
    // Health on the HUD (Matt, 2026-10-17): Rivet's row of green hexagons in the top-left corner, and a row of red
    // ones over each boss (the Heavy Loader). A hexagon drains from the top down, so part of one shows as part full:
    // Scampers drain it slowly, a Flinger's rubble takes half. A lost hexagon flashes and the row shakes; the last one
    // pulses while it's all he has, and the row throbs red while Scampers are draining him.
    public class HealthHud : MonoBehaviour
    {
        static readonly Color Fill = new(0.36f, 1f, 0.46f), FillLow = new(0.75f, 1f, 0.35f), Slot = new(0.02f, 0.09f, 0.04f, 0.85f);
        static readonly Color Rim = new(0.55f, 0.85f, 0.6f, 0.9f), Flash = new(1f, 0.35f, 0.3f);
        static readonly Color BossFill = new(1f, 0.25f, 0.2f), BossSlot = new(0.12f, 0.02f, 0.02f, 0.8f), BossRim = new(1f, 0.55f, 0.5f, 0.85f);
        const float HexW = 26, HexH = 30, Gap = 5, BossW = 15, BossH = 17, BossGap = 3;

        class Hex { public RectTransform root; public Image slot, fill, rim; public float flash, shown; }
        RectTransform row;
        readonly List<Hex> hexes = new();
        readonly List<(RectTransform row, List<Hex> hexes)> bosses = new();
        RectTransform hud;
        float shakeT, prevHealth = -1;

        public static HealthHud Create(RectTransform hud)
        {
            var h = hud.gameObject.AddComponent<HealthHud>();
            h.hud = hud;
            h.row = new GameObject("Health", typeof(RectTransform)).GetComponent<RectTransform>();
            h.row.SetParent(hud, false);
            RivetUI.Corner(h.row, new Vector2(0, 1), new Vector2(16, -10), new Vector2(300, HexH));
            return h;
        }

        public bool Visible { set { if (row.gameObject.activeSelf != value) row.gameObject.SetActive(value); } }

        static Hex MakeHex(RectTransform parent, float w, float h, Color slot, Color fill, Color rim)
        {
            var hx = new Hex { root = new GameObject("Hexagon", typeof(RectTransform)).GetComponent<RectTransform>() };
            hx.root.SetParent(parent, false);
            RivetUI.Corner(hx.root, new Vector2(0, 1), Vector2.zero, new Vector2(w, h));
            hx.slot = RivetUI.Img("Slot", hx.root, slot); hx.slot.sprite = CellSprite(); RivetUI.Stretch(hx.slot.rectTransform);
            hx.fill = RivetUI.Img("Fill", hx.root, fill); hx.fill.sprite = CellSprite(); RivetUI.Stretch(hx.fill.rectTransform);
            hx.fill.type = Image.Type.Filled; hx.fill.fillMethod = Image.FillMethod.Vertical; hx.fill.fillOrigin = (int)Image.OriginVertical.Bottom;
            hx.rim = RivetUI.Img("Rim", hx.root, rim); hx.rim.sprite = RimSprite(); RivetUI.Stretch(hx.rim.rectTransform);
            return hx;
        }

        // Rivet's health, every frame while playing.
        public void Set(float health, float max, bool draining, float dt)
        {
            int n = Mathf.CeilToInt(max - 1e-3f);
            while (hexes.Count < n)
            {
                var hx = MakeHex(row, HexW, HexH, Slot, Fill, Rim);
                hx.root.anchoredPosition = new Vector2(hexes.Count * (HexW + Gap), 0);
                hexes.Add(hx);
            }
            for (int i = 0; i < hexes.Count; i++) hexes[i].root.gameObject.SetActive(i < n);

            if (prevHealth >= 0 && health < prevHealth - 0.2f)
            {
                shakeT = 0.4f;   // a hit: the row shakes and the hexagons it emptied flash red
                for (int i = 0; i < n; i++) if (health < i + 1 && prevHealth > i) hexes[i].flash = 1;
            }
            prevHealth = health;
            shakeT = Mathf.Max(0, shakeT - dt);
            row.anchoredPosition = new Vector2(16, -10) + (shakeT > 0 ? Random.insideUnitCircle * 4 * (shakeT / 0.4f) : Vector2.zero);

            bool last = health <= 1.001f && health > 0;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (draining ? 14 : 6));
            for (int i = 0; i < n; i++)
            {
                var hx = hexes[i];
                float f = Mathf.Clamp01(health - i);
                hx.shown = Mathf.MoveTowards(hx.shown, f, dt * 3);   // drains smoothly rather than snapping
                hx.fill.fillAmount = hx.shown;
                var c = last ? Color.Lerp(Fill, FillLow, pulse) : Fill;
                if (draining && f > 0 && f < 1) c = Color.Lerp(c, Flash, 0.35f * pulse);
                hx.flash = Mathf.Max(0, hx.flash - dt * 2.5f);
                hx.fill.color = c;
                hx.slot.color = Color.Lerp(Slot, Flash * 0.8f, hx.flash);
                hx.rim.color = Color.Lerp(Rim, Flash, hx.flash);
                hx.root.localScale = Vector3.one * (1 + 0.25f * hx.flash + (last && i == 0 ? 0.06f * pulse : 0));
            }
        }

        // Boss k's red hexagons, centred over screenPos; hidden when show is false. hp can be fractional (The Watcher's
        // damaged tentacles show as half hexagons).
        public void SetBoss(int k, Vector3 screenPos, float hp, int max, bool show)
        {
            while (bosses.Count <= k)
            {
                var r = new GameObject("Boss Health", typeof(RectTransform)).GetComponent<RectTransform>();
                r.SetParent(hud, false);
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.pivot = new Vector2(0.5f, 0.5f);
                bosses.Add((r, new List<Hex>()));
            }
            var (row2, list) = bosses[k];
            show &= screenPos.z > 0;
            if (row2.gameObject.activeSelf != show) row2.gameObject.SetActive(show);
            if (!show) return;
            while (list.Count < max)
            {
                var hx = MakeHex(row2, BossW, BossH, BossSlot, BossFill, BossRim);
                hx.shown = 1;
                list.Add(hx);
            }
            float width = max * BossW + (max - 1) * BossGap;
            row2.sizeDelta = new Vector2(width, BossH);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(hud, screenPos, null, out var local);
            row2.anchoredPosition = local;
            for (int i = 0; i < list.Count; i++)
            {
                var hx = list[i];
                hx.root.gameObject.SetActive(i < max);
                hx.root.anchoredPosition = new Vector2(i * (BossW + BossGap), 0);
                float f = Mathf.Clamp01(hp - i);
                if (f < hx.shown - 0.01f) hx.flash = 1;   // just knocked off (or half off)
                hx.shown = f;
                hx.flash = Mathf.Max(0, hx.flash - Time.deltaTime * 2);
                hx.fill.fillAmount = f;
                hx.slot.color = Color.Lerp(BossSlot, Color.white, hx.flash * 0.7f);
                hx.root.localScale = Vector3.one * (1 + 0.4f * hx.flash);
            }
        }

        public void HideBossesFrom(int k)
        {
            for (int i = k; i < bosses.Count; i++) if (bosses[i].row.gameObject.activeSelf) bosses[i].row.gameObject.SetActive(false);
        }

        public void ResetFeedback() { prevHealth = -1; shakeT = 0; foreach (var h in hexes) { h.flash = 0; h.shown = 1; } }

        // ---- sprites: a pointy-top hexagon cell with a bevelled face, and its rim on its own ----
        static Sprite cell, rim;
        static Sprite CellSprite() => cell ? cell : cell = HexSprite(false);
        static Sprite RimSprite() => rim ? rim : rim = HexSprite(true);

        // Distance-like measure from the centre of a pointy-top hexagon filling the square: 1 at its edge.
        static float HexD(float u, float v)
        {
            float ax = Mathf.Abs(u) / 0.92f, ay = Mathf.Abs(v);
            return Mathf.Max(ax, ax * 0.5f + ay * 0.866f / 0.92f * 1.06f);
        }

        static Sprite HexSprite(bool rimOnly)
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2 - 1, v = (y + 0.5f) / n * 2 - 1;
                    float d = HexD(u, v);
                    float a = Mathf.Clamp01((0.97f - d) * 24);
                    if (rimOnly)
                    {
                        float band = Mathf.Clamp01((d - 0.8f) * 24);   // just the outer band
                        px[y * n + x] = new Color(1, 1, 1, a * band);
                    }
                    else
                    {
                        // a lit bevel: brighter towards the top, a soft core
                        float face = d < 0.72f ? 0.85f + 0.15f * v : 0.6f + 0.25f * v;
                        px[y * n + x] = new Color(face, face, face, a);
                    }
                }
            tex.SetPixels(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }
    }
}
