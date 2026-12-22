using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static Sleigh.PixelUI;

namespace Sleigh
{
    public partial class GameRoot
    {
        // Pickers can replace the entire screen. Observe the real changes after
        // that replacement, without simulating a second roll or touching the save.
        void WithDeckFeedback(Action change, Gift source = null)
        {
            if (!Application.isPlaying || run == null || ScreenName == "Combat" || ScreenName == "LeaveGift")
            { change(); return; }
            var before = new Dictionary<int, bool>(run.bag.Count);
            foreach (var card in run.bag) before[card.Uid] = card.Upgrade;
            change();
            if (run == null || modal || ScreenName == "Combat" || !fx) return;
            int ordinal = 0;
            foreach (var gift in run.bag)
            {
                bool existed = before.TryGetValue(gift.Uid, out var upgraded);
                if (existed && (upgraded || !gift.Upgrade)) continue;
                bool copy = !existed && source != null && source.Id == gift.Id && run.bag.Contains(source);
                StartCoroutine(ShowDeckChange(gift.Copy(), existed, copy ? source.Copy() : null, ordinal++));
            }
        }
        RectTransform FeedbackFace(Gift gift)
        {
            var face = Card(fx, gift, 0, 0);
            face.pivot = new Vector2(.5f, .5f);
            Ensure<CanvasGroup>(face).blocksRaycasts = false;
            return face;
        }
        IEnumerator ShowDeckChange(Gift gift, bool upgrade, Gift copy, int order)
        {
            if (order > 0) yield return Wait(order * .77f);
            bool duplicate = copy != null;
            var center = new Vector2(ScreenName == "Reward" ? 545 : ScreenName == "Shop" ? 96 :
                ScreenName == "Event" ? 133 : 324, ScreenName == "Event" ? 159 : 132);
            var end = new Vector2(445, 12);
            var face = FeedbackFace(gift);
            CardLight(face, gift);
            var group = Ensure<CanvasGroup>(face);
            var tint = upgrade ? Green : RarityInk(gift);
            var note = Label(fx, center.x - 79, center.y + 56, 158,
                duplicate ? "复制年礼" : upgrade ? "年礼升级" : "获得年礼", .94f, tint, 1);
            note.outlined = true; note.SetVerticesDirty();
            string cue = upgrade ? "bell" : duplicate ? "clink" : gift.Def.rarity == 3 && ScreenName != "Reward"
                && ScreenName != "Shop" ? "rare" : "jingle";
            if (reduceMotion)
            {
                PoseCard(face, center, 1, 0);
                sound.Play(cue); yield return Wait(.55f);
            }
            else
            {
                if (upgrade)
                {
                    var original = gift.Copy(); original.Upgrade = false;
                    var old = FeedbackFace(original);
                    group.alpha = 0;
                    yield return Tween(.16f, p =>
                    {
                        PoseCard(old, center, 1, 0);
                        old.localScale = new Vector3(1 - p * p, 1 + .12f * p, 1);
                    });
                    Release(old); group.alpha = 1;
                }
                var twin = duplicate ? FeedbackFace(copy) : null;
                sound.Play(cue);
                Burst(center.x, center.y, tint, 13, true);
                yield return Tween(.21f, p =>
                {
                    float t = BackOut(p);
                    PoseCard(face, center + Vector2.right * (duplicate ? t * 31 : 0),
                        duplicate ? .92f : upgrade ? 1.12f : .22f + .86f * t, duplicate ? -7 * t : 0);
                    if (upgrade) face.localScale = new Vector3(1.12f * t, 1.12f, 1);
                    if (twin) PoseCard(twin, center - Vector2.right * (t * 31), .92f, 7 * t);
                });
                yield return Wait(.22f);
                var start = CardCenter(face);
                float scale = face.localScale.y;
                yield return Tween(.28f, p =>
                {
                    float t = p * p;
                    var path = Vector2.Lerp(start, end, t) + Vector2.down * (Mathf.Sin(Mathf.PI * p) * 22);
                    PoseCard(face, path, Mathf.Lerp(scale, .12f, t), Mathf.Lerp(duplicate ? -7 : 0, -22, t));
                    if (twin) PoseCard(twin, path - Vector2.right * ((1 - t) * 62), Mathf.Lerp(.92f, .1f, t), 7);
                    var c = tint; c.a = 1 - p; note.color = c;
                });
                if (twin) Release(twin);
                Burst(end.x, end.y, Gold, 6);
            }
            Release(note); Release(face);
        }
    }
}
