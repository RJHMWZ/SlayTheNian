using UnityEngine;
using UnityEngine.UI;
using static Sleigh.PixelUI;

namespace Sleigh
{
    public sealed partial class FestivalBattleEffects
    {
        public void Cracks(Vector2 feet, bool heavy)
            => AddAccent(Accent.Crack, Style.Gong, feet, feet, heavy ? .61f : .38f, 1, heavy ? 1.38f : .83f);

        public void Charms(Vector2 centre, bool rising)
            => AddAccent(Accent.Charm, rising ? Style.Blessing : Style.Seal, centre, centre, .52f, rising ? -1 : 1, 1);

        // Contiguous pixel runs with a hard tessellation budget, even across
        // the entire stage. No line textures, gradient sprites or additive fog.
        static void RunLine(VertexHelper vh, Vector2 a, Vector2 b, float width, Color c, int limit)
        {
            var d = b - a;
            int steps = Mathf.Clamp(Mathf.CeilToInt(Mathf.Min(Mathf.Abs(d.x), Mathf.Abs(d.y))), 1, limit);
            var step = d / steps;
            float w = Mathf.Abs(step.x) + width, h = Mathf.Abs(step.y) + width;
            for (int i = 0; i < steps; i++)
            {
                var p = a + step * (i + .5f);
                Box(vh, p.x - w * .5f, p.y - h * .5f, w, h, c);
            }
        }

        static void Fracture(VertexHelper vh, Effect e, float t)
        {
            float alpha = Mathf.Clamp01((1 - t) * 2);
            int length = Mathf.Min(8, 1 + (int)(t * 34));
            for (int side = -1; side <= 1; side += 2)
            {
                var prev = e.to;
                for (int i = 1; i <= length; i++)
                {
                    float jog = (i * 7 + e.variant + side + 1) % 5 - 2;
                    var p = e.to + new Vector2((i * 6 + jog * 2) * side * e.strength, i * .65f + jog * 1.8f);
                    RunLine(vh, prev, p, i < 4 ? 3 : 1, Hex(0x2b1728, alpha), 7);
                    if (i < 6) RunLine(vh, prev, p, 1, Hex(0xffb248, alpha * (1 - t)), 7);
                    if (i == 3 || i == 6)
                        RunLine(vh, p, p + new Vector2(11 * side, -5), 1, Hex(0x361e34, alpha), 6);
                    prev = p;
                }
            }
        }

        static void Blade(VertexHelper vh, Effect e, float t, Color ink)
        {
            bool sweep = e.style == Style.Sweep;
            float tilt = (e.variant % 2 == 0 ? 1 : -1) * (sweep ? .24f : .91f);
            float span = (sweep ? 49 : 32) * e.strength;
            for (int k = 2; k >= 0; k--)
            {
                float travel = t * 3.8f - k * .21f;
                float start = Mathf.Clamp01((t - .2f) * 1.26f);
                var silk = Hex(k == 0 ? 0xffaf47 : 0xe85138, ink.a * (1 - k * .27f));
                for (int i = 0; i <= 45; i++)
                {
                    float u = i / 45f;
                    if (u < start || u > travel) continue;
                    float j = 2 * u - 1, arch = 1 - j * j;
                    var p = e.to + new Vector2(j * span, tilt * (-j * span + arch * 14) + k * 7);
                    float w = 1 + arch * (k == 0 ? 6 : 3) * (1 - t);
                    Box(vh, p.x - 1, p.y - w / 2, 4, w + 1, silk);
                    if (k == 0) Box(vh, p.x, p.y - 1, 4, 1 + arch * 3, Hex(0xfffee0, ink.a));
                }
            }
        }

        // One chain of lamp nodes between the true source and victim. Do not
        // branch to unrelated actors or consume any of the run's random stream.
        static void Chain(VertexHelper vh, Effect e, float t, Color ink)
        {
            int phase = (int)(t * 7) + e.variant;
            Vector2 prev = e.from;
            int last = Mathf.Clamp(Mathf.CeilToInt(t * 16), 1, 16);
            for (int i = 1; i <= last; i++)
            {
                float u = i / 16f;
                Vector2 p = OnArc(e, u);
                if (i % 4 != 0) p.y += ((i * 13 + phase * 7) % 17 - 8) * 1.58f;
                RunLine(vh, prev, p, 3, Hex(0x5675cd, ink.a), 10);
                RunLine(vh, prev, p, 1, Hex(0xf2ffff, ink.a), 10);
                if (i % 4 == 0 && i < 16)
                {
                    Box(vh, p.x - 4, p.y - 5, 9, 11, Hex(0xad3040, ink.a));
                    Box(vh, p.x - 3, p.y - 3, 7, 7, Hex(0xffb539, ink.a));
                    Box(vh, p.x - 1, p.y - 2, 3, 5, Hex(0xfffee7, ink.a));
                    Box(vh, p.x - 1, p.y + 6, 2, 4, Hex(0xe94d35, ink.a));
                }
                else if (i % 4 == 2)
                {
                    var fork = p + new Vector2(-6, 8);
                    RunLine(vh, p, fork, 1, ink, 6);
                    RunLine(vh, fork, fork + new Vector2(11, 4), 1, ink, 4);
                }
                prev = p;
            }
            Star(vh, prev, 6, ink);
        }

        static void Discharge(VertexHelper vh, Effect e, float t, Color ink)
        {
            for (int i = 0; i < 7; i++)
            {
                float angle = i * .898f + e.variant * .57f + (int)(t * 6) * .23f;
                var d = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var bend = new Vector2(-d.y, d.x) * 6;
                var a = e.to + d * (4 + t * 15);
                var b = a + d * 14 + bend;
                var c = b - bend * 1.8f;
                RunLine(vh, a, b, 2, ink, 10);
                RunLine(vh, b, c, 2, Hex(0xf9ffec, ink.a), 8);
                RunLine(vh, c, c + d * (9 + i % 3 * 4), 1, ink, 12);
            }
            if (t < .35f) Star(vh, e.to, 15 * (1 - t), ink);
        }

        static void Bubble(VertexHelper vh, Vector2 p, float r, Color ink)
        {
            var shade = Hex(0x287666, ink.a);
            Box(vh, p.x - r, p.y - r + 2, r * 2, r * 2 - 4, shade);
            Box(vh, p.x - r + 2, p.y - r, r * 2 - 4, r * 2, shade);
            Box(vh, p.x - r + 1, p.y - r + 1, r * 2 - 2, r * 2 - 3, ink);
            Box(vh, p.x - r + 2, p.y - r + 2, r, r, Hex(0x51ac73, ink.a));
            Box(vh, p.x - r + 2, p.y - r + 1, 2, 2, Hex(0xf7ffcb, ink.a));
        }

        static void Fangs(VertexHelper vh, Effect e, float t, Color ink)
        {
            for (int i = 0; i < 8; i++)
            {
                var p = OnArc(e, Mathf.Max(0, t - i * .024f));
                p.y += Mathf.Sin(14 * t + i * .98f) * 6;
                Bubble(vh, p, i < 2 ? 5 : 3, ink);
            }
            var tip = OnArc(e, t);
            for (int i = -1; i <= 1; i += 2)
                RunLine(vh, tip + new Vector2(0, i * 9), tip + new Vector2(Mathf.Sign(e.to.x - e.from.x) * 13, i * 4), 2, Hex(0xecffe6, ink.a), 6);
        }

        static void Miasma(VertexHelper vh, Effect e, float t, Color ink)
        {
            for (int i = 0; i < 11; i++)
            {
                float u = Mathf.Repeat(t + i * .09f, 1);
                var p = e.to + new Vector2(25 * Mathf.Sin(i * 3.91f + u), 31 - 73 * u);
                if (u < .78f) Bubble(vh, p, 3 + i % 3, ink);
                else for (int j = -1; j <= 1; j++)
                    Box(vh, p.x + j * (5 + 12 * (u - .78f)), p.y + Mathf.Abs(j) * 4, 2, 2, ink);
            }
        }

        static void Flames(VertexHelper vh, Effect e, float t, Color ink)
        {
            // Seven tapering tongues with a cooler carmine rim and ochre core.
            for (int i = -3; i <= 3; i++)
            {
                float x = e.to.x + i * 7, y = e.to.y + 28 - t * 19;
                float height = (41 - Mathf.Abs(i) * 6 + 8 * Mathf.Sin(15 * t + i * 4))
                    * Mathf.Clamp01(t * 7 + .25f) * (1 - t * .54f);
                for (int j = 0; j < 10; j++)
                {
                    float u = j * .1f;
                    float w = (1 - u) * 10 + 1;
                    float bend = Mathf.Sin(t * 14 + u * 5 + i * 3) * (1 + u * 5);
                    float top = y - u * height;
                    Box(vh, x + bend - w / 2, top, w, height * .1f + 1, Hex(0xe44528, ink.a));
                    if (j < 7) Box(vh, x + bend - w * .29f, top, w * .6f, height * .1f + 1, ink);
                    if (j < 3) Box(vh, x + bend - 2, top, 4, height * .1f + 1, Hex(0xfff4ae, ink.a));
                }
                Box(vh, x + 4 * Mathf.Sin(12 * t + i), y - height - 9 - t * 19, 2, 4, ink);
            }
        }

        static void Crystal(VertexHelper vh, Vector2 p, int h, Color ink)
        {
            for (int i = -h; i <= h; i++)
            {
                float w = 1 + (h - Mathf.Abs(i)) * .49f;
                Box(vh, p.x - w, p.y + i, w + 1, 1, i < 0 ? Hex(0xeaffff, ink.a) : ink);
                Box(vh, p.x + 1, p.y + i, w, 1, i < 0 ? ink : Hex(0x5796d1, ink.a));
            }
        }

        static void Shatter(VertexHelper vh, Effect e, float t, Color ink)
        {
            float open = 1 - (1 - t) * (1 - t);
            for (int i = 0; i < 9; i++)
            {
                float a = i * .698f + e.variant * .37f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var p = e.to + dir * (5 + open * (25 + 5 * (i % 3))) * e.strength;
                p.y += 21 * t * t - 7 * open;
                Crystal(vh, p, 6 - i % 3, ink);
                Box(vh, p.x - dir.x * 8, p.y - dir.y * 9, 2, 2, ink);
            }
            if (t < .3f) Star(vh, e.to, 10, ink);
        }

        static void Paper(VertexHelper vh, Effect e, float t, Color ink)
        {
            bool up = e.side < 0;
            for (int i = -1; i <= 1; i += 2)
            {
                float x = e.to.x + i * (27 + Mathf.Sin(7 * t) * 3);
                float y = e.to.y + e.side * (57 * t - 26);
                var rim = Hex(up ? 0xe34427 : 0x543269, ink.a);
                var face = Hex(up ? 0xffdd74 : 0xe4a0ec, ink.a);
                Box(vh, x - 5, y - 10, 11, 21, rim);
                Box(vh, x - 3, y - 8, 7, 1, face);
                Box(vh, x - 3, y + 8, 7, 1, face);
                for (int n = -3; n <= 3; n++)
                    Box(vh, x + n, y + e.side * (3 - Mathf.Abs(n)), 1, 2, face);
                Box(vh, x - 1, y - 3, 3, 6, face);
                for (int j = 0; j < 3; j++)
                    Box(vh, x - 4 + j * 4, y - e.side * (13 + 3 * (j % 2)), 2, 4, face);
            }
        }
    }
}
