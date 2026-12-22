using UnityEngine;
using UnityEngine.UI;
using static Sleigh.PixelUI;
using static Sleigh.FestivalInlay;

namespace Sleigh
{
    // Five-column bitmap numerals. Run-length rows keep the ink border, coloured
    // lower edge and face together in a single untextured UI mesh.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ImpactDigits : MaskableGraphic
    {
        static readonly byte[,] Rows =
        {
            {14,27,27,27,27,27,14}, {4,12,28,12,12,12,30}, {14,27,3,6,12,24,31},
            {30,3,3,14,3,3,30}, {6,14,22,22,31,6,6}, {31,24,24,30,3,27,14},
            {7,12,24,30,27,27,14}, {31,27,3,6,12,12,12}, {14,27,27,14,27,27,14},
            {14,27,27,15,3,6,28}, {0,4,4,31,4,4,0}
        };
        string digits;
        int step;
        bool strong;
        public static RectTransform Create(Transform parent, string value, Color ink, bool heavy, float x, float y)
        {
            int unit = heavy ? 3 : 2;
            var rect = Acquire(parent, "StrikeNumber", "Combat numerals", x, y, (value.Length * 6 - 1) * unit, unit * 7);
            rect.pivot = new Vector2(.5f, .5f);
            var item = Ensure<ImpactDigits>(rect);
            item.raycastTarget = false; item.color = ink; item.digits = value; item.step = unit;
            item.strong = heavy; item.SetVerticesDirty();
            return rect;
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (string.IsNullOrEmpty(digits)) return;
            float x0 = Mathf.Round(rectTransform.rect.xMin), y0 = Mathf.Round(-rectTransform.rect.yMax);
            var edge = Hex(0x200f21);
            var shadow = Color.Lerp(color, Hex(0x63152e), .48f);
            var light = Color.Lerp(color, White, .36f);
            for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < digits.Length; i++)
            {
                int digit = digits[i] == '+' ? 10 : digits[i] - '0';
                if (digit < 0 || digit > 10) continue;
                for (int row = 0; row < 7; row++)
                {
                    int mask = Rows[digit, row];
                    int col = 0;
                    while (col < 5)
                    {
                        if ((mask & (16 >> col)) == 0) { col++; continue; }
                        int first = col;
                        while (col < 5 && (mask & (16 >> col)) != 0) col++;
                        float x = x0 + (i * 6 + first) * step + (strong ? (6 - row) / 3 : 0);
                        float y = y0 + row * step;
                        float width = (col - first) * step;
                        if (pass == 0) Box(vh, x - 1, y - 1, width + 3, step + 4, edge);
                        else
                        {
                            Box(vh, x, y + 1, width, step + 1, shadow);
                            Box(vh, x, y, width, step, row < 2 ? light : color);
                        }
                    }
                }
            }
        }
    }
}
