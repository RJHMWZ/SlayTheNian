using UnityEngine;
using UnityEngine.UI;
using static Sleigh.PixelUI;

namespace Sleigh
{
    // Draw the entire frame as one UI mesh. Coordinates are in the 640 x 360 design grid.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed partial class FestivalInlay : MaskableGraphic
    {
        // Keep frame geometry in the same VertexHelper as the card surface effect.
        public FestivalInlay() { useLegacyMeshGeneration = false; }

        public enum Style { Panel, Key, Gift, Shadow, Focus, Badge, Track, Contact, CardLight, CardBack, Scroll, Ribbon, Canopy, Rule, Toggle, Energy, Pile }
        public Style style;
        public int rank;
        public bool upgraded;
        static readonly Color Ink = Hex(0x1e1221), Brass = Hex(0xd49254), Light = Hex(0xffdf97);
        public static FestivalInlay Draw(Transform parent, Style style, float x, float y, float w, float h, Color tint, int rank = 0, bool upgraded = false)
        {
            var r = Acquire(parent, "Inlay", "Festival inlay", x, y, w, h);
            var item = Ensure<FestivalInlay>(r);
            item.style = style; item.color = tint; item.raycastTarget = false;
            item.rank = rank; item.upgraded = upgraded; item.SetVerticesDirty();
            return item;
        }

        internal static void Box(VertexHelper vh, float x, float y, float w, float h, Color c)
        {
            if (w <= 0 || h <= 0 || c.a <= 0) return;
            int n = vh.currentVertCount;
            vh.AddVert(new Vector3(x, -y), c, Vector2.zero);
            vh.AddVert(new Vector3(x + w, -y), c, Vector2.zero);
            vh.AddVert(new Vector3(x + w, -y - h), c, Vector2.zero);
            vh.AddVert(new Vector3(x, -y - h), c, Vector2.zero);
            vh.AddTriangle(n, n + 1, n + 2); vh.AddTriangle(n, n + 2, n + 3);
        }
        static void Bevel(VertexHelper vh, float x, float y, float w, float h, Color c)
        {
            Box(vh, x + 3, y, w - 6, 1, c);
            Box(vh, x + 1, y + 1, w - 2, 2, c);
            Box(vh, x, y + 3, w, h - 6, c);
            Box(vh, x + 1, y + h - 3, w - 2, 2, c);
            Box(vh, x + 3, y + h - 1, w - 6, 1, c);
        }
        internal static void Diamond(VertexHelper vh, float x, float y, Color c)
        {
            Box(vh, x - 2, y, 5, 1, c); Box(vh, x - 1, y - 1, 3, 3, c); Box(vh, x, y - 2, 1, 5, c);
        }
        internal static void Oval(VertexHelper vh, float cx, float cy, float w, float h, Color c)
        {
            for (int y = 0; y < h; y++)
            {
                float t = (2 * y + 1) / h - 1;
                float half = Mathf.Round(w * .5f * Mathf.Sqrt(1 - t * t));
                Box(vh, cx - half, cy + y - h * .5f, half * 2, 1, c);
            }
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            float w = rectTransform.rect.width, h = rectTransform.rect.height;
            switch (style)
            {
                case Style.Gift:
                    Gift(vh, 66, 88, false); break;
                case Style.Scroll:
                    Gift(vh, w, h, true); break;
                case Style.CardBack:
                    Envelope(vh); break;
                case Style.Ribbon:
                    Ribbon(vh, w, h); break;
                case Style.Canopy:
                    Canopy(vh, w, h); break;
                case Style.Rule:
                    Rule(vh, w); break;
                case Style.Toggle:
                    Toggle(vh, w, h); break;
                case Style.Energy:
                    Energy(vh, w, h); break;
                case Style.Pile:
                    Pile(vh, w, h); break;
                case Style.CardLight:
                    Bevel(vh, -4, 3, w + 10, h + 6, Hex(0x140f20, .18f));
                    Bevel(vh, -2, 2, w + 6, h + 4, Hex(0x130d20, .45f));
                    var glow = color; glow.a = .24f;
                    Bevel(vh, -4, -4, w + 8, h + 8, glow);
                    Bevel(vh, -2, -2, w + 4, h + 4, color);
                    Box(vh, 7, -2, w - 14, 1, Light);
                    Diamond(vh, 4, -1, White); Diamond(vh, w - 5, -1, White);
                    break;
                case Style.Shadow:
                    Oval(vh, w / 2, h / 2, w, h, color);
                    Oval(vh, w / 2, h / 2, w * .7f, h / 2, color);
                    break;
                case Style.Contact:
                    Oval(vh, 3, -1, w, 12, Hex(0x120f20, .31f));
                    Oval(vh, 0, 0, Mathf.Round(w * .76f), 8, color);
                    Oval(vh, 0, 0, Mathf.Round(w * .56f), 4, Hex(0x100a19, .69f));
                    break;
                case Style.Focus:
                    for (int i = 0; i < 4; i++)
                    {
                        float x = i % 2 == 0 ? 0 : w - 2, y = i < 2 ? 0 : h - 2;
                        Box(vh, x, i < 2 ? y + 2 : y - 8, 2, 8, color);
                        Box(vh, i % 2 == 0 ? x + 2 : x - 9, y, 9, 2, color);
                        Box(vh, x, y, 2, 2, White);
                    }
                    break;
                case Style.Track:
                    Box(vh, 0, 0, w, 2, Ink);
                    for (int i = 0; i < 24; i++)
                    {
                        float x = Mathf.Round(i * (w - 4) / 23);
                        if (i == rank) Diamond(vh, x + 2, 0, Light);
                        else Box(vh, x, -1, 4, 4, i < rank ? Brass : Hex(0x915463));
                    }
                    break;
                case Style.Badge:
                    Bevel(vh, 0, 0, w, h, color);
                    Box(vh, 4, h - 1, w - 8, 1, Brass);
                    break;
                case Style.Key:
                    Bevel(vh, 0, 1, w, h + 1, Ink);
                    Bevel(vh, 0, 0, w, h, Color.Lerp(Brass, color, .36f));
                    Bevel(vh, 1, 1, w - 2, h - 2, color);
                    Box(vh, 3, 1, w - 6, 1, Hex(0xffdfa8, .22f));
                    Box(vh, 2, h - 4, w - 4, 3, Hex(0x280d24, .33f));
                    if (w >= 80 && h >= 19)
                    {
                        for (int i = 0; i < 2; i++)
                        {
                            float x = i == 0 ? 7 : w - 8, mid = Mathf.Floor(h / 2);
                            Box(vh, x, 4, 1, h - 9, Hex(0xffda89, .33f));
                            Diamond(vh, x, mid, Brass);
                            Box(vh, x, mid, 1, 1, Light);
                        }
                    }
                    break;
                default:
                    Bevel(vh, 0, 3, w, h + 1, Hex(0x140e1b, .52f));
                    Bevel(vh, 0, 0, w, h, Ink);
                    Bevel(vh, 1, 1, w - 2, h - 2, color);
                    Bevel(vh, 2, 2, w - 4, h - 4, Hex(0x582838));
                    Bevel(vh, 4, 4, w - 8, h - 8, Panel);
                    Box(vh, 8, 4, w - 16, 1, Hex(0xcf7559, .45f));
                    if (h > 60 && w > 90)
                    {
                        Box(vh, 15, 6, w - 30, 1, Hex(0x99534f, .29f));
                        Box(vh, 15, h - 7, w - 30, 1, Hex(0x99534f, .29f));
                        Corners(vh, 5, 5, w - 10, h - 10, Hex(0xc97554, .62f));
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        float x = i % 2 == 0 ? 5 : w - 6, y = i < 2 ? 5 : h - 6;
                        Box(vh, i % 2 == 0 ? x : x - 7, y, 8, 1, color);
                        Box(vh, x, i < 2 ? y : y - 7, 1, 8, color);
                        Diamond(vh, x, y, Light);
                    }
                    break;
            }
        }


    }
}
