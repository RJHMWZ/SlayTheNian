using UnityEngine;
using UnityEngine.UI;
using static Sleigh.PixelUI;

namespace Sleigh
{
    public sealed partial class FestivalBattleEffects
    {
        enum Accent { None, Form, Deflect, Split, Wave, Comet, Ash, Chips, Petals, Finale, Crack, Charm }

        void AddAccent(Accent accent, Style ink, Vector2 from, Vector2 to, float duration, float side, float size)
        {
            if (reduced) return;
            int i = cursor;
            Play(ink, from, to, false, size);
            effects[i].accent = accent; effects[i].life = Mathf.Max(.04f, duration);
            effects[i].side = side;
        }
        public void Trail(Style ink, Vector2 from, Vector2 to, float time, float size)
        {
            if (reduced) return;
            int i = cursor;
            Play(ink, from, to, true, size);
            effects[i].life = Mathf.Max(.042f, time);
        }
        public void Across(Style style, Vector2 from, Vector2 to, float time)
            => AddAccent(style == Style.Blessing ? Accent.Comet : Accent.Wave, style, from, to, time, Mathf.Sign(to.x - from.x), 1);
        public void Ward(Vector2 centre, float side, bool forming, bool broken, float strength)
            => AddAccent(forming ? Accent.Form : broken ? Accent.Split : Accent.Deflect, Style.Guard,
                centre, centre, forming ? .42f : broken ? .39f : .28f, side, strength);
        public void Remains(Vector2 centre, ActorStyle kind, bool boss, float side)
        {
            var shape = boss ? Accent.Finale : kind == ActorStyle.Wing || kind == ActorStyle.Caster ? Accent.Petals
                : kind == ActorStyle.Heavy || kind == ActorStyle.Blade || kind == ActorStyle.Beast ? Accent.Chips : Accent.Ash;
            AddAccent(shape, kind == ActorStyle.Caster ? Style.Frost : Style.Firecracker, centre, centre, boss ? .98f : .61f, side, boss ? 1.35f : 1);
        }

        static void DrawAccent(VertexHelper vh, Effect e, float t, Color ink)
        {
            if (e.accent == Accent.Crack) { Fracture(vh, e, t); return; }
            if (e.accent == Accent.Charm) { Paper(vh, e, t, ink); return; }
            float ease = 1 - (1 - t) * (1 - t);
            Color core = White; core.a = ink.a;
            if (e.accent == Accent.Wave)
            {
                // A gold cutting edge, two ranks of red silk and dust under the leading foot.
                var p = Vector2.Lerp(e.from, e.to, t);
                var silk = Hex(0xeb4936, ink.a);
                for (int j = 0; j < 24; j++)
                {
                    float u = j / 24f;
                    float x = p.x - j * 5 * e.side;
                    float y = p.y + Mathf.Sin(t * 9 - u * 3) * 7 + u * u * 19;
                    Box(vh, x, y, 6, 8 * (1 - u), silk);
                    Box(vh, x, y - 1, 6, 4 * (1 - u), ink);
                    Box(vh, x, y - 1, 5, 2 * (1 - u), core);
                    if (j % 3 == 0) Box(vh, x, 218 - j % 8, 6, 2, ink);
                }
                for (int i = -8; i <= 8; i++)
                    Box(vh, p.x - e.side * .42f * i * i, p.y + i * 3, 6, 4, i % 3 == 0 ? core : ink);
                return;
            }
            if (e.accent == Accent.Comet)
            {
                Vector2 p = Vector2.Lerp(e.from, e.to, t * t);
                Vector2 axis = (e.to - e.from).normalized;
                for (int i = -1; i <= 1; i++)
                {
                    var tip = p + new Vector2(i * 6, 0);
                    Stroke(vh, tip, tip - axis * (i == 0 ? 47 : 29), i == 0 ? 4 : 2, i == 0 ? core : ink);
                }
                Star(vh, p, 9, Gold);
                return;
            }
            if (e.accent == Accent.Form || e.accent == Accent.Deflect || e.accent == Accent.Split)
            {
                bool forming = e.accent == Accent.Form, broken = e.accent == Accent.Split;
                float grow = forming ? Mathf.Min(1, ease * 2) : 1;
                float split = broken ? Mathf.Clamp01((t - .15f) * 1.75f) : 0;
                float radius = (forming ? 13 + grow * 18 : 29 - Mathf.Sin(t * Mathf.PI) * 6) * e.strength;
                var blue = Hex(0x69d7fe, ink.a); var rim = Hex(0x377eac, ink.a * .84f);
                var centre = e.to;
                for (int i = -10; i <= 10; i++)
                {
                    if (Mathf.Abs(i) > grow * 10 || Mathf.Abs(i) < split * 13) continue;
                    float f = i * .1f;
                    float x = centre.x + e.side * (radius * (1 - .47f * f * f) + split * (i % 4) * 4);
                    float y = centre.y + f * (33 + split * 21);
                    Box(vh, x - 3, y, 7, 5, rim);
                    Box(vh, x - 2, y, 5, 4, blue);
                    Box(vh, x, y, 2, 4, core);
                }
                var contact = centre + Vector2.right * (radius * e.side);
                if (forming)
                {
                    Ring(vh, new Vector2(centre.x, 222), 12 + 21 * ease, blue, .22f);
                    for (int j = -1; j <= 1; j += 2) Star(vh, contact + new Vector2(-12 * e.side, j * grow * 25), 4, blue);
                }
                else
                {
                    if (t < .35f) Star(vh, contact, 12 * (1 - t), core);
                    Ring(vh, contact, 7 + 28 * ease, blue, .8f);
                }
                if (broken)
                    for (int i = 0; i < 15; i++)
                    {
                        float theta = i * 2.4f;
                        var chip = contact + new Vector2(Mathf.Cos(theta), Mathf.Sin(theta)) * (6 + ease * (20 + i % 5 * 6));
                        chip.y += t * t * 26;
                        Stroke(vh, chip, chip + new Vector2(i % 6 - 3, i % 2 == 0 ? -6 : 4), 3, blue);
                        Box(vh, chip.x, chip.y, 2, 2, core);
                    }
                return;
            }
            bool finale = e.accent == Accent.Finale;
            if (finale)
            {
                Ring(vh, e.to, (8 + 69 * ease), ink, .81f);
                Ring(vh, new Vector2(e.to.x, 224), 28 + ease * 119, ink, .12f);
                for (int i = 0; i < 10; i++)
                {
                    float angle = i * Mathf.PI * .2f;
                    var axis = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    var point = e.to + axis * (10 + ease * 66);
                    Stroke(vh, point, point + axis * ((1 - t) * 29), 3, ink);
                    Star(vh, point, 5, core);
                }
            }
            for (int i = 0; i < (finale ? 42 : 22); i++)
            {
                float angle = i * 2.39996f + e.variant * .317f;
                float reach = (18 + i % 7 * 6) * e.strength;
                float x = e.to.x + (Mathf.Cos(angle) * reach + e.side * 11) * ease;
                float y = e.to.y + Mathf.Sin(angle) * reach * ease;
                if (e.accent == Accent.Chips) y += t * t * 68 - 20 * t;
                else y -= t * (finale ? 23 : 43);
                y = Mathf.Min(222, y);
                var tint = i % 3 == 0 ? core : i % 3 == 1 ? ink :
                    e.accent == Accent.Petals ? Hex(0x8c9cdb, ink.a) : Hex(0xb52c40, ink.a);
                float w = (1 - t) * (i % 4 + 3);
                Box(vh, x, y, w, w * .8f, tint);
                if (e.accent == Accent.Petals || finale) Box(vh, x + 1, y - 2, w * .6f, w + 2, tint);
                else if (e.accent == Accent.Chips) Box(vh, x - 1, y + w * .65f, w + 1, 2, Hex(0x613343, ink.a));
                else Box(vh, x - 2, y - 2, w + 4, w + 4, Hex(0xa88792, ink.a * .24f));
            }
        }
    }
}
