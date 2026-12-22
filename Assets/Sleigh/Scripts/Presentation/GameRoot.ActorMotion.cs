using System.Collections;
using UnityEngine;
using static Sleigh.PixelUI;
using Fx = Sleigh.FestivalBattleEffects.Style;

namespace Sleigh
{
    public partial class GameRoot
    {
        static bool Boss(Unit u) => u != null && !u.IsPlayer && u.Def != null && u.Def.tier == "boss";
        static bool Solid(ActorVisual a) => Boss(a.frame) || a.Body.Style == ActorStyle.Heavy
            || a.Body.Style == ActorStyle.Beast && a.frame.Id != "viper";
        static Fx AttackInk(BattleCue cue, Gift gift, bool guest)
        {
            if (guest) return Fx.Summon;
            if (cue.frame.IsPlayer)
                return gift == null ? Fx.Slash : FestivalBattleEffects.ForGift(gift.Id, gift.Def.type);
            switch (cue.frame.Id)
            {
                case "jackfrost": case "snowman": case "ornament": case "angel": return Fx.Frost;
                case "lights": case "witch": case "naughtylist": case "slime": return Fx.Seal;
                case "coalgolem": case "jack": case "yeti": case "santa": return Fx.Gong;
                case "viper": case "nutgrunt": case "alpha": case "toysoldier": return Fx.Pierce;
                case "general": case "krampus": case "bat": return Fx.Sweep;
                default: return Fx.Slash;
            }
        }
        static ActorState StrikeType(ActorVisual a, Fx fx, int damage)
        {
            var u = a.frame;
            bool spell = fx == Fx.Frost || fx == Fx.Seal || a.Body.Style == ActorStyle.Caster;
            if (u.Move == "cut" && u.Id == "naughtylist") spell = false;
            if (spell) return ActorState.Cast;
            return Solid(a) || damage >= 14 || fx == Fx.Gong ? ActorState.HeavyAttack : ActorState.Attack;
        }

        // All presentation is driven by the captured combat events. Never reroll damage
        // or select a new target while the simulation is ahead of the visible action.
        IEnumerator PerformStrike(ActorVisual a, BattleCue cue, ActorState state, Fx style, float speed, bool repeat)
        {
            if (reduceMotion || a == null) yield break;
            bool boss = Boss(a.frame), heavy = state == ActorState.HeavyAttack;
            bool swift = a.Body.Style == ActorStyle.Quick, magic = state == ActorState.Cast;
            float side = cue.frame.IsPlayer || cue.frame.Charmed ? 1 : -1;
            float wind = boss ? .36f : magic ? .245f : heavy ? .215f : swift ? .09f : .13f;
            float action = boss ? .16f : heavy ? .124f : swift ? .073f : .094f;
            if (cue.frame.IsPlayer) wind *= .82f;
            if (repeat) wind *= .54f;
            float reach = cue.frame.IsPlayer ? 37 : a.x > 485 && enemyLine.Count > 1 ? 13 : boss ? 41 : swift ? 32 : 25;
            float withdraw = heavy ? 12 : swift ? 10 : 7;
            if (!cue.frame.IsPlayer) sound.Play("windup");
            var focus = new Vector2(a.x + side * a.Width * .32f, 226 - a.Height * .54f);
            if (magic || boss) BattleEffects().Gather(style, focus, wind / speed);
            if (boss && battleScenery) battleScenery.Strike(-side, .48f * ShakeScale);
            yield return Tween(wind / speed, p =>
            {
                a.Body.Show(magic ? ActorState.Cast : ActorState.Prepare, magic ? p * .65f : p);
                a.offsetX = -side * withdraw * EaseOut(p);
                a.offsetY = magic ? -3 * p : 0;
            });
            if (!magic) Burst(a.x - side * 12, 222, Hex(0xffb360), heavy ? 10 : 4, true);
            yield return Tween(action / speed, p =>
            {
                a.Body.Show(state, magic ? .65f + p * .35f : p);
                a.offsetX = side * Mathf.Lerp(-withdraw, magic ? 6 : reach, EaseOut(p));
                a.offsetY = magic ? -3 * (1-p) : -Mathf.Sin(p * Mathf.PI) * (heavy ? 10 : swift ? 6 : 3);
            });
            if (heavy) Land(a, boss, side);
            FestivalFlight(style, cue.unit, cue.target);
            yield return Wait(.12f);
            if (magic) Burst(focus.x, focus.y, FestivalBattleEffects.Ink(style), boss ? 15 : 7, true);
        }

        void Land(ActorVisual a, bool boss, float direction)
        {
            if (reduceMotion) return;
            var feet = new Vector2(a.x + a.offsetX, 225);
            BattleEffects().Footfall(feet, boss);
            Burst(feet.x, feet.y, Gold, boss ? 15 : 7, true);
            stage.Impact(boss ? 5 : 2, boss ? .032f : .012f, direction);
            if (battleScenery) battleScenery.Strike(direction, ShakeScale * (boss ? 1 : .64f));
        }

        IEnumerator SkillPose(ActorVisual a, ActorState state, float seconds, Fx style)
        {
            if (a == null || reduceMotion) yield break;
            var body = a.Body;
            if (state == ActorState.Cast)
            {
                var centre = EffectCenter(a.unit);
                centre.x += (a.frame.IsPlayer || a.frame.Charmed ? 1 : -1) * a.Width * .25f;
                BattleEffects().Gather(style, centre, seconds * .76f);
            }
            yield return Tween(seconds, p => body.Show(state,p));
            if (state == ActorState.Cast)
            {
                body.Recover(0);
                yield return Tween(.085f, body.Recover);
            }
            body.Relax();
        }

        IEnumerator EnemyMove(ActorVisual a, BattleCue cue, float speed)
        {
            Floating(cue.unit, cue.text, cue.frame.Charmed ? Pink : Gold, .9f);
            bool attack = false, defence = false, hostile = false;
            var move = cue.frame.Def.Move(cue.frame.Move);
            foreach (var action in move.actions)
            {
                attack |= action.op == "atk"; defence |= action.op == "def";
                hostile |= action.op == "debuff" || action.op == "add" || action.op == "steal";
            }
            if (a == null || reduceMotion || attack || defence && !hostile && a.Body.Style != ActorStyle.Caster)
            { yield return Wait(.18f / speed); yield break; }
            Fx ink = cue.frame.Id == "jackfrost" ? Fx.Frost : hostile ? Fx.Seal : Fx.Blessing;
            yield return SkillPose(a, ActorState.Cast, (Boss(a.frame) ? .38f : .245f) / speed, ink);
            if (hostile && !cue.frame.Charmed)
            {
                FestivalFlight(ink, cue.unit, battle.Player);
                yield return Wait(.12f);
            }
        }

        IEnumerator Fallen(ActorVisual a, float speed)
        {
            bool boss = Boss(a.frame);
            if (a.hud) a.hud.gameObject.SetActive(false);
            if (!reduceMotion)
            {
                Burst(a.x, 226 - a.Height / 2, White, 18);
                FestivalEffect(Fx.Firecracker, a.unit, 1.32f);
                stage.Impact(boss ? 6 : 3, .025f);
                yield return Tween((boss ? .76f : Solid(a) ? .51f : .39f) / speed, p =>
                {
                    a.Body.Show(ActorState.Death, p);
                    a.flash = Mathf.Max(0, 1 - 3 * p);
                    a.alpha = 1 - Mathf.SmoothStep(0,1,Mathf.Clamp01((p-.5f)*2));
                    a.offsetY = -Mathf.Sin(p * Mathf.PI) * 4;
                });
                BattleEffects().Footfall(new Vector2(a.x,225), boss);
                Burst(a.x, 220, Gold, boss ? 38 : 20, true);
            }
            a.hidden = true;
            Release(a.shadow); Release(a.root); actors.Remove(a.unit);
        }

        IEnumerator Celebration(bool victory)
        {
            if (!victory && actors.TryGetValue(battle.Player, out var hero))
                yield return Fallen(hero, 1);
            if (reduceMotion) yield break;
            yield return Tween(.66f, p =>
            {
                foreach (var a in actors.Values)
                {
                    if (a.hidden || (a.frame.IsPlayer || a.frame.Charmed) != victory) continue;
                    a.Body.Show(ActorState.Victory, p);
                    a.offsetY = -Mathf.Abs(Mathf.Sin(2 * Mathf.PI * p)) * (Solid(a) ? 3 : 7);
                }
            });
            foreach (var a in actors.Values) { a.offsetY = 0; a.Body.Relax(); }
        }

        IEnumerator ChangePhase(ActorVisual a, BattleCue cue)
        {
            sound.Duck(.25f); sound.Play("transform");
            if (a != null)
            {
                if (!reduceMotion)
                {
                    if (a.hud) a.hud.gameObject.SetActive(false);
                    BattleEffects().Gather(Fx.Seal,EffectCenter(a.unit),.55f);
                    yield return Tween(.56f,p =>
                    {
                        a.Body.Show(ActorState.Transform,p*.55f);
                        if (battleScenery) battleScenery.SetEclipse(p);
                        a.flash = .75f * p*p;
                        a.offsetY = -13 * EaseOut(p);
                    });
                    Burst(a.x, 168, Red, 34, true);
                    stage.Flash(Red,.23f,.28f);
                }
                UpdateActorArt(a);
                if (battleScenery) battleScenery.SetEclipse(1);
                if (!reduceMotion)
                {
                    FestivalEffect(Fx.Sweep, a.unit, 1.4f);
                    yield return Tween(.27f,p =>
                    {
                        a.Body.Show(ActorState.Transform,.55f+p*.45f);
                        a.flash=.75f*(1-p); a.offsetY=-13*(1-p*p);
                    });
                    Land(a,true,-1);
                    a.Body.Show(ActorState.HeavyAttack,1);
                    a.Body.Recover(0);
                    yield return Tween(.24f,a.Body.Recover);
                }
                a.offsetY = a.flash = 0; a.Body.Relax(); BuildUnitHud(a);
            }
            sound.Duck(1); yield return Banner("KRAMPUS",cue.text,Red,.83f);
        }
    }
}
