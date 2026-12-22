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
        void OpenLedger(int selection = 0, int page = 0)
        {
            const int pageSize = 9;
            var all = DB.All.enemies.Where(e => e.id != "naughtylist" || Ledger.Get(e.id).seen).ToArray(); selection = Mathf.Clamp(selection, 0, all.Length - 1); page = Mathf.Clamp(page, 0, (all.Length - 1) / pageSize);
            var m = OpenModal("NICE & NAUGHTY LEDGER / " + all.Count(e => Ledger.Get(e.id).seen) + "/" + all.Length, titleScale: 1.4f);
            var p = PanelBox(m, 30, 49, 580, 258, Gold); Rect(p, 198, 8, 1, 242, Hex(0x54618c));
            for (int i = 0; i < pageSize && page * pageSize + i < all.Length; i++)
            { int index = page * pageSize + i; var e = all[index]; var l = Ledger.Get(e.id); Button(p, 8, 9 + i * 26, 182, 24, l.seen ? e.name : "???", () => OpenLedger(index, page), index == selection ? Hex(0xa8741f) : Hex(0x253262), captionScale: 1.05f); }
            var d = all[selection]; var entry = Ledger.Get(d.id); var art = Sprite(p, "Enemy", d.id, 278, 153, Mathf.Min(1.4f, 95f / DB.Frame("Enemy", d.id).height)); if (art && !entry.seen) art.color = Color.black;
            Label(p, 212, 10, 352, entry.seen ? d.name : "???", 1.3f, Gold, 1);
            string description = entry.seen ? d.lore + "\n\nLoves: " + (entry.love ? DB.LikeLabel(d.love) : "???") + "\nHates: " + (entry.hate ? DB.LikeLabel(d.hate) : "???") + "\nDefeated: " + entry.kills + " / Befriended: " + entry.charms : "You haven't met this monster yet.";
            Label(p, 332, 43, 228, description, 1.1f, White, 0, true);
            if (entry.charms > 0 && DB.Gifts.ContainsKey("f_" + d.id)) Card(p, new Gift { Id = "f_" + d.id }, 243, 158, .8f);
            int pg = page; Button(m, 50, 316, 50, 28, "<", () => OpenLedger((pg - 1) * pageSize, pg - 1), null, page > 0, 1.1f);
            Button(m, 110, 316, 50, 28, ">", () => OpenLedger((pg + 1) * pageSize, pg + 1), null, (page + 1) * pageSize < all.Length, 1.1f);
            Label(m, 174, 323, 160, (page + 1) + " / " + ((all.Length + pageSize - 1) / pageSize), 1.05f, White, 1);
            Button(m, 455, 316, 140, 28, "BACK", CloseModal, captionScale: 1.05f);
        }
        void ShowEnding(bool victory, bool afterPoem = false)
        {
            run.active = false; if (!IsBaking) run.Save();
            NewScreen(victory ? "Victory" : "Defeat", victory ? "end" : null); TiledBackground(victory && !afterPoem);
            if (victory && !afterPoem)
            {
                var poem = new List<string> { run.secret ? "The Naughty List shredded, its dark magic fled," : "The Krampus fell silent, the dark shadow fled", run.secret ? "And Santa stood laughing, his cheeks rosy red." : "And Santa stood blinking, his cheeks rosy red." };
                poem.Add(run.character == "mrs" ? "\"Martha,\" he whispered, \"you've saved Christmas Day!\"" : run.character == "tinsel" ? "\"Tinsel,\" he whispered, \"you've saved Christmas Day!\"" : "\"Rudie,\" he whispered, \"you've saved Christmas Day!\"");
                poem.Add(run.character == "mrs" ? "\"I know, dear,\" she said. \"Now get on that sleigh!\"" : run.character == "tinsel" ? "\"I know, boss,\" she grinned. \"Now get on that sleigh!\"" : "So Rudolph just snorted and lit up the way.");
                if (run.secret) poem.AddRange(new[] { "And all of the friends that were won on the way", "Climbed into the sleigh for the ride Christmas Day." });
                poem.AddRange(new[] { "And kids heard them say as they flew out of sight:", "\"Merry Christmas to all! Have a jolly good night!\"" });
                PlayPoem(new[] { poem.ToArray() }, () => ShowEnding(true, true)); return;
            }
            if (!victory) Rect(bg, 0, 0, 640, 360, Hex(0x1f1031, .48f));
            var theme = victory ? Hex(0x9a2334) : Hex(0x46304d);
            FestivalInlay.Draw(ui, FestivalInlay.Style.Ribbon, 128, 28, 384, 48, theme);
            Label(ui, 168, 41, 304, victory ? run.secret ? "A TRULY NICE CHRISTMAS!" : "MERRY CHRISTMAS!" : "GAME HO-HO-HOVER!",
                1.58f, victory ? Hex(0xffecaf) : White, 1);
            float heroX = victory ? 120 : 167;
            FestivalInlay.Draw(world, FestivalInlay.Style.Shadow, heroX - 67, 272, 134, 16, Hex(0x271320, .56f));
            Sprite(world, "Claus", DB.CharacterArt(run.character), heroX, 280, 1.48f);
            float left = victory ? 207 : 270;
            var scroll = PanelBox(ui, left, victory ? 122 : 99, 226, victory ? 171 : 180, victory ? Gold : Muted);
            Appear(scroll);
            void Stat(int y, string icon, string text, string value)
            {
                Sprite(scroll, "Icon", icon, 22, y + 6, .92f);
                Label(scroll, 39, y, 96, text, 1, White);
                Label(scroll, 129, y, 78, value, 1, victory ? Hex(0xffdb84) : Hex(0xf4baae), 2);
            }
            if (victory)
            {
                int unlocked = Mathf.Min(10, run.advent + 1);
                if (!IsBaking) PlayerPrefs.SetInt("Sleigh.Advent", Mathf.Max(PlayerPrefs.GetInt("Sleigh.Advent", 0), unlocked));
                FestivalInlay.Draw(world, FestivalInlay.Style.Shadow, 455, 273, 132, 16, Hex(0x271320, .52f));
                Sprite(world, "Enemy", "santa", 521, 280, 1.28f);
                var poem = Label(ui, 103, 80, 434, run.secret ? "The list is torn. Every friend you were kind to\ncame to help. Santa remembers who he is." : "The coal falls away. Santa is himself again.\nChristmas Day is safe.", 1, White, 1, true);
                poem.outlined = true; poem.lineGap = 4;
                Stat(15, "tree", "年味", run.spirit + "  " + run.SpiritName);
                Stat(39, "gift", "留下年礼", run.stats.left.ToString());
                Stat(63, "ledger", "实现愿望", run.stats.wishes.ToString());
                Stat(87, "sword", "击败", run.stats.kills.ToString());
                Stat(111, "heart", "结交", run.stats.charmed.ToString());
                FestivalInlay.Draw(scroll, FestivalInlay.Style.Rule, 16, 131, 194, 5, Hex(0xa45443));
                Label(scroll, 12, 143, 202, "Advent " + unlocked + " unlocked!", 1, Green, 1);
            }
            else
            {
                Label(scroll, 12, 15, 202, "守岁记录", 1.15f, Gold, 1);
                FestivalInlay.Draw(scroll, FestivalInlay.Style.Rule, 16, 38, 194, 5, Hex(0xa45443));
                Stat(55, "ledger", "走过岁程", run.night + " / 24");
                Stat(85, "sword", "击败怪物", run.stats.kills.ToString());
                Stat(115, "gift", "留下年礼", run.stats.left.ToString());
                Stat(145, "tree", "带来的年味", run.stats.joy.ToString());
            }
            if (victory) Button(ui, 257, 310, 126, 28, "THE END", ShowTitle, Hex(0x1c5a3a));
            else { Button(ui, 183, 306, 126, 28, "TRY AGAIN", ShowCharacters, Hex(0x8e1d2b)); Button(ui, 331, 306, 126, 28, "TITLE", ShowTitle); }
        }
    }
}
