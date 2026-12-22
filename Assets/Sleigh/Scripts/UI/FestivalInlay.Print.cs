using UnityEngine;
using UnityEngine.UI;
using static Sleigh.PixelUI;

namespace Sleigh
{
    // Block-printed borders share one pixel grid with the illustrations.
    public sealed partial class FestivalInlay
    {
        public static Color Rarity(int rarity)
        {
            switch (rarity)
            {
                case 1: return Hex(0xffe0aa);
                case 2: return Hex(0x74e8d2);
                case 3: return Hex(0xffbf38);
                case 4: return Hex(0xff95ae);
                case 9: return Hex(0xc393eb);
                default: return Hex(0xd98b5e);
            }
        }

        static void Corners(VertexHelper vh, float x, float y, float w, float h, Color c)
        {
            for (int k = 0; k < 4; k++)
            {
                float dx = (k & 1) == 0 ? 1 : -1, dy = k < 2 ? 1 : -1;
                float a = x + (dx > 0 ? 0 : w - 1), b = y + (dy > 0 ? 0 : h - 1);
                Box(vh, a + (dx > 0 ? 2 : -12), b + dy * 3, 11, 1, c);
                Box(vh, a + dx * 3, b + (dy > 0 ? 2 : -12), 1, 11, c);
                Box(vh, a + dx * 8, b + (dy > 0 ? 0 : -6), 1, 7, c);
                Box(vh, a + (dx > 0 ? 0 : -6), b + dy * 8, 7, 1, c);
                Box(vh, a + dx * 6, b + dy * 6, 1, 1, c);
            }
        }

        static void Coin(VertexHelper vh, float x, float y, int r, Color c)
        {
            Oval(vh, x, y + 1, r * 2 + 2, r * 2 + 2, Ink);
            Oval(vh, x, y, r * 2, r * 2, Hex(0x9f5238));
            Oval(vh, x, y - 1, r * 2, r * 2 - 2, Light);
            Oval(vh, x, y, r * 2 - 4, r * 2 - 4, c);
            Box(vh, x - 3, y - r + 2, 6, 1, Hex(0xfff6cd, .38f));
        }

        void Gift(VertexHelper vh, float w, float h, bool large)
        {
            float cx = w / 2, top = large ? 32 : 19, bottom = large ? 118 : 67;
            Color trim = Rarity(rank);
            Bevel(vh, 0, 2, w, h, Ink);
            Bevel(vh, 0, 0, w, h, Ink);
            Bevel(vh, 1, 1, w - 2, h - 2, trim);
            Bevel(vh, 2, 2, w - 4, h - 4, color);
            Box(vh, 5, 3, w - 10, 1, Hex(0xffe3be, .33f));
            Box(vh, 6, top - 2, w - 12, 1, Hex(0x2a1022, .55f));
            Bevel(vh, 4, top, w - 8, h - top - 4, Ink);
            Bevel(vh, 5, top + 1, w - 10, h - top - 6, Hex(0xe0a25e));
            Bevel(vh, 6, top + 2, w - 12, h - top - 8, Hex(0xffe6b4));
            Box(vh, 6, top + 4, w - 12, bottom - top - 4, Hex(0xf4c280));
            float cy = (top + bottom) / 2;
            float moon = large ? 78 : 42;
            Oval(vh, cx, cy, moon + 10, moon + 2, Hex(0xffd998));
            Oval(vh, cx, cy, moon, moon, Hex(0xffefd0));
            // Embroidered cloud steps and double rules flank the image.
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side < 0 ? 8 : w - 9;
                Box(vh, x, top + 6, 1, bottom - top - 11, Hex(0xae5741, .6f));
                for (int i = 0; i < 3; i++)
                {
                    float y = cy + i * 4, len = (large ? 20 : 6) - i * 2;
                    Box(vh, x + (side < 0 ? 1 : -len), y, len, 1, Hex(0xe8a15a));
                }
                Diamond(vh, x, top + 5, color); Diamond(vh, x, bottom - 5, color);
            }
            if (large)
            {
                Corners(vh, 7, top + 3, w - 14, bottom - top - 5, Hex(0xb76240));
                Box(vh, 7, bottom + 17, w - 14, h - bottom - 25, Hex(0xffebc5));
                Box(vh, 7, bottom + 22, w - 14, 1, Hex(0xcf8850));
                Corners(vh, 7, h - 20, w - 14, 14, Hex(0xc37a47, .65f));
            }
            float band = large ? 22 : 17;
            Bevel(vh, 4, bottom, w - 8, band, Color.Lerp(color, Ink, .49f));
            Box(vh, 7, bottom, w - 14, 1, trim);
            Box(vh, 7, bottom + band - 1, w - 14, 1, trim);
            int gems = rank == 4 ? 2 : rank == 9 ? 1 : Mathf.Clamp(rank, 0, 3);
            for (int i = 0; i < gems; i++)
            {
                float x = cx + (i * 2 - gems + 1) * 4;
                Diamond(vh, x, bottom, Ink);
                Diamond(vh, x, bottom - 1, trim);
                Box(vh, x, bottom - 1, 1, 1, White);
            }
            if (rank != 9) Coin(vh, large ? 15 : 6, large ? 16 : 9, large ? 14 : 10, Hex(0x732339));
            if (upgraded)
            {
                float x = w - 12;
                Box(vh, x - 1, top, 11, 14, Ink);
                Box(vh, x, top, 9, 13, Hex(0x14614e));
                for (int j = -3; j <= 3; j++)
                    for (int i = 0; i < 2; i++)
                        Box(vh, x + 4 + j, top + 2 + Mathf.Abs(j) + i * 5, 1, 2, Hex(0xcaffb1));
            }
        }

        void Envelope(VertexHelper vh)
        {
            Bevel(vh, 0, 0, 66, 88, Ink);
            Bevel(vh, 1, 1, 64, 86, Brass);
            Bevel(vh, 2, 2, 62, 84, Hex(0x8b1d33));
            Bevel(vh, 4, 4, 58, 80, Gold);
            Bevel(vh, 5, 5, 56, 78, Hex(0xbc2630));
            Corners(vh, 6, 6, 54, 76, Gold);
            for (int i = 0; i < 6; i++)
            {
                int x = 9 + i * 9;
                for (int j = 0; j < 6; j++)
                    Diamond(vh, x + (j % 2) * 3, 19 + j * 10, Hex(0x9e2034));
            }
            for (int i = -19; i <= 19; i++)
            {
                int r = 19 - Mathf.Abs(i);
                Box(vh, 32 - r, 43 + i, 2 * r + 3, 1, Light);
                Box(vh, 34 - r, 43 + i, 2 * r - 1, 1, Hex(0x731d36));
            }
            Coin(vh, 33, 43, 12, Hex(0xe5912f));
            Box(vh, 28, 38, 10, 10, Hex(0x98312b));
            Box(vh, 30, 40, 6, 6, Gold);
            for (int i = -1; i <= 1; i += 2)
            {
                Diamond(vh, 33, 43 + i * 26, Gold);
                Box(vh, 23, 43 + i * 28, 21, 1, Gold);
                Box(vh, 28, 43 + i * 31, 11, 1, Brass);
            }
        }

        void Canopy(VertexHelper vh, float w, float h)
        {
            Box(vh, 0, 0, w, h, Hex(0x261725, .97f));
            Box(vh, 0, 0, w, 2, Hex(0x7e2839));
            Box(vh, 0, h - 3, w, 2, Hex(0x863645));
            Box(vh, 0, h - 1, w, 1, Brass);
            for (int i = 0; i < w - 8; i += 16)
            {
                Box(vh, i + 5, h - 3, 6, 2, Hex(0xb95037));
                Box(vh, i + 7, h - 4, 2, 1, Brass);
            }
            for (int i = 0; i < 3; i++)
            {
                float x = i == 0 ? 102 : i == 1 ? 166 : 254;
                Box(vh, x, 6, 1, h - 14, Hex(0x8b4843));
                Diamond(vh, x, 14, Brass);
            }
        }

        void Ribbon(VertexHelper vh, float w, float h)
        {
            float half = Mathf.Floor(h * .5f);
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? 0 : w - 18;
                for (int j = 0; j < h - 5; j++)
                {
                    float indent = Mathf.Max(0, 7 - Mathf.Abs(j - half + 2));
                    Box(vh, x + (i == 0 ? indent : 0), j + 5, 18 - indent, 1,
                        j == 2 || j == h - 8 ? Brass : Hex(0x882139));
                }
            }
            Bevel(vh, 13, 3, w - 26, h - 2, Ink);
            Bevel(vh, 13, 0, w - 26, h - 3, Brass);
            Bevel(vh, 14, 1, w - 28, h - 5, color);
            Box(vh, 18, 2, w - 36, 1, Hex(0xffad6e, .55f));
            Box(vh, 18, h - 7, w - 36, 3, Hex(0x360e26, .33f));
            Corners(vh, 16, 3, w - 32, h - 9, Brass);
            Diamond(vh, 31, half - 2, Light);
            Diamond(vh, w - 32, half - 2, Light);
        }

        void Rule(VertexHelper vh, float w)
        {
            Box(vh, 4, 2, w - 8, 1, color);
            Diamond(vh, 3, 2, Brass); Diamond(vh, w - 4, 2, Brass);
            Diamond(vh, Mathf.Floor(w / 2), 2, Light);
        }

        void Toggle(VertexHelper vh, float w, float h)
        {
            Bevel(vh, 0, 1, w, h, Ink);
            Bevel(vh, 0, 0, w, h, color);
            Bevel(vh, 1, 1, w - 2, h - 2, rank > 0 ? Hex(0x186450) : Hex(0x532538));
            float x = rank > 0 ? w - h + 2 : 2;
            Bevel(vh, x, 2, h - 4, h - 4, rank > 0 ? Hex(0xbef7cb) : Hex(0xdba27c));
            Diamond(vh, x + h * .5f - 2, h * .5f, rank > 0 ? Hex(0x317764) : Hex(0x733d42));
        }

        void Energy(VertexHelper vh, float w, float h)
        {
            Bevel(vh, 0, 0, w, h, Ink);
            Bevel(vh, 1, 1, w - 2, h - 2, Brass);
            Bevel(vh, 2, 2, w - 4, h - 4, Hex(0x4a1b2a));
            Box(vh, 6, 3, w - 12, 1, Hex(0xb83e32));
            Coin(vh, 17, 20, 15, Hex(0x8f2732));
            for (int i = 0; i < 3; i++) Diamond(vh, 12 + 5 * i, 36, i == 1 ? Gold : Brass);
            Box(vh, 6, h - 3, w - 12, 1, Hex(0x934031));
        }

        void Pile(VertexHelper vh, float w, float h)
        {
            Bevel(vh, 0, 0, w, h, Hex(0x241324, .94f));
            Box(vh, 5, h - 1, w - 10, 1, color);
            if (rank == 2)
            {
                for (int i = 0; i < 3; i++)
                {
                    float x = 8 + i * 4, y = h - 6 - (i == 1 ? 11 : 7);
                    Box(vh, x, y, 3, h - y - 6, color);
                    Box(vh, x + 1, y - 2, 2, 3, Light);
                }
                Box(vh, 8, h - 8, 11, 3, Brass);
                return;
            }
            for (int i = 2; i >= 0; i--)
            {
                float x = 5 + i * 2, y = h / 2 - 6 - i * 2;
                Box(vh, x, y, 13, 16, Ink);
                Box(vh, x + 1, y + 1, 11, 14, color);
                Box(vh, x + 2, y + 2, 9, 12, rank == 0 ? Hex(0xad2730) : Hex(0x493352));
                Diamond(vh, x + 6, y + 8, Light);
            }
        }
    }
}
