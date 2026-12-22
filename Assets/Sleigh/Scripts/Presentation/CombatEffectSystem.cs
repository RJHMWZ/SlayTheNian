using UnityEngine;
using Fx = Sleigh.FestivalBattleEffects.Style;

namespace Sleigh
{
    // One per stage. Resolve from the recorded action, never from live HP, a
    // localized label or the target's unrelated, possibly newer status list.
    public sealed class CombatEffectSystem
    {
        FestivalBattleEffects field;

        public CombatEffectSystem Bind(FestivalBattleEffects renderer, bool reduced)
        {
            field = renderer;
            field.reduced = reduced;
            return this;
        }

        public void Clear() => field.ClearEffects();

        public static Fx AttackInk(BattleCue cue, Gift gift, string guest)
        {
            if (guest == null && cue.frame.IsPlayer)
                return gift == null ? Fx.Slash : FestivalBattleEffects.ForGift(gift.Id, gift.Def.type);
            switch (guest ?? cue.frame.Id)
            {
                case "lights": return Fx.Lightning;
                case "viper": return guest != null || cue.frame.Move == "fangs" ? Fx.Venom : Fx.Pierce;
                case "jackfrost": case "snowman": case "ornament": case "angel": return Fx.Frost;
                case "witch": case "naughtylist": case "slime": return Fx.Seal;
                case "coalgolem": case "jack": case "yeti": case "santa": return Fx.Gong;
                case "nutgrunt": case "alpha": case "toysoldier": return Fx.Pierce;
                case "general": case "krampus": case "bat": return Fx.Sweep;
                default: return guest == null ? Fx.Slash : Fx.Summon;
            }
        }

        public static Fx DamageInk(string source)
        {
            switch (source)
            {
                case "candles": case "yulelog": return Fx.Flame;
                case "blizzard": case "frostbite": return Fx.Frost;
                case "holly": return Fx.Pierce;
                default: return Fx.Firecracker;
            }
        }

        public void Status(BattleCue cue, Vector2 point)
        {
            switch (cue.effectKey)
            {
                case "candles": field.Play(Fx.Flame, point, point); return;
                case "frostbite": case "chilled": field.Play(Fx.Frost, point, point); return;
                case "brittle": case "soggy": field.Charms(point, false); return;
            }
            if (cue.kind == "buff") field.Charms(point, true);
            else field.Play(cue.kind == "debuff" ? Fx.Seal : Fx.Blessing, point, point);
        }

        public void Play(Fx style, Vector2 from, Vector2 to, bool travelling, float strength = 1)
            => field.Play(style, from, to, travelling, strength);
        public void Trail(Fx ink, Vector2 from, Vector2 to, float seconds, float strength)
            => field.Trail(ink, from, to, seconds, strength);
        public void Across(Fx style, Vector2 from, Vector2 to, float seconds)
            => field.Across(style, from, to, seconds);
        public void Gather(Fx style, Vector2 centre, float seconds) => field.Gather(style, centre, seconds);
        public void Footfall(Vector2 feet, bool heavy)
        {
            field.Footfall(feet, heavy);
            field.Cracks(feet, heavy);
        }
        public void Ward(Vector2 centre, float side, bool forming, bool broken, float strength)
            => field.Ward(centre, side, forming, broken, strength);
        public void Remains(Vector2 centre, ActorStyle kind, bool boss, float side)
            => field.Remains(centre, kind, boss, side);
    }
}
