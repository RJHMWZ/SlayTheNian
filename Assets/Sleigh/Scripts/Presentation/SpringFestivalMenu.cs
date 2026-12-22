using UnityEngine;
using UnityEngine.UI;
using static Sleigh.PixelUI;

namespace Sleigh
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SpringFestivalMenu : MaskableGraphic
    {
        public bool foreground;
        static readonly Color Cream = Hex(0xffecae), GoldInk = Hex(0xffcb55), RedInk = Hex(0xe52f36);
        [SerializeField] RectTransform[] titleGlyphs;
        [SerializeField] Vector2[] titleOrigins;
        float clock, lastFrame = -1;

        public static void Build(RectTransform background, RectTransform ui, string title)
        {
            AddDrawing(background, false);
            var titleRoot = Group(ui, "Spring festival title", 0, 0);
            Ensure<SleighMotion>(titleRoot).ResetMotion();
            var ornaments = AddDrawing(titleRoot, true);
            string text = string.IsNullOrWhiteSpace(title) ? "爆竹驱年" : title;
            float scale = Mathf.Min(6.25f, 330 / Mathf.Max(1, PixelLabel.Measure(text)));
            float width = PixelLabel.Measure(text, scale), left = (640 - width) * .5f;
            ornaments.titleGlyphs = new RectTransform[text.Length];
            ornaments.titleOrigins = new Vector2[text.Length];
            for (int i = 0; i < text.Length; i++)
            {
                float advance = PixelLabel.CharWidth(text[i]) * scale;
                float arc = Mathf.Abs(i - (text.Length - 1) * .5f) * 5;
                var glyph = Group(titleRoot, "Festival title character " + i, 0, 0, advance, 86);
                glyph.pivot = new Vector2(.5f, .5f);
                glyph.anchoredPosition = new Vector2(left + advance * .5f, -94 - arc);
                ornaments.titleGlyphs[i] = glyph; ornaments.titleOrigins[i] = glyph.anchoredPosition;
                string letter = text[i].ToString();
                Ink(glyph, 5, 9, advance, letter, scale, Hex(0x811423));
                Ink(glyph, 3, 5, advance, letter, scale, Hex(0xe76a18));
                for (int edge = 0; edge < 8; edge++)
                {
                    float angle = edge * Mathf.PI * .25f;
                    Ink(glyph, Mathf.Round(Mathf.Cos(angle) * 2), Mathf.Round(Mathf.Sin(angle) * 2), advance, letter, scale, GoldInk);
                }
                Ink(glyph, 0, 0, advance, letter, scale, Cream);
                left += advance;
            }
            ornaments.AnimateLetters(0, false);
            Label(ui, 120, 146, 400, "爆竹声中，迎春除岁", .9f, Cream, 1);
            Label(ui, 180, 166, 280, "—  新春奇遇  —", .75f, GoldInk, 1);
        }

        static void Ink(Transform parent, float x, float y, float width, string text, float scale, Color ink)
        { var label = Label(parent, x, y, width, text, scale, ink, 1); label.shadow = false; }

        public static Hotspot MenuButton(Transform parent, float y, float height, string caption, System.Action click)
            => MenuButton(parent, 240, y, 160, height, caption, click);

        public static Hotspot MenuButton(Transform parent, float x, float y, float width, float height, string caption, System.Action click, float captionScale = 1)
        {
            var frame = Acquire(parent, "FestivalButton", "Firecracker button:" + caption, x, y, width, height);
            // Scale the whole button about its centre, including the caption.
            frame.pivot = new Vector2(.5f, .5f);
            frame.anchoredPosition += new Vector2(width * .5f, -height * .5f);
            var art = Acquire(frame, "FirecrackerArt", "Red paper firecracker", 0, 0, width, height);
            var background = Ensure<FirecrackerButtonBackground>(art);
            background.raycastTarget = false; background.ResetInteraction(); background.SetVerticesDirty();
            Label(frame, 18, (height - 12 * captionScale) * .5f, width - 36, caption, captionScale, Cream, 1);
            var button = Hot(frame, -5, -2, width + 28, height + 4, () => { SleighAudio.Instance?.Play("click"); click?.Invoke(); });
            button.enter = () => { background.SetHovered(true); SleighAudio.Instance?.Play("hover"); };
            button.exit = () => background.SetHovered(false);
            button.press = background.SetPressed;
            return button;
        }

        static SpringFestivalMenu AddDrawing(Transform parent, bool front)
        {
            var rect = Acquire(parent, "SpringFestivalDrawing", front ? "Title embers and firecrackers" : "Spring festival illustration");
            var drawing = Ensure<SpringFestivalMenu>(rect);
            drawing.foreground = front; drawing.raycastTarget = false; drawing.color = Color.white; drawing.SetVerticesDirty();
            return drawing;
        }

        void Update()
        {
            bool reduced = GameRoot.Instance && GameRoot.Instance.ReduceMotion;
            float time = Application.isPlaying && !reduced ? Time.unscaledTime : 0;
            if (foreground) AnimateLetters(time, reduced);
            float frame = Mathf.Floor(time * 30);
            if (frame == lastFrame) return;
            lastFrame = frame; clock = frame / 30; SetVerticesDirty();
        }

        void AnimateLetters(float time, bool reduced)
        {
            if (titleGlyphs == null || titleOrigins == null) return;
            for (int i = 0; i < titleGlyphs.Length && i < titleOrigins.Length; i++)
            {
                var glyph = titleGlyphs[i]; if (!glyph) continue;
                float beat = reduced ? 0 : Mathf.Max(0, Mathf.Sin(time * 2.8f - i * .5f));
                glyph.anchoredPosition = titleOrigins[i] + Vector2.up * (beat * beat * 3.5f);
                glyph.localScale = Vector3.one * (1 + beat * .025f);
                float fan = (i - (titleGlyphs.Length - 1) * .5f) * -4;
                glyph.localRotation = Quaternion.Euler(0, 0, fan + (reduced ? 0 : Mathf.Sin(time * 1.8f + i) * 1.3f));
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (foreground) { TitleOrnaments(vh); return; }
            // The background and actors have their own layers. This mesh contains only moving sparks.
            Firework(vh, 102, 132, 0); Firework(vh, 532, 110, 2.7f);
            Firework(vh, 201, 42, 4.8f); Firework(vh, 420, 48, 1.5f);
            for (int i = 0; i < 18; i++)
            {
                float x = 25 + i * 35;
                float y = 27 + Mathf.Repeat(i * 47 + clock * (3 + i % 3), 280);
                if (x > 205 && x < 435 && y > 175) continue;
                Diamond(vh, x, 330 - y, i % 3 == 0 ? 2 : 1, Hex(0xffd386, .55f));
            }
            for (int i = 0; i < 22; i++)
            {
                float x = Mathf.Repeat(i * 53 + Mathf.Sin(clock + i) * 7, 640);
                float y = Mathf.Repeat(i * 37 + clock * (12 + i % 5), 390) - 15;
                if (x > 220 && x < 420) continue;
                Box(vh, x, y, i % 2 == 0 ? 3 : 2, 3 + Mathf.Sin(clock * 3 + i) * 2, i % 3 == 0 ? GoldInk : Hex(0xff9980, .85f));
            }
        }

        void TitleOrnaments(VertexHelper vh)
        {
            Wedge(vh, new Vector2(182, 123), Mathf.PI, .28f, 34, Hex(0x9b1424));
            Wedge(vh, new Vector2(458, 123), 0, .28f, 34, Hex(0x9b1424));
            Box(vh, 180, 126, 280, 10, Hex(0xbd182b));
            Box(vh, 180, 126, 280, 1, GoldInk); Box(vh, 180, 135, 280, 1, GoldInk);
            for (int i = 0; i < 18; i++)
            {
                float x = 177 + i * 17;
                Flame(vh, x, 130, 5 + Mathf.Sin(clock * 6 + i * 1.7f) * 2);
            }
            Firecrackers(vh, 146, 64, .3f); Firecrackers(vh, 494, 64, 1.7f);
            for (int i = 0; i < 18; i++)
            {
                float phase = Mathf.Repeat(clock * .38f + i * .137f, 1);
                float x = 167 + i * 18 + Mathf.Sin(i * 4 + clock) * 5;
                float y = 65 - phase * 34;
                Diamond(vh, x, y, phase < .5f ? 2 : 1, Hex(0xffec9e, (1 - phase) * .9f));
            }
        }

        void Firecrackers(VertexHelper vh, float x, float y, float phase)
        {
            x += Mathf.Sin(clock * 2 + phase) * 2;
            Box(vh, x - 1, y - 8, 2, 77, GoldInk);
            for (int i = 0; i < 7; i++)
            {
                float px = x + (i % 2 == 0 ? -12 : 3), py = y + i * 9;
                Box(vh, px, py + 2, 10, 16, Hex(0x841a27));
                Box(vh, px, py, 9, 15, Hex(0xff5141));
                Box(vh, px, py, 9, 3, Cream); Box(vh, px, py + 11, 9, 3, GoldInk);
                Box(vh, px + 2, py + 4, 2, 6, Hex(0xffab55));
            }
            float flicker = Mathf.Sin(clock * 7 + phase);
            Flame(vh, x, y - 8, 8 + flicker * 2);
            for (int i = 0; i < 7; i++)
            {
                float progress = Mathf.Repeat(clock * .7f + i / 7f + phase, 1);
                float angle = i * 2.4f;
                float radius = 3 + 18 * progress;
                Diamond(vh, x + Mathf.Cos(angle) * radius, y - 10 + Mathf.Sin(angle) * radius,
                    1, Hex(0xffe9af, 1 - progress));
            }
        }

        static void Flame(VertexHelper vh, float x, float y, float size)
        {
            Disk(vh, x, y - 2, size * .7f, size, Hex(0xff9659, .5f));
            Wedge(vh, new Vector2(x, y - size * 2), Mathf.PI * .5f, .35f, size * 2.5f, Hex(0xffb52f));
            Wedge(vh, new Vector2(x, y - size), Mathf.PI * .5f, .28f, size * 1.5f, Cream);
        }

        void Firework(VertexHelper vh, float x, float y, float phase)
        {
            float age = Mathf.Repeat(clock + phase, 6.8f);
            if (age < .8f)
            {
                float rise = age / .8f;
                for (int i = 0; i < 5; i++)
                    Diamond(vh, x, y + 58 * (1 - rise) + i * 3, 1, Hex(0xffdb79, (1 - i / 5f) * .8f));
            }
            else if (age < 2.8f)
            {
                float t = (age - .8f) / 2;
                float radius = 3 + 32 * (1 - Mathf.Pow(1 - t, 3));
                for (int i = 0; i < 12; i++)
                {
                    float angle = i * Mathf.PI / 6;
                    for (int tail = 0; tail < 3; tail++)
                    {
                        float r = Mathf.Max(0, radius - tail * 3);
                        Diamond(vh, x + Mathf.Cos(angle) * r, y + Mathf.Sin(angle) * r + t * t * 13,
                            tail == 0 ? 1.6f : .8f, Hex(i % 3 == 0 ? 0xfff0b0 : 0xffbd39, (1 - t) * (1 - tail * .25f)));
                    }
                }
            }
        }

        static void Wedge(VertexHelper vh, Vector2 origin, float angle, float spread, float length, Color ink)
        {
            Vector2 a = origin + new Vector2(Mathf.Cos(angle - spread), Mathf.Sin(angle - spread)) * length;
            Vector2 b = origin + new Vector2(Mathf.Cos(angle + spread), Mathf.Sin(angle + spread)) * length;
            int n = vh.currentVertCount;
            vh.AddVert(new Vector3(Mathf.Clamp(origin.x, 0, 640), -Mathf.Clamp(origin.y, 0, 360)), ink, Vector2.zero);
            vh.AddVert(new Vector3(Mathf.Clamp(a.x, 0, 640), -Mathf.Clamp(a.y, 0, 360)), ink, Vector2.zero);
            vh.AddVert(new Vector3(Mathf.Clamp(b.x, 0, 640), -Mathf.Clamp(b.y, 0, 360)), ink, Vector2.zero);
            vh.AddTriangle(n, n + 1, n + 2);
        }
        static void Disk(VertexHelper vh, float cx, float cy, float rx, float ry, Color ink)
        {
            for (float y = -ry; y < ry; y += 2)
            {
                float half = Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow((y + 1) / ry, 2))) * rx;
                Box(vh, Mathf.Round(cx - half), Mathf.Round(cy + y), Mathf.Round(half * 2), 2, ink);
            }
        }
        static void Diamond(VertexHelper vh, float x, float y, float radius, Color ink)
        {
            Box(vh, Mathf.Round(x - radius), Mathf.Round(y), Mathf.Ceil(radius * 2 + 1), 1, ink);
            Box(vh, Mathf.Round(x), Mathf.Round(y - radius), 1, Mathf.Ceil(radius * 2 + 1), ink);
        }
        static void Box(VertexHelper vh, float x, float y, float w, float h, Color ink)
        {
            float right = Mathf.Min(640, x + w), bottom = Mathf.Min(360, y + h);
            x = Mathf.Max(0, x); y = Mathf.Max(0, y);
            w = right - x; h = bottom - y;
            if (w <= 0 || h <= 0) return;
            int n = vh.currentVertCount;
            vh.AddVert(new Vector3(x, -y), ink, Vector2.zero); vh.AddVert(new Vector3(x + w, -y), ink, Vector2.zero);
            vh.AddVert(new Vector3(x + w, -y - h), ink, Vector2.zero); vh.AddVert(new Vector3(x, -y - h), ink, Vector2.zero);
            vh.AddTriangle(n, n + 1, n + 2); vh.AddTriangle(n + 2, n + 3, n);
        }
    }
}
