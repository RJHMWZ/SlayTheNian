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
        class ShopItem { public string type, id; public int price; public bool sold; }
        List<ShopItem> shopItems;
        int rewrapPrice, donatePrice;
        bool shopRewrapped;

        void ShowShop(bool generate)
        {
            if (generate)
            {
                float discount = (run.Has("elfcoupon") ? .8f : 1) * (run.Adv(7) ? 1.15f : 1); int price(int b) => Battle.Round((b + run.Int(-6, 6)) * discount);
                shopItems = new List<ShopItem>(); shopRewrapped = false;
                foreach (var id in run.GiftChoices(false, 5)) shopItems.Add(new ShopItem { type = "gift", id = id, price = price(new[] { 0, 50, 76, 150 }[DB.Gifts[id].rarity]) });
                for (int i = 0; i < 3; i++) { string id = run.RandomRelic(); if (id != null && !shopItems.Any(x => x.type == "relic" && x.id == id)) shopItems.Add(new ShopItem { type = "relic", id = id, price = price(new[] { 0, 150, 210, 270 }[DB.Relics[id].rarity]) }); }
                for (int i = 0; i < 3; i++) shopItems.Add(new ShopItem { type = "potion", id = run.RandomPotion(), price = price(56) });
                var parts = DB.Parts.Keys.ToList(); run.Shuffle(parts); foreach (var id in parts.Take(2)) shopItems.Add(new ShopItem { type = "part", id = id, price = price(new[] { 0, 45, 65, 90 }[DB.Parts[id].rarity]) });
                rewrapPrice = Battle.Round(75 * discount); donatePrice = Battle.Round(40 * discount);
            }
            NewScreen("Shop"); Scenery("FestivalLanternStreet", Hex(0x94727d)); Hud();
            var counter = PanelBox(ui, 155, 55, 477, 256, Hex(0xd99b56));
            FestivalInlay.Draw(counter, FestivalInlay.Style.Rule, 15, 126, 447, 5, Hex(0xb25849));
            FestivalInlay.Draw(ui, FestivalInlay.Style.Ribbon, 9, 63, 140, 36, Hex(0x9e2836));
            Label(ui, 28, 72, 101, "年货铺", 1.23f, White, 1);
            FestivalInlay.Draw(world, FestivalInlay.Style.Shadow, 35, 216, 96, 12, Hex(0x1e1221, .6f));
            Sprite(world, "Enemy", "witch", 83, 222, .95f);
            Label(ui, 10, 107, 140, "年礼都是手工制作。", .96f, White, 1).outlined = true;
            Label(ui, 169, 191, 165, "遗物", 1, Gold, 1);
            Label(ui, 339, 191, 166, "年节补给", 1, Gold, 1);
            Label(ui, 509, 191, 110, "年礼配件", 1, Gold, 1);
            Rect(ui, 336, 194, 1, 101, Hex(0x79404a));
            Rect(ui, 506, 194, 1, 101, Hex(0x79404a));
            Label(ui, 164, 326, 343, "捐赠压岁钱获得6点年味。", .95f, White).outlined = true;
            int gi = 0, ri = 0, pi = 0, ti = 0;
            bool announceRare = generate;
            foreach (var item in shopItems)
            {
                float x, y; RectTransform root; string desc, title;
                bool isCard = item.type == "gift";
                int centre;
                if (isCard)
                {
                    centre = 207 + gi++ * 93;
                    x = centre - 33; y = 68;
                    var g = new Gift { Id = item.id, Uid = -1 };
                    root = Card(ui, g, x, y);
                    if (generate)
                    {
                        bool announce = announceRare && g.Def.rarity == 3;
                        Appear(root, .036f * gi, false, announce ? "rare" : null);
                        if (announce) announceRare = false;
                    }
                    title = g.Name; desc = CompareTip(g, null);
                }
                else
                {
                    centre = item.type == "relic" ? 195 + ri++ * 55 : item.type == "potion" ? 365 + pi++ * 56 : 536 + ti++ * 55;
                    x = centre - 25; y = 211;
                    var d = item.type == "relic" ? DB.Relics[item.id] : item.type == "potion" ? DB.Potions[item.id] : DB.Parts[item.id];
                    title = d.name; desc = d.desc;
                    root = Group(ui, "Shop:" + title, x, y, 50, 76);
                    FestivalInlay.Draw(root, FestivalInlay.Style.Shadow, 9, 27, 32, 7, Hex(0x170f20, .64f));
                    var art = Sprite(root, "Icon", item.type + "_" + item.id, 25, 15, 1.44f);
                    if (art) SleighMotion.Add(art.rectTransform, SleighMotion.Style.Float, 1, 2.5f, x);
                    var label = Label(root, 0, 36, 50, title, .9f, White, 1, true);
                    label.lineGap = 1;
                }
                if (item.sold)
                {
                    root.gameObject.SetActive(false);
                    Label(ui, centre - 24, y + (isCard ? 40 : 24), 48, "SOLD", 1, Muted, 1);
                    continue;
                }
                bool enough = run.cookies >= item.price;
                float w = isCard ? 66 : 50, h = isCard ? 109 : 83;
                var hsp = Hot(root, 0, 0, w, h, () => Buy(item));
                var focus = FestivalInlay.Draw(root, FestivalInlay.Style.Focus, -2, -2, w + 4, h + 4, enough ? Gold : Pink);
                focus.gameObject.SetActive(false);
                hsp.enter = () => { focus.gameObject.SetActive(true); sound.Play(isCard ? "cardHover" : "hover"); };
                hsp.exit = () => { if (focus) focus.gameObject.SetActive(false); };
                BindTip(hsp, title, desc + "\n\n" + (enough ? item.price + " 压岁钱" : "还差 " + (item.price - run.cookies) + " 压岁钱"));
                float priceY = isCard ? 99 : 73;
                Sprite(root, "Icon", "coin", w / 2 - 12, priceY, .86f);
                Label(root, w / 2 - 4, priceY - 6, 29, item.price.ToString(), 1, enough ? Gold : Pink);
            }
            Button(ui, 16, 237, 127, 28, "REWRAP " + rewrapPrice, () => OpenGiftPicker("REWRAP A GIFT", run.bag.Where(x => x.CanUpgrade).ToList(), g => { if (run.Spend(rewrapPrice)) { g.Upgrade = true; shopRewrapped = true; ShowShop(false); } }), Hex(0x1c5a3a), !shopRewrapped && run.cookies >= rewrapPrice && run.bag.Any(x => x.CanUpgrade));
            Button(ui, 16, 274, 127, 28, "DONATE " + donatePrice, () => { if (run.Spend(donatePrice)) { run.AddSpirit(6); donatePrice += 20; ShowShop(false); } }, Hex(0xa8741f), run.cookies >= donatePrice);
            Button(ui, 518, 319, 111, 27, "LEAVE >", FinishNode, Hex(0x8e1d2b));
        }
        void Buy(ShopItem item)
        {
            if (item.sold || run.cookies < item.price) { sound.Play("error"); Toast("Not enough cookies, love!", Red); return; }
            if (item.type == "potion" && run.potions.All(x => !string.IsNullOrEmpty(x))) { Toast("Your potion belt is full!", Red); return; }
            if (item.type == "part") { if (!run.bag.Any(x => x.CanPart)) { Toast("None of your gifts has room for it!", Red); return; } InstallPart(item.id, () => { run.Spend(item.price); item.sold = true; ShowShop(false); }); return; }
            if (!run.Spend(item.price)) return;
            WithDeckFeedback(() =>
            {
                if (item.type == "gift") run.AddGift(item.id); if (item.type == "relic") run.AddRelic(item.id); if (item.type == "potion") run.AddPotion(item.id);
                item.sold = true; ShowShop(false); sound.Play(item.type == "relic" ? "relic" : "clink"); Burst(116, 27, Gold, 12); Pulse(hudCookies.rectTransform);
            });
        }
    }
}
