using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using static Sleigh.PixelUI;

namespace Sleigh
{
    public partial class GameRoot
    {
        PixelLabel hudHp, hudCookies, hudSpirit;
        Image hudLife;
        void LifeGauge(int hp, int max)
        {
            if (!hudLife) return;
            float life = Mathf.Clamp01((float)hp / Mathf.Max(1, max));
            hudLife.rectTransform.sizeDelta = new Vector2(Mathf.Round(64 * life), 3);
            hudLife.color = life <= .25f ? Hex(0xff923e) : Hex(0xf65c58);
        }
        float ambientTimer, ambientFireTimer, mapTarget, mapFling, lastMapDrag;
        RectTransform floatingRelic;
        Gift previewGift;
        string previewPart;
        int previewBaseDamage;
        Unit previousAim;
        int shownHp, shownMaxHp, shownCookies, shownSpirit;
        void UpdateHudNumbers()
        {
            if (!usingVisualNumbers || run == null) return;
            if (!countersValid || shownHp != viewHp || shownMaxHp != viewMaxHp)
            {
                if (hudHp) hudHp.Set(Mathf.Max(0, viewHp) + "/" + viewMaxHp);
                LifeGauge(viewHp, viewMaxHp);
            }
            if ((!countersValid || shownCookies != viewCookies) && hudCookies) hudCookies.Set(viewCookies.ToString());
            if ((!countersValid || shownSpirit != viewSpirit) && hudSpirit)
            {
                string tier = viewSpirit >= 90 ? "Jolly" : viewSpirit >= 70 ? "Festive" : viewSpirit >= 50 ? "Merry" : viewSpirit >= 25 ? "Fading" : "Grim";
                hudSpirit.Set("SPIRIT " + viewSpirit + " " + tier);
                hudSpirit.color = viewSpirit >= 50 ? Green : Pink;
            }
            shownHp = viewHp; shownMaxHp = viewMaxHp; shownCookies = viewCookies; shownSpirit = viewSpirit;
        }
        void TickPresentation()
        {
            if (IsBaking || !Application.isPlaying) return;
            float dt = Time.unscaledDeltaTime;
            if (ScreenName == "Map" && mapContent)
            {
                if (!Input.GetMouseButton(0) && Time.unscaledTime - lastMapDrag > .03f)
                {
                    mapTarget = Mathf.Clamp(mapTarget + mapFling * dt, 0, 1676);
                    mapFling = mapTarget <= 0 || mapTarget >= 1676 ? 0 : mapFling * Mathf.Exp(-8 * dt);
                }
                mapScroll = Mathf.Lerp(mapScroll, mapTarget, 1 - Mathf.Exp(-10 * dt)); mapContent.anchoredPosition = new Vector2(-Mathf.Round(mapScroll), 0);
            }
            if (ScreenName == "Rest" || ScreenName == "Treasure" || ScreenName == "Victory")
            {
                ambientTimer -= dt;
                if (ambientTimer <= 0)
                {
                    ambientTimer = ScreenName == "Victory" ? .65f : ScreenName == "Rest" ? 1f / 15 : 1f / 6;
                    if (ScreenName == "Victory") { if (!reduceMotion) stage.particles.Confetti(new Vector2(UnityEngine.Random.Range(100, 540), UnityEngine.Random.Range(55, 145)), 30); }
                    else if (ScreenName == "Rest") stage.particles.Burst(new Vector2(UnityEngine.Random.Range(343, 375), 206), 2, Hex(0xf08a3c), 30, -140, .9f, true, false);
                    else if (floatingRelic) stage.particles.Burst(new Vector2(UnityEngine.Random.Range(298, 342), UnityEngine.Random.Range(76, 120)), 2, Gold, 20, -10, .6f, false, false);
                }
                if (ScreenName == "Rest") { ambientFireTimer -= dt; if (ambientFireTimer <= 0) { ambientFireTimer = .25f; sound.Play("fire"); } }
            }
            if (ScreenName != "Combat" || battle == null) return;
            TickDrag(dt); TickHand(dt); TickAim();
            if (battleScenery) battleScenery.CameraPan(stage.CameraFeedback.Parallax);
            if (energyOrb)
            {
                float remaining = Mathf.Max(0, energyUntil - Time.unscaledTime);
                energyOrb.rectTransform.localScale = Vector3.one * (reduceMotion ? 1 : 1 + .21f * Mathf.Sin(remaining * Mathf.PI / .27f));
                energyOrb.color = remaining > 0 && rejectUntil > Time.unscaledTime ? Pink : White;
            }
            if (powerButton && !reduceMotion && !busy) powerButton.localScale = Vector3.one * (viewPower >= 100 || !usingVisualNumbers && battle.Power >= 100 ? 1 + .025f * Mathf.Sin(Time.unscaledTime * 5) : 1);
            var player = Display(battle.Player); bool low = player.Hp > 0 && player.Hp < player.MaxHp * .3f;
            stage.lowHealthRoot.gameObject.SetActive(low && !reduceMotion);
            if (low)
            {
                stage.lowHealthRoot.GetComponent<CanvasGroup>().alpha = .6f + .4f * Mathf.Max(0, Mathf.Sin(Time.unscaledTime * 7));
                if (Time.unscaledTime >= heartbeatAt) { heartbeatAt = Time.unscaledTime + .9f; sound.Play("heartbeat"); }
            }
            handViews.TryGetValue(raisedUid, out var raised);
            foreach (var a in actors.Values)
            {
                if (a.meters && a.hud && !a.frame.Charmed)
                {
                    bool covered = raised != null && Mathf.Abs(raised.x - a.x) < 30 + 35 * raised.scale && raised.y - 44 * raised.scale < 254;
                    // Keep health readable when a hand slot rises over a combatant.
                    Vector2 offset = !covered ? Vector2.zero : a.unit.IsPlayer ?
                        new Vector2(raised.x < a.x ? 84 : -84, 0) :
                        new Vector2(0, Mathf.Max(113, a.Height + 23) + (a.hasStatus ? 54 : 36));
                    a.meters.anchoredPosition = offset;
                }
                if (a.hud) a.hud.anchoredPosition = new Vector2(Mathf.Round(a.x + a.laneShift), -232);
                if (a.hearts != null) foreach (var h in a.hearts) if (h) { var c = h.color; c.a = a.alpha; h.color = c; }
            }
        }
        static float HandStep(int count) => Mathf.Min(80, 378f / Mathf.Max(1, count - 1));
        static float HandX(int index, int count) => 310 + (index - (count - 1) * .5f) * HandStep(count);
        static float Approach(float from, float to, float rate) => Mathf.Abs(to - from) < .001f ? to : Mathf.Lerp(from, to, rate);
        int raisedUid = int.MinValue;

        void TickHand(float dt)
        {
            int count = handOrder.Count;
            if (count == 0) return;
            int slots = Mathf.Max(count, dealSlots);
            float mid = (slots - 1) * .5f;
            bool ready = HandAvailable && !dragGhost;
            int raised = queuedGift?.Uid ?? (ready ? selectedGift?.Uid ?? hoveredCard : int.MinValue);
            int hover = -1;
            for (int i = 0; i < count; i++)
                if (handOrder[i].gift.Uid == raised) { hover = i; break; }
            if (raisedUid != raised)
            {
                for (int i = 0; i < count; i++) if (i != hover) handOrder[i].root.SetAsLastSibling();
                if (hover >= 0) handOrder[hover].root.SetAsLastSibling();
                raisedUid = raised;
            }
            float k = reduceMotion ? 1 : 1 - Mathf.Exp(-23 * dt);
            for (int i = 0; i < count; i++)
            {
                var v = handOrder[i];
                float home = HandX(i, slots), off = (i - mid) / Mathf.Max(mid, 3.25f);
                bool hidden = dragGhost && selectedGift?.Uid == v.gift.Uid;
                bool pulse = v.gleamUntil > Time.unscaledTime;
                bool lit = !hidden && (hover == i || pulse);
                if (v.light.gameObject.activeSelf != lit) v.light.gameObject.SetActive(lit);
                float opacity = hidden || v.faceDown ? 0 : v.playable || i == hover ? 1 : .86f;
                if (v.opacity.alpha != opacity) v.opacity.alpha = opacity;
                if (!v.drawing)
                {
                    float x = home, y = 304 + off * off * 8, scale = Mathf.Lerp(.98f, .87f, Mathf.InverseLerp(5, 10, count));
                    float angle = reduceMotion ? 0 : -off * Mathf.Min(10, 6 + count * .45f);
                    if (hover >= 0 && hover != i)
                        x = Mathf.Clamp(x + (i < hover ? -1 : 1) * (count > 6 ? 22 : 14) / Mathf.Abs(i - hover), 114, 506);
                    if (pulse && !reduceMotion) y -= 9 * Mathf.Sin(Mathf.Min(1, (v.gleamUntil - Time.unscaledTime) * 2.1f) * Mathf.PI);
                    if (!reduceMotion && v.gift.Uid == rejectedUid && rejectUntil > Time.unscaledTime)
                        x += Mathf.Sin((rejectUntil - Time.unscaledTime) * 54) * Mathf.Max(0, rejectUntil - Time.unscaledTime - .38f) * 18;
                    if (i == hover)
                    {
                        y = queuedGift != null ? 276 : 275;
                        scale = queuedGift != null ? 1.06f : 1.21f; angle = 0;
                        if (selectedGift != null)
                        {
                            x = AimCardCenter.x; y = 221; scale = .7f;
                        }
                    }
                    if (v.x == x && v.y == y && v.scale == scale && v.rotation == angle && v.slotReady == ready && v.slotCount == slots) continue;
                    v.x = Approach(v.x, x, k); v.y = Approach(v.y, y, k);
                    v.scale = Approach(v.scale, scale, k); v.rotation = Approach(v.rotation, angle, k);
                }
                var pos = new Vector2(v.x, -v.y);
                var rot = Quaternion.Euler(0, 0, v.rotation);
                v.root.anchoredPosition = pos;
                v.root.localScale = new Vector3(v.scale * v.flip, v.scale, 1);
                v.root.localRotation = rot;
                v.slotReady = ready; v.slotCount = slots;

                // Keep the pointer in a stable slot while the illustration rises and neighbours fan out.
                if (v.drawing) continue;
                float width = Mathf.Min(66, HandStep(slots));
                float edge = count > 1 ? (66 - width) * .5f : 0;
                float dx = i == 0 ? -edge * .5f : i == count - 1 ? edge * .5f : 0;
                v.hit.sizeDelta = new Vector2(width + (dx == 0 ? 0 : edge), 93);
                v.hit.localRotation = Quaternion.Inverse(rot);
                v.hit.localScale = Vector3.one / v.scale;
                v.hit.anchoredPosition = v.hit.localRotation * ((new Vector2(home + dx, -310) - pos) / v.scale);
            }
        }
        static bool LikeMatches(string like, Gift gift)
        {
            if (string.IsNullOrEmpty(like)) return false; if (like == "rare") return gift.Def.rarity == 3;
            string value = like.StartsWith("part:", StringComparison.Ordinal) ? gift.ToyPart : gift.Def.type;
            return value != null && like.Length == value.Length + 5 && string.CompareOrdinal(like, 5, value, 0, value.Length) == 0;
        }
        bool previousAimExists;
        CardAimTrail aimTrail;
        void TickAim()
        {
            bool on = HandAvailable && (selectedGift != null && selectedGift.Def.target == "e" || powerAim || potionAim >= 0);
            bool show = on || dragGhost && HandAvailable;
            bool warning = Time.unscaledTime < rejectUntil;
            Vector2 point = dragGhost ? dragPoint : LocalPointer(Input.mousePosition);
            bool inField = InPlayArea(point);
            Unit aim = on && (!dragGhost || inField) ? TargetAt(point) : null;
            if (battleScenery) battleScenery.LookAt(aim != null ? actors[aim].x : 320);
            aimStrip.gameObject.SetActive(show || warning || queuedGift != null);
            if (warning || queuedGift != null)
            {
                aimLabel.color = warning ? Pink : Green;
                aimLabel.Set(warning ? rejectReason : queueText);
                aimDamage = -1;
            }
            targetFrame.gameObject.SetActive(aim != null);
            if (!show && aimTrail) aimTrail.Retract(reduceMotion);
            if (!show && !previousAimExists && previewGift == null) return;
            previousAimExists = show;
            if (aim != null)
            {
                var actor = actors[aim];
                float w = Mathf.Clamp(actor.Width + 8, 62, battle.Units.Count > 2 ? 86 : 138);
                targetFrame.sizeDelta = new Vector2(w, actor.Height + 5);
                targetFrame.anchoredPosition = new Vector2(actor.x - w / 2, -223 + actor.Height);
                point = new Vector2(actor.x, 226 - actor.Height * .5f);
            }
            if (aim != previousAim) { if (aim != null) sound.Play("tick"); previousAim = aim; }
            bool random = selectedGift?.Id == "baubles";
            bool all = selectedGift?.Def.target == "a" || selectedGift?.Id == "offkey" || selectedGift?.Id == "globe";
            if (show)
            {
                if (!aimTrail) aimTrail = Ensure<CardAimTrail>(Acquire(fx, "CardTrail", "Festival targeting ribbon"));
                float sx = powerAim ? 590 : potionAim >= 0 ? 184 + potionAim * 19 : handViews.TryGetValue(selectedGift.Uid, out var card) ? card.x : 326;
                float sy = powerAim ? 268 : potionAim >= 0 ? 22 : handViews.TryGetValue(selectedGift.Uid, out var selected) ? selected.y - 44 * selected.scale : 230;
                if (dragGhost) { sx = dragGhost.anchoredPosition.x; sy = -dragGhost.anchoredPosition.y - dragGhost.localScale.y * 44; }
                aimTrail.Begin(new Vector2(sx, sy), reduceMotion);
                foreach (var foe in battle.Units)
                {
                    if (foe.Dead || foe.Pending || foe.Charmed || !actors.TryGetValue(foe, out var a)) continue;
                    float edge = Mathf.Clamp(a.Width * .45f, 23, 43);
                    if (on && foe != aim) aimTrail.Add(new Vector2(a.x, 223 - a.Height), Gold, true);
                    else if (on) aimTrail.Add(new Vector2(a.x - edge, 226 - a.Height * .54f), Gold);
                    else if (inField && (all || random))
                        aimTrail.Add(new Vector2(a.x - edge - 9, 204), random ? Ice : Gold, sweep: true);
                }
                if (on && aim == null)
                {
                    bool invalid = dragGhost && inField;
                    aimTrail.Add(point, invalid ? Pink : White, false, invalid);
                }
                if (!on && inField && (!all && !random || selectedGift.Id == "globe"))
                    aimTrail.Add(new Vector2(HeroX + 30, 192), Green);
            }
            if (previewGift != selectedGift || selectedGift != null && previewPart != selectedGift.ToyPart)
            {
                if (previewGift != null && previewBaseDamage > 0 && handViews.TryGetValue(previewGift.Uid, out var oldCard))
                {
                    var stat = oldCard.root.Find("Gift value");
                    if (stat) StatText(stat.GetComponent<PixelLabel>(), previewBaseDamage,
                        battle.DamageCalc(Display(battle.Player), null, previewBaseDamage), Hits(previewGift));
                }
                previewGift = selectedGift; previewPart = selectedGift?.ToyPart; previewBaseDamage = 0;
                if (selectedGift != null)
                {
                    selectedGift.Values().TryGetValue("d", out previewBaseDamage);
                    if (selectedGift.Id == "bellybump") previewBaseDamage = battle.Player.Block;
                }
                aimDamage = -1;
            }
            int estimate = 0;
            bool reaction = false;
            foreach (var pair in actors)
            {
                var a = pair.Value; var u = a.frame; if (u == null || u.IsPlayer || u.Charmed || u.Dead) continue;
                int damage = 0, pip = 0; bool loved = false, hated = false;
                if (HandAvailable && selectedGift != null)
                {
                    bool here = selectedGift.Def.target == "e" && pair.Key == aim;
                    if (previewBaseDamage > 0 && (here || selectedGift.Def.target == "a" && selectedGift.Id != "baubles" && InPlayArea(point)))
                        damage = Mathf.Max(0, battle.DamageCalc(Display(battle.Player), u, previewBaseDamage) * Hits(selectedGift) - u.Block);
                    if (here) estimate = damage;
                    var entry = Ledger.Get(u.Id); bool rawLove = LikeMatches(u.Love, selectedGift); loved = rawLove && (entry.love || u.Id == "santa"); hated = !rawLove && LikeMatches(u.Hate, selectedGift) && (entry.hate || u.Id == "santa");
                    if (here) pip = (loved ? 2 : 0) - (hated ? 1 : 0) + (selectedGift.ToyPart == "ribbon" ? 1 : 0); else if (aim != null && hated) pip = -1;
                    if (here && (loved || hated))
                    {
                        reaction = true; stage.reactionIcon.sprite = DB.Sprite("Icon", hated ? "intent_debuff" : "heart"); stage.reactionIcon.rectTransform.anchoredPosition = new Vector2(a.x, -(226 - a.Height - 35 + Mathf.Sin(Time.unscaledTime * 6) * 2));
                    }
                }
                float alpha = reduceMotion ? .7f : .55f + .35f * Mathf.Sin(Time.unscaledTime * 10);
                if (a.previewFill)
                {
                    int lost = Mathf.Min(Mathf.Max(0, u.Hp), damage); a.previewFill.rectTransform.anchoredPosition = new Vector2(-28 + Mathf.Round(56f * (u.Hp - lost) / u.MaxHp), 0);
                    a.previewFill.rectTransform.sizeDelta = new Vector2(Mathf.Round(56f * lost / u.MaxHp), 5); a.previewFill.color = Hex(0xffffff, lost > 0 ? alpha : 0);
                }
                if (a.pipPreview != null)
                    for (int i = 0; i < a.pipPreview.Length; i++)
                    { bool pop = pip > 0 && !u.Soft && i < u.Pips && i >= u.Pips - pip, back = pip < 0 && i == u.Pips; if (a.pipPreview[i]) a.pipPreview[i].color = Hex(back ? 0xff5050 : 0xffffff, pop || back ? alpha : 0); }
            }
            stage.reactionIcon.gameObject.SetActive(reaction);
            if (!show) { aimDamage = -1; return; }
            if (warning) return;
            if (aim != aimUnit || estimate != aimDamage || !on || aim == null)
            {
                if (on && selectedGift != null && previewBaseDamage > 0 && (aim != aimUnit || estimate != aimDamage))
                {
                    var face = dragGhost ? dragGhost : handViews.TryGetValue(selectedGift.Uid, out var picked) ? picked.root : null;
                    var stat = face ? face.Find("Gift value") : null;
                    if (stat) StatText(stat.GetComponent<PixelLabel>(), previewBaseDamage,
                        battle.DamageCalc(Display(battle.Player), aim == null ? null : Display(aim), previewBaseDamage), Hits(selectedGift));
                }
                aimUnit = aim; aimDamage = estimate;
                aimLabel.color = on && aim == null && dragGhost && inField ? Pink : Gold;
                aimLabel.Set(dragGhost && !inField ? "向上拖动出牌"
                    : !on ? random ? "随机敌人  ×3" : all ? selectedGift.Id == "globe" ? "自身和全体敌人" : "全体敌人" : "自身  ·  松开出牌"
                    : dragGhost && aim == null ? "请选择敌人"
                    : aim == null ? "CHOOSE A MONSTER / RIGHT CLICK TO CANCEL"
                    : aim.Soft && !aim.SoftHit && previewBaseDamage > 0 ? "IT WON'T JOIN NOW"
                    : aim.Name + (previewBaseDamage > 0 ? "   预计伤害 " + estimate : ""));
            }
        }
        void Appear(RectTransform rect, float delay = 0, bool scale = false, string revealSound = null)
        {
            if (!rect) return; var cg = PixelUI.Ensure<CanvasGroup>(rect);
            if (!Application.isPlaying || IsBaking) { cg.alpha = 1; return; }
            if (reduceMotion) { cg.alpha = 1; if (revealSound != null) sound.Play(revealSound); return; }
            StartCoroutine(Appearance(rect, cg, delay, scale, revealSound));
        }
        IEnumerator Appearance(RectTransform rect, CanvasGroup cg, float delay, bool scale, string revealSound)
        {
            Vector2 origin = rect.anchoredPosition; Vector3 size = rect.localScale; cg.alpha = 0;
            var slot = rect.GetComponent<PixelPoolElement>();
            int generation = slot ? slot.generation : 0;
            if (delay > 0) yield return Wait(delay);
            yield return Tween(rect == modal ? .13f : .23f, p =>
            {
                if (!rect || !rect.gameObject.activeSelf || slot && slot.generation != generation) return;
                cg.alpha = Mathf.Min(1, p * 1.4f);
                if (revealSound != null && cg.alpha >= .45f && rect.gameObject.activeInHierarchy)
                {
                    sound.Play(revealSound);
                    revealSound = null;
                }
                if (rect != modal) rect.anchoredPosition = origin + Vector2.down * Mathf.Round(6 * (1 - EaseOut(p)));
                if (scale) rect.localScale = size * Mathf.LerpUnclamped(.94f, 1, BackOut(p));
            });
        }
        void DragMap(float delta)
        { MoveMap(delta); mapFling = Mathf.Clamp(delta / Mathf.Max(.01f, Time.unscaledDeltaTime), -1200, 1200); lastMapDrag = Time.unscaledTime; }
    }
}
