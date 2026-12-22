using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Sleigh.PixelUI;

namespace Sleigh
{
    public partial class GameRoot : MonoBehaviour
    {
        public static GameRoot Instance;
        [SerializeField] SleighStage stage;
        [SerializeField] string menuTitle = "爆竹驱年";
        [NonSerialized]
        public Run run;
        [NonSerialized]
        public Battle battle;
        public bool ReduceMotion => reduceMotion;
        public float ShakeScale { get; private set; } = 1;
        public float FlashScale { get; private set; } = 1;
        public bool IsBaking { get; private set; }
        public SleighStage Stage => stage;
        public string ScreenName { get; private set; }
        RectTransform area, bg, world, ui, fx, pop, modal, tip;
        Canvas canvas;
        SleighAudio sound;
        bool busy, reduceMotion, fastEnemy, confirmEnd;
        float uiScale = 1;
        int characterIndex, advent, newRunSlot = -1;
        readonly string[] characters = { "mrs", "tinsel", "rudolph" };
        readonly Dictionary<Unit, ActorVisual> actors = new Dictionary<Unit, ActorVisual>();
        Action modalBack;
        Action skipPoem;

        void Awake()
        {
            if (Instance && Instance != this) { Destroy(gameObject); return; } Instance = this;
            DB.Load(); Application.targetFrameRate = 60; Application.runInBackground = true; Screen.orientation = ScreenOrientation.LandscapeLeft;
            // Respect desktop window size, display mode and launch arguments. FitViewport handles scaling.
            if (!stage || !stage.canvas)
            { Debug.LogError("This scene has no baked stage. Run Sleigh/Bake Scene and Presentation.", this); enabled = false; return; }
            BindStage(stage, false);
            ShakeScale = Mathf.Clamp01(PlayerPrefs.GetFloat("Sleigh.ShakeScale", 1));
            FlashScale = Mathf.Clamp01(PlayerPrefs.GetFloat("Sleigh.FlashScale", 1));
            reduceMotion = PlayerPrefs.GetInt("Sleigh.ReduceMotion", 0) != 0; fastEnemy = PlayerPrefs.GetInt("Sleigh.FastEnemy", 0) != 0; confirmEnd = PlayerPrefs.GetInt("Sleigh.ConfirmEnd", 0) != 0;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= PrepareForEditorReload;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += PrepareForEditorReload;
#endif
        }
#if UNITY_EDITOR
        void OnEnable()
        {
            // Script reload preserves scene objects, but not Awake/Start's runtime bindings.
            if (Application.isPlaying && !Instance && stage && stage.canvas)
            {
                Awake();
                if (enabled) StartCoroutine(RestoreEditorMenu());
            }
        }
        IEnumerator RestoreEditorMenu()
        {
            // Audio and other scene components must finish their OnEnable recovery first.
            yield return null;
            if (enabled && Instance == this) ShowTitle();
        }
#endif
        void Start() { if (stage && ScreenName == null) ShowTitle(); }
        public void BindStage(SleighStage value, bool baking)
        {
            stage = value; IsBaking = baking; canvas = value.canvas; area = value.viewport; sound = value.audioPlayer;
            fx = value.effectPool; pop = value.popupPool; uiScale = -1;
            if (Application.isPlaying && !baking)
            {
                uiScale = stage.FitViewport(new Vector2(Screen.width, Screen.height), Screen.safeArea);
                var bead = DB.Sprite("Icon", "path_dot");
                for (int i = 0; i + 1 < stage.arrowDots.Length; i++)
                {
                    stage.arrowDots[i].sprite = bead;
                    stage.arrowDots[i].rectTransform.sizeDelta = new Vector2(5, 5);
                }
            }
            if (value.snowRoot) value.snowRoot.gameObject.SetActive(false);
        }
        void Update()
        {
            if (!area) return;
            uiScale = stage.FitViewport(new Vector2(Screen.width, Screen.height), Screen.safeArea);
            foreach (var a in actors.Values) a.Tick(reduceMotion);
            TickPresentation();
            if (tip && tip.gameObject.activeSelf)
            {
                Vector2 p = LocalPointer(Input.mousePosition); float height = tip.sizeDelta.y;
                bool handTip = ScreenName == "Combat" && hoveredCard != int.MinValue && !modal;
                float x = p.x + 18 + tip.sizeDelta.x > 636 ? p.x - tip.sizeDelta.x - 18 : p.x + 18;
                if (handTip) x = 71;
                float y = handTip ? 32 : p.y - height - 8;
                if (!handTip && y < 30 && p.y + height < 344) y = p.y + 14;
                tip.anchoredPosition = new Vector2(Mathf.Clamp(x, 4, 636 - tip.sizeDelta.x), -Mathf.Clamp(y, 30, Mathf.Max(30, 354 - height)));
            }
            if (stage.IsTransitioning || busy && !acceptingNext) return;
            if (busy)
            {
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1)) CancelAim();
                else if (HandAvailable && !dragGhost) CardShortcut();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1))
            { if (modal) { modalBack?.Invoke(); } else if (skipPoem != null) skipPoem(); else if (ScreenName == "Combat" && (selectedGift != null || powerAim || potionAim >= 0)) CancelAim(); else ShowSettings(); return; }
            if (modal) return;
            if (dragGhost) return;
            if (Input.GetKeyDown(KeyCode.Tab) && run != null) { OpenBag(run.bag, "YOUR SACK"); return; }
            if (ScreenName == "Combat")
            {
                if (Input.GetKeyDown(KeyCode.E)) { RequestEndTurn(); return; }
                if (Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.Q)) { PressPower(); return; }
                CardShortcut();
            }
            else if (ScreenName == "Title" && Input.GetKeyDown(KeyCode.Return)) Navigate(ShowCharacters);
            else if (ScreenName == "CharacterSelect")
            { if (Input.GetKeyDown(KeyCode.LeftArrow)) { characterIndex = (characterIndex + characters.Length - 1) % characters.Length; ShowCharacters(); } if (Input.GetKeyDown(KeyCode.RightArrow)) { characterIndex = (characterIndex + 1) % characters.Length; ShowCharacters(); } if (Input.GetKeyDown(KeyCode.Return)) Navigate(BeginRun); }
            else if (ScreenName == "Map")
            { if (Input.GetKey(KeyCode.RightArrow)) MoveMap(300 * Time.unscaledDeltaTime); if (Input.GetKey(KeyCode.LeftArrow)) MoveMap(-300 * Time.unscaledDeltaTime); }
        }
        void OnApplicationQuit() { PlayerPrefs.Save(); }
        void CardShortcut()
        {
            for (int i = 0; i < Mathf.Min(10, handOrder.Count); i++)
            {
                if (!Input.GetKeyDown(i == 9 ? KeyCode.Alpha0 : KeyCode.Alpha1 + i)) continue;
                int uid = handOrder[i].gift.Uid;
                foreach (var gift in battle.Hand) if (gift.Uid == uid) { SelectGift(gift); break; }
                return;
            }
        }
        void OnApplicationFocus(bool focused) { if (!focused) ResetPointerInteraction(); }
        void OnApplicationPause(bool paused) { if (paused) ResetPointerInteraction(); }
        void OnDestroy()
        {
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= PrepareForEditorReload;
#endif
            ReleaseActorMaterials(); if (Instance == this) Instance = null;
        }
        void Navigate(Action next)
        {
            if (IsBaking || !Application.isPlaying) next?.Invoke();
            else stage.Navigate(next);
        }
        Vector2 LocalPointer(Vector2 screen)
        { RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screen, null, out var p); return new Vector2(p.x + 320, 180 - p.y); }
        void NewScreen(string name, string music = "calm", bool preserveLayout = false)
        {
            if (Application.isPlaying) StopAllCoroutines();
            ResetPointerInteraction(); acceptingNext = false; committedCard = null; aimTrail = null;
            HideTip(); CloseModal(); skipPoem = null; ScreenName = name; busy = false; selectedGift = null; powerAim = false; potionAim = -1;
            var view = stage.Show(name); bg = view.background; world = view.world; ui = view.ui;
            if (!preserveLayout) foreach (var layer in new[] { bg, world, ui }) Clear(layer);
            foreach (var layer in new[] { fx, pop }) Clear(layer);
            actors.Clear(); handViews.Clear(); handOrder.Clear(); displayedUnits.Clear(); assistingGuest = null; usingVisualNumbers = false; ambientTimer = .2f; ambientFireTimer = .25f; floatingRelic = null; tip = null; sound.Duck(1); sound.Music(music); stage.Transition();
            if (!preserveLayout) Rect(bg, 0, 0, 640, 360, Hex(0x060914));
        }
        void Scenery(string asset, Color ink)
        {
            var sprite = Resources.Load<Sprite>("Sleigh/Art/Backgrounds/" + asset);
            if (!sprite) throw new InvalidOperationException("Missing festival background: " + asset);
            var backdrop = Ensure<Image>(Acquire(bg, "FestivalScenery", asset, 0, 0, 640, 360));
            backdrop.sprite = sprite; backdrop.type = Image.Type.Simple;
            backdrop.color = ink; backdrop.raycastTarget = false;
        }
        void TiledBackground(bool intro = false, bool boss = false)
        {
            if (ScreenName == "Combat")
                battleScenery = BattleScenery.Mount(bg, run?.night ?? 0, boss);
            else if (ScreenName == "Map" || ScreenName == "Victory" || ScreenName == "Defeat")
            {
                bool map = ScreenName == "Map";
                Scenery(map ? "FestivalMapBackground" : "FestivalBattleBackground", Color.white);
                FestivalSkyline.Add(bg, map, boss, ScreenName == "Victory" || ScreenName == "Defeat");
            }
            else Scenery("FestivalLanternStreet", Hex(intro ? 0x866d7f : 0xb9a0ac));
        }
        void BindTip(Hotspot h, string title, string description)
        {
            Action enter = h.enter, exit = h.exit;
            h.enter = () => { enter?.Invoke(); ShowTip(title + "\n\n" + description); };
            h.exit = () => { exit?.Invoke(); HideTip(); };
        }
        void ShowTip(string content)
        {
            content = Chinese.Text(content);
            if (busy && (!acceptingNext || hoveredCard == int.MinValue) || dragGhost || !modal && (selectedGift != null || powerAim || potionAim >= 0)) return;
            int split = content.IndexOf("\n\n", StringComparison.Ordinal);
            string heading = split > 0 ? content.Substring(0, split) : null;
            string body = split > 0 ? content.Substring(split + 2) : content;
            float top = heading == null ? 10 : 29;
            float height = top + 10 + PixelLabel.Lines(body, 244, 1, true).Count * 15;
            var panel = TipPanel(268, height, Hex(0xd49254));
            if (heading != null)
            {
                Label(panel, 12, 8, 244, heading, 1, Gold);
                Rect(panel, 12, 24, 244, 1, Hex(0x844049));
            }
            Label(panel, 12, top, 244, body, 1, White, 0, true).lineGap = 3;
        }

        RectTransform TipPanel(float width, float height, Color trim)
        {
            if (!tip) tip = Acquire(pop, "Hint", "年礼提示");
            else Clear(tip);
            tip.sizeDelta = new Vector2(width, height);
            tip.SetAsLastSibling();
            tip.gameObject.SetActive(true);
            FestivalInlay.Draw(tip, FestivalInlay.Style.Panel, 0, 0, width, height, trim);
            return tip;
        }
        void HideTip() { if (tip) tip.gameObject.SetActive(false); }
        RectTransform OpenModal(string title, Action back = null, float titleScale = 1.1f)
        {
            bool animate = !modal || modal.name != "Modal:" + title;
            ResetPointerInteraction(); CloseModal(); HideTip();
            modal = Acquire(pop, "Dialog", "Modal:" + title);
            if (handRaycaster) handRaycaster.enabled = false;
            if (animate && !reduceMotion && !IsBaking && Application.isPlaying) Appear(modal);
            stage.CoverScreen(Rect(modal, 0, 0, 640, 360, Hex(0x1c1221, .97f), true).rectTransform);
            bool shortTitle = PixelLabel.Measure(Chinese.Text(title), titleScale) <= 184;
            float width = shortTitle ? 264 : 536;
            FestivalInlay.Draw(modal, FestivalInlay.Style.Ribbon, 320 - width / 2, 6, width, 34, Hex(0x94273a));
            FestivalInlay.Draw(modal, FestivalInlay.Style.Rule, 42, 352, 556, 5, Hex(0x9c5148));
            modalBack = back ?? CloseModal;
            Label(modal, 360 - width / 2, Mathf.Round(20 - 6 * titleScale), width - 80, title, titleScale, Hex(0xffedb7), 1);
            if (tip) tip.SetAsLastSibling(); return modal;
        }
        void CloseModal()
        {
            if (modal) Release(modal);
            modal = null; modalBack = null; HideTip();
            if (handRaycaster) handRaycaster.enabled = true;
        }
        void Toast(string text, Color? c = null) { if (!fx || !Application.isPlaying) return; var t = Label(fx, 40, 56, 560, text, .9f, c ?? Gold, 1, true); StartCoroutine(FloatAndDestroy(t.rectTransform, 1.8f, 14)); }
        IEnumerator FloatAndDestroy(RectTransform r, float duration, float rise)
        {
            if (!r) yield break; var slot = r.GetComponent<PixelPoolElement>(); int token = slot ? slot.generation : 0;
            var start = r.anchoredPosition; float t = 0; var group = PixelUI.Ensure<CanvasGroup>(r);
            while (t < duration && r && (!slot || slot.generation == token)) { t += Time.unscaledDeltaTime; r.anchoredPosition = start + Vector2.up * (rise * t / duration); group.alpha = Mathf.Min(1, (duration - t) * 3); yield return null; }
            if (r && (!slot || slot.generation == token)) Release(r);
        }
        void Hud()
        {
            if (run == null) return;
            FestivalInlay.Draw(ui, FestivalInlay.Style.Canopy, 0, 0, 640, 29, White);
            Sprite(ui, "Icon", "heart", 15, 14);
            hudHp = Label(ui, 28, 4, 66, run.hp + "/" + run.maxHp, 1, White, 1);
            Rect(ui, 29, 19, 64, 3, Hex(0x643039));
            hudLife = Rect(ui, 29, 19, 64, 3, Red);
            LifeGauge(run.hp, run.maxHp);
            Sprite(ui, "Icon", "coin", 116, 14);
            hudCookies = Label(ui, 128, 8, 35, run.cookies.ToString(), 1, Gold);
            for (int i = 0; i < run.potionSlots; i++)
            {
                int slot = i; string id = run.potions[i]; float x = 184 + i * 19;
                if (string.IsNullOrEmpty(id))
                {
                    Sprite(ui, "Icon", "potion_empty", x, 13);
                    BindTip(Hot(ui, x - 8, 3, 17, 22, null), "空葫芦位", "可携带一份年节补给。获得补给后，葫芦会亮起。");
                    continue;
                }
                Sprite(ui, "Icon", "potion_" + id, x, 13);
                BindTip(Hot(ui, x - 8, 3, 17, 22, () => PotionMenu(slot)), DB.Potions[id].name, DB.Potions[id].desc + "\nClick to drink or discard.");
            }
            Sprite(ui, "Icon", "tree", 271, 14);
            hudSpirit = Label(ui, 284, 8, 143, "SPIRIT " + run.spirit + " " + run.SpiritName, 1, run.SpiritTier >= 2 ? Green : Pink);
            BindTip(Hot(ui, 260, 1, 159, 23, () => ShowSpirit()), "Christmas Spirit", "Fades by 1 each night.\n0-24: draw 1 fewer.\n25-49: Krampus grows stronger.\n50-69: Merry.\n70-89: +1 Cheer on turn 1.\n90-100: +1 Cheer each turn.\nLeave gifts and fulfill wishes to raise it.");
            var bagButton = Button(ui, 423, 3, 78, 21, "", () => OpenBag(run.bag, "YOUR SACK"));
            var bagRoot = bagButton.transform.parent;
            Sprite(bagRoot, "Icon", "sack", 10, 9, 1, true, 13, 14);
            Label(bagRoot, 19, 5, 56, "年礼 " + run.bag.Count, .9f, White, 1);
            BindTip(bagButton, "年礼福袋", "Tab: view your permanent deck.");
            var ledgerButton = Button(ui, 505, 3, 66, 21, "", () => OpenLedger());
            Sprite(ledgerButton.transform.parent, "Icon", "ledger", 10, 9, 1, true, 13, 13);
            Label(ledgerButton.transform.parent, 19, 5, 43, "图鉴", .93f, White, 1);
            var menuButton = Button(ui, 575, 3, 60, 21, "", () => ShowSettings());
            Sprite(menuButton.transform.parent, "Icon", "menu", 10, 9, 1, true, 13, 13);
            Label(menuButton.transform.parent, 19, 5, 37, "菜单", .93f, White, 1);
            if (run.relics.Count > 0)
            {
                int columns = Mathf.Min(23, run.relics.Count);
                FestivalInlay.Draw(ui, FestivalInlay.Style.Badge, 4, 29, 9 + 22 * columns,
                    22 * Mathf.CeilToInt(run.relics.Count / 23f), Hex(0x251525, .85f));
            }
            for (int i = 0; i < run.relics.Count; i++)
            {
                var r = run.relics[i]; float x = 18 + i % 23 * 22, y = 40 + i / 23 * 22;
                Sprite(ui, "Icon", "relic_" + r.id, x, y);
                BindTip(Hot(ui, x - 8, y - 8, 17, 17, () => ShowItem(DB.Relics[r.id].name, DB.Relics[r.id].desc, "relic_" + r.id)), DB.Relics[r.id].name, DB.Relics[r.id].desc);
            }
            FestivalInlay.Draw(ui, FestivalInlay.Style.Badge, 533, 29, 102, 20, Hex(0x231226, .86f));
            Label(ui, 536, 33, 96, "DEC " + Mathf.Min(24, run.night + 1) + " / 24", .94f, Hex(0xffda96), 1);
        }
        void ShowSpirit() => ShowItem("CHRISTMAS SPIRIT: " + run.spirit, "Current tier: " + run.SpiritName + ".\n\nSpirit fades every night. Leave gifts to keep Christmas alive.\n\nGrim: draw 1 fewer. Fading: Krampus grows stronger. Merry: kids still believe. Festive: +1 Cheer on the first turn. Jolly: +1 Cheer every turn.", "tree");
        void ShowItem(string title, string text, string icon)
        { var m = OpenModal(title); Sprite(m, "Icon", icon, 320, 90, 3); Label(m, 110, 130, 420, text, 1, White, 1, true); Button(m, 250, 308, 140, 24, "BACK", CloseModal); }
        string CharacterText(string s)
        { string id = run?.character ?? characters[characterIndex]; return Chinese.Text(s).Replace("{nick}", DB.CharacterName(id)).Replace("{name}", DB.CharacterName(id)).Replace("{title}", DB.CharacterName(id)); }
        public void ShowTitle()
        {
            var titleView = stage.views.First(v => v.name == "Title").ui.GetComponent<SpringFestivalTitleView>();
            bool authored = !IsBaking && titleView && titleView.IsReady;
            battle = null; run = null; newRunSlot = -1; NewScreen("Title", "menu", preserveLayout: authored);
            if (!authored)
            {
                SpringFestivalMenu.Build(bg, ui, menuTitle);
                titleView = PixelUI.Ensure<SpringFestivalTitleView>(ui);
                titleView.SetAuthoredButtons(new[] {
                    SpringFestivalMenu.MenuButton(ui, 180, 194, 264, 28, "NEW RUN", null, 1.25f),
                    SpringFestivalMenu.MenuButton(ui, 188, 234, 248, 26, "CONTINUE", null, 1.15f),
                    SpringFestivalMenu.MenuButton(ui, 166, 272, 76, 22, "玩法", null),
                    SpringFestivalMenu.MenuButton(ui, 382, 272, 76, 22, "SETTINGS", null),
                    SpringFestivalMenu.MenuButton(ui, 274, 272, 76, 22, "LEDGER", null)
                });
            }
            // Retain the five authored controls and their scene references.
            if (!authored || !bg.Find("FestivalLanternStreet"))
            {
                Scenery("FestivalLanternStreet", Hex(0xdfc8d4));
                var sparks = bg.GetComponentInChildren<SpringFestivalMenu>();
                if (sparks) sparks.transform.SetAsLastSibling();
                FestivalInlay.Draw(world, FestivalInlay.Style.Shadow, 74, 331, 94, 13, Hex(0x231323, .7f));
                FestivalInlay.Draw(world, FestivalInlay.Style.Shadow, 482, 331, 126, 13, Hex(0x231323, .7f));
                var hero = Sprite(world, "Claus", DB.CharacterArt("mrs"), 121, 337);
                var foe = Sprite(world, "Enemy", "santa", 545, 337);
                // Sprite.Create produces transient frames. The saved actors draw
                // from their joint atlas instead, using their serialized keys.
                if (!Application.isPlaying) hero.sprite = foe.sprite = null;
                if (stage.actorFlashMaterials?.Length > 0) hero.material = foe.material = stage.actorFlashMaterials[0];
            }
            titleView.Bind(() => Navigate(ShowCharacters), () => ShowSaveSlots(false), ShowHelp, ShowSettings, () => OpenLedger());
        }
        void ShowCharacters()
        {
            NewScreen("CharacterSelect", "menu");
            Scenery("FestivalStage", Color.white);
            Label(ui, 120, 17, 400, "谁来守岁？", 1.82f, Hex(0xffe8aa), 1);
            FestivalInlay.Draw(ui, FestivalInlay.Style.Rule, 218, 48, 204, 5, Gold);
            for (int i = 0; i < characters.Length; i++)
            {
                int slot = i;
                string hero = characters[i];
                bool selected = i == characterIndex;
                float x = 106 + i * 123, floor = selected ? 236 : 227;
                var shade = selected ? White : Hex(0xd4bfd2);
                if (selected) FestivalInlay.Draw(world, FestivalInlay.Style.Shadow, x - 65, floor - 13, 130, 27, Hex(0xffb94e, .34f));
                FestivalInlay.Draw(world, FestivalInlay.Style.Contact, x, floor, selected ? 112 : 84, 12, Hex(0x2a0e20, .46f));
                var portrait = Sprite(world, "Claus", DB.CharacterArt(hero), x, floor, selected ? 1.48f : 1.12f);
                if (stage.actorFlashMaterials?.Length > 0) portrait.material = stage.actorFlashMaterials[0];
                portrait.color = shade;
                if (selected)
                    FestivalInlay.Draw(ui, FestivalInlay.Style.Ribbon, x - 56, 245, 112, 26, Hex(0xb72533));
                else
                    FestivalInlay.Draw(ui, FestivalInlay.Style.Badge, x - 34, 247, 68, 20, Hex(0x271322, .92f));
                var name = Label(ui, x - 45, selected ? 248 : 250, 90, DB.CharacterName(hero), selected ? 1.22f : 1, selected ? Gold : White, 1);
                var hit = Hot(ui, x - 61, 85, 122, 187, () =>
                {
                    if (slot == characterIndex) return;
                    sound.Play("pick"); characterIndex = slot; ShowCharacters();
                });
                hit.name = "Guardian " + hero;
                if (!selected)
                {
                    hit.enter = () => { portrait.color = Color.white; name.color = Gold; sound.Play("hover"); };
                    hit.exit = () => { if (portrait) portrait.color = shade; if (name) name.color = White; };
                }
            }
            string id = characters[characterIndex];
            bool lamp = id == "mrs", maker = id == "tinsel";
            string relic = lamp ? "cookietin" : maker ? "toolbelt" : "rednose";
            string trade = lamp ? "提灯人" : maker ? "爆竹匠" : "迎春醒狮";
            string line = lamp ? "灯火照着归家路，\n一盒年糕暖人心。" : maker ? "竹筒藏巧思，\n一点星火破千祟。" : "锣鼓一响，瑞狮献福，\n十二生肖来相助。";
            var panel = PanelBox(ui, 434, 74, 177, 198, Gold);
            Label(panel, 10, 13, 157, trade + " · " + DB.CharacterName(id), 1.2f, Gold, 1);
            Label(panel, 10, 38, 157, line, 1, White, 1, true).lineGap = 3;
            Sprite(panel, "Icon", "heart", 24, 86);
            Label(panel, 35, 80, 32, DB.CharacterHP(id).ToString(), 1, Hex(0xffb6a1));
            Sprite(panel, "Icon", "relic_" + relic, 77, 86, 1, true, 16, 16);
            Label(panel, 90, 80, 78, DB.Relics[relic].name, 1, White);
            BindTip(Hot(panel, 67, 73, 100, 24, null), DB.Relics[relic].name, DB.Relics[relic].desc);
            FestivalInlay.Draw(panel, FestivalInlay.Style.Rule, 13, 102, 151, 5, Hex(0xa5644a));
            Label(panel, 12, 115, 153, DB.PowerName(id), 1.12f, Gold, 1);
            string tip = lamp ? "探明喜好，降低一格祟气\n并施加随机减益。\n打出技能或降祟可充能。"
                : maker ? "为手中一份年礼装配件。\n福袋里的改装永久保留。\n打出年礼可充能。"
                : "召请生肖守护者助阵。\n每场战斗按随机顺序出场。\n受伤或格挡可充能。";
            Label(panel, 11, 138, 155, tip, 1, White, 1, true).lineGap = 3;
            BindTip(Hot(panel, 8, 111, 161, 79, null), DB.PowerName(id), DB.PowerDesc(id));
            int unlocked = PlayerPrefs.GetInt("Sleigh.Advent", 0); advent = Mathf.Clamp(advent, 0, unlocked);
            Button(ui, 228, 286, 22, 21, "-", () => { advent = Mathf.Max(0, advent - 1); ShowCharacters(); }, null, advent > 0);
            Label(ui, 255, 290, 130, advent == 0 ? "ADVENT OFF" : "ADVENT " + advent, .8f, Gold, 1);
            Button(ui, 390, 286, 22, 21, "+", () => { advent = Mathf.Min(unlocked, advent + 1); ShowCharacters(); }, null, advent < unlocked);
            if (advent > 0) BindTip(Hot(ui, 250, 286, 140, 22, () => ShowItem("ADVENT " + advent, string.Join("\n", DB.Advent.Take(advent)), "calendar")), "Advent " + advent, string.Join("\n", DB.Advent.Take(advent)));
            Button(ui, 192, 318, 108, 27, "< BACK", () => Navigate(ShowTitle)); Button(ui, 314, 318, 134, 27, "BEGIN >", () => Navigate(BeginRun), Hex(0x1c5a3a));
        }
        void BeginRun()
        {
            if (newRunSlot >= 0 && !Run.HasSave(newRunSlot)) StartRunInSlot(newRunSlot);
            else ShowSaveSlots(true);
        }
        void ShowIntro()
        {
            NewScreen("Intro"); TiledBackground(true);
            PlayPoem(FestivalOpening(run.character), () => Navigate(ShowMap));
        }
        void PlayPoem(string[][] stanzas, Action onDone)
        {
            PlayFestivalStory(stanzas, onDone);
        }
        void FinishNode()
        { CloseModal(); battle = null; run.FinishNode(); if (run.night >= 24) ShowEnding(true); else ShowMap(); }
        void EnterNode(string type)
        {
            run.Save(); run.map[run.night].chosen = type; if (run.night > 0) run.AddSpirit(-(1 + (run.Has("treestar") ? 1 : 0)));
            switch (type)
            { case "battle": StartBattle(run.Encounter(run.night < 3 ? "weak" : "normal"), "normal"); break;
                case "elite": StartBattle(run.Encounter("elite"), "elite"); break; case "boss": StartBattle(new[] { "santa" }, "boss"); break;
                case "event": ShowEvent(run.Event()); break; case "shop": ShowShop(true); break; case "rest": restMessage = null; ShowRest(); break; case "treasure": ShowTreasure(); break; }
        }
        void ShowHelp()
        {
            var m = OpenModal("HOW TO SAVE CHRISTMAS", titleScale: 1.4f);
            var guide = PanelBox(m, 46, 53, 548, 240, Hex(0xe5a25d));
            void row(int y, string icon, string title, string body)
            {
                Sprite(guide, "Icon", icon, 35, y + 21, 1, true, 23, 23);
                Label(guide, 66, y, 448, title, 1, Gold);
                Label(guide, 66, y + 17, 448, body, 1, White, 0, true).lineGap = 3;
            }
            row(15, "orb", "消耗喜气，打出年礼", "点击年礼再选择目标，或直接拖动出牌。\n每回合恢复喜气。护甲可抵挡伤害，持续至下回合。");
            row(70, "heart", "化解祟气，结交伙伴", "为年礼装上配件，送出怪物喜欢的年礼来降低祟气。\n安抚后它会跳过行动，别再伤害它，就能结为伙伴。");
            row(125, "gift", "留下年礼，点亮灯火", "每晚留下年礼，福袋至少保留5张。满足心愿可额外获得4点年味。\n年味会影响年兽的实力，走完24站迎战年兽。");
            row(180, "ledger", "快捷操作", "1-9 和 0 选择手牌，右键取消。E 结束回合，P 或 Q 使用能力，Tab 查看福袋。");
            Button(m, 240, 314, 160, 28, "LET'S GO", CloseModal, Hex(0x1c5a3a), captionScale: 1.05f);
        }
        void ShowSettings()
        {
            if (busy) return;
            var m = OpenModal("SETTINGS", titleScale: 1.35f);
            PanelBox(m, 45, 54, 550, 241, Hex(0xe1a852));
            Rect(m, 324, 75, 1, 200, Hex(0x82423c));
            Label(m, 68, 69, 216, "声音与画面", 1.1f, Gold);
            Label(m, 350, 69, 212, "战斗与操作", 1.1f, Gold);
            Rect(m, 67, 88, 237, 1, Hex(0x804040));
            Rect(m, 348, 88, 224, 1, Hex(0x804040));

            void Volume(string name, int y, Func<float> get, Action<float> set)
            {
                Label(m, 68, y, 114, name, 1, White);
                var number = Label(m, 181, y, 45, "", 1, Gold, 2);
                var baseBar = Rect(m, 69, y + 19, 152, 4, Hex(0x643046));
                var fill = Rect(m, 69, y + 19, 1, 4, Hex(0xf8ac42));
                var thumb = FestivalInlay.Draw(m, FestivalInlay.Style.Badge, 66, y + 16, 7, 10, Hex(0xffecaf));
                void Repaint()
                {
                    float x = Mathf.Round(152 * get());
                    fill.rectTransform.sizeDelta = new Vector2(x, 4);
                    thumb.rectTransform.anchoredPosition = new Vector2(66 + x, -y - 16);
                    number.Set(Mathf.RoundToInt(100 * get()) + "%");
                }
                void Change(float value)
                {
                    value = Mathf.Clamp01(Mathf.Round(value * 100) / 100);
                    if (Mathf.Abs(value - get()) < .0001f) return;
                    set(value); Repaint();
                }
                void Scrub(PointerEventData e)
                {
                    if (RectTransformUtility.ScreenPointToLocalPointInRectangle(baseBar.rectTransform,
                        e.position, e.pressEventCamera, out var p)) Change(p.x / 152);
                }
                var zone = Hot(m, 64, y + 12, 163, 18, null);
                zone.pointDown = zone.drag = Scrub;
                Button(m, 239, y, 29, 25, "-", () => Change(get() - .1f), captionScale: 1.18f);
                Button(m, 275, y, 29, 25, "+", () => Change(get() + .1f), captionScale: 1.18f);
                Repaint();
            }
            Volume("MASTER", 99, () => sound.master, v => { sound.master = v; sound.Apply(); });
            Volume("MUSIC", 136, () => sound.musicVolume, v => { sound.musicVolume = v; sound.Apply(); });
            Volume("EFFECTS", 173, () => sound.effectsVolume, v => { sound.effectsVolume = v; sound.Apply(); });
            Volume("屏幕震动", 210, () => ShakeScale, v => { ShakeScale = v; PlayerPrefs.SetFloat("Sleigh.ShakeScale", v); });
            Volume("闪光强度", 247, () => FlashScale, v => { FlashScale = v; PlayerPrefs.SetFloat("Sleigh.FlashScale", v); });

            void Toggle(string name, int y, Func<bool> get, Action click)
            {
                var row = FestivalInlay.Draw(m, FestivalInlay.Style.Badge, 344, y, 229, 34, Hex(0x452134));
                Label(row.transform, 10, 11, 134, name, 1, White);
                var state = Label(row.transform, 144, 11, 29, "", 1, White, 1);
                var key = FestivalInlay.Draw(row.transform, FestivalInlay.Style.Toggle, 180, 7, 40, 20, Gold);
                void Repaint()
                {
                    bool active = get();
                    key.rank = active ? 1 : 0;
                    key.color = state.color = active ? Green : Muted;
                    key.SetVerticesDirty();
                    state.Set(active ? "开启" : "关闭");
                }
                Hot(row.transform, 0, 0, 229, 34, () => { click(); Repaint(); sound.Play("click"); },
                    () => row.color = Hex(0x643047), () => row.color = Hex(0x452134));
                Repaint();
            }
            Toggle("静音", 98, () => sound.mute, () => { sound.mute = !sound.mute; sound.Apply(); });
            Toggle("减少动态效果", 146, () => reduceMotion, () => { reduceMotion = !reduceMotion; PlayerPrefs.SetInt("Sleigh.ReduceMotion", reduceMotion ? 1 : 0); });
            Toggle("加速敌方行动", 194, () => fastEnemy, () => { fastEnemy = !fastEnemy; PlayerPrefs.SetInt("Sleigh.FastEnemy", fastEnemy ? 1 : 0); });
            Toggle("结束回合前确认", 242, () => confirmEnd, () => { confirmEnd = !confirmEnd; PlayerPrefs.SetInt("Sleigh.ConfirmEnd", confirmEnd ? 1 : 0); });
            bool inRun = run != null && run.active;
            Button(m, inRun ? 185 : 260, 312, 120, 28, "BACK", CloseModal, Hex(0x1c5a48), captionScale: 1.05f);
            if (inRun) Button(m, 335, 312, 120, 28, "TITLE", () => Confirm("Return to title? Continue resumes from the start of this night.", () => Navigate(ShowTitle)), captionScale: 1.05f);
        }
        void Confirm(string text, Action yes)
        { var m = OpenModal("ARE YOU SURE?"); Label(m, 120, 115, 400, text, 1, White, 1, true); Button(m, 170, 250, 140, 26, "YES", () => { CloseModal(); yes(); }, Hex(0x8e1d2b)); Button(m, 330, 250, 140, 26, "BACK", CloseModal); }
    }
}
