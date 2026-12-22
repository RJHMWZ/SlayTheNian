using UnityEngine;
using UnityEngine.UI;
using static Sleigh.PixelUI;

namespace Sleigh
{
    // Draw the entire frame as one UI mesh. Coordinates are in the 640 x 360 design grid.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class FestivalInlay : MaskableGraphic
    {
        public enum Style { Panel, Key, Gift, Shadow, Focus, Badge, Track, Contact, CardLight }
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
                    Gift(vh); break;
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
                    if (w >= 90)
                    {
                        Diamond(vh, 6, Mathf.Floor(h / 2), Brass);
                        Diamond(vh, w - 7, Mathf.Floor(h / 2), Brass);
                    }
                    break;
                default:
                    Bevel(vh, 0, 3, w, h + 1, Hex(0x140e1b, .52f));
                    Bevel(vh, 0, 0, w, h, Ink);
                    Bevel(vh, 1, 1, w - 2, h - 2, color);
                    Bevel(vh, 2, 2, w - 4, h - 4, Hex(0x582838));
                    Bevel(vh, 4, 4, w - 8, h - 8, Panel);
                    Box(vh, 8, 4, w - 16, 1, Hex(0xcf7559, .45f));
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

        void Gift(VertexHelper vh)
        {
            var trim = upgraded ? Hex(0xa3f3c6) : rank >= 3 && rank != 9 ? Gold : Brass;
            Bevel(vh, 0, 2, 66, 88, Ink);
            Bevel(vh, 0, 0, 66, 88, Ink);
            Bevel(vh, 1, 1, 64, 86, trim);
            Bevel(vh, 2, 2, 62, 84, color);
            Box(vh, 5, 3, 56, 1, Hex(0xffdab0, .36f));
            Bevel(vh, 4, 19, 58, 49, Ink);
            Bevel(vh, 5, 20, 56, 47, Hex(0xd99a61));
            Bevel(vh, 6, 21, 54, 45, Hex(0xffdfa4));
            Oval(vh, 33, 43, 43, 42, Hex(0xffefcc));
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? 8 : 57;
                Diamond(vh, x, 23, color); Diamond(vh, x, 63, color);
                Box(vh, x, 29, 1, 29, Hex(0xbb6343, .55f));
                Diamond(vh, x, 44, Brass);
            }
            Bevel(vh, 4, 68, 58, 16, Color.Lerp(color, Ink, .42f));
            Box(vh, 8, 68, 50, 1, trim);
            int gems = rank > 0 && rank <= 3 ? rank : 0;
            for (int i = 0; i < gems; i++) Diamond(vh, 33 + (i - (gems - 1) * .5f) * 6, 68, Light);
            if (rank != 9)
            {
                Bevel(vh, -2, -2, 17, 18, Ink);
                Bevel(vh, -1, -1, 15, 16, Light);
                Bevel(vh, 0, 0, 13, 14, Hex(0x813038));
            }
        }
    }
}
