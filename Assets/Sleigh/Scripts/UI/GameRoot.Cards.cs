using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static Sleigh.PixelUI;

namespace Sleigh
{
    public partial class GameRoot
    {
        GameObject giftPrefab;
        static Color CardInk(string type)
        {
            switch (type)
            {
                case "atk": return Hex(0xb92c36);
                case "skl": return Hex(0x176558);
                case "friend": return Hex(0x9a405f);
                case "pow": return Hex(0xad591d);
                default: return Hex(0x533068);
            }
        }
        static bool IsGuard(Gift g) => g.Def.type == "skl" && g.Def.values.Any(v => v.key == "b");
        static string CardKind(Gift g) => IsGuard(g) ? "防御" : Chinese.Text(DB.TypeName(g.Def.type));
        static string Grade(Gift g)
        {
            switch (g.Def.rarity)
            {
                case 1: return "普通";
                case 2: return "罕见";
                case 3: return "稀有";
                case 4: return "伙伴";
                case 9: return "诅咒";
                default: return "初始";
            }
        }
        static Color BodyInk(Gift g) => IsGuard(g) ? Hex(0x23588a) : CardInk(g.Def.type);
        static string CardMark(Gift g)
        {
            string kind = CardKind(g), grade = Grade(g);
            return (kind == grade ? kind : kind + "  ·  " + grade) + (g.Upgrade ? "  + " : "");
        }

        // Use a separate readable layout for reward and inspection cards. Never
        // resize the hand slots or the target surface when previewing a gift.
        RectTransform FullCard(Transform parent, Gift g, float x, float y, Battle preview = null)
        {
            const float w = 140, h = 228;
            var root = Acquire(parent, "ReadCard", "年礼详情 " + g.Name, x, y, w, h);
            FestivalInlay.Draw(root, FestivalInlay.Style.Scroll, 0, 0, w, h, BodyInk(g), g.Def.rarity, g.Upgrade);
            bool priced = !g.Def.flags.Contains("u");
            if (priced) Label(root, 2, 6, 26, g.Cost.ToString(), 1.5f, White, 1);
            Label(root, priced ? 30 : 5, 7, priced ? 104 : 130, g.Name, 1.3f, g.Upgrade ? Green : White, 1);
            if (g.Def.type == "friend")
            {
                var f = DB.Frame("Enemy", g.Def.enemy);
                Sprite(root, "Enemy", g.Def.enemy, 70, 114, Mathf.Min(100f / f.width, 76f / f.height), portrait: true);
            }
            else
            {
                string art = DB.Frame("Gift", g.Id) != null ? g.Id : g.Def.type;
                Sprite(root, "Gift", art, 30, 35, 1, false, 80, 80);
            }
            if (!string.IsNullOrEmpty(g.ToyPart)) Sprite(root, "Icon", "part_" + g.ToyPart, 117, 103);
            var mark = Label(root, 7, 122, 126, CardMark(g), 1, RarityInk(g), 1);
            if (g.Def.rarity == 0) mark.color = White;
            string text = g.Description(preview);
            float size = 1;
            int lines = PixelLabel.Lines(text, 112, size, true).Count;
            while (lines > 4 && size > .76f)
            {
                size -= .05f;
                lines = PixelLabel.Lines(text, 112, size, true).Count;
            }
            var desc = Label(root, 14, Mathf.Round(180 - lines * (12 * size + 3) / 2), 112, text,
                size, Hex(0x401e29), 1, true);
            desc.shadow = false;
            desc.numberInk = IsGuard(g) ? Hex(0x145798) : g.Def.type == "skl" ? Hex(0x00644a) : Hex(0xab1a22);
            desc.lineGap = 3;
            return root;
        }

        void DescribeHand(Gift g)
        {
            if (busy && !acceptingNext || dragGhost || selectedGift != null || modal) return;
            string desc = g.Description(battle);
            if (!string.IsNullOrEmpty(g.ToyPart)) desc += "\n" + DB.Parts[g.ToyPart].name + "  " + DB.Parts[g.ToyPart].desc;
            int lines = PixelLabel.Lines(desc, 202, 1, true).Count;
            var panel = TipPanel(226, 31 + 14 * lines, RarityInk(g));
            Label(panel, 12, 6, 99, g.Name, 1, g.Upgrade ? Green : Gold);
            Label(panel, 111, 6, 103, CardMark(g), 1, White, 2);
            Rect(panel, 12, 21, 202, 1, Hex(0x844049));
            var body = Label(panel, 12, 24, 202, desc, 1, White, 0, true);
            body.lineGap = 2; body.numberInk = Gold;
        }

        static int Hits(Gift g)
        {
            if (g.Id == "baubles" || g.Id == "stampede") return 3;
            if (g.Def.type == "friend")
                foreach (var move in g.Def.steps) if (move.op == "atk") return Mathf.Max(1, move.hits);
            return 1;
        }

        // Always show damage before armour on the face. The aim strip and
        // target HP preview show how much life the actual target would lose.
        static void StatText(PixelLabel label, int original, int value, int hits)
        {
            label.Set(value + (hits > 1 ? "×" + hits : ""));
            label.color = value == original ? White : value > original ? Hex(0xa6ff9b) : Hex(0xff9986);
        }

        RectTransform Card(Transform parent, Gift g, float x, float y, float scale = 1, Battle preview = null)
        {
            if (!giftPrefab) giftPrefab = Resources.Load<GameObject>("Sleigh/Prefabs/GiftView");
            var r = Acquire(parent, "Card", "Gift", x, y, 66, 88, giftPrefab);
            r.name = "Gift " + g.Uid + ": " + g.Name; r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, -y); r.localScale = Vector3.one * scale;
            string art = g.Def.type == "friend" ? g.Def.enemy : g.Id;
            if (g.Def.type != "friend" && DB.Frame("Gift", art) == null) art = g.Def.type;
            var body = r.GetComponent<Image>();
            if (body) { body.color = Color.clear; body.raycastTarget = false; }
            bool priced = !g.Def.flags.Contains("u");
            FestivalInlay.Draw(r, FestivalInlay.Style.Gift, 0, 0, 66, 88, BodyInk(g), g.Def.rarity, g.Upgrade);
            Image illustration;
            if (g.Def.type == "friend")
            {
                var f = DB.Frame("Enemy", art);
                illustration = Sprite(r, "Enemy", art, 33, 64, Mathf.Min(44f / f.width, 42f / f.height), portrait: true);
            }
            else illustration = Sprite(r, "Gift", art, 13, 23, 1, false, 40, 40);
            if (illustration) illustration.name = "Festival card illustration";
            Label(r, priced ? 17 : 3, 4, priced ? 45 : 60, g.Def.name, .94f, g.Upgrade ? Hex(0xc8ffb0) : White, 1);
            if (priced) Label(r, -3, 1, 18, g.Cost.ToString(), 1.2f, preview != null && g.Cost > preview.Energy ? Pink : White, 1).name = "Gift cost";
            var values = g.Values();
            bool damage = values.TryGetValue("d", out int baseAmount);
            if (g.Id == "bellybump" && preview != null) { damage = true; baseAmount = preview.Player.Block; }
            if (damage || values.TryGetValue("b", out baseAmount))
            {
                int actual = preview == null ? baseAmount : damage ? preview.DamageCalc(preview.Player, null, baseAmount)
                    : preview.BlockCalc(preview.Player, baseAmount);
                int hits = damage ? Hits(g) : 1;
                Sprite(r, "Icon", damage ? "sword" : "shield", hits > 1 ? 16 : 22, 76);
                var amount = Label(r, hits > 1 ? 25 : 31, 70, hits > 1 ? 35 : 29, "", 1.05f);
                amount.name = "Gift value";
                StatText(amount, baseAmount, actual, hits);
            }
            else Label(r, 3, 70, 60, g.Id == "bellybump" ? "护甲" : CardKind(g), 1, White, 1);
            if (!string.IsNullOrEmpty(g.ToyPart)) Sprite(r, "Icon", "part_" + g.ToyPart, 60, 21);
            if (Application.isPlaying && !IsBaking)
                PixelUI.Ensure<CardSurfaceEffects>(r).Configure(g.Uid, reduceMotion);
            return r;
        }
        string GiftTip(Gift g, Battle c = null)
        { return CardMark(g) + "\n" + g.Description(c, hoveredUnit) + (string.IsNullOrEmpty(g.ToyPart) ? "" : "\n" + DB.Parts[g.ToyPart].name + "  " + DB.Parts[g.ToyPart].desc); }

        string CompareTip(Gift g, Battle c)
        {
            string text = GiftTip(g, c);
            if (!g.CanUpgrade) return text;
            var up = g.Copy(); up.Upgrade = true;
            return text + "\n\n升级后  " + up.Cost + " 喜气\n" + up.Description(c);
        }
        void OpenBag(IEnumerable<Gift> list, string title)
        {
            OpenGiftPicker(title, list.OrderBy(x => x.Def.type).ThenBy(x => x.Def.rarity).ThenBy(x => x.Name).ToList(),
                g => ShowGiftDetail(g, () => OpenBag(list, title)), "BACK", null, "Hover or tap a gift to inspect it.");
        }
        void ShowGiftDetail(Gift g, Action back)
        {
            var m = OpenModal(g.Name, back);
            var preview = ScreenName == "Combat" ? battle : null;
            bool compare = g.CanUpgrade || g.Upgrade;
            var first = g.Copy(); first.Upgrade = false;
            FullCard(m, first, compare ? 128 : 250, 68, preview);
            if (compare)
            {
                var upgraded = g.Copy(); upgraded.Upgrade = true;
                FullCard(m, upgraded, 372, 68, preview);
                Label(m, 128, 46, 140, g.Upgrade ? "原版" : "当前", 1, White, 1);
                Label(m, 372, 46, 140, g.Upgrade ? "已升级" : "升级后", 1, Green, 1);
                Sprite(m, "Icon", "st_might", 320, 149, 1.4f);
                string change = "升级";
                var before = first.Values();
                if (first.Cost != upgraded.Cost) change = "喜气 " + first.Cost + " > " + upgraded.Cost;
                else foreach (var pair in upgraded.Values())
                {
                    if (!before.TryGetValue(pair.Key, out int old) || old == pair.Value) continue;
                    string key = pair.Key == "b" ? "护甲" : pair.Key == "d" ? "伤害" : "效果";
                    change = key + "\n" + old + " > " + pair.Value;
                    break;
                }
                Label(m, 275, 169, 90, change, 1, Gold, 1).lineGap = 4;
            }
            if (!string.IsNullOrEmpty(g.ToyPart))
                Label(m, 40, 303, 560, DB.Parts[g.ToyPart].name + "  " + DB.Parts[g.ToyPart].desc, 1, Gold, 1);
            Button(m, 268, 323, 104, 23, "BACK", back);
        }
        void OpenGiftPicker(string title, IList<Gift> list, Action<Gift> pick, string cancel = "BACK", Action onCancel = null, string subtitle = null, Func<Gift, string> badge = null, Action<RectTransform> footer = null, int page = 0)
        {
            Action close = onCancel ?? CloseModal;
            var m = OpenModal(title, cancel == null ? (Action)(() => { }) : close);
            if (!string.IsNullOrEmpty(subtitle)) Label(m, 30, 44, 580, subtitle, .95f, Pink, 1, true);
            var sorted = list.ToList(); int pageCount = Mathf.Max(1, Mathf.CeilToInt(sorted.Count / 12f)); page = Mathf.Clamp(page, 0, pageCount - 1);
            for (int j = 0; j < 12 && j + page * 12 < sorted.Count; j++)
            {
                var g = sorted[j + page * 12]; float x = 47 + j % 6 * 94, y = 71 + j / 6 * 114;
                var card = Card(m, g, x, y);
                var h = Hot(card, 0, 0, 66, 88, () => { CloseModal(); WithDeckFeedback(() => pick(g), g); });
                BindTip(h, g.Name, CompareTip(g, ScreenName == "Combat" ? battle : null));
                if (badge != null) Label(m, x - 10, y + 91, 86, badge(g), .63f, Gold, 1, true);
            }
            if (sorted.Count == 0) Label(m, 80, 148, 480, "No gifts available.", 1, Muted, 1);
            int p = page;
            if (pageCount > 1)
            { Button(m, 19, 137, 24, 28, "<", () => OpenGiftPicker(title, list, pick, cancel, onCancel, subtitle, badge, footer, p - 1), null, page > 0);
                Button(m, 600, 137, 24, 28, ">", () => OpenGiftPicker(title, list, pick, cancel, onCancel, subtitle, badge, footer, p + 1), null, page < pageCount - 1);
                Label(m, 255, 304, 130, (page + 1) + " / " + pageCount, .7f, Muted, 1); }
            if (cancel != null) Button(m, 250, 328, 140, 22, cancel, close);
            footer?.Invoke(m);
        }
        void ChooseGifts(string[] ids, string title, Action<string> pick, Action skip = null)
        {
            var m = OpenModal(title, skip ?? CloseModal);
            bool friends = ids.Length > 0 && DB.Gifts[ids[0]].type == "friend";
            Label(m, 60, 43, 520, friends ? "选择一位伙伴同行" : "选择一件年礼加入福袋", 1, Muted, 1);
            float step = Mathf.Min(168, 612f / Mathf.Max(1, ids.Length));
            float scale = Mathf.Min(1, (step - 8) / 140);
            bool rareAnnounced = false;
            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i]; var g = new Gift { Id = id, Uid = -1 };
                float cx = 320 + (i - (ids.Length - 1) * .5f) * step;
                var card = FullCard(m, g, Mathf.Round(cx - 70 * scale), Mathf.Round(184 - 114 * scale));
                card.localScale = Vector3.one * scale;
                var focus = FestivalInlay.Draw(card, FestivalInlay.Style.Focus, -3, -3, 146, 234, Gold);
                focus.gameObject.SetActive(false);
                var hot = Hot(card, 0, 0, 140, 228, () => { CloseModal(); WithDeckFeedback(() => pick(id)); });
                hot.enter = () => { focus.gameObject.SetActive(true); sound.Play("cardHover"); };
                hot.exit = () => { if (focus) focus.gameObject.SetActive(false); };
                bool announce = !rareAnnounced && g.Def.rarity == 3;
                Appear(card, .035f * i, true, announce ? "rare" : null);
                rareAnnounced |= announce;
            }
            Button(m, 265, 315, 110, 25, "SKIP", () => { CloseModal(); skip?.Invoke(); });
        }
        void ChooseParts(string[] ids, Action<string> pick, Action skip = null)
        {
            var m = OpenModal("CHOOSE A TOY PART", skip ?? CloseModal);
            Label(m, 40, 50, 560, "Then choose a gift to fit it on.", .85f, Muted, 1);
            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i]; var d = DB.Parts[id]; float x = 320 - ids.Length * 170 / 2 + i * 170;
                var box = PanelBox(m, x + 5, 104, 160, 158, Gold); Sprite(box, "Icon", "part_" + id, 80, 34, 2);
                Label(box, 8, 61, 144, d.name, .9f, Gold, 1); Label(box, 12, 88, 136, d.desc, .85f, White, 1, true);
                Button(box, 14, 126, 132, 22, "CHOOSE", () => { CloseModal(); pick(id); });
            }
            Button(m, 250, 313, 140, 24, "NOT NOW", () => { CloseModal(); skip?.Invoke(); });
        }
        void InstallPart(string id, Action done)
        {
            OpenGiftPicker("FIT " + DB.Parts[id].name.ToUpperInvariant(), run.bag.Where(g => g.CanPart).ToList(), g => { g.ToyPart = id; done?.Invoke(); }, "BACK", null, DB.Parts[id].desc);
        }
        void PotionMenu(int slot)
        {
            if (busy) return; string id = run.potions[slot]; if (string.IsNullOrEmpty(id)) return;
            var d = DB.Potions[id]; bool inBattle = ScreenName == "Combat";
            var m = OpenModal(d.name); Sprite(m, "Icon", "potion_" + id, 320, 98, 3); Label(m, 130, 147, 380, d.desc, 1, White, 1, true);
            Button(m, 120, 266, 120, 24, "DRINK", () =>
            {
                CloseModal();
                if (inBattle)
                { if (id == "smoke" && battle.Kind != "normal") { Toast("No running from this one!", Red); return; } if (d.target == "e") { potionAim = slot; powerAim = false; selectedGift = null; RefreshBattleUI(); } else { if (battle.UsePotion(slot)) PlayBattleCues(); } }
                else
                { if (id == "hotcocoa") run.Heal(20); if (id == "deermilk") run.GainMaxHP(5); if (id == "wishbone") run.Heal(Battle.Round(run.maxHp * .3f)); if (id == "elixir") run.AddSpirit(10); run.potions[slot] = null; sound.Play("potion"); RefreshCurrentScreen(); }
            }, Hex(0x1c5a3a), inBattle || d.outside);
            Button(m, 260, 266, 120, 24, "DISCARD", () => { run.potions[slot] = null; CloseModal(); RefreshCurrentScreen(); });
            Button(m, 400, 266, 120, 24, "BACK", CloseModal);
        }
        void RefreshCurrentScreen()
        {
            if (ScreenName == "Combat") RefreshBattleUI(); else if (ScreenName == "Map") ShowMap(); else if (ScreenName == "Shop") ShowShop(false);
            else if (ScreenName == "Event") RenderEvent(); else if (ScreenName == "Reward") RenderReward();
            else if (ScreenName == "Rest") ShowRest();
        }
    }
}
