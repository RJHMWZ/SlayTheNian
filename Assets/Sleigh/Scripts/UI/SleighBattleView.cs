using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static Sleigh.PixelUI;

namespace Sleigh
{
    public partial class GameRoot
    {
        Gift selectedGift;
        BattleScenery battleScenery;
        const float HeroX = 169;
        static readonly Vector2 AimCardCenter = new Vector2(266, 230);
        readonly List<ActorVisual> enemyLine = new List<ActorVisual>(3);
        Unit hoveredUnit;
        bool powerAim;
        int potionAim = -1;
        RectTransform dragGhost, handRoot, battleControls;
        GraphicRaycaster handRaycaster;
        int dragPointer = int.MinValue;
        PixelLabel orbNumber, drawNumber, discardNumber, consumedNumber, comboNumber;
        Image powerFill, energyOrb;
        bool orbLit;
        GameObject actorPrefab;
        Vector2 dragPoint;
        readonly Dictionary<int, HandVisual> priorHand = new Dictionary<int, HandVisual>(10);
        RectTransform aimStrip, targetFrame;
        PixelLabel aimLabel;
        int controlsPower, controlsTurn;
        int aimDamage = -1;
        Unit aimUnit;
        Image assistingGuest;
        float guestHomeX, guestKick;
        RectTransform powerButton;
        readonly Dictionary<Unit, Unit> displayedUnits = new Dictionary<Unit, Unit>();
        readonly Dictionary<int, HandVisual> handViews = new Dictionary<int, HandVisual>();
        readonly List<Gift> presentedHand = new List<Gift>(10);
        readonly List<HandVisual> handOrder = new List<HandVisual>(10);
        readonly Dictionary<Material, Material> actorMaterials = new Dictionary<Material, Material>();
        int hoveredCard = int.MinValue, comboCount, dealSlots;
        float heartbeatAt;
        bool usingVisualNumbers;
        int viewHp, viewMaxHp, viewEnergy, viewPower, viewCookies, viewSpirit, viewDraw, viewDiscard, viewConsumed;

        sealed class HandVisual
        { public Gift gift; public RectTransform root, light; public float gleamUntil; public PixelLabel cost; public RectTransform hit; public Hotspot button; public CanvasGroup opacity; public bool playable, slotReady; public int slotCount; public float x, y, rotation, scale = 1; public bool drawing, faceDown; public float flip = 1; }
        sealed class ActorVisual
        {
            static readonly int FrayProperty = Shader.PropertyToID("_Fray");
            public float fray;
            float lastFray = float.NaN;
            static readonly int FlashProperty = Shader.PropertyToID("_Flash");
            public Unit unit, frame; public RectTransform root, hud, meters, shadow; public float nextFloat, slide, laneShift; public int floatLane, numberLane, reaction; public float numberUntil;
            public bool restoring, hasStatus;
            public Image art, ghostFill, healthFill, healthEdge, previewFill;
            public Image[] hearts, pips, pipPreview; public PixelLabel hpLabel, intentLabel, shieldLabel;
            public float x, y = 226, offsetX, offsetY, sx = 1, sy = 1, alpha = 1, flash, ghost, ghostDelay, allyWidth = 76;
            public bool hidden;
            public PixelActorImage Body => (PixelActorImage)art;
            float lastFlash = float.NaN;
            public float Height => art ? art.rectTransform.sizeDelta.y : 70;
            public float Width => art ? art.rectTransform.sizeDelta.x : 60;
            public void Tick(bool reduced)
            {
                if (!root || hidden || !art) return;
                float dt = Time.unscaledDeltaTime;
                root.anchoredPosition = new Vector2(Mathf.Round(x + (reduced ? 0 : offsetX)), -Mathf.Round(y + (reduced ? 0 : offsetY)));
                root.localScale = reduced ? Vector3.one : new Vector3(sx, sy, 1);
                if (shadow)
                {
                    float attachment = reduced ? 1 : Mathf.Clamp01(alpha + offsetY / 65);
                    shadow.anchoredPosition = new Vector2(Mathf.Round(x + (reduced ? 0 : offsetX)), -226);
                    shadow.localScale = new Vector3(attachment * Mathf.Min(1, Mathf.Abs(sx)), attachment, 1);
                }
                art.color = new Color(1, 1, 1, alpha);
                float visibleFlash = reduced ? 0 : flash;
                if (lastFlash != visibleFlash)
                {
                    if (art.material && art.material.HasProperty(FlashProperty)) art.material.SetFloat(FlashProperty, visibleFlash);
                    lastFlash = visibleFlash;
                }
                float erosion = reduced ? 0 : fray;
                if (lastFray != erosion)
                {
                    if (art.material && art.material.HasProperty(FrayProperty)) art.material.SetFloat(FrayProperty, erosion);
                    lastFray = erosion;
                }
                if (frame != null && ghostFill && !restoring)
                {
                    if (ghost > frame.Hp) { ghostDelay += dt; if (ghostDelay > .35f) ghost = Mathf.Max(frame.Hp, ghost - dt * frame.MaxHp * .9f); }
                    else { ghost = frame.Hp; ghostDelay = 0; }
                    ghostFill.rectTransform.sizeDelta = new Vector2(Mathf.Round(56 * Mathf.Max(0, ghost) / frame.MaxHp), 5);
                }
            }
        }
        Unit Display(Unit u) => displayedUnits.TryGetValue(u, out var f) ? f : u;
        public void StartBattle(string[] ids, string kind)
        {
            NewScreen("Combat", kind == "boss" ? "boss" : "battle"); TiledBackground(boss: kind == "boss");
            battle = new Battle(run, ids, kind); presentedHand.Clear(); usingVisualNumbers = true; comboCount = 0;
            viewHp = run.hp; viewMaxHp = run.maxHp; viewCookies = run.cookies; viewSpirit = run.spirit;
            viewEnergy = 0; viewPower = 40; viewDraw = run.bag.Count; viewDiscard = viewConsumed = 0;
            var player = battle.Player.Snapshot(); player.Status.Clear(); player.Block = 0; displayedUnits[battle.Player] = player;
            foreach (var cue in battle.Cues) if (cue.kind == "spawn") displayedUnits[cue.unit] = cue.frame;
            AddActor(battle.Player);
            foreach (var e in battle.Units) { var a = AddActor(e); if (!reduceMotion) a.sx = a.sy = .01f; }
            AlignFoes();
            RefreshBattleUI();
            if (Application.isPlaying) { var a = actors[battle.Player]; if (!reduceMotion) { a.x = -40; StartCoroutine(Tween(.5f, p => a.x = Mathf.Lerp(-40, HeroX, EaseOut(p)))); } PlayBattleCues(); }
        }
        // Keep the model's X and slot indices for summon selection and replay. Only move
        // the presentation, including hit areas and effect endpoints, when a foe arrives.
        void AlignFoes()
        {
            enemyLine.Clear();
            foreach (var unit in battle.Units)
            {
                if (!actors.TryGetValue(unit, out var a) || a.frame.Dead || a.frame.Charmed) continue;
                int order = 0;
                while (order < enemyLine.Count && enemyLine[order].frame.X <= a.frame.X) order++;
                enemyLine.Insert(order, a);
            }
            for (int i = 0; i < enemyLine.Count; i++)
            {
                var a = enemyLine[i];
                float mark = enemyLine.Count == 1 ? 453 : enemyLine.Count == 2 ? 390 + i * 132 : 352 + i * 106;
                a.slide = a.hud && !reduceMotion ? a.x - mark : 0;
                a.x = mark;
            }
        }
        void SlideFoes(float progress)
        {
            foreach (var foe in enemyLine)
                foe.laneShift = foe.offsetX = foe.slide * (1 - EaseOut(progress));
        }
        void AlignAllies()
        {
            int count = 0;
            foreach (var actor in actors.Values)
                if (actor.frame.Charmed && !actor.frame.Dead) count++;
            foreach (var actor in actors.Values)
            {
                if (!actor.frame.Charmed || actor.frame.Dead) continue;
                int slot = actor.frame.Slot;
                actor.x = count == 1 ? 76 : count == 2 ? 90 - slot * 56 : 97 - slot * 38;
                actor.allyWidth = count == 1 ? 76 : count == 2 ? 52 : 35;
                FitActor(actor);
                ConfigureHearts(actor);
                BuildUnitHud(actor);
            }
        }
        static void FitActor(ActorVisual a)
        {
            var u = a.frame;
            var f = DB.Frame(u.IsPlayer ? "Claus" : "Enemy", u.IsPlayer ? DB.CharacterArt(u.Id) : u.Id);
            float scale = u.IsPlayer ? 1.1f : u.Def.scale;
            if (!u.IsPlayer)
            {
                if (u.Charmed) scale = Mathf.Min(1, Mathf.Min(a.allyWidth / f.width, 84f / f.height));
                else if (u.Id == "santa" || u.Id == "krampus") scale = 1.16f;
                else scale = Mathf.Min(scale, Mathf.Min(130f / f.height, (u.Id == "naughtylist" ? 135f : 97f) / f.width));
            }
            float w = Mathf.Round(f.width * scale), h = Mathf.Round(f.height * scale);
            a.art.rectTransform.sizeDelta = new Vector2(w,h);
            a.shadow.sizeDelta = new Vector2(2 * Mathf.Round(w * .55f),14);
        }
        ActorVisual AddActor(Unit model)
        {
            if (actors.TryGetValue(model, out var existing)) return existing;
            var frame = Display(model);
            if (!actorPrefab) actorPrefab = Resources.Load<GameObject>("Sleigh/Prefabs/ActorView");
            var root = Acquire(world, "Actor", model.Name, frame.X, 226, 1, 1, actorPrefab);
            var a = new ActorVisual { unit = model, frame = frame, x = frame.IsPlayer ? HeroX : frame.X, ghost = frame.Hp, root = root };
            a.art = Sprite(root, frame.IsPlayer ? "Claus" : "Enemy", frame.IsPlayer ? DB.CharacterArt(frame.Id) : frame.Id, 0, 0, frame.IsPlayer ? 1 : frame.Def.scale);
            if (Application.isPlaying && !IsBaking && stage.actorFlashMaterials != null && stage.actorFlashMaterials.Length > 0)
            {
                // Pooled actors need independent flash state even after a charm, spawn or layout reload.
                // The count can shrink after a kill. A summon must not inherit a
                // surviving actor's material slot during an independent hit or death.
                foreach (var source in stage.actorFlashMaterials)
                {
                    if (!source) continue;
                    var candidate = ActorMaterial(source);
                    bool taken = false;
                    foreach (var active in actors.Values)
                        if (active.art.material == candidate) { taken = true; break; }
                    if (taken) continue;
                    a.art.material = candidate;
                    break;
                }
            }
            a.shadow = FestivalInlay.Draw(world, FestivalInlay.Style.Contact, a.x, 226, 72, 14, Hex(0x160f24, .55f)).rectTransform;
            a.shadow.pivot = new Vector2(.5f,.5f);
            FitActor(a);
            a.shadow.SetAsFirstSibling();
            a.hearts = new[] { Sprite(root, "HeartEye", "Animation 1", -6, -50), Sprite(root, "HeartEye", "Animation 1", 6, -50) };
            actors.Add(model, a); ConfigureHearts(a); return a;
        }
        Material ActorMaterial(Material source)
        {
            if (actorMaterials.TryGetValue(source, out var material)) return material;
            if (actorMaterials.ContainsValue(source)) return source;
            material = new Material(source) { name = source.name + " (Runtime)", hideFlags = HideFlags.DontSave };
            actorMaterials.Add(source, material);
            return material;
        }
        void ReleaseActorMaterials()
        {
            foreach (var material in actorMaterials.Values)
                if (material) { if (Application.isPlaying) Destroy(material); else DestroyImmediate(material); }
            actorMaterials.Clear();
        }
#if UNITY_EDITOR
        void PrepareForEditorReload()
        {
            if (actorMaterials.Count == 0) return;
            var originals = actorMaterials.ToDictionary(pair => pair.Value, pair => pair.Key);
            foreach (var image in GetComponentsInChildren<Image>(true))
                if (image.material && originals.TryGetValue(image.material, out var source)) image.material = source;
            foreach (var material in actorMaterials.Values) if (material) DestroyImmediate(material);
            actorMaterials.Clear();
        }
#endif
        void ConfigureHearts(ActorVisual a)
        {
            var f = DB.Frame(a.frame.IsPlayer ? "Claus" : "Enemy", a.frame.IsPlayer ? DB.CharacterArt(a.frame.Id) : a.frame.Id);
            for (int i = 0; i < a.hearts.Length; i++)
            {
                var heart = a.hearts[i]; if (!heart) continue; heart.gameObject.SetActive(a.frame.Charmed);
                Vector2 point = f.eyes != null && i < f.eyes.Length ? f.eyes[i] : new Vector2(.45f + i * .1f, .22f);
                heart.rectTransform.anchoredPosition = new Vector2((point.x - f.pivotX) * a.Width, -(point.y - f.pivotY) * a.Height);
                if (a.frame.Charmed) { var pos = heart.rectTransform.anchoredPosition; pos.x = -pos.x; heart.rectTransform.anchoredPosition = pos; }
            }
            a.art.rectTransform.localScale = new Vector3(a.frame.Charmed ? -1 : 1, 1, 1);
        }
        void UpdateActorArt(ActorVisual a)
        {
            var u = a.frame; var f = DB.Frame(u.IsPlayer ? "Claus" : "Enemy", u.IsPlayer ? DB.CharacterArt(u.Id) : u.Id);
            a.art.sprite = DB.Sprite(u.IsPlayer ? "Claus" : "Enemy", u.IsPlayer ? DB.CharacterArt(u.Id) : u.Id);
            a.Body.Bind(u.IsPlayer ? DB.CharacterArt(u.Id) : u.Id, a.x);
            FitActor(a);
            a.art.rectTransform.pivot = new Vector2(f.pivotX, 1 - f.pivotY); ConfigureHearts(a);
        }
        void RefreshBattleUI()
        {
            if (ScreenName != "Combat" || battle == null) return;
            foreach (var actor in actors.Values) { actor.meters = actor.hud = null; actor.healthFill = actor.ghostFill = actor.previewFill = null; actor.pips = actor.pipPreview = null; actor.intentLabel = null; }
            countersValid = false;
            controlsPower = battle.Power; controlsTurn = battle.Turn; doubleAtStart = battle.DoubleNext;
            priorHand.Clear();
            foreach (var visual in handOrder) priorHand[visual.gift.Uid] = visual;
            int hover = hoveredCard;
            Clear(ui); handViews.Clear(); handOrder.Clear(); Hud();
            raisedUid = int.MinValue;
            Hot(ui, 0, 45, 640, 206, () => { if (!busy || acceptingNext) CancelAim(); });
            foreach (var u in new[] { battle.Player }.Concat(battle.Units)) if (!Display(u).Dead) BuildUnitHud(AddActor(u));
            handRoot = Acquire(ui, "BattleHand", "Hand (reused gift slots)");
            // Rotated cards animate independently of the pixel-snapped HUD. Keep
            // the inherited sort order and raycast each card in its original slot.
            if (Application.isPlaying && !IsBaking)
            {
                var handCanvas = Ensure<Canvas>(handRoot);
                handCanvas.overridePixelPerfect = true;
                handCanvas.pixelPerfect = false;
                handCanvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
                handRaycaster = Ensure<GraphicRaycaster>(handRoot);
                handRaycaster.enabled = !modal;
            }
            var cards = IsBaking ? battle.Hand : usingVisualNumbers ? presentedHand : battle.Hand;
            if (!usingVisualNumbers) { presentedHand.Clear(); presentedHand.AddRange(battle.Hand.Select(g => g.Copy())); }
            foreach (var g in cards.ToArray()) MakeHandVisual(g, false);
            if (handViews.TryGetValue(hover, out var hovered) && HandAvailable && !dragGhost)
            {
                hoveredCard = hover;
                DescribeHand(hovered.gift);
            }
            priorHand.Clear();
            battleControls = Acquire(ui, "BattleControls", "Battle controls");
            FestivalInlay.Draw(battleControls, FestivalInlay.Style.Energy, 5, 261, 73, 51, Gold);
            orbLit = (usingVisualNumbers ? viewEnergy : battle.Energy) > 0;
            energyOrb = Sprite(battleControls, "Icon", orbLit ? "orb" : "orb_empty", 22, 281, 1, true, 21, 21);
            orbNumber = Label(battleControls, 35, 275, 39, (usingVisualNumbers ? viewEnergy : battle.Energy) + "/" + battle.MaxEnergy, 1.27f, White, 1);
            Label(battleControls, 33, 293, 39, "喜气", .91f, Gold, 1);
            BindTip(Hot(battleControls, 5, 261, 73, 51, null), "Cheer", "Spent to give gifts. Refills every turn.");

            PixelLabel Pile(int type, string name, float x, float y, int count, Color tint, Action click, string hint)
            {
                bool left = type == 0;
                float w = left ? 73 : 92, h = left ? 34 : 21;
                var plate = FestivalInlay.Draw(battleControls, FestivalInlay.Style.Pile, x, y, w, h, tint, type).rectTransform;
                Label(plate, 23, left ? 11 : 5, left ? 30 : 42, name, left ? .86f : .95f, White);
                var value = Label(plate, w - 22, left ? 10 : 4, 19, count.ToString(), 1, tint, 1);
                var zone = Hot(plate, 0, 0, w, h, click);
                var focus = FestivalInlay.Draw(plate, FestivalInlay.Style.Focus, 0, 0, w, h, tint);
                focus.gameObject.SetActive(false);
                zone.enter = () => focus.gameObject.SetActive(true);
                zone.exit = () => { if (focus) focus.gameObject.SetActive(false); };
                BindTip(zone, name, hint);
                return value;
            }
            drawNumber = Pile(0, "抽牌堆", 5, 318, battle.DrawPile.Count, Gold,
                () => OpenBag(battle.DrawPile.OrderBy(x => x.Name).ToList(), "抽牌堆"), "Click to view. Order is hidden.");
            consumedNumber = Pile(2, "消耗堆", 543, 311, battle.Consumed.Count, Hex(0xf4a28f),
                () => OpenBag(battle.Consumed, "消耗堆"), "本场战斗中已消耗的年礼。");
            discardNumber = Pile(1, "弃牌堆", 543, 335, battle.Discard.Count, Hex(0xd6bef8),
                () => OpenBag(battle.Discard, "弃牌堆"), "Refills the Sack when it runs out.");
            var power = Button(battleControls, 543, 255, 92, 20, DB.PowerName(run.character), PressPower,
                battle.Power >= 100 ? Hex(0xa8741f) : Hex(0x37305d), captionScale: .94f);
            powerButton = (RectTransform)power.transform.parent;
            Rect(battleControls, 546, 276, 86, 3, Hex(0x362540));
            powerFill = Rect(battleControls, 546, 276, (usingVisualNumbers ? viewPower : battle.Power) * .86f, 3, Pink);
            string nextAid = battle.AidOrder[battle.AidIndex % battle.AidOrder.Length];
            BindTip(power, DB.PowerName(run.character) + " / " + battle.Power + "%", DB.PowerDesc(run.character) + (run.character == "rudolph" ? "\n下一位：" + DB.Enemies[nextAid].name + "\n" + DB.ZodiacAidDescription(nextAid) : ""));
            var endTurn = Button(battleControls, 543, 282, 92, 25, "END TURN", RequestEndTurn, Hex(0xb42c33), captionScale: 1.09f);
            BindTip(endTurn, "结束回合", "按 E 结束回合，轮到敌人行动。");
            comboNumber = Label(battleControls, 9, 82, 158, comboCount >= 2 ? "GIFT COMBO x" + comboCount : "", .94f, Gold);
            comboNumber.outlined = true;
            FestivalInlay.Draw(battleControls, FestivalInlay.Style.Badge, 5, 54, 65, 22, Hex(0x4f2030, .97f));
            Label(battleControls, 9, 59, 57, "TURN " + battle.Turn, 1, White, 1);
            aimStrip = Group(battleControls, "Aim instructions", 201, 51, 238, 24);
            FestivalInlay.Draw(aimStrip, FestivalInlay.Style.Badge, 0, 0, 238, 24, Hex(0x221323, .96f));
            aimLabel = Label(aimStrip, 5, 6, 228, "", 1, Gold, 1);
            aimStrip.gameObject.SetActive(false); aimDamage = -1;
            targetFrame = FestivalInlay.Draw(battleControls, FestivalInlay.Style.Focus, 0, 0, 60, 80, Gold).rectTransform;
            targetFrame.gameObject.SetActive(false);
            if (usingVisualNumbers) UpdateBattleCounters();
        }
        void ShowStatuses(Unit frame, int page = 0)
        {
            const int pageSize = 6;
            var effects = frame.Status.Where(kv => kv.Value > 0 && Array.IndexOf(DB.StatusIds, kv.Key) >= 0).ToArray();
            int pages = Mathf.Max(1, (effects.Length + pageSize - 1) / pageSize);
            var m = OpenModal(frame.Name + "  ·  状态");
            var list = PanelBox(m, 65, 52, 510, 250, Hex(0xc88548));
            for (int i = 0; i < pageSize && i + pageSize * page < effects.Length; i++)
            {
                var entry = effects[i + page * pageSize];
                int id = Array.IndexOf(DB.StatusIds, entry.Key);
                int y = 12 + 38 * i;
                Sprite(list, "Icon", "st_" + entry.Key, 24, y + 12, 1.24f);
                Label(list, 43, y + 6, 96, DB.StatusNames[id] + "  " + entry.Value, 1,
                    DB.Debuff(entry.Key) ? Pink : Green);
                Label(list, 147, y + 2, 346, DB.StatusDesc[id], .93f, White, 0, true).lineGap = 2;
                if (i != pageSize - 1) Rect(list, 17, y + 31, 477, 1, Hex(0x633342));
            }
            if (pages > 1)
            {
                Button(m, 72, 315, 30, 25, "<", () => ShowStatuses(frame, page - 1), null, page > 0);
                Label(m, 105, 321, 60, (page + 1) + " / " + pages, 1, Gold, 1);
                Button(m, 170, 315, 30, 25, ">", () => ShowStatuses(frame, page + 1), null, page + 1 < pages);
            }
            Button(m, 265, 315, 110, 25, "BACK", CloseModal);
        }

        static float HealthWidth(Unit u) => 56 * Mathf.Max(0, u.Hp) / u.MaxHp;
        static Color HealthTint(Unit u) =>
            u.Block > 0 ? Hex(0x4d9ade) : u.Hp * 4 <= u.MaxHp ? Hex(0xff8834) : Hex(0xe23d48);

        static void UpdateHitMeter(ActorVisual actor)
        {
            var unit = actor.frame;
            int hp = Mathf.Max(0, unit.Hp);
            float width = HealthWidth(unit);
            actor.healthFill.rectTransform.sizeDelta = new Vector2(width, 5);
            actor.healthEdge.rectTransform.sizeDelta = new Vector2(width, 1);
            actor.healthFill.color = HealthTint(unit);
            actor.hpLabel.Set(hp + "/" + unit.MaxHp);
            // ActorVisual.Tick owns the delayed white bar, including during a combo.
        }

        void BuildUnitHud(ActorVisual a)
        {
            var u = a.frame = Display(a.unit);
            if (!a.hud) a.hud = Acquire(ui, "UnitHUD", "Unit HUD: " + u.Name, u.X, 232, 1, 1); else Clear(a.hud);
            a.hud.gameObject.SetActive(!u.Dead); a.hud.anchoredPosition = new Vector2(a.x, -232);
            if (u.Dead) return;
            var p = a.hud;
            a.meters = null;
            if (!u.Charmed)
            {
                p = a.meters = Acquire(a.hud, "Meters", "Health and affinity", 0, 0, 1, 1);
                FestivalInlay.Draw(p, FestivalInlay.Style.Badge, -32, -3, 64, u.IsPlayer ? 23 : 27, Hex(0x1d1120, .96f)); Rect(p, -28, 0, 56, 5, Hex(0x3a1018));
                a.ghostFill = Rect(p, -28, 0, 56 * Mathf.Max(0, a.ghost) / u.MaxHp, 5, Color.white);
                a.healthFill = Rect(p, -28, 0, HealthWidth(u), 5, HealthTint(u));
                a.healthEdge = Rect(p, -28, 0, HealthWidth(u), 1, Hex(0xffffff, .35f));
                a.previewFill = Rect(p, 0, 0, 0, 5, Color.clear);
                int textY = 6;
                if (!u.IsPlayer)
                {
                    Rect(p, -30, 5, 60, 8, Hex(0x201222)); textY = 11;
                    Rect(p, -28, 7, 56, 4, Hex(0x1a1020));
                    a.pips = new Image[u.PipMax]; a.pipPreview = new Image[u.PipMax];
                    int width = u.PipMax > 0 ? Mathf.Min(10, (56 - u.PipMax + 1) / u.PipMax) : 0;
                    float x0 = -Mathf.Round((u.PipMax * width + u.PipMax - 1) / 2f);
                    for (int i = 0; i < u.PipMax; i++)
                    {
                        a.pips[i] = Rect(p, x0 + i * (width + 1), 7, width, 4, u.Soft ? u.SoftHit ? Hex(0x8a5a6a) : Pink : i < u.Pips ? Hex(0xb05ae0) : Hex(0x3a2848));
                        a.pipPreview[i] = Rect(p, x0 + i * (width + 1), 7, width, 4, Color.clear);
                    }
                    if (u.PipMax == 0) { Rect(p, -28, 7, 56, 4, Hex(0x3a3a44)); for (int x = -26; x < 28; x += 6) Rect(p, x, 8, 3, 2, Hex(0x55556a)); }
                }
                a.hpLabel = Label(p, -46, textY, 92, Mathf.Max(0, u.Hp) + "/" + u.MaxHp, .95f, White, 1);
                a.shieldLabel = null;
                if (u.Block > 0)
                {
                    FestivalInlay.Draw(p, FestivalInlay.Style.Badge, -54, -4, 23, 26, Hex(0x152544));
                    Sprite(p, "Icon", "shield", -43, 2, .83f);
                    a.shieldLabel = Label(p, -54, 8, 23, u.Block.ToString(), 1, Ice, 1);
                }
                p = a.hud;
                int st = 0, active = 0;
                foreach (var entry in u.Status) if (entry.Value > 0) active++;
                a.hasStatus = active > 0;
                foreach (var kv in u.Status)
                {
                    if (kv.Value <= 0) continue;
                    bool bad = DB.Debuff(kv.Key);
                    float x = Mathf.Round((st - (Mathf.Min(4, active) - 1) * .5f) * 25) - 8;
                    float y = u.IsPlayer ? -Mathf.Max(115, a.Height + 18) : -Mathf.Max(113, a.Height + 23) - 25;
                    if (st == 3 && active > 4)
                    {
                        FestivalInlay.Draw(p, FestivalInlay.Style.Badge, x - 4, y - 2, 24, 17, Hex(0x482341));
                        Label(p, x - 4, y, 24, "+" + (active - 3), .96f, Gold, 1);
                        var more = Hot(p, x - 4, y - 2, 24, 17, () =>
                        {
                            if (selectedGift != null || powerAim || potionAim >= 0) { if (!u.IsPlayer) ClickUnit(a.unit); }
                            else ShowStatuses(u);
                        });
                        BindTip(more, "全部状态", "点击查看全部增益和减益。");
                        break;
                    }
                    var tint = bad ? Hex(0xffaaa4) : Hex(0xbbf1be);
                    FestivalInlay.Draw(p, FestivalInlay.Style.Badge, x - 4, y - 2, 24, 17, bad ? Hex(0x5d1831) : Hex(0x123c38));
                    Sprite(p, "Icon", "st_" + kv.Key, x + 3, y + 6, 1, true, 13, 13);
                    Label(p, x + 8, y, 12, kv.Value.ToString(), .96f, tint, 1);
                    int id = Array.IndexOf(DB.StatusIds, kv.Key); if (id >= 0)
                    {
                        var status = Hot(p, x - 4, y - 2, 24, 17, () =>
                        {
                            if (selectedGift != null || powerAim || potionAim >= 0) { if (!u.IsPlayer) ClickUnit(a.unit); }
                            else ShowItem(DB.StatusNames[id], DB.StatusDesc[id], "st_" + kv.Key);
                        });
                        BindTip(status, DB.StatusNames[id] + " " + kv.Value, DB.StatusDesc[id]);
                    }
                    st++;
                }
            }
            if (!u.IsPlayer)
            {
                float intentY = u.Charmed ? -106 - u.Slot * 22 : -Mathf.Max(113, a.Height + 23);
                float intentX = u.Charmed ? Mathf.Clamp(a.x, 45, 79) - a.x : 0;
                var move = !string.IsNullOrEmpty(u.Move) ? u.Def.Move(u.Move) : null;
                string icon = u.Soft || u.Charmed ? "heart" : move != null && move.actions.Any(ac => ac.op == "atk") ? "intent_attack" : move != null && move.actions.Any(ac => ac.op == "flee") ? "intent_escape" : move != null && move.actions.Any(ac => ac.op == "def") ? "intent_defend" : "intent_buff";
                string intent = DisplayIntent(u);
                bool attacking = icon == "intent_attack", guard = icon == "intent_defend";
                var bgInk = attacking ? Hex(0x5f1929) : guard ? Hex(0x162f50) : Hex(0x342039);
                FestivalInlay.Draw(p, FestivalInlay.Style.Badge, intentX - 48, intentY - 8, 96, 21, bgInk);
                Sprite(p, "Icon", icon, intentX - 37, intentY + 2);
                a.intentLabel = Label(p, intentX - 27, intentY - 4, 70, intent, 1, u.Charmed || u.Soft ? Pink : attacking ? Hex(0xffd585) : guard ? Ice : White, 1);
                var model = a.unit;
                float width = u.Charmed ? a.allyWidth : Mathf.Max(60, a.Width);
                var hot = Hot(p, -width / 2, -a.Height - 6, width, a.Height + 23, () => ClickUnit(model), () => { hoveredUnit = model; }, () => { if (hoveredUnit == model) hoveredUnit = null; });
                hot.transform.SetAsFirstSibling();
                var entry = Ledger.Get(u.Id);
                BindTip(hot, u.Name, intent + (u.PipMax > 0 ? "\nGrumpy: " + u.Pips + "/" + u.PipMax + "\nLoves: " + (entry.love || u.Id == "santa" ? DB.LikeLabel(u.Love) : "???") + "\nHates: " + (entry.hate || u.Id == "santa" ? DB.LikeLabel(u.Hate) : "???") : "\nCannot be won over.") + (u.Soft ? "\nLeave it unharmed to win it over." : ""));
            }
        }
        string DisplayIntent(Unit u)
        {
            if (u.Soft) return u.SoftHit ? "Softened / won't join" : "Softened / joins if unharmed";
            if (u.SkipTurn) return "Too flustered...";
            if (string.IsNullOrEmpty(u.Move)) return "?";
            var move = u.Def.Move(u.Move); var attack = move.actions.FirstOrDefault(x => x.op == "atk");
            return move.name + (attack == null ? "" : " " + battle.DamageCalc(u, u.Charmed ? null : Display(battle.Player), attack.n) + (attack.hits > 1 ? "×" + attack.hits : ""));
        }
        HandVisual MakeHandVisual(Gift gift, bool drawing)
        {
            if (handViews.TryGetValue(gift.Uid, out var old)) return old;
            int i = handViews.Count; float x = HandX(i, presentedHand.Count);
            var r = Card(handRoot, gift, x - 33, 274, 1, battle); r.pivot = new Vector2(.5f, .5f);
            var v = new HandVisual { gift = gift, root = r, opacity = Ensure<CanvasGroup>(r), x = drawing ? 30 : x, y = drawing ? 336 : 310, scale = drawing ? .15f : 1, drawing = drawing,
                playable = !gift.Def.flags.Contains("u") && gift.Cost <= battle.Energy };
            if (!drawing && priorHand.TryGetValue(gift.Uid, out var prior))
            {
                v.x = prior.x; v.y = prior.y; v.rotation = prior.rotation; v.scale = prior.scale;
                v.gleamUntil = prior.gleamUntil;
                if (gift.Upgrade && !prior.gift.Upgrade)
                {
                    v.gleamUntil = Time.unscaledTime + .48f + i * .025f;
                    Burst(v.x, v.y - 34, Gold, 6);
                }
            }
            v.light = CardLight(r, gift); v.light.gameObject.SetActive(false);
            PoseCard(r, new Vector2(v.x, v.y), v.scale, v.rotation);
            var hot = Hot(r, 0, 0, 66, 88, () => SelectGift(battle.Hand.Find(g => g.Uid == gift.Uid)));
            var cost = r.Find("Gift cost");
            if (cost && cost.gameObject.activeSelf) v.cost = cost.GetComponent<PixelLabel>();
            v.button = hot;
            v.hit = (RectTransform)hot.transform;
            v.hit.pivot = v.hit.anchorMin = v.hit.anchorMax = new Vector2(.5f, .5f);
            hot.enter = () =>
            {
                if (!HandAvailable || dragGhost || v.drawing || selectedGift != null) return;
                hoveredCard = gift.Uid;
                DescribeHand(gift);
                sound.Play("cardHover", Mathf.Max(0, handOrder.IndexOf(v)));
            };
            hot.exit = () => { if (hoveredCard == gift.Uid) { hoveredCard = int.MinValue; HideTip(); } };
            hot.beginDrag = e =>
            {
                if (!HandAvailable || dragGhost || v.drawing) return;
                var g = battle.Hand.Find(c => c.Uid == gift.Uid);
                if (g == null || !battle.Playable(g)) { RejectCard(g, false); return; }
                selectedGift = g; powerAim = false; potionAim = -1; HideTip(); sound.Play("pick");
                rejectUntil = 0; dragPointer = e.pointerId; hoveredCard = int.MinValue;
                dragGhost = Card(fx, g, 0, 0, 1, battle); dragGhost.pivot = new Vector2(.5f, .5f);
                CardLight(dragGhost, g);
                var cg = Ensure<CanvasGroup>(dragGhost); cg.blocksRaycasts = false;
                v.opacity.alpha = 0;
                PoseCard(dragGhost, new Vector2(v.x, v.y), v.scale, v.rotation);
                tilt = tiltSpeed = 0; dragPoint = LocalPointer(e.position); MoveDrag(dragPoint);
            };
            hot.drag = e => { if (dragGhost && e.pointerId == dragPointer && selectedGift?.Uid == gift.Uid) MoveDrag(LocalPointer(e.position)); };
            hot.endDrag = e =>
            {
                if (e.pointerId != dragPointer || selectedGift?.Uid != gift.Uid) return;
                dragPointer = int.MinValue;
                var p = LocalPointer(e.position);
                if (!HandAvailable || !InPlayArea(p)) { CancelAim(); return; }
                PlayGift(selectedGift, TargetAt(p));
            };
            handViews.Add(gift.Uid, v); handOrder.Add(v); raisedUid = int.MinValue;
            return v;
        }
        static bool InPlayArea(Vector2 p) => p.x >= 0 && p.x <= 640 && p.y >= 45 && p.y < 252;
        Unit TargetAt(Vector2 point)
        {
            if (battle == null) return null;
            // Same frontmost-foe ordering, without allocating a list and LINQ closures every frame.
            for (int i = battle.Units.Count - 1; i >= 0; i--)
            {
                var u = battle.Units[i];
                if (u.Dead || u.Charmed || u.Pending || !actors.TryGetValue(u, out var a)) continue;
                if (Mathf.Abs(point.x - a.x) < Mathf.Max(32, a.Width / 2) && point.y >= 220 - a.Height && point.y <= 253) return u;
            }
            return null;
        }
        void ResetPointerInteraction()
        {
            DropPreview();
            queuedGift = null; queuedTarget = null; rejectUntil = 0;
            if (!Application.isFocused && aimTrail) aimTrail.Retract(true);
            dragPointer = int.MinValue;
            if (aimStrip) aimStrip.gameObject.SetActive(false);
            if (targetFrame) targetFrame.gameObject.SetActive(false);
            selectedGift = null; powerAim = false; potionAim = -1;
            hoveredCard = int.MinValue; hoveredUnit = null; previousAim = null; mapFling = 0;
            HideTip();
            if (stage && stage.arrowRoot) stage.arrowRoot.gameObject.SetActive(false);
            if (stage && stage.reactionIcon) stage.reactionIcon.gameObject.SetActive(false);
        }
        void ClickUnit(Unit target)
        {
            if (!HandAvailable || dragGhost || busy && selectedGift == null) return;
            if (target.Charmed || target.Dead || target.Pending) { RejectCard(selectedGift, true); return; }
            if (selectedGift != null) { PlayGift(selectedGift, target); return; }
            if (powerAim) { powerAim = false; if (battle.UsePower(target)) PlayBattleCues(); return; }
            if (potionAim >= 0) { int slot = potionAim; potionAim = -1; if (battle.UsePotion(slot, target)) PlayBattleCues(); return; }
            ShowItem(target.Name, battle.Intent(target) + "\n\n" + target.Def.lore + "\n\n" + (target.PipMax > 0 ? "Grumpy: " + target.Pips + "/" + target.PipMax + "\nGive it gifts it loves. Leave it unharmed once Softened." : "This enemy cannot be won over."), "intent_attack");
        }
        void PressPower()
        {
            if (busy || modal || dragGhost || battle.Ended || !battle.PlayerPhase || battle.Power < 100) { sound.Play("error"); Toast("Still charging...", Muted); return; }
            selectedGift = null; potionAim = -1; HideTip(); hoveredCard = int.MinValue;
            if (run.character == "mrs") { powerAim = true; sound.Play("pick"); }
            else if (run.character == "rudolph") { if (battle.UsePower()) PlayBattleCues(); }
            else
            {
                if (!battle.Hand.Any(x => x.Def.type != "curse")) { Toast("No gifts to tinker with.", Muted); return; }
                var parts = DB.Parts.Keys.ToList(); run.Shuffle(parts);
                ChooseParts(parts.Take(3).ToArray(), part => OpenGiftPicker("FIT " + DB.Parts[part].name.ToUpperInvariant(), battle.Hand.Where(x => x.Def.type != "curse").ToList(),
                    g => { if (battle.UsePower(null, part, g)) PlayBattleCues(); }, "CANCEL", null, "Replaces any part already on the gift. Permanent for gifts in your sack."));
            }
        }
        void RequestEndTurn()
        {
            if (busy || modal || dragGhost || battle.Ended || !battle.PlayerPhase) return;
            void end() { ResetPointerInteraction(); comboCount = 0; battle.EndTurn(); PlayBattleCues(); }
            if (confirmEnd && battle.Energy > 0 && battle.Hand.Any(battle.Playable)) Confirm("You still have Cheer and gifts you can give. End your turn anyway?", end); else end();
        }
        void PlayBattleCues() { if (!busy && Application.isPlaying) StartCoroutine(AnimateBattle()); }
        void ApplyCueFrame(BattleCue cue)
        {
            // The intent is chosen by the model before the transformation cue; keep Santa visible until that cue is played.
            if (cue.kind == "intent" && cue.unit != null && actors.TryGetValue(cue.unit, out var pendingActor) && pendingActor.frame != null && cue.frame != null && pendingActor.frame.Id != cue.frame.Id) return;
            usingVisualNumbers = true; viewHp = cue.playerHp; viewMaxHp = cue.playerMaxHp; viewEnergy = cue.energy; viewPower = cue.power; viewCookies = cue.cookies; viewSpirit = cue.spirit;
            viewDraw = cue.drawCount; viewDiscard = cue.discardCount; viewConsumed = cue.consumedCount;
            if (cue.unit != null && cue.frame != null)
            {
                displayedUnits[cue.unit] = cue.frame;
                if (!cue.frame.Dead || actors.ContainsKey(cue.unit))
                {
                    var actor = AddActor(cue.unit);
                    bool sameDetails = actor.hud && SameHudDetails(actor.frame, cue.frame);
                    bool dirty = !sameDetails || actor.frame.Hp != cue.frame.Hp;
                    string oldId = actor.frame?.Id; actor.frame = cue.frame;
                    if (oldId != cue.frame.Id && cue.kind != "transform") UpdateActorArt(actor);
                    if (dirty && sameDetails && cue.kind == "hit" && !cue.frame.Charmed && !cue.frame.Dead &&
                        actor.meters && actor.healthFill && actor.healthEdge && actor.hpLabel)
                        UpdateHitMeter(actor);
                    else if (dirty && cue.kind != "death" && cue.kind != "charm" && cue.kind != "flee" && cue.kind != "transform") BuildUnitHud(actor);
                }
            }
            UpdateBattleCounters();
        }
        static bool SameHudDetails(Unit a, Unit b)
        {
            if (a == null || b == null || a.Id != b.Id || a.MaxHp != b.MaxHp ||
                a.Block != b.Block || a.Pips != b.Pips || a.PipMax != b.PipMax ||
                a.Soft != b.Soft || a.SoftHit != b.SoftHit || a.Move != b.Move || a.Charmed != b.Charmed ||
                a.SkipTurn != b.SkipTurn || a.Dead != b.Dead || a.Status.Count != b.Status.Count) return false;
            foreach (var status in a.Status) if (b.S(status.Key) != status.Value) return false;
            return true;
        }

        // A normal play leaves the other cards, top bar and controls intact. Rebind the
        // complete view for changes to inventory, turn, power, buffs or card properties.
        bool KeepHand(BattleCue[] cues)
        {
            if (controlsPower != battle.Power || controlsTurn != battle.Turn || handOrder.Count != battle.Hand.Count) return false;
            // Pure pile moves and damage waves already updated every affected widget.
            // Other non-card actions (notably potions) can change the inventory.
            bool played = false, playerHit = false, incremental = cues.Length > 0;
            foreach (var cue in cues)
            {
                if (cue.kind == "gift") played = true;
                if (cue.kind == "hit" && cue.unit == battle.Player) playerHit = true;
                if (cue.kind != "draw" && cue.kind != "shuffle" && cue.kind != "handDiscard" &&
                    cue.kind != "melt" && cue.kind != "addDiscard" && cue.kind != "attack" &&
                    cue.kind != "hit" && cue.kind != "blocked" && cue.kind != "wrapBreak") incremental = false;
                if (cue.kind == "ready" || cue.kind == "transform" || cue.kind == "charm" ||
                    cue.kind == "love" || cue.kind == "hate" || cue.kind == "spawn" ||
                    cue.unit == battle.Player && (cue.kind == "buff" || cue.kind == "debuff" || cue.kind == "block")) return false;
            }
            if ((!incremental && (!played || playerHit)) || doubleAtStart != battle.DoubleNext) return false;
            for (int i = 0; i < handOrder.Count; i++)
            {
                var v = handOrder[i]; var g = battle.Hand[i];
                if (v.gift.Uid != g.Uid || v.gift.Id != g.Id || v.gift.ToyPart != g.ToyPart ||
                    v.gift.Upgrade != g.Upgrade || v.gift.Cost != g.Cost) return false;
            }
            foreach (var v in handOrder)
            {
                v.playable = !v.gift.Def.flags.Contains("u") && v.gift.Cost <= battle.Energy;
                if (v.cost) v.cost.color = v.playable ? White : Pink;
            }
            return true;
        }
        bool doubleAtStart;

        bool countersValid;
        int shownEnergy, shownMaxEnergy, shownDraw, shownDiscard, shownConsumed, shownPower;

        void UpdateBattleCounters()
        {
            if (energyOrb && orbLit != (viewEnergy > 0))
            {
                orbLit = viewEnergy > 0;
                energyOrb.sprite = DB.Sprite("Icon", orbLit ? "orb" : "orb_empty");
            }
            if (acceptingNext)
                foreach (var v in handOrder)
                {
                    bool playable = !v.gift.Def.flags.Contains("u") && v.gift.Cost <= battle.Energy;
                    if (v.playable == playable) continue;
                    v.playable = playable;
                    if (v.cost) v.cost.color = playable ? White : Pink;
                }
            if ((!countersValid || shownEnergy != viewEnergy || shownMaxEnergy != battle.MaxEnergy) && orbNumber)
                orbNumber.Set(viewEnergy + "/" + battle.MaxEnergy);
            if ((!countersValid || shownDraw != viewDraw) && drawNumber) drawNumber.Set(viewDraw.ToString());
            if ((!countersValid || shownDiscard != viewDiscard) && discardNumber) discardNumber.Set(viewDiscard.ToString());
            if ((!countersValid || shownConsumed != viewConsumed) && consumedNumber) consumedNumber.Set(viewConsumed.ToString());
            if ((!countersValid || shownPower != viewPower) && powerFill) powerFill.rectTransform.sizeDelta = new Vector2(viewPower * .86f, 3);
            shownEnergy = viewEnergy; shownMaxEnergy = battle.MaxEnergy; shownPower = viewPower;
            shownDraw = viewDraw; shownDiscard = viewDiscard; shownConsumed = viewConsumed;
            UpdateHudNumbers();
            countersValid = usingVisualNumbers;
        }
        bool HoldingHandCard()
        {
            if (dragGhost) return true;
            if (!acceptingNext || queuedGift != null) return false;
            foreach (var visual in handOrder)
                if (visual.button && visual.button.IsPressed) return true;
            return false;
        }
        IEnumerator AnimateBattle()
        {
            dealSlots = 0; busy = true; HideTip(); stage.arrowRoot.gameObject.SetActive(false); stage.reactionIcon.gameObject.SetActive(false);
            var cues = battle.Cues.ToArray(); battle.Cues.Clear(); ActorVisual lunging = null; bool enemySequence = false;
            int lastBlow = CameraFeedbackSystem.LastBlow(cues);
            string guestId = null;
            acceptingNext = battle.PlayerPhase && !battle.Ended && Array.Exists(cues, c => c.kind == "gift");
            var barrier = Acquire(pop, "BattleBarrier", "Resolving actions");
            var mask = Ensure<Image>(barrier); mask.color = Color.clear; mask.raycastTarget = true;
            Ensure<CardInputGate>(barrier).owner = this;
            stage.CoverScreen(barrier);
            RectTransform played = null;
            Gift effectGift = null;
            ImpactBeat beat = new ImpactBeat { contactIndex = -1, nextIndex = -1 };
            int falling = 0;
            IEnumerator FallDuringWave(ActorVisual actor, float pace)
            {
                falling++;
                yield return Fallen(actor, pace);
                falling--;
            }
            for (int index = 0; index < cues.Length; index++)
            {
                var cue = cues[index]; if (ScreenName != "Combat") break;
                bool generated = cue.kind == "draw" && cue.drawCount == viewDraw;
                if (cue.kind != "gift") ApplyCueFrame(cue);
                actors.TryGetValue(cue.unit ?? battle.Player, out var a);
                if (cue.kind == "turn") { enemySequence = cue.text.StartsWith("ENEMY"); effectGift = null; }
                float speed = fastEnemy && enemySequence ? 2.2f : 1;
                if (cue.kind == "intent") continue;
                if (cue.kind == "draw")
                {
                    sound.Paper(handOrder.Count); if (cue.gift != null)
                    {
                        if (!presentedHand.Any(g => g.Uid == cue.gift.Uid)) presentedHand.Add(cue.gift);
                        var card = MakeHandVisual(cue.gift, !reduceMotion);
                        if (!reduceMotion)
                        {
                            if (dealSlots == 0)
                            {
                                dealSlots = handOrder.Count;
                                for (int j = index + 1; j < cues.Length && cues[j].kind == "draw"; j++)
                                    if (cues[j].gift != null) dealSlots++;
                            }
                            var flight = StartCoroutine(DealCard(card, handOrder.Count - 1, dealSlots, .235f / speed, generated));
                            if (index + 1 < cues.Length && cues[index + 1].kind == "draw")
                                yield return Wait(.048f / speed);
                            else { yield return flight; dealSlots = 0; }
                        }
                    }
                    continue;
                }
                if (cue.kind == "shuffle")
                {
                    sound.Play("shuffle");
                    if (!reduceMotion) { StartCoroutine(Riffle()); yield return Wait(.20f / speed); }
                    continue;
                }
                if (cue.kind == "gift")
                {
                    effectGift = cue.gift; comboCount++;
                    if (comboNumber) comboNumber.Set(comboCount >= 2 ? "GIFT COMBO x" + comboCount : "");
                    if (cue.gift != null)
                    {
                        played = TakePlayedCard(cue.gift);
                        if (!reduceMotion) sound.Play("grab");
                        yield return FlyPlayedGift(cue, played);
                    }
                    continue;
                }
                if (played && (cue.kind == "discard" || cue.kind == "consume" || cue.kind == "powerGift"))
                {
                    StartCoroutine(FinishGift(played, cue.kind)); played = null;
                }
                if (cue.kind == "handDiscard" || cue.kind == "melt")
                {
                    if (cue.gift != null)
                    {
                        var discard = StartCoroutine(DiscardHandVisual(cue.gift, cue.kind == "melt"));
                        if (index + 1 < cues.Length && (cues[index + 1].kind == "handDiscard" || cues[index + 1].kind == "melt"))
                        { if (!reduceMotion) yield return Wait(.027f); }
                        else yield return discard;
                    }
                    continue;
                }
                if (cue.kind == "discard" || cue.kind == "addDiscard") { if (cue.kind == "addDiscard") sound.Play("discard"); Burst(610, 336, Gold, 4); continue; }
                if (cue.kind == "consume") { Floating(cue.unit, "CONSUMED", Muted, .75f); continue; }
                if (cue.kind == "powerGift") { Burst(HeroX, 196, Gold, 24, true); continue; }
                if (cue.kind == "ready")
                {
                    sound.Play("spirit"); Burst(590, 266, Gold, 18, true);
                    var ready = Label(fx, 540, 245, 98, "POWER READY!", .88f, Gold, 1);
                    ready.outlined = true;
                    StartCoroutine(FloatAndDestroy(ready.rectTransform, .91f, 14));
                    continue;
                }
                if (cue.kind == "spawn")
                {
                    AlignFoes();
                    if (reduceMotion && a != null && Boss(a.frame) && !a.frame.JustSpawned)
                        sound.Play("bossLand");
                    if (a != null && !reduceMotion)
                    {
                        if (Boss(a.frame) && !a.frame.JustSpawned)
                        {
                            yield return BossEntrance(a);
                            continue;
                        }
                        a.slide = 0;
                        yield return Tween(.32f / speed, p =>
                        {
                            a.sx = a.sy = BackOut(p);
                            SlideFoes(p);
                        });
                        a.sx = a.sy = 1;
                    }
                    continue;
                }
                if (cue.kind == "attack")
                {
                    bool guest = assistingGuest && cue.frame.IsPlayer;
                    var ink = CombatEffectSystem.AttackInk(cue, effectGift, guest ? guestId : null);
                    beat = ImpactBeat.Read(cues, index, beat, ink, !guest && a != null && Solid(a));
                    if (a != null && beat.contactIndex >= 0)
                    {
                        var state = StrikeType(a, ink, beat.heavy ? 14 : beat.loss);
                        yield return PerformStrike(a, cue, state, beat, speed, guest, beat.contactIndex == lastBlow);
                        lunging = a;
                    }
                    continue;
                }
                if (cue.kind == "hit" || cue.kind == "blocked")
                {
                    if (index == lastBlow && !reduceMotion)
                        stage.CameraFeedback.Focus(CameraFeedbackSystem.Shot.FinalBlow, EffectCenter(cue.unit));
                    bool strike = beat.contactIndex == index;
                    var contact = strike ? beat : ImpactBeat.Contact(cue,
                        CombatEffectSystem.DamageInk(cue.effectKey),
                        cue.frame.IsPlayer || cue.frame.Charmed ? -1 : 1);
                    ContactFeedback(a, cue, contact);
                    if (!strike && beat.ContinueWave && lunging != null && a == lunging)
                    {
                        // Reflected damage gets a number and contact without interrupting the sweep.
                        if (!reduceMotion) StartCoroutine(ReflectDuringSwing(a));
                    }
                    else if (contact.ContinueWave)
                    {
                        StartCoroutine(Respond(a, null, contact, speed));
                        yield return null;
                    }
                    else
                    {
                        yield return Respond(a, strike ? lunging : null, contact, speed);
                        if (strike) lunging = null;
                    }
                    continue;
                }
                if (cue.kind == "death")
                {
                    if (a == null) continue;
                    if (!reduceMotion && beat.ContinueWave && !Boss(a.frame))
                        StartCoroutine(FallDuringWave(a, speed));
                    else yield return Fallen(a, speed, lastBlow >= 0 && cues[lastBlow].unit == a.unit);
                    continue;
                }
                if (cue.kind == "charm")
                {
                    sound.Play("charm"); stage.Flash(Pink, .08f, .23f); Floating(cue.unit, "WON OVER!", Pink, 1.1f);
                    if (a != null) { Burst(a.x, 226 - a.Height * .6f, Pink, 40, true); if (a.hud) a.hud.gameObject.SetActive(false); float x0 = a.x;
                        AlignAllies();
                        float home = a.x;
                        if (!reduceMotion)
                        {
                            a.hud.gameObject.SetActive(false);
                            yield return Tween(.6f, p => { a.x = Mathf.Lerp(x0, home, EaseOut(p)); a.offsetY = -Mathf.Sin(p * Mathf.PI) * 15; });
                            a.hud.gameObject.SetActive(true);
                        }
                        a.x = home; a.offsetY = 0;
                    }
                    continue;
                }
                if (cue.kind == "transform")
                {
                    yield return ChangePhase(a,cue); continue;
                }
                if (cue.kind == "friend" || cue.kind == "zodiac") { guestId = cue.text; if (cue.kind == "zodiac") sound.Play("zodiac"); yield return Guest(cue.text, DB.Enemies[cue.text].name + (cue.kind == "zodiac" ? "·拜年助阵" : "")); continue; }
                if (cue.kind == "guestExit") { yield return GuestExit(); continue; }
                if (cue.kind == "flee")
                { sound.Play("whoosh"); Floating(cue.unit, cue.text, Muted); if (a != null) { float x = a.x; yield return Tween(.5f / speed, p => a.x = Mathf.Lerp(x, cue.frame.IsPlayer ? -80 : 720, p * p)); Release(a.shadow); Release(a.root); actors.Remove(cue.unit); } continue; }
                if (cue.kind == "victory" || cue.kind == "defeat")
                {
                    while (falling > 0) yield return null;
                    sound.Music(null); sound.Play(cue.kind);
                    if (cue.kind == "victory")
                    {
                        if (!reduceMotion) stage.particles.Confetti(new Vector2(320, 110), 90);
                    }
                    else stage.Flash(Color.black, .6f, 1.2f);
                    yield return Celebration(cue.kind == "victory");
                    if (cue.kind == "victory")
                        yield return VictoryRibbon(battle.Kind == "boss" ? cue.text : "回合 " + battle.Turn + "   ·   生命 " + Mathf.Max(0, cue.playerHp) + "/" + cue.playerMaxHp);
                    else yield return Banner("GAME HO-HO-HOVER!", cue.text, Red, 1);
                    continue;
                }
                if (cue.kind == "banner" || cue.kind == "turn")
                {
                    if (cue.kind == "turn") sound.Play(cue.text.StartsWith("ENEMY") ? "enemyTurn" : "turn");
                    yield return Banner(CharacterText(cue.text), "", cue.text.StartsWith("ENEMY") ? Red : Gold, .35f); continue;
                }
                if (cue.kind == "say")
                {
                    // A warning (e.g. losing a recruit) cannot pause a strike in mid-air.
                    if (index < beat.contactIndex) Toast(CharacterText(cue.text), Pink);
                    else yield return Say(a, CharacterText(cue.text));
                    continue;
                }
                if (cue.kind == "move") { yield return EnemyMove(a, cue, speed); continue; }
                // The shield break was already rendered at the exact contact frame.
                if (cue.kind == "wrapBreak") continue;
                sound.Play(cue.kind);
                if (cue.kind == "heal" || cue.kind == "block")
                {
                    if (a != null) yield return Restore(a, cue, speed);
                    continue;
                }
                if (cue.kind == "debuff" || cue.kind == "buff" || cue.kind == "energy" || cue.kind == "love" || cue.kind == "soft")
                    BattleEffects().Status(cue, EffectCenter(cue.unit ?? battle.Player));
                string text = cue.text ?? (cue.kind == "energy" ? "CHEER" : "");
                if (cue.n != 0) text = (cue.n > 0 ? "+" : "") + cue.n + " " + text;
                Color tint = cue.kind == "debuff" || cue.kind == "hate" || cue.kind == "soft" ? Pink : Gold;
                if (!string.IsNullOrEmpty(text)) Floating(cue.unit ?? battle.Player, text, tint, .85f);
                bool cast = cue.kind == "cast" || cue.kind == "blessing" || cue.kind == "potion";
                if (a != null && (cast || cue.kind == "buff" || cue.kind == "debuff"
                    || cue.kind == "soft" || cue.kind == "love"))
                {
                    var state = cast ? ActorState.Cast
                        : cue.kind == "debuff" ? ActorState.Debuff : ActorState.Buff;
                    Burst(a.x, state == ActorState.Buff ? 220 : 226 - a.Height / 2, tint, cast ? 18 : 12, true);
                    yield return SkillPose(a,state,(cast ? .29f : .19f) / speed,FestivalBattleEffects.Style.Blessing);
                }
                else yield return Wait(.06f / speed);
            }
            while (falling > 0) yield return null;
            stage.CameraFeedback.Focus(CameraFeedbackSystem.Shot.Home);
            // Recompose once after a chain resolves, never between two hits of one card.
            if (ScreenName == "Combat" && battle != null && !battle.Ended)
            {
                int previous = enemyLine.Count;
                AlignFoes();
                if (previous != enemyLine.Count && !reduceMotion)
                {
                    yield return Tween(fastEnemy && enemySequence ? .08f : .16f, SlideFoes);
                }
            }
            // A held drag owns its original hotspot until release, including across a HUD refresh.
            while (HoldingHandCard()) yield return null;
            acceptingNext = false;
            if (barrier) Release(barrier); busy = false; usingVisualNumbers = false;
            if (ScreenName != "Combat") yield break;
            if (battle.Ended)
            {
                if (battle.Escaped) FinishNode();
                else if (!battle.Won) ShowEnding(false);
                else
                {
                    void Reward() { if (battle.Kind == "boss") ShowEnding(true); else ShowReward(); }
                    if (!stage.Navigate(Reward)) Reward();
                }
            }
            else
            {
                displayedUnits.Clear();
                bool keep = KeepHand(cues);
                foreach (var pair in actors)
                {
                    var frame = pair.Key.Snapshot();
                    displayedUnits[pair.Key] = frame;
                    if (keep && (!SameHudDetails(pair.Value.frame, frame) || pair.Value.frame.Hp != frame.Hp)) BuildUnitHud(pair.Value);
                    else pair.Value.frame = frame;
                }
                if (!keep) RefreshBattleUI();
                PlayQueued();
            }
        }
        void RemoveHandVisual(int uid)
        { if (handViews.TryGetValue(uid, out var visual)) { Release(visual.root); handOrder.Remove(visual); handViews.Remove(uid); } presentedHand.RemoveAll(g => g.Uid == uid); }
        static Color GiftColor(Gift gift) => gift.Def.type == "atk" ? Red : gift.Def.type == "skl" ? Green : gift.Def.type == "friend" ? Pink : Gold;
        IEnumerator Guest(string id, string text)
        {
            if (assistingGuest) Release(assistingGuest);
            sound.Play("whoosh"); assistingGuest = Sprite(world, "Enemy", id, -40, 226, DB.Enemies[id].scale); if (!assistingGuest) yield break;
            assistingGuest.rectTransform.localScale = new Vector3(-1, 1, 1); guestKick = 0;
            guestHomeX = HeroX + 51 + assistingGuest.rectTransform.sizeDelta.x / 2;
            FestivalEffect(FestivalBattleEffects.Style.Summon, battle.Player);
            yield return Tween(.3f, p => assistingGuest.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-40, guestHomeX, EaseOut(p)), -226));
            Floating(battle.Player, text, Pink, .9f); yield return Wait(.15f);
        }
        IEnumerator GuestExit()
        {
            if (!assistingGuest) yield break;
            var guest = assistingGuest; float from = guest.rectTransform.anchoredPosition.x;
            yield return Wait(.15f); yield return Tween(.45f, p => guest.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(from, 700, p * p), -226));
            Release(guest); assistingGuest = null; guestKick = 0;
        }
        IEnumerator Banner(string title, string subtitle, Color tint, float hold)
        {
            var r = stage.bannerRoot; r.gameObject.SetActive(true); stage.bannerTitle.Set(title); stage.bannerTitle.color = tint; stage.bannerSubtitle.Set(subtitle);
            var cg = r.GetComponent<CanvasGroup>(); Vector2 home = new Vector2(100, -100);
            yield return Tween(.18f, p => { cg.alpha = p; r.anchoredPosition = home + (reduceMotion ? Vector2.zero : Vector2.right * 60 * (1 - EaseOut(p))); r.localScale = reduceMotion ? Vector3.one : Vector3.one * Mathf.Lerp(.92f, 1, BackOut(p)); });
            yield return Wait(hold); yield return Tween(.15f, p => { cg.alpha = 1 - p; r.anchoredPosition = home + (reduceMotion ? Vector2.zero : Vector2.left * p * 40); }); r.gameObject.SetActive(false);
        }
        IEnumerator Say(ActorVisual actor, string text)
        {
            text = Chinese.Text(text);
            var r = stage.bubbleRoot; r.gameObject.SetActive(true); stage.bubbleText.Set(""); var cg = r.GetComponent<CanvasGroup>(); cg.alpha = 1;
            r.anchoredPosition = new Vector2(Mathf.Clamp((actor?.x ?? 320) - 135, 5, 365), -Mathf.Clamp(226 - (actor?.Height ?? 80) - 80, 46, 170));
            float characters = 0; while (characters < text.Length)
            {
                characters += Time.unscaledDeltaTime * (reduceMotion || Input.GetMouseButton(0) || Input.GetKey(KeyCode.Space) ? 800 : 58);
                int count = Mathf.Min(text.Length, (int)characters);
                if (count != stage.bubbleText.text.Length) { stage.bubbleText.Set(text.Substring(0, count)); sound.Play("type"); }
                yield return null;
            }
            stage.bubbleText.Set(text); yield return Wait(.6f); r.gameObject.SetActive(false);
        }
        static float EaseOut(float p) => 1 - Mathf.Pow(1 - p, 3);
        static float BackOut(float p) { float t = p - 1; return 1 + 2.70158f * t * t * t + 1.70158f * t * t; }
        IEnumerator Wait(float seconds) { yield return new WaitForSecondsRealtime(seconds); }
        IEnumerator Tween(float duration, Action<float> setter)
        { float t = 0; while (t < duration) { t += Time.unscaledDeltaTime; setter(Mathf.Clamp01(t / duration)); yield return null; } setter(1); }
        void Floating(Unit unit, string text, Color tint, float scale = 1)
        {
            if (!Application.isPlaying) return;
            ActorVisual actor = null;
            if (unit != null) actors.TryGetValue(unit, out actor);
            int lane = 0;
            if (actor != null)
            {
                actor.floatLane = Time.unscaledTime < actor.nextFloat ? (actor.floatLane + 1) % 3 : 0;
                lane = actor.floatLane; actor.nextFloat = Time.unscaledTime + .51f;
            }
            float x = Mathf.Clamp((actor?.x ?? 320) + (lane == 1 ? -21 : lane == 2 ? 21 : 0), 90, 550);
            float y = 226 - (actor?.Height ?? 70) * .66f - 8 + lane * 17;
            var label = Label(fx, x, y, 178, text, scale, tint, 1, true);
            label.rectTransform.pivot = new Vector2(.5f, .8f);
            label.outlined = scale >= 1;
            StartCoroutine(Rise(label.rectTransform, x, y, scale >= 1.5f));
        }
        IEnumerator Rise(RectTransform label, float x, float y, bool damage)
        {
            var slot = label.GetComponent<PixelPoolElement>(); int generation = slot.generation;
            var group = Ensure<CanvasGroup>(label);
            float duration = damage ? .76f : .93f;
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / duration)
            {
                if (!label || slot.generation != generation) yield break;
                if (!reduceMotion)
                {
                    label.localScale = Vector3.one * (.8f + .2f * EaseOut(Mathf.Min(t * 8, 1)) + (damage ? .36f : .16f) * Mathf.Sin(Mathf.Min(1, t * 4) * Mathf.PI));
                    label.anchoredPosition = new Vector2(x, -y + 26 * EaseOut(t));
                }
                group.alpha = Mathf.Clamp01((1 - t) * 3);
                yield return null;
            }
            if (label && slot.generation == generation) Release(label);
        }
        void Burst(float x, float y, Color tint, int count, bool up = false)
        { if (!reduceMotion && Application.isPlaying) stage.particles.Burst(new Vector2(x, y), count, tint, 140, up ? -70 : 220, .65f, up, !up); }
        void Pulse(RectTransform rect)
        { if (rect && Application.isPlaying && !reduceMotion) StartCoroutine(Tween(.2f, p => rect.localScale = Vector3.one * (1 + Mathf.Sin(p * Mathf.PI) * .2f))); }
    }
}
