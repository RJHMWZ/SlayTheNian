using UnityEngine;
using UnityEngine.UI;
using static Sleigh.PixelUI;
using static Sleigh.FestivalInlay;

namespace Sleigh
{
    // One pooled mesh for every branch of the trail. Quantize each mark in the
    // design grid, including the arrowheads, to keep the moving edges crisp.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CardAimTrail : MaskableGraphic
    {
        struct Branch { public Vector2 end; public Color ink; public bool hint, cross, sweep; }
        readonly Branch[] paths = new Branch[10];
        static readonly Color Edge = Hex(0x2a1222, .94f);
        int count;
        float extent, flow;
        Vector2 start;
        public void Begin(Vector2 from, bool reduced)
        {
            count = 0; start = from; raycastTarget = false;
            extent = reduced ? 1 : Mathf.MoveTowards(extent, 1, Time.unscaledDeltaTime * 11);
            flow = reduced ? .5f : Mathf.Repeat(Time.unscaledTime * 3, 1);
            SetVerticesDirty();
        }
        public void Add(Vector2 point, Color ink, bool hint = false, bool cross = false, bool sweep = false)
        {
            if (count < paths.Length) paths[count++] = new Branch { end = point, ink = ink, hint = hint, cross = cross, sweep = sweep };
        }
        public void Retract(bool instant)
        {
            if (extent == 0) return;
            extent = instant ? 0 : Mathf.MoveTowards(extent, 0, Time.unscaledDeltaTime * 10);
            if (extent == 0) count = 0;
            SetVerticesDirty();
        }
        static void Pixel(VertexHelper vh, Vector2 point, int size, Color ink)
        {
            Box(vh, Mathf.Round(point.x) - size / 2, Mathf.Round(point.y) - size / 2, size, size, ink);
        }
        static void Feather(VertexHelper vh, Vector2 p, Vector2 dir, Color ink, int n)
        {
            Vector2 side = new Vector2(-dir.y, dir.x) * .68f;
            for (int pass = 0; pass < 2; pass++)
            {
                int size = pass == 0 ? 4 : 2;
                Color tint = pass == 0 ? Edge : ink;
                for (int j = 0; j < n; j++)
                {
                    Pixel(vh, p - (dir + side) * j, size, tint);
                    if (j > 0) Pixel(vh, p - (dir - side) * j, size, tint);
                }
            }
            Pixel(vh, p, 2, White);
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            for (int i = 0; i < count; i++)
            {
                var path = paths[i];
                Vector2 end = path.end;
                if (path.hint)
                {
                    if (extent > .6f) Feather(vh, end, Vector2.up, path.ink, 5);
                    continue;
                }
                Vector2 origin = start;
                if (path.sweep)
                {
                    origin.y += 19;
                    origin.x += Mathf.Sign(end.x - start.x) * 24;
                }
                float length = Vector2.Distance(origin, end);
                Vector2 bend = new Vector2((origin.x + end.x) * .5f,
                    path.sweep ? 215 + Mathf.Min(22, length * .09f) :
                    Mathf.Max(77, Mathf.Min(origin.y, end.y) - Mathf.Min(58, length * .27f)));
                int steps = Mathf.Clamp(Mathf.RoundToInt(length / 9), 4, 66);
                Vector2 tip = Vector2.zero, dir = Vector2.zero;
                for (int j = 0; j <= steps; j++)
                {
                    float t = j == steps ? extent : (j + flow) / steps;
                    if (t >= extent - .6f / steps && j < steps) continue;
                    Vector2 a = Vector2.Lerp(origin, bend, t), b = Vector2.Lerp(bend, end, t);
                    tip = Vector2.Lerp(a, b, t); dir = (b - a).normalized;
                    if (j == steps) break;
                    if (j % 4 == 2) Feather(vh, tip, dir, path.ink, 4);
                    else { Pixel(vh, tip, 4, Edge); Pixel(vh, tip, 2, path.ink); }
                }
                if (path.cross)
                {
                    for (int k = -4; k <= 4; k++)
                    {
                        Pixel(vh, tip + new Vector2(k, k), 2, path.ink);
                        Pixel(vh, tip + new Vector2(k, -k), 2, path.ink);
                    }
                }
                else Feather(vh, tip, dir, path.ink, 9);
            }
        }
    }
}
