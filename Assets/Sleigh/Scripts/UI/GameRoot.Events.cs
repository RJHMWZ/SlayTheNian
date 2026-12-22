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
        EventDef currentEvent;
        EventOutcome eventOutcome;
        string restMessage;

        void ShowEvent(EventDef e)
        { currentEvent = e; eventOutcome = null; RenderEvent(); }
        static string EventPicture(string id)
        {
            switch (id)
            {
                case "lostelf": return "snowman";
                case "pond": case "blizzard": return "jackfrost";
                case "elfgame": case "naughtykid": return "krampimp";
                case "cookiejar": return "coalbaron";
                case "stable": case "sleigh": return "toysoldier";
                case "ball": return "general";
                case "gingerhouse": return "gingerling";
                case "snowmanfriend": return "snowman";
                case "well": case "fallenstar": case "mirror": return "alpha";
                case "carolers": case "angels": return "bat";
                case "cocoastand": case "toymaker": return "witch";
                case "mistletoe": case "postman": return "penguin";
                case "fishing": return "fruitcake";
                case "workshop": case "factory": return "nutgrunt";
                default: return "jack";
            }
        }
        void RenderEvent()
        {
            NewScreen("Event"); TiledBackground(true); Hud(); var p = PanelBox(ui, 60, 54, 520, 286, Gold);
            Label(p, 12, 12, 496, currentEvent.title.ToUpperInvariant(), 1.2f, Gold, 1);
            Rect(p, 35, 38, 450, 1, Hex(0x8c4842));
            string art = EventPicture(currentEvent.id);
            FestivalInlay.Draw(p, FestivalInlay.Style.Shadow, 34, 156, 97, 12, Hex(0x1e1221, .68f));
            Sprite(p, "Enemy", art, 82, 160, Mathf.Min(1.22f, 100f / DB.Frame("Enemy", art).width));
            string story = CharacterText(eventOutcome?.text ?? currentEvent.text);
            float size = PixelLabel.Lines(story, 336, 1, true).Count > 9 ? .85f : 1;
            float height = PixelLabel.Lines(story, 336, size, true).Count * 12 * size;
            Label(p, 157, Mathf.Round(111 - height / 2), 336, story, size, White, 0, true);
            if (eventOutcome == null)
            {
                for (int i = 0; i < currentEvent.choices.Length; i++)
                {
                    int index = i; var c = currentEvent.choices[i]; bool ok = run.cookies >= c.price && (!c.needsPotion || run.potions.Any(x => !string.IsNullOrEmpty(x)));
                    Button(p, 16, 192 + i * 26, 488, 22, (i + 1) + ". " + c.label, () =>
                    WithDeckFeedback(() =>
                    {
                        int relicCount = run.relics.Count, money = run.cookies, hp = run.hp;
                        eventOutcome = EventRules.Resolve(run, currentEvent.id, index);
                        RenderEvent();
                        if (run.relics.Count > relicCount) sound.Play("relic");
                        if (run.cookies > money) sound.Play("coin");
                        if (run.hp != hp) sound.Play(run.hp > hp ? "heal" : "hurt");
                        HandleEventOutcome();
                    }), null, ok);
                }
            }
            else Button(p, 160, 244, 200, 24, eventOutcome.fight != null ? "FIGHT!" : "CONTINUE >", () =>
            { if (eventOutcome.fight != null) StartBattle(eventOutcome.fight, eventOutcome.kind); else FinishNode(); }, Hex(0x1c5a3a));
        }
        void HandleEventOutcome()
        {
            if (eventOutcome.choose != null) ChooseGifts(eventOutcome.choose, "CHOOSE A GIFT", id => { run.AddGift(id); RenderEvent(); });
            else if (eventOutcome.picker != null) EventPicker(eventOutcome.picker);
        }
        void EventPicker(string mode)
        {
            var list = mode == "upgrade" ? run.bag.Where(x => x.CanUpgrade).ToList() : mode == "dup" ? run.bag.Where(x => x.Def.type != "curse").ToList() : run.bag.ToList();
            if (mode == "leave" && run.bag.Count <= 5) { run.doubleJoy = false; Toast("Your sack is too light to spare a gift.", Muted); return; }
            if (list.Count == 0) { Toast("Nothing to rewrap.", Muted); return; }
            OpenGiftPicker(mode == "upgrade" ? "REWRAP A GIFT" : mode == "leave" ? "LEAVE A GIFT" : mode == "dup" ? "DUPLICATE A GIFT" : "TRANSFORM A GIFT", list, g =>
            {
                if (mode == "upgrade") g.Upgrade = true;
                else if (mode == "leave") run.LeaveGift(g);
                else if (mode == "dup") run.AddGift(g.Id, g.Upgrade);
                else { int rarity = g.Def.rarity; run.bag.Remove(g); string id = run.RandomGift(rarity >= 1 && rarity <= 3 ? Mathf.Min(3, rarity + (run.Random() < .3 ? 1 : 0)) : run.RollRarity()); run.AddGift(id); eventOutcome.text += "\nIt became " + DB.Gifts[id].name + "!"; }
                RenderEvent(); sound.Play("buff");
            }, "SKIP", () => { run.doubleJoy = false; CloseModal(); }, null, mode == "leave" ? (Func<Gift, string>)(g => { int n = run.Joy(g); if (run.doubleJoy && n > 0) n *= 2; return (n > 0 ? "+" : "") + n + " SPIRIT"; }) : null);
        }
        void ShowRest()
        {
            NewScreen("Rest"); Scenery("FestivalHearth", Hex(0xead5d5)); Hud();
            FestivalInlay.Draw(ui, FestivalInlay.Style.Badge, 218, 44, 204, 26, Hex(0x301526, .96f));
            FestivalInlay.Draw(world, FestivalInlay.Style.Shadow, 190, 299, 89, 13, Hex(0x241322, .49f));
            Sprite(world, "Claus", DB.CharacterArt(run.character), 234, 305, 1);
            PanelBox(ui, 448, 107, 190, 150, Hex(0xbd794b));
            Label(ui, 460, 118, 166, run.hp + " / " + run.maxHp + " 生命", .88f, Gold, 1);
            Label(ui, 40, 51, 560, "FIRESIDE - A QUIET NIGHT", 1, Gold, 1);
            if (restMessage != null)
            { Label(ui, 462, 152, 164, restMessage, .86f, White, 0, true); Button(ui, 460, 218, 166, 24, "CONTINUE >", FinishNode, Hex(0x1c5a3a)); return; }
            int heal = Battle.Round(run.maxHp * (run.Adv(5) ? .22f : .3f)) + (run.Has("cocoapot") ? 15 : 0);
            void finish(string message, string cue = null)
            { restMessage = message; ShowRest(); if (cue != null) sound.Play(cue); }
            Button(ui, 460, 140, 166, 24, "REST (+" + heal + " HP)", () => { run.Heal(heal); finish("You doze by the crackling fire. The aches fade away.", "heal"); }, Hex(0x1c5a3a));
            Button(ui, 460, 174, 166, 24, "REWRAP A GIFT", () => OpenGiftPicker("REWRAP A GIFT", run.bag.Where(x => x.CanUpgrade).ToList(), g => { g.Upgrade = true; finish("Ribbons tied, bows fluffed. Good as new."); }), null, run.bag.Any(x => x.CanUpgrade));
            Button(ui, 460, 208, 166, 24, "写下新春祝愿（年味+8）", () => { run.AddSpirit(8); finish("Dear Nick, remember the boy who carved toys for everyone?\n+8 Spirit"); }, Hex(0x8e1d2b));
        }
        void ShowTreasure()
        {
            NewScreen("Treasure"); TiledBackground(); Hud();
            Label(ui, 40, 56, 560, "A STOCKING STUFFED WITH SOMETHING...", 1, Gold, 1);
            var sock = SpringFestivalProp.BlessingBag(world, 320, 140);
            sock.rectTransform.pivot = new Vector2(.5f, 1); SleighMotion.Add(sock.rectTransform, SleighMotion.Style.Swing, 1.45f, 3);
            Action open = () => { if (busy) return; string id = run.RandomRelic(); if (id != null) run.AddRelic(id); else run.cookies += 100;
                if (Application.isPlaying) StartCoroutine(OpenStocking(sock, id)); else RevealStocking(id); };
            var hot = Hot(world, 280, 130, 80, 150, open, () => { if (!busy) SleighMotion.Add(sock.rectTransform, SleighMotion.Style.Swing, 3.4f, 3); }, () => { if (!busy) SleighMotion.Add(sock.rectTransform, SleighMotion.Style.Swing, 1.45f, 3); });
            Button(ui, 240, 290, 160, 26, "OPEN STOCKING", open, Hex(0x8e1d2b));
        }
    }
}
