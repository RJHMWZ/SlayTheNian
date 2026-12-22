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
        float ambientTimer, ambientFireTimer, mapTarget, mapFling, lastMapDrag;
        RectTransform floatingRelic;
        Gift previewGift;
        string previewPart;
        int previewBaseDamage;
        Unit previousAim;
        void UpdateHudNumbers()
        {
            if (!usingVisualNumbers || run == null) return;
            if (hudHp) hudHp.Set(Mathf.Max(0, viewHp) + "/" + viewMaxHp);
            if (hudCookies) hudCookies.Set(viewCookies.ToString());
            if (hudSpirit) { string tier = viewSpirit >= 90 ? "Jolly" : viewSpirit >= 70 ? "Festive" : viewSpirit >= 50 ? "Merry" : viewSpirit >= 25 ? "Fading" : "Grim"; hudSpirit.Set("SPIRIT " + viewSpirit + " " + tier); hudSpirit.color = viewSpirit >= 50 ? Green : Pink; }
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
            TickHand(dt); TickAim();
            if (powerButton && !reduceMotion && !busy) powerButton.localScale = Vector3.one * (viewPower >= 100 || !usingVisualNumbers && battle.Power >= 100 ? 1 + .025f * Mathf.Sin(Time.unscaledTime * 5) : 1);
            var player = Display(battle.Player); bool low = player.Hp > 0 && player.Hp < player.MaxHp * .3f;
            stage.lowHealthRoot.gameObject.SetActive(low && !reduceMotion);
            if (low)
            {
                stage.lowHealthRoot.GetComponent<CanvasGroup>().alpha = .6f + .4f * Mathf.Max(0, Mathf.Sin(Time.unscaledTime * 7));
                if (Time.unscaledTime >= heartbeatAt) { heartbeatAt = Time.unscaledTime + .9f; sound.Play("heartbeat"); }
            }
            foreach (var a in actors.Values)
            {
                if (a.hud) a.hud.anchoredPosition = new Vector2(Mathf.Round(a.x + a.laneShift), -232);
                if (a.hearts != null) foreach (var h in a.hearts) if (h) { var c = h.color; c.a = a.alpha; h.color = c; }
            }
        }
        static float HandStep(int count) => Mathf.Min(70, 386f / Mathf.Max(1, count - 1));
        static float HandX(int index, int count) => 310 + (index - (count - 1) * .5f) * HandStep(count);
        static float Approach(float from, float to, float rate) => Mathf.Abs(to - from) < .001f ? to : Mathf.Lerp(from, to, rate);
        int raisedUid = int.MinValue;

        void TickHand(float dt)
        {
            int count = handOrder.Count;
            if (count == 0) return;
            float mid = (count - 1) * .5f;
            bool ready = !busy && !modal && !dragGhost;
            int raised = ready ? selectedGift?.Uid ?? hoveredCard : int.MinValue;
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
                float home = HandX(i, count), off = (i - mid) / Mathf.Max(mid, 2);
                float opacity = dragGhost && selectedGift?.Uid == v.gift.Uid ? 0 : busy || v.playable || i == hover ? 1 : .56f;
                if (v.opacity.alpha != opacity) v.opacity.alpha = opacity;
                if (!v.drawing && hitPause <= 0)
                {
                    float x = home, y = 308 + off * off * 4, scale = count > 7 ? .90f : .97f;
                    float angle = reduceMotion ? 0 : -off * 4;
                    if (hover >= 0 && hover != i)
                        x += (i < hover ? -1 : 1) * Mathf.Min(14, 40 / Mathf.Abs(i - hover));
                    if (i == hover)
                    {
                        y = selectedGift != null ? 254 : 278;
                        scale = 1.23f; angle = 0;
                    }
                    if (v.x == x && v.y == y && v.scale == scale && v.rotation == angle && v.slotReady == ready && v.slotCount == count) continue;
                    v.x = Approach(v.x, x, k); v.y = Approach(v.y, y, k);
                    v.scale = Approach(v.scale, scale, k); v.rotation = Approach(v.rotation, angle, k);
                }
                var pos = new Vector2(v.x, -v.y);
                var rot = Quaternion.Euler(0, 0, v.rotation);
                v.root.anchoredPosition = pos;
                v.root.localScale = Vector3.one * v.scale;
                v.root.localRotation = rot;
                v.slotReady = ready; v.slotCount = count;

                // Keep the pointer in a stable slot while the illustration rises and neighbours fan out.
                if (!ready) continue;
                float width = Mathf.Min(66, HandStep(count));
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
        void TickAim()
        {
            bool on = !busy && !modal && (selectedGift != null && selectedGift.Def.target == "e" || powerAim || potionAim >= 0);
            stage.arrowRoot.gameObject.SetActive(on);
            Vector2 point = dragGhost ? dragPoint : LocalPointer(Input.mousePosition);
            Unit aim = on && (!dragGhost || InPlayArea(point)) ? TargetAt(point) : null;
            if (battleScenery) battleScenery.LookAt(aim != null ? actors[aim].x : 320);
            bool show = on || dragGhost && !busy && !modal;
            aimStrip.gameObject.SetActive(show);
            targetFrame.gameObject.SetActive(aim != null);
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
            if (on)
            {
                float sx = powerAim ? 590 : potionAim >= 0 ? 184 + potionAim * 19 : handViews.TryGetValue(selectedGift.Uid, out var card) ? card.x : 326;
                float sy = powerAim ? 268 : potionAim >= 0 ? 22 : handViews.TryGetValue(selectedGift.Uid, out var selected) ? selected.y - 44 * selected.scale : 230;
                if (dragGhost) { sx = AimCardCenter.x; sy = AimCardCenter.y - 29; }
                float cx = (sx + point.x) * .5f, cy = Mathf.Min(sy, point.y) - 70;
                for (int i = 0; i < stage.arrowDots.Length; i++)
                {
                    float t = (i + 1f) / stage.arrowDots.Length, a = 1 - t;
                    var dot = stage.arrowDots[i]; dot.rectTransform.anchoredPosition = new Vector2(a * a * sx + 2 * a * t * cx + t * t * point.x, -(a * a * sy + 2 * a * t * cy + t * t * point.y));
                    dot.color = aim != null ? Gold : White; if (i == stage.arrowDots.Length - 1) dot.rectTransform.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(point.y - cy, point.x - cx) * Mathf.Rad2Deg);
                }
            }
            if (previewGift != selectedGift || selectedGift != null && previewPart != selectedGift.ToyPart)
            {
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
                if (!busy && selectedGift != null)
                {
                    bool here = selectedGift.Def.target == "e" && pair.Key == aim;
                    if (previewBaseDamage > 0 && (here || selectedGift.Def.target == "a" && selectedGift.Id != "baubles" && InPlayArea(point)))
                        damage = Mathf.Max(0, battle.DamageCalc(Display(battle.Player), u, previewBaseDamage) * (selectedGift.Id == "stampede" ? 3 : 1) - u.Block);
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
            if (aim != aimUnit || estimate != aimDamage || !on)
            {
                aimUnit = aim; aimDamage = estimate;
                aimLabel.Set(!on ? InPlayArea(point) ? "松开出牌" : "向上拖动出牌"
                    : aim == null ? "CHOOSE A MONSTER / RIGHT CLICK TO CANCEL"
                    : aim.Soft && !aim.SoftHit && previewBaseDamage > 0 ? "IT WON'T JOIN NOW"
                    : aim.Name + (previewBaseDamage > 0 ? "   预计伤害 " + estimate : ""));
            }
        }
        void Appear(RectTransform rect, float delay = 0, bool scale = false)
        {
            if (!rect) return; var cg = PixelUI.Ensure<CanvasGroup>(rect);
            if (!Application.isPlaying) { cg.alpha = 1; return; }
            StartCoroutine(Appearance(rect, cg, delay, scale));
        }
        IEnumerator Appearance(RectTransform rect, CanvasGroup cg, float delay, bool scale)
        {
            Vector2 origin = rect.anchoredPosition; Vector3 size = rect.localScale; cg.alpha = 0;
            if (delay > 0) yield return Wait(delay);
            yield return Tween(.35f, p => { cg.alpha = p; rect.anchoredPosition = origin + (reduceMotion ? Vector2.zero : Vector2.down * 8 * (1 - EaseOut(p))); if (scale) rect.localScale = reduceMotion ? size : size * Mathf.Lerp(.92f, 1, BackOut(p)); });
        }
        void DragMap(float delta)
        { MoveMap(delta); mapFling = Mathf.Clamp(delta / Mathf.Max(.01f, Time.unscaledDeltaTime), -1200, 1200); lastMapDrag = Time.unscaledTime; }
    }
}
