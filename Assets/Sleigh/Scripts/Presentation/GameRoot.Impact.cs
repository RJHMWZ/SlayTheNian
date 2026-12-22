using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using static Sleigh.PixelUI;
using Fx = Sleigh.FestivalBattleEffects.Style;

namespace Sleigh
{
    public partial class GameRoot
    {
        void ContactFeedback(ActorVisual target, BattleCue cue, ImpactBeat beat)
        {
            sound.StrikeSound(beat, false, cue.frame.IsPlayer);
            if (target == null) return;
            var point = EffectCenter(cue.unit);
            float force = beat.force;
            if (!reduceMotion)
            {
                if (beat.absorbed > 0)
                    BattleEffects().Ward(point, -beat.side, false, beat.broken, .98f);
                if (beat.loss > 0)
                {
                    FestivalEffect(beat.ink, cue.unit, force);
                    Burst(point.x, point.y, FestivalBattleEffects.Ink(beat.ink), Mathf.RoundToInt(5 + 10 * force));
                    if (beat.heavy)
                    {
                        BattleEffects().Footfall(new Vector2(point.x, 224), beat.final || beat.lethal);
                        Burst(point.x + 5 * beat.side, 222, Hex(0xffb361), 12, true);
                    }
                }
                if (beat.loss > 0 || beat.absorbed > 0)
                {
                    float strength = beat.blocked ? 1.8f : (beat.heavy ? 5.2f : 3.1f) * force;
                    stage.Impact(strength * (beat.ContinueWave ? .45f : 1), beat.area ? 0 : beat.heavy ? .023f : .009f, beat.side);
                    if (battleScenery) battleScenery.Strike(beat.side, ShakeScale * Mathf.Clamp01(force * .71f));
                    if (cue.frame.IsPlayer && beat.loss > 0) stage.Flash(Hex(0xff3531), beat.heavy ? .076f : .038f, .135f);
                }
            }
            if (beat.absorbed > 0)
            {
                string message = (beat.blocked ? "格挡 " : "吸收 ") + beat.absorbed;
                if (beat.broken) message += "  破盾";
                Vital(target, message, Ice, .89f, VitalKind.Shield, beat.side, false);
            }
            if (!beat.blocked)
                Vital(target, beat.loss.ToString(), cue.frame.IsPlayer ? Pink : beat.heavy ? Gold : White,
                    beat.heavy ? 1.97f + .23f * force : 1.44f + .19f * force, VitalKind.Damage, beat.side, beat.heavy);
        }

        // Only the attacker and the victim hold a pose. The card queue, camera,
        // input, particles and unrelated fighters all keep their own clocks.
        IEnumerator Respond(ActorVisual target, ActorVisual source, ImpactBeat beat, float speed)
        {
            if (target == null) yield break;
            int token = ++target.reaction;
            var reaction = beat.blocked ? ActorState.Block : beat.heavy ? ActorState.CriticalHit : ActorState.Hit;
            float weight = Solid(target) ? .46f : target.Body.Style == ActorStyle.Quick ? 1.1f : 1;
            if (beat.blocked) weight *= .29f;
            float push = beat.side * weight * Mathf.Min(22, (beat.heavy ? 12 : 9) * beat.force);
            if (beat.loss == 0 && !beat.blocked) push = 0;
            float flash = (beat.blocked ? .14f : beat.loss == 0 ? 0 : beat.heavy ? .78f : .59f) * FlashScale;
            bool recover = source != null && source != target && !beat.ContinueWave;
            var guest = recover ? assistingGuest as PixelActorImage : null;
            float start = recover ? source.offsetX : 0;
            if (!reduceMotion)
            {
                target.Body.Show(reaction, 0);
                target.flash = flash;
                target.offsetX = push * .31f;
                target.Tick(false);
                if (beat.loss > 0 || beat.absorbed > 0) yield return Wait(beat.Hold / speed);
            }
            if (token != target.reaction) yield break;
            if (recover) source.Body.Recover(0);
            if (guest) guest.Recover(0);
            if (beat.last && stage.CameraFeedback.Current != CameraFeedbackSystem.Shot.FinalBlow)
                stage.CameraFeedback.Focus(CameraFeedbackSystem.Shot.Home);
            float duration = beat.heavy ? .205f : .149f;
            if (beat.Middle) duration *= .63f;
            if (beat.ContinueWave) duration = .164f;
            if (!reduceMotion) yield return Tween(duration / speed, p =>
            {
                if (target.reaction != token || target.hidden) return;
                float t = beat.lethal ? p * .32f : p;
                target.Body.Show(reaction, t);
                target.flash = Mathf.Max(0, 1 - p * 3.55f) * flash;
                // Sharp outward impulse, then a damped return with a small overshoot.
                float kick = t < .23f ? .31f + .69f * EaseOut(t / .23f) : 1 - BackOut((t - .23f) / .77f);
                target.offsetX = push * kick;
                target.offsetY = -Mathf.Sin(t * Mathf.PI) * (beat.heavy ? 8 : 2.5f) * weight;
                if (recover)
                {
                    source.offsetX = start * (1 - EaseOut(p));
                    source.Body.Recover(p);
                }
                if (guest)
                {
                    guest.rectTransform.anchoredPosition = new Vector2(guestHomeX + guestKick * (1 - EaseOut(p)), -226);
                    guest.Recover(p);
                }
            });
            if (token != target.reaction) yield break;
            target.flash = 0;
            if (!beat.lethal || target.frame.Id == "santa")
            {
                target.offsetX = target.offsetY = 0;
                target.Body.Relax();
            }
            if (recover) { source.offsetX = source.offsetY = 0; source.Body.Relax(); }
            if (guest) { guest.Relax(); guestKick = 0; }
        }

        IEnumerator ReflectDuringSwing(ActorVisual actor)
        {
            int id = ++actor.reaction;
            yield return Tween(.079f, p =>
            {
                if (actor.reaction == id && !actor.hidden) actor.flash = .53f * (1 - p) * FlashScale;
            });
        }

        IEnumerator VictoryRibbon(string subtitle)
        {
            var panel = Acquire(fx, "VictoryRibbon", "Victory scroll", 320, 83, 270, 58);
            panel.pivot = new Vector2(.5f, .5f);
            var group = Ensure<CanvasGroup>(panel); group.blocksRaycasts = false;
            FestivalInlay.Draw(panel, FestivalInlay.Style.Panel, 0, 0, 270, 58, Gold);
            FestivalInlay.Draw(panel, FestivalInlay.Style.Badge, 11, 6, 248, 27, Hex(0x831e33));
            Sprite(panel, "Icon", "gift", 30, 20);
            Sprite(panel, "Icon", "gift", 240, 20);
            Label(panel, 43, 10, 184, "VICTORY!", 1.45f, Gold, 1);
            Label(panel, 5, 38, 260, subtitle, .91f, White, 1);
            yield return Tween(.22f, t =>
            {
                group.alpha = EaseOut(t);
                if (!reduceMotion) panel.anchoredPosition = new Vector2(320, -83 + 22 * (1 - BackOut(t)));
            });
            yield return Wait(.67f);
            yield return Tween(.14f, t => group.alpha = 1 - t);
            Release(panel);
        }

        IEnumerator Restore(ActorVisual actor, BattleCue cue, float speed)
        {
            bool heal = cue.kind == "heal";
            var frame = cue.frame;
            if (frame == null) yield break;
            var centre = EffectCenter(actor.unit);
            int end = heal ? frame.Hp : frame.Block;
            int start = Mathf.Max(0, end - cue.n);
            int last = -1;
            if (heal)
            {
                actor.restoring = true;
                FestivalEffect(Fx.Heal, cue.unit);
                Vital(actor, "+" + cue.n, Green, 1.44f, VitalKind.Heal, 0, false);
                if (!string.IsNullOrEmpty(cue.text)) Floating(cue.unit, cue.text, Green, .81f);
            }
            else
            {
                if (!reduceMotion) BattleEffects().Ward(centre, frame.IsPlayer || frame.Charmed ? 1 : -1, true, false, 1);
                Vital(actor, "+" + cue.n + " 护甲", Ice, 1, VitalKind.Shield, 0, false);
            }
            void Show(float p)
            {
                float amount = Mathf.Lerp(start, end, Mathf.SmoothStep(0, 1, p));
                int current = Mathf.RoundToInt(amount);
                if (heal && actor.healthFill)
                {
                    float width = Mathf.Round(56 * amount / frame.MaxHp);
                    actor.healthFill.rectTransform.sizeDelta = actor.ghostFill.rectTransform.sizeDelta = new Vector2(width, 5);
                    actor.healthEdge.rectTransform.sizeDelta = new Vector2(width, 1);
                    actor.ghost = amount;
                }
                if (last != current)
                {
                    if (heal)
                    {
                        if (actor.hpLabel) actor.hpLabel.Set(current + "/" + frame.MaxHp);
                        if (frame.IsPlayer && hudHp) hudHp.Set(current + "/" + frame.MaxHp);
                    }
                    else if (actor.shieldLabel) actor.shieldLabel.Set(current.ToString());
                    last = current;
                }
                if (!reduceMotion)
                {
                    actor.Body.Show(heal ? ActorState.Buff : ActorState.Defend, p);
                    if (heal) actor.offsetY = -3 * Mathf.Sin(p * Mathf.PI);
                    else if (actor.shieldLabel) actor.shieldLabel.color = Color.Lerp(Ice, White, Mathf.Sin(p * Mathf.PI));
                }
            }
            if (!reduceMotion)
            {
                Show(0);
                yield return Tween((heal ? .41f : .28f) / speed, Show);
            }
            else Show(1);
            actor.restoring = false; actor.offsetX = actor.offsetY = 0; actor.Body.Relax();
        }

        enum VitalKind { Damage, Shield, Heal }
        void Vital(ActorVisual a, string text, Color ink, float size, VitalKind kind, float side, bool heavy)
        {
            bool damage = kind == VitalKind.Damage;
            int lane = 0;
            if (damage)
            {
                lane = a.numberLane = Time.unscaledTime < a.numberUntil ? (a.numberLane + 1) % 3 : 0;
                a.numberUntil = Time.unscaledTime + .68f;
            }
            float x = a.x + (damage ? side * (lane == 1 ? -24 : lane == 2 ? 32 : 6) : 0);
            float y = damage ? 226 - Mathf.Clamp(a.Height * .68f, 43, 77) + (lane == 1 ? 13 : lane == 2 ? 7 : -6) :
                kind == VitalKind.Heal ? 171 : 210;
            float half = Mathf.Max(18, PixelLabel.Measure(text, size) * .6f + 7);
            x = Mathf.Clamp(x, half + 5, 635 - half);
            RectTransform visual;
            if (kind == VitalKind.Shield)
            {
                float width = Mathf.Ceil(2 * half);
                visual = Acquire(fx, "ShieldMessage", "Shield feedback", x, y, width, 19);
                visual.pivot = new Vector2(.5f, .5f);
                FestivalInlay.Draw(visual, FestivalInlay.Style.Badge, 0, 0, width, 19, Hex(0x13213b, .96f));
                Label(visual, 0, 4, width, text, size, ink, 1);
            }
            else
            {
                // Leave the eyes, the incoming intent, and each prior hit visible.
                if (damage)
                {
                    x = Mathf.Clamp(a.x + side * (lane == 1 ? -25 : lane == 2 ? 5 : 26), half + 5, 635 - half - 15);
                    y = Mathf.Max(151, y) + (lane == 2 ? 10 : 0);
                }
                else { x += a.unit.IsPlayer ? -33 : 30; y = 177; }
                visual = ImpactDigits.Create(fx, text, ink, heavy, x, y);
            }
            StartCoroutine(FloatVital(visual, x, y, side, kind, heavy));
        }
        IEnumerator FloatVital(RectTransform label, float x, float y, float side, VitalKind kind, bool heavy)
        {
            var slot = label.GetComponent<PixelPoolElement>(); int generation = slot.generation;
            var group = Ensure<CanvasGroup>(label); group.blocksRaycasts = false;
            float time = heavy ? .87f : kind == VitalKind.Heal ? .99f : .69f;
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / time)
            {
                if (!label || generation != slot.generation) yield break;
                if (!reduceMotion)
                {
                    bool damage = kind == VitalKind.Damage;
                    float pop = Mathf.Sin(Mathf.Min(1, t * 3.8f) * Mathf.PI);
                    float drift = damage ? side * (heavy ? 15 : 10) * EaseOut(t) : 0;
                    float rise = damage ? EaseOut(t) * 19 - 10 * t * t : kind == VitalKind.Heal ? t * 38 : 9 * EaseOut(t);
                    label.localScale = Vector3.one * (1 + pop * (heavy ? .31f : damage ? .26f : .13f));
                    label.anchoredPosition = new Vector2(Mathf.Round(x + drift), -Mathf.Round(y - rise));
                }
                group.alpha = Mathf.Clamp01((1 - t) * 3.6f);
                yield return null;
            }
            if (label && slot.generation == generation) Release(label);
        }
    }
}
