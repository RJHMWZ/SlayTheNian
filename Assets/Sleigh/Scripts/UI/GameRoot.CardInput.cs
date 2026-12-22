using UnityEngine;
using UnityEngine.UI;
using static Sleigh.PixelUI;

namespace Sleigh
{
    public partial class GameRoot
    {
        // Model resolution is synchronous. A single cancellable intention may be held
        // while the first set of cues plays. Never resolve two cue streams at once.
        bool acceptingNext;
        Gift queuedGift;
        Unit queuedTarget;
        RectTransform committedCard;
        float tilt, tiltSpeed, lastDragTime, rejectUntil, energyUntil;
        int rejectedUid = int.MinValue;
        string rejectReason, queueText;
        bool HandAvailable => !modal && (!busy || acceptingNext) && queuedGift == null;
        internal bool AcceptCardPointer(Vector2 screen)
        {
            if (!acceptingNext || !HandAvailable) return false;
            var p = LocalPointer(screen);
            return p.x >= 79 && p.x <= 543 && p.y >= 260 && p.y <= 360 ||
                   selectedGift != null && InPlayArea(p);
        }
        static Color RarityInk(Gift gift)
        {
            switch (gift.Def.rarity)
            {
                case 2: return Hex(0x68f3db);
                case 3: return Hex(0xffbb41);
                case 4: return Hex(0xff90be);
                case 9: return Hex(0xb38cd3);
                default: return Hex(0xffe8ad);
            }
        }
        static RectTransform CardLight(RectTransform parent, Gift gift)
        {
            var light = FestivalInlay.Draw(parent, FestivalInlay.Style.CardLight, 0, 0, 66, 88, RarityInk(gift)).rectTransform;
            light.SetAsFirstSibling();
            return light;
        }
        static Vector2 CardCenter(RectTransform card) => Vector2.Scale(card.anchoredPosition, new Vector2(1, -1));
        static void PoseCard(RectTransform card, Vector2 center, float scale, float angle)
        {
            card.anchoredPosition = new Vector2(center.x, -center.y);
            card.localScale = Vector3.one * scale;
            card.localRotation = Quaternion.Euler(0, 0, angle);
        }
        static void CopyPose(HandVisual v, RectTransform card)
        {
            Vector2 center = CardCenter(card);
            v.x = center.x; v.y = center.y; v.scale = card.localScale.x;
            v.rotation = Mathf.DeltaAngle(0, card.localEulerAngles.z);
        }
        void RejectCard(Gift gift, bool target)
        {
            if (gift == null) return;
            bool cost = !target && !gift.Def.flags.Contains("u") && gift.Cost > battle.Energy;
            rejectedUid = gift.Uid; rejectUntil = Time.unscaledTime + .68f;
            rejectReason = target ? "请选择敌人" : cost ? "喜气不足" : "无法打出这张牌";
            if (cost) energyUntil = Time.unscaledTime + .27f;
            HideTip(); sound.Play("error");
        }
        void MoveDrag(Vector2 p)
        {
            float dt = Mathf.Max(.008f, Time.unscaledTime - lastDragTime);
            float dx = p.x - dragPoint.x;
            if (!reduceMotion && Mathf.Abs(dx) > .1f)
            {
                tilt = Mathf.Lerp(tilt, Mathf.Clamp(-dx / dt * .015f, -9, 9), .66f);
                tiltSpeed = 0;
            }
            lastDragTime = Time.unscaledTime;
            dragPoint = p;
            // No lag at pickup or over the hand. Fold toward the gap between
            // the combatants as the cursor clears the hand, keeping targets visible.
            TickDrag(Time.unscaledDeltaTime);
        }
        void TickDrag(float dt)
        {
            if (!dragGhost) return;
            float aim = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(275, 232, dragPoint.y));
            Vector2 center = new Vector2(Mathf.Clamp(dragPoint.x, 34, 606), Mathf.Clamp(dragPoint.y - 12, 58, 316));
            Vector2 anchor = AimCardCenter + new Vector2(Mathf.Clamp((dragPoint.x - 320) * .09f, -19, 19), -6);
            if (Time.unscaledTime - lastDragTime > .022f)
                tilt = Mathf.SmoothDamp(tilt, 0, ref tiltSpeed, .065f, Mathf.Infinity, dt);
            float k = reduceMotion || aim == 0 ? 1 : 1 - Mathf.Exp(-36 * dt);
            PoseCard(dragGhost, Vector2.Lerp(CardCenter(dragGhost), Vector2.Lerp(center, anchor, aim), k),
                Mathf.Lerp(dragGhost.localScale.x, Mathf.Lerp(1.03f, .68f, aim), k), reduceMotion ? 0 : tilt);
        }
        void DropPreview()
        {
            if (!dragGhost) return;
            if (selectedGift != null && handViews.TryGetValue(selectedGift.Uid, out var v))
            {
                CopyPose(v, dragGhost); v.opacity.alpha = 1;
                PoseCard(v.root, new Vector2(v.x, v.y), v.scale, v.rotation);
            }
            Release(dragGhost); dragGhost = null;
        }
        void SelectGift(Gift gift)
        {
            if (dragGhost || !HandAvailable || gift == null || !handViews.TryGetValue(gift.Uid, out var v) || v.drawing) return;
            if (!battle.Playable(gift)) { RejectCard(gift, false); return; }
            rejectUntil = 0;
            if (gift.Def.target != "e") { PlayGift(gift, null); return; }
            selectedGift = selectedGift == gift ? null : gift;
            powerAim = false; potionAim = -1; hoveredCard = int.MinValue;
            sound.Play("pick"); HideTip();
        }
        void PlayGift(Gift gift, Unit target)
        {
            if (!HandAvailable || gift == null) return;
            HideTip();
            bool invalid = gift.Def.target == "e" &&
                (target == null || target.Dead || target.Pending || target.Charmed || !battle.Units.Contains(target));
            if (invalid || !battle.Playable(gift))
            {
                DropPreview(); selectedGift = null; RejectCard(gift, invalid); return;
            }
            if (busy)
            {
                DropPreview(); queuedGift = gift; queuedTarget = target;
                queueText = "下一张  " + gift.Name + "  ·  右键取消";
                sound.Play("pick");
            }
            else
            {
                if (!battle.Play(gift, target)) { DropPreview(); RejectCard(gift, false); selectedGift = null; return; }
                committedCard = dragGhost; dragGhost = null;
            }
            rejectUntil = 0; selectedGift = null; powerAim = false; potionAim = -1;
            hoveredUnit = null; hoveredCard = int.MinValue;
            if (!busy) PlayBattleCues();
        }
        void PlayQueued()
        {
            if (queuedGift == null) return;
            Gift gift = queuedGift; Unit target = queuedTarget;
            queuedGift = null; queuedTarget = null;
            if (battle.PlayerPhase && !battle.Ended && !modal) PlayGift(gift, target);
        }
        void CancelAim()
        {
            if (busy && !acceptingNext) return;
            DropPreview(); ResetPointerInteraction(); sound.Play("whiff");
        }
    }
}
