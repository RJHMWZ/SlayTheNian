using UnityEngine;

namespace Sleigh
{
    public enum ActorState
    {
        Idle, Breathe, Prepare, Attack, HeavyAttack, Cast, Defend, Hit, CriticalHit,
        Block, Buff, Debuff, Death, Victory, Transform
    }

    public enum ActorStyle { Quick, Fighter, Blade, Heavy, Caster, Wing, Beast, Scroll }

    // Keys are displacements in source pixels and clockwise joint angles in degrees.
    // Forward is positive. Facing and charm mirroring are applied by the renderer.
    public struct ActorPose
    {
        public float chest, lift, nod, reach, raise, wrist, guard, flick, jaw, step, foot, wing, bow;
        public bool blink;
        public static ActorStyle Style(string id)
        {
            switch (id)
            {
                case "gingerling": case "penguin": case "rat": case "rogueelf":
                case "krampimp": case "grumpkin": case "tinsel_idle": return ActorStyle.Quick;
                case "general": case "nutgrunt": case "coalbaron": return ActorStyle.Blade;
                case "coalgolem": case "yeti": case "jack": case "fruitcake": case "creeper": return ActorStyle.Heavy;
                case "idle": case "snowman": case "ornament": case "lights": case "witch": case "jackfrost": case "slime": return ActorStyle.Caster;
                case "bat": case "angel": return ActorStyle.Wing;
                case "rudolph_idle": case "alpha": case "santa": case "krampus": case "viper": return ActorStyle.Beast;
                case "naughtylist": return ActorStyle.Scroll;
                default: return ActorStyle.Fighter;
            }
        }

        public static float Rhythm(ActorStyle style)
        {
            switch (style)
            {
                case ActorStyle.Quick: return 1.36f;
                case ActorStyle.Wing: return 1.12f;
                case ActorStyle.Heavy: return 2.48f;
                case ActorStyle.Beast: return 2.18f;
                case ActorStyle.Caster: case ActorStyle.Scroll: return 2.04f;
                default: return 1.78f;
            }
        }

        public static ActorPose Sample(string id, ActorState state, float p, float clock)
        {
            var s = Style(id);
            bool blade = s == ActorStyle.Blade, winged = s == ActorStyle.Wing;
            bool heavy = s == ActorStyle.Heavy || s == ActorStyle.Beast;
            var k = new ActorPose();
            float beat = Mathf.PI * 2 * clock / Rhythm(s);
            float wave = Mathf.Sin(beat), delayed = Mathf.Sin(beat - .85f);
            float accent = Mathf.Sin(beat * 2.5f + .45f);
            float pulse = Mathf.Sin(p * Mathf.PI), ease = 1 - (1 - p) * (1 - p);
            float wind = blade ? -26 : heavy ? -18 : -22;
            switch (state)
            {
                case ActorState.Idle:
                case ActorState.Breathe:
                    k.lift = (state == ActorState.Breathe ? 1.5f : 1) * wave;
                    k.nod = delayed * (heavy ? 2 : 3);
                    k.chest = Mathf.Sin(beat * .5f) * (s == ActorStyle.Quick ? 1.4f : .8f);
                    k.raise = -delayed; k.wrist = (blade ? 4 : 6) * delayed;
                    k.guard = wave * 5; k.flick = 5 * accent;
                    k.step = s == ActorStyle.Quick ? Mathf.Max(0, accent) * 2 : 0;
                    k.jaw = Mathf.Max(0, delayed) * 2;
                    k.blink = Mathf.Repeat(clock, 3.75f) < .15f;
                    if (winged) k.wing = 19 * Mathf.Sin(beat * 2);
                    if (s == ActorStyle.Scroll) { k.flick = 8 * delayed; k.wrist = 12 * wave; k.guard = 12 * delayed; }
                    if (id == "lights" || id == "ornament") { k.raise = 2 * delayed; k.guard = 11 * accent; }
                    if (id == "jack") { k.lift = 0; k.nod = 4 + 5 * wave; k.jaw = 2 + 2 * accent; }
                    if (id == "idle") { k.wrist = 8 * delayed; k.flick = 6 * wave; k.guard = 4 * delayed; }
                    if (id == "tinsel_idle") { k.raise = -2 * wave; k.wrist = 3 * delayed; k.flick = 8 * accent; }
                    if (id == "rudolph_idle") { k.nod = 3 * delayed; k.jaw = 4 * Mathf.Max(0, wave); k.flick = 10 * accent; }
                    if (id == "viper") { k.chest = 3 * wave; k.nod = 4 * delayed; }
                    break;
                case ActorState.Prepare:
                    k.chest = -3 * ease; k.lift = -(heavy ? 5 : 3) * ease;
                    k.nod = 6 * ease; k.raise = 2 * ease; k.reach = -2 * ease;
                    k.wrist = wind * ease; k.guard = 13 * ease; k.flick = -12 * ease;
                    k.step = 3 * ease; k.wing = 25 * ease; k.jaw = ease * 3;
                    break;
                case ActorState.Attack:
                case ActorState.HeavyAttack:
                    bool slam = state == ActorState.HeavyAttack;
                    float force = slam ? 1.25f : 1;
                    k.chest = Mathf.Lerp(-3, 4 * force, ease);
                    k.lift = Mathf.Lerp(heavy ? -5 : -3, slam ? -2 : 0, ease) + pulse * 3;
                    k.nod = Mathf.Lerp(6, heavy ? 8 : -4, ease);
                    k.reach = Mathf.Lerp(-2, 5 * force, ease); k.raise = 2 + pulse * (slam ? 6 : 4);
                    k.wrist = Mathf.Lerp(wind, blade ? (slam ? 64 : 48) : heavy ? 26 : 34, ease);
                    k.guard = Mathf.Lerp(13, -17, ease); k.jaw = (slam ? 6 : 4) * ease;
                    k.step = 3 * (1 - p) + 3 * pulse; k.foot = ease * 4; k.wing = 25 - ease * 48;
                    k.flick = Mathf.Lerp(-12, 14, p); k.bow = slam ? 4 * ease : 0;
                    if (id == "tinsel_idle")
                    {
                        // Level the tube, then kick the muzzle up against the shoulder.
                        float recoil = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.7f, 1, p));
                        k.wrist -= 19 * recoil; k.reach -= 5 * recoil; k.flick += 10 * recoil;
                    }
                    else if (id == "rudolph_idle")
                    {
                        k.nod += 7 * pulse; k.jaw += 5 * pulse; k.step += 4 * pulse;
                    }
                    else if (id == "idle")
                    {
                        k.raise += 3 * pulse; k.wrist *= .62f; k.guard -= 8 * pulse;
                    }
                    break;
                case ActorState.Cast:
                    float gather = Mathf.Min(1,p * 1.55f);
                    float release = Mathf.Clamp01((p-.66f)*3);
                    k.nod = -6 * gather + 9 * release;
                    k.lift = 2 * pulse; k.chest = -2 * gather + 5 * release;
                    k.raise = 6 * gather - 4 * release; k.reach = 5 * release;
                    k.wrist = -24 * gather + 45 * release; k.guard = 25 * pulse;
                    k.flick = 12 * pulse; k.wing = 28 * pulse; k.jaw = 4 * release;
                    if (id == "idle") { k.raise += 5 * gather; k.wrist *= .38f; }
                    if (id == "rudolph_idle") { k.jaw += 5 * pulse; k.nod -= 6 * pulse; }
                    break;
                case ActorState.Defend:
                case ActorState.Block:
                    float brace = state == ActorState.Block ? 1 - ease : pulse;
                    k.lift = -3 * brace; k.chest = -2 * brace; k.nod = 6 * brace;
                    k.reach = 3 * brace; k.raise = 6 * brace; k.wrist = 28 * brace;
                    k.guard = -23 * brace; k.wing = -17 * brace; k.flick = 6 * brace;
                    break;
                case ActorState.Hit:
                case ActorState.CriticalHit:
                    float shock = (state == ActorState.CriticalHit ? 1.45f : 1) * (1 - ease);
                    if (heavy) shock *= .68f;
                    k.chest = -4 * shock; k.lift = -2 * shock; k.nod = -9 * shock;
                    k.wrist = -21 * shock; k.guard = 18 * shock; k.flick = 14 * shock;
                    k.jaw = shock * 3; k.foot = -3 * shock; k.wing = -25 * shock; k.blink = p < .42f;
                    break;
                case ActorState.Buff:
                case ActorState.Debuff:
                    float up = (state == ActorState.Buff ? 1 : -1) * pulse;
                    k.lift = 3 * up; k.raise = 4 * up; k.guard = 19 * up;
                    k.wrist = -18 * up; k.nod = -7 * up; k.flick = 12 * up; k.wing = 12 * up;
                    k.chest = state == ActorState.Debuff ? Mathf.Sin(p * Mathf.PI * 4) * 2 : 0;
                    break;
                case ActorState.Death:
                    float fall = Mathf.Clamp01((p - .15f) * 1.6f);
                    k.lift = -6 * fall; k.nod = -7 * pulse + 21 * fall;
                    k.chest = -3 * pulse + 5 * fall; k.bow = fall * 28;
                    k.raise = -5 * fall; k.wrist = 46 * fall; k.guard = -25 * fall;
                    k.wing = -41 * fall; k.flick = 23 * fall; k.jaw = 3 * fall;
                    if (s == ActorStyle.Wing)
                    {
                        k.wing = -82 * fall + 23 * pulse;
                        k.nod += 19 * fall; k.bow = 12 * fall;
                    }
                    else if (s == ActorStyle.Caster || s == ActorStyle.Scroll)
                    {
                        k.wrist = -28 * pulse + 63 * fall;
                        k.guard = 30 * pulse; k.flick = -38 * pulse;
                        k.bow = 8 * fall;
                    }
                    else if (heavy)
                    {
                        k.lift -= 5 * fall; k.jaw += 6 * pulse;
                        k.foot = -5 * fall; k.chest = -6 * pulse;
                    }
                    else if (blade) { k.wrist = -70 * fall; k.reach = 9 * fall; }
                    k.blink = p > .32f;
                    break;
                case ActorState.Victory:
                    float cheer = Mathf.Abs(Mathf.Sin(p * Mathf.PI * 2));
                    k.raise = 7 * cheer; k.wrist = (blade ? -14 : -40) * cheer; k.guard = 34 * cheer;
                    k.lift = 3 * cheer; k.nod = -7 * cheer; k.step = 4 * cheer;
                    k.jaw = cheer * 4; k.wing = cheer * 25; k.flick = 12 * accent;
                    break;
                case ActorState.Transform:
                    k.lift = -6 * pulse; k.nod = -11 * pulse;
                    k.jaw = 8 * pulse; k.step = 5 * pulse; k.wrist = -31 * pulse;
                    k.chest = 2 * Mathf.Sin(8 * Mathf.PI * p); k.flick = 19 * accent; k.wing = 17 * pulse;
                    break;
            }
            return k;
        }
    }
}
