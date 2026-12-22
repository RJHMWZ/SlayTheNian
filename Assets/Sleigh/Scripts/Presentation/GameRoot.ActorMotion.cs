using System.Collections;
using UnityEngine;
using static Sleigh.PixelUI;
using Shot = Sleigh.CameraFeedbackSystem.Shot;
using Fx = Sleigh.FestivalBattleEffects.Style;

namespace Sleigh
{
    public partial class GameRoot
    {
        static bool Boss(Unit u) => u != null && !u.IsPlayer && u.Def != null && u.Def.tier == "boss";
        static bool Solid(ActorVisual a) => Boss(a.frame) || a.Body.Style == ActorStyle.Heavy
            || a.Body.Style == ActorStyle.Beast && a.frame.Id != "viper";
        static ActorState StrikeType(ActorVisual a, Fx fx, int damage)
        {
            var u = a.frame;
            bool spell = fx == Fx.Lightning || fx == Fx.Frost || fx == Fx.Seal || a.Body.Style == ActorStyle.Caster;
            if (u.Move == "cut" && u.Id == "naughtylist") spell = false;
            if (spell) return ActorState.Cast;
            return Solid(a) || damage >= 14 || fx == Fx.Gong ? ActorState.HeavyAttack : ActorState.Attack;
        }

        // All presentation is driven by the captured combat events. Never reroll damage
        // or select a new target while the simulation is ahead of the visible action.
        IEnumerator PerformStrike(ActorVisual a, BattleCue cue, ActorState state, ImpactBeat beat, float speed, bool guest, bool lastBlow)
        {
            if (reduceMotion || a == null) yield break;
            bool boss = Boss(a.frame), heavy = beat.heavy || state == ActorState.HeavyAttack;
            bool swift = a.Body.Style == ActorStyle.Quick, magic = state == ActorState.Cast;
            float side = beat.side;
            float wind = boss ? .34f : magic ? .225f : heavy ? .235f : swift ? .091f : .126f;
            float action = heavy ? .121f : swift ? .073f : .088f;
            if (cue.frame.IsPlayer && !heavy) wind *= .82f;
            wind *= beat.Pace / speed;
            action *= Mathf.Lerp(.62f, 1, beat.Pace) / speed;
            float reach = cue.frame.IsPlayer ? heavy ? 48 : 37 : a.x > 485 && enemyLine.Count > 1 ? 13 : boss ? 41 : swift ? 32 : 25;
            float withdraw = heavy ? 15 : swift ? 10 : 7;
            var shot = beat.area ? Shot.Wide : lastBlow ? Shot.FinalBlow :
                magic ? Shot.Skill : heavy ? Shot.Heavy : Shot.Light;
            stage.CameraFeedback.Focus(shot, EffectCenter(magic && !lastBlow ? cue.unit : cue.target));
            if (beat.first && !guest)
            {
                if (!cue.frame.IsPlayer || heavy) sound.Play("windup");
                var focus = new Vector2(a.x + side * a.Width * .32f, 226 - a.Height * .54f);
                if (magic || heavy) BattleEffects().Gather(beat.ink, focus, wind);
                if (boss && battleScenery) battleScenery.Strike(-side, .48f * ShakeScale);
                yield return Tween(wind, p =>
                {
                    a.Body.Show(magic ? ActorState.Cast : ActorState.Prepare, magic ? p * .65f : p);
                    a.offsetX = -side * withdraw * EaseOut(p);
                    a.offsetY = magic ? -3 * p : 0;
                });
                if (!magic) Burst(a.x - side * 12, 222, Hex(0xffb360), heavy ? 10 : 4, true);
                sound.StrikeSound(beat, true);
                yield return Tween(action, p =>
                {
                    a.Body.Show(state, magic ? .65f + p * .35f : p);
                    a.offsetX = side * Mathf.Lerp(-withdraw, magic ? 6 : reach, EaseOut(p));
                    a.offsetY = magic ? -3 * (1-p) : -Mathf.Sin(p * Mathf.PI) * (heavy ? 9 : swift ? 6 : 3);
                });
                if (heavy && !magic) BattleEffects().Footfall(new Vector2(a.x + a.offsetX, 225), boss);
            }
            else if (guest)
            {
                var helper = (PixelActorImage)assistingGuest;
                yield return Tween(.08f * beat.Pace / speed, p => helper.Show(ActorState.Prepare, p));
                sound.StrikeSound(beat, true);
                yield return Tween(.08f / speed, p =>
                {
                    helper.Show(heavy ? ActorState.HeavyAttack : ActorState.Attack, p);
                    guestKick = 18 * EaseOut(p);
                    helper.rectTransform.anchoredPosition = new Vector2(guestHomeX + guestKick, -226);
                });
            }

            var to = EffectCenter(cue.target);
            var from = guest ? new Vector2(guestHomeX + guestKick, 182) : EffectCenter(cue.unit);
            from.x += side * (guest ? 15 : a.Width * .29f);
            float travel = Mathf.Max(.045f, beat.Flight / speed);
            if (beat.area && beat.ink == Fx.Blessing)
            {
                // Send a separate comet to each actual recipient, in event order.
                if (!beat.first) travel = .072f / speed;
                BattleEffects().Across(beat.ink, new Vector2(to.x - 66, 71), to, travel);
            }
            else if (beat.area)
            {
                // Extend the same moving edge through the row. Each section takes
                // just long enough for the front to arrive at the next target.
                if (!beat.first) { from = sweepEnd; travel = .057f / speed; }
                from.y = 194; to.y = 194;
                BattleEffects().Across(beat.ink, from, to, travel);
                sweepEnd = to;
            }
            else BattleEffects().Trail(beat.ink, from, to, travel, beat.force);
            float arrival = Time.unscaledTime + travel;
            while (Time.unscaledTime < arrival) yield return null;
        }
        Vector2 sweepEnd;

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
                stage.CameraFeedback.Focus(Shot.Skill, centre);
                centre.x += (a.frame.IsPlayer || a.frame.Charmed ? 1 : -1) * a.Width * .25f;
                BattleEffects().Gather(style, centre, seconds * .76f);
            }
            yield return Tween(seconds, p => body.Show(state,p));
            if (state == ActorState.Cast)
            {
                stage.CameraFeedback.Focus(Shot.Home);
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

        IEnumerator BossEntrance(ActorVisual a)
        {
            // Let the scene iris reveal the stage before the first footfall.
            a.sx = a.sy = 1;
            a.alpha = 0;
            if (a.hud) a.hud.gameObject.SetActive(false);
            while (stage.IsTransitioning) yield return null;
            var centre = EffectCenter(a.unit);
            stage.CameraFeedback.Focus(Shot.Entrance, centre);
            sound.Play("bossRise");
            BattleEffects().Gather(Fx.Gong, centre, .42f);
            yield return Tween(.48f, p =>
            {
                SlideFoes(p);
                a.alpha = Mathf.Min(1, 2.8f * p);
                a.offsetX = 56 * (1 - EaseOut(p));
                a.offsetY = -22 * (1 - p * p);
                a.Body.Show(ActorState.Prepare, p);
            });
            a.alpha = 1;
            a.offsetX = a.offsetY = 0;
            a.Body.Show(ActorState.HeavyAttack, 1);
            Land(a, true, -1);
            sound.Play("bossLand");
            sound.Play("bell", 79);
            yield return Wait(.09f);
            stage.CameraFeedback.Focus(Shot.Home);
            yield return Tween(.25f, a.Body.Recover);
            a.Body.Relax();
            if (a.hud) a.hud.gameObject.SetActive(true);
        }

        IEnumerator Fallen(ActorVisual a, float speed, bool finishingTarget = false)
        {
            ++a.reaction;
            bool boss = Boss(a.frame);
            if (reduceMotion && !a.frame.IsPlayer) sound.Play(boss ? "bossFall" : "death");
            if (a.hud) a.hud.gameObject.SetActive(false);
            float side = a.frame.IsPlayer || a.frame.Charmed ? -1 : 1;
            if (!reduceMotion)
            {
                var kind = a.Body.Style;
                bool solid = Solid(a), wing = kind == ActorStyle.Wing;
                bool floating = kind == ActorStyle.Caster || kind == ActorStyle.Scroll;
                float x = a.offsetX, y = a.offsetY;
                float eclipse = battleScenery ? battleScenery.Eclipse : 0;
                if (boss)
                {
                    stage.CameraFeedback.Focus(Shot.FinalBlow, EffectCenter(a.unit));
                    sound.Duck(.23f); sound.Play("windup");
                    BattleEffects().Gather(Fx.Gong, EffectCenter(a.unit), .54f);
                }
                yield return Wait((boss ? .12f : .054f) / speed);
                float duration = boss ? .49f : solid ? .27f : .17f;
                yield return Tween(duration / speed, p =>
                {
                    a.Body.Show(ActorState.Death, p * .65f);
                    a.offsetX = Mathf.Lerp(x, side * (solid ? 6 : 15), EaseOut(p));
                    a.offsetY = Mathf.Lerp(y, floating ? -12 : 0, p) - Mathf.Sin(p * Mathf.PI) * (wing ? 13 : solid ? 2 : 6);
                    a.flash = (boss ? p * p * .68f : .36f * (1 - p)) * FlashScale;
                });
                var center = EffectCenter(a.unit);
                if (boss)
                {
                    sound.Play("bossFall");
                    stage.CameraFeedback.Focus(Shot.Release); stage.Flash(Gold, .085f, .18f);
                    sound.Duck(.6f);
                    if (battleScenery) battleScenery.Strike(side, ShakeScale);
                }
                else if (finishingTarget && stage.CameraFeedback.Current == Shot.FinalBlow) stage.CameraFeedback.Focus(Shot.Home);
                if (!boss && !a.frame.IsPlayer) sound.Play("death");
                if (solid) BattleEffects().Footfall(new Vector2(center.x, 224), boss);
                stage.Impact(boss ? 8 : solid ? 3 : 1, 0, side);
                BattleEffects().Remains(center, kind, boss, side);
                Burst(center.x, center.y, floating ? Ice : boss ? Gold : Hex(0xffb774), boss ? 40 : 12, true);
                float fallenY = a.offsetY;
                yield return Tween((boss ? .71f : solid ? .38f : .32f) / speed, p =>
                {
                    a.Body.Show(ActorState.Death, .65f + p * .35f);
                    a.offsetY = fallenY + (floating ? -13 * p : 4 * p);
                    a.flash = boss ? (1 - EaseOut(p)) * .68f * FlashScale : 0;
                    a.fray = Mathf.SmoothStep(0, 1, p);
                    a.alpha = 1 - p * p * p;
                    if (boss && battleScenery) battleScenery.SetEclipse(eclipse * (1 - p));
                });
                if (boss) { sound.Duck(1); stage.CameraFeedback.Focus(Shot.Home); yield return Wait(.13f); }
            }
            a.hidden = true;
            Release(a.shadow); Release(a.root); actors.Remove(a.unit);
        }

        IEnumerator Celebration(bool victory)
        {
            if (!victory && actors.TryGetValue(battle.Player, out var hero))
                yield return Fallen(hero, 1, true);
            if (reduceMotion) yield break;
            if (victory) stage.CameraFeedback.Focus(Shot.Victory, EffectCenter(battle.Player));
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
                    stage.CameraFeedback.Focus(Shot.Phase, EffectCenter(a.unit));
                    BattleEffects().Gather(Fx.Seal,EffectCenter(a.unit),.55f);
                    yield return Tween(.56f,p =>
                    {
                        a.Body.Show(ActorState.Transform,p*.55f);
                        if (battleScenery) battleScenery.SetEclipse(p);
                        a.flash = .68f * p*p * FlashScale;
                        a.offsetY = -13 * EaseOut(p);
                    });
                    Burst(a.x, 168, Red, 34, true);
                    stage.CameraFeedback.Focus(Shot.Release);
                    stage.Flash(Red,.085f,.21f);
                }
                UpdateActorArt(a);
                if (battleScenery) battleScenery.SetEclipse(1);
                if (!reduceMotion)
                {
                    FestivalEffect(Fx.Sweep, a.unit, 1.4f);
                    yield return Tween(.27f,p =>
                    {
                        a.Body.Show(ActorState.Transform,.55f+p*.45f);
                        a.flash=.68f*(1-p)*FlashScale; a.offsetY=-13*(1-p*p);
                    });
                    Land(a,true,-1);
                    stage.CameraFeedback.Focus(Shot.Home);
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
