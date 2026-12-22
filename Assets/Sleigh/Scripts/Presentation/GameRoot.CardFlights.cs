using System.Collections;
using UnityEngine;
using static Sleigh.PixelUI;

namespace Sleigh
{
    public partial class GameRoot
    {
        IEnumerator DealCard(HandVisual card, int index, int slots, float duration, bool generated)
        {
            // Aim at the final slot of this batch. Later launches must never
            // pull an airborne card backwards in the middle of its arc.
            float landingX = HandX(index, slots);
            float sx = generated ? 266 : 30, sy = generated ? 206 : 336;
            RectTransform back = null;
            if (!generated && !reduceMotion)
            {
                back = FestivalInlay.Draw(handRoot, FestivalInlay.Style.CardBack, 0, 0, 66, 88, Gold).rectTransform;
                back.pivot = Vector2.one * .5f;
                card.faceDown = true;
                card.opacity.alpha = 0;
            }
            yield return Tween(duration, p =>
            {
                float t = 1 - (1 - p) * (1 - p);
                float arc = Mathf.Sin(Mathf.PI * p);
                card.x = Mathf.Lerp(sx, landingX, t);
                card.y = Mathf.Lerp(sy, 304, t) - (generated ? 21 : 45) * arc;
                card.rotation = (generated ? -26 : 37) * (1 - t) - 8 * arc;
                card.scale = .17f + .82f * BackOut(p);
                if (back)
                {
                    card.faceDown = p < .44f;
                    card.flip = Mathf.Max(.06f, Mathf.Abs(Mathf.Clamp((p - .44f) * 4, -1, 1)));
                    back.gameObject.SetActive(card.faceDown);
                    if (card.faceDown)
                    {
                        PoseCard(back, new Vector2(card.x, card.y), card.scale, card.rotation);
                        back.localScale = new Vector3(card.scale * card.flip, card.scale, 1);
                    }
                }
            });
            if (back) Release(back);
            card.faceDown = card.drawing = false;
            card.flip = 1;
            if (generated)
            {
                card.gleamUntil = Time.unscaledTime + .5f;
                Burst(card.x, card.y - 21, RarityInk(card.gift), 9);
            }
            sound.Paper(index, true);
        }
        RectTransform TakePlayedCard(Gift gift)
        {
            var card = committedCard; committedCard = null;
            if (!card)
            {
                card = Card(fx, gift, 0, 0, 1, battle);
                card.pivot = new Vector2(.5f, .5f);
                Ensure<CanvasGroup>(card).blocksRaycasts = false;
                CardLight(card, gift);
                if (handViews.TryGetValue(gift.Uid, out var hand))
                    PoseCard(card, new Vector2(hand.x, hand.y), hand.scale, hand.rotation);
                else PoseCard(card, new Vector2(320, 283), .94f, 0);
            }
            RemoveHandVisual(gift.Uid);
            return card;
        }
        IEnumerator FlyPlayedGift(BattleCue cue, RectTransform card)
        {
            var gift = cue.gift;
            var start = CardCenter(card);
            float size = card.localScale.x, angle = Mathf.DeltaAngle(0, card.localEulerAngles.z);
            var style = FestivalBattleEffects.ForGift(gift.Id, gift.Def.type);
            bool attack = gift.Def.type == "atk", power = gift.Def.type == "pow", guest = gift.Def.type == "friend";
            bool spell = !reduceMotion && !attack && style != FestivalBattleEffects.Style.Guard;
            PixelActorImage caster = spell && actors.TryGetValue(battle.Player, out var hero) ? hero.Body : null;
            if (caster)
            {
                var centre = EffectCenter(battle.Player);
                stage.CameraFeedback.Focus(CameraFeedbackSystem.Shot.Skill, centre);
                BattleEffects().Gather(style, centre + Vector2.right * 22, .13f);
            }
            var focus = new Vector2(attack ? 282 : 260, power ? 142 : 166);
            var art = (RectTransform)card.Find("Festival card illustration");
            if (reduceMotion) PoseCard(card, focus, .89f, 0);
            else yield return Tween(attack ? .105f : .135f, p =>
            {
                if (caster) caster.Show(ActorState.Cast, p);
                float t = EaseOut(p);
                var pos = Vector2.Lerp(start, focus, t) + Vector2.down * (Mathf.Sin(p * Mathf.PI) * 10);
                PoseCard(card, pos, Mathf.Lerp(size, 1.02f, t), Mathf.Lerp(angle, attack ? -6 : 0, t));
                if (art)
                {
                    art.localScale = Vector3.one * (1 + t * (guest ? .26f : .16f));
                    if (!guest) art.anchoredPosition = new Vector2(13 - t * 3, -23 + t * 3);
                }
            });
            ApplyCueFrame(cue);
            if (gift.Cost > 0)
            {
                energyUntil = Time.unscaledTime + .27f;
                Burst(24, 289, Gold, 6);
                sound.Play("spend");
            }
            sound.Play("play", comboCount - 1);
            if (!attack && gift.Def.target != "e" && style != FestivalBattleEffects.Style.Guard
                && style != FestivalBattleEffects.Style.Heal && style != FestivalBattleEffects.Style.Summon)
                FestivalEffect(style, battle.Player);
            Burst(focus.x, focus.y, FestivalBattleEffects.Ink(style), 12);
            // Keep the card on stage until its own destination cue, clear of actors.
            if (reduceMotion) yield return Wait(.045f);
            else yield return Tween(.085f, p =>
            {
                if (caster) caster.Recover(p);
                float t = p * p;
                PoseCard(card, Vector2.Lerp(focus, new Vector2(272, 126), t), 1.02f - .56f * t,
                    attack ? -6 * (1 - t) : 0);
            });
            if (caster)
            {
                caster.Relax();
                stage.CameraFeedback.Focus(CameraFeedbackSystem.Shot.Home);
            }
            var light = card.GetComponentInChildren<FestivalInlay>();
            if (light && light.style == FestivalInlay.Style.CardLight) light.gameObject.SetActive(false);
        }
        IEnumerator FinishGift(RectTransform card, string destination)
        {
            var surface = card.GetComponent<CardSurfaceEffects>();
            var group = Ensure<CanvasGroup>(card);
            Vector2 start = CardCenter(card);
            bool consume = destination == "consume", power = destination == "powerGift";
            float scale = card.localScale.x;
            if (!power) sound.Play(consume ? "burn" : "discard");
            if (reduceMotion) yield return Tween(.11f, p => group.alpha = 1 - p);
            else yield return Tween(consume ? .33f : .25f, p =>
            {
                float arc = Mathf.Sin(Mathf.PI * p);
                float t = p * p;
                Vector2 end = consume ? start + Vector2.down * 24 : power ? new Vector2(HeroX, 170) : new Vector2(610, 336);
                var pos = Vector2.Lerp(start, end, t) + Vector2.down * ((power ? 28 : 16) * arc);
                PoseCard(card, pos, consume ? scale + .17f * arc : Mathf.Lerp(scale, .1f, t), consume ? 0 : (power ? 16 : -38) * arc);
                if (surface) surface.SetDissolve(consume ? p : power ? t : Mathf.InverseLerp(.6f, 1, p));
            });
            Release(card);
            if (!power && !consume)
            {
                Burst(610, 336, Gold, 5);
                sound.Paper(0, true);
            }
        }
        IEnumerator DiscardHandVisual(Gift gift, bool melt)
        {
            if (!handViews.TryGetValue(gift.Uid, out var visual)) yield break;
            visual.drawing = true;
            var start = new Vector2(visual.x, visual.y);
            float scale = visual.scale, angle = visual.rotation;
            var surface = visual.root.GetComponent<CardSurfaceEffects>();
            sound.Play(melt ? "burn" : "discard");
            if (!reduceMotion) yield return Tween(.21f, p =>
            {
                visual.x = Mathf.Lerp(start.x, melt ? start.x : 610, p * p);
                visual.y = Mathf.Lerp(start.y, melt ? start.y - 30 : 336, p) - Mathf.Sin(p * Mathf.PI) * 27;
                visual.scale = Mathf.Lerp(scale, melt ? .77f : .15f, p);
                if (melt && surface) surface.SetDissolve(p);
                else visual.rotation = Mathf.Lerp(angle, -47, p);
            });
            if (melt) Burst(start.x, start.y, Hex(0xf08359), 10);
            RemoveHandVisual(gift.Uid);
        }
        IEnumerator Riffle()
        {
            // Face-down miniature envelopes never reveal shuffled deck order.
            var backs = new RectTransform[3];
            for (int i = 0; i < backs.Length; i++)
            {
                var back = FestivalInlay.Draw(fx, FestivalInlay.Style.CardBack, 0, 0, 66, 88, Gold).rectTransform;
                back.pivot = new Vector2(.5f, .5f);
                back.localScale = Vector3.one * .21f;
                backs[i] = back;
            }
            yield return Tween(.32f, p =>
            {
                for (int i = 0; i < backs.Length; i++)
                {
                    float t = Mathf.Clamp01(1.36f * p - i * .18f);
                    float a = Mathf.Sin(t * Mathf.PI);
                    PoseCard(backs[i], new Vector2(Mathf.Lerp(610, 30, t), 336 - (46 + 7 * i) * a),
                        .2f + a * .28f, (i - 1) * 26 * a);
                }
            });
            foreach (var back in backs) Release(back);
            Burst(30, 336, Gold, 10);
        }
    }
}
