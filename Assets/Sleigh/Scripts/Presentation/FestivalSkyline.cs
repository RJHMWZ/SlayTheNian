using UnityEngine;
using UnityEngine.UI;
using static Sleigh.PixelUI;
using static Sleigh.FestivalInlay;

namespace Sleigh
{
    // One untextured layer between the imported scenery and the actors.
    // Motion is sampled on the pixel grid and independent of both game and Unity RNGs.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class FestivalSkyline : MaskableGraphic
    {
        bool map, boss, ending;
        int frame = -1;
        public static void Add(Transform parent, bool map, bool boss, bool ending)
        {
            var root = Acquire(parent, "Skyline", "Moonlight and lantern sparks");
            var sky = Ensure<FestivalSkyline>(root);
            sky.raycastTarget = false; sky.map = map; sky.boss = boss; sky.ending = ending;
            sky.frame = 0; sky.SetVerticesDirty();
        }

        void Update()
        {
            int next = GameRoot.Instance && GameRoot.Instance.ReduceMotion ? 0 : Mathf.FloorToInt(Time.unscaledTime * 12);
            if (frame == next) return;
            frame = next; SetVerticesDirty();
        }

        static void Halo(VertexHelper vh, float x, float y, int size, Color ink)
        {
            for (int i = 1; i <= 4; i++)
            {
                float d = size * i;
                // Stepped, low-alpha bands match the lights embedded in the background.
                for (int k = -4; k <= 4; k++)
                {
                    float half = Mathf.Round(d * Mathf.Sqrt(1 - k * k / 20f));
                    Box(vh, x - half, y + k * d / 4, half * 2, d / 4, ink);
                }
            }
        }
        static void Cloud(VertexHelper vh, float x, float y, Color ink)
        {
            Box(vh, x, y, 39, 2, ink); Box(vh, x + 5, y - 3, 24, 3, ink);
            Box(vh, x + 10, y - 5, 11, 2, ink); Box(vh, x - 7, y + 3, 26, 1, ink);
        }
        static void Bloom(VertexHelper vh, float x, float y, float t, Color ink)
        {
            if (t > 1) return;
            ink.a *= Mathf.Sin(t * Mathf.PI);
            float radius = (1 - (1 - t) * (1 - t)) * 29;
            for (int i = 0; i < 14; i++)
            {
                float a = Mathf.PI * i / 7;
                float d = radius * (i % 2 == 0 ? 1 : .69f);
                for (int j = 0; j < 3; j++)
                {
                    float r = d - j * 3;
                    Box(vh, Mathf.Round(x + Mathf.Cos(a) * r), Mathf.Round(y + Mathf.Sin(a) * r + 10 * t * t), j == 0 ? 2 : 1, 1, ink);
                }
            }
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            float t = frame / 12f;
            Box(vh, 0, 0, 640, 360, Hex(boss ? 0x690f27 : 0x211a42, map ? .17f : boss ? .32f : .13f));
            float mx = map ? 98 : ending ? 100 : 179, my = map ? 83 : 66;
            Halo(vh, mx, my, 12, Hex(0xff996d, .055f));
            Oval(vh, mx, my, 35, 34, Hex(boss ? 0xff6650 : 0xffce8d));
            Oval(vh, mx - 2, my - 2, 29, 28, Hex(boss ? 0xff9970 : 0xffe2ab));
            Cloud(vh, mx - 26 + Mathf.Round(Mathf.Sin(t * .17f) * 8), my + 7, Hex(0xb2676e, .89f));
            Cloud(vh, mx + 8, my + 12, Hex(0x723d52, .8f));
            for (int i = 0; i < 32; i++)
            {
                float x = 44 + i * 157 % 546, y = 31 + i * 53 % 63;
                if (Mathf.Abs(x - mx) < 22) continue;
                float glint = .42f + .34f * Mathf.Sin(i * 7.31f + t * 1.5f);
                Box(vh, x, y, 1, 1, Hex(0xffd585, glint));
                if (glint > .73f) Diamond(vh, x, y, Hex(0xffdf9d, .22f));
            }
            Bloom(vh, 481, 66, Mathf.Repeat(t + .25f, 7), Hex(0xffbd68, .84f));
            Bloom(vh, 147, 68, Mathf.Repeat(t + 3, 7), Hex(0xff8179, .7f));
            if (!map)
            {
                // Warm pools of light on the tiles. The alley recedes into cool plum shadows.
                Box(vh, 0, 258, 640, 102, Hex(0x170e27, .14f));
                for (int side = 0; side < 2; side++)
                {
                    int sign = side == 0 ? 1 : -1;
                    float x = 320 - sign * 42;
                    float pulse = Mathf.Sin(t * 2.3f + side);
                    Halo(vh, x, 155, 8, Hex(0xff9743, .079f + .011f * pulse));
                    Box(vh, x - 2, 151, 4, 7, Hex(0xffdf94, .83f + .14f * pulse));
                    Halo(vh, 320 - sign * 290, 91, 8, Hex(0xff9c50, .071f));
                    Halo(vh, 320 - sign * 296, 180, 12, Hex(0xffac51, .067f));
                    for (int i = 0; i < 8; i++)
                    {
                        float w = 9 + (i * 19 % 25);
                        Box(vh, x - w / 2 + i % 4 - sign * i, 211 + i * 3, w, 1, Hex(0xffb352, .3f - i * .032f));
                    }
                }
            }
            for (int i = 0; i < 27; i++)
            {
                float phase = Mathf.Repeat(t * (.075f + i % 4 * .013f) + i * .379f, 1);
                float x = 26 + i * 83 % 580 + Mathf.Sin(phase * 6 + i) * 13;
                float y = (map ? 312 : 230) - phase * (map ? 260 : 175);
                Box(vh, Mathf.Round(x), Mathf.Round(y), i % 3 == 0 ? 2 : 1, 2,
                    Hex(i % 4 == 0 ? 0xff7158 : 0xffd074, Mathf.Sin(phase * Mathf.PI) * .82f));
            }
        }
    }
}
