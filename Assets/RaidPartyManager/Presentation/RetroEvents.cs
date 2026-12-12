using System.Collections.Generic;
using RaidPartyManager.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    // Props that convey a decision. Read the live visit, never simulate a second
    // draw, shuffle or purchase. The table stays between the prompt and actions.
    internal static class RetroEvents
    {
        private const int Ink = 0x0f, White = 0x30, Gold = 0x38, Brass = 0x17;
        private static readonly string[] HatKeys = { "hat-0", "hat-1", "hat-2" };
        private static readonly string[] Positions = { "左", "中", "右" };

        internal static void Arrange(VisualElement root, List<DeskControl> rows)
        {
            if (root.Q<HatGameView>() is { Visit: { } visit } hats)
            {
                // Buttons are bound to hat identities. Showing them in that order
                // would always put the winning hat first, even after a swap.
                var targets = rows.FindAll(row => row.element is "hat-0" or "hat-1" or "hat-2");
                rows.RemoveAll(row => row.element is "hat-0" or "hat-1" or "hat-2");
                if (hats.SwapProgress >= 0 || visit.HatStep < visit.HatSwaps.Count) return;
                int pos = 0;
                for (int slot = 0; slot < 3; slot++)
                {
                    int id = visit.HatPositions[slot];
                    var row = targets.Find(r => r.element == HatKeys[id]);
                    if (row == null) continue;
                    if (visit.Resolved)
                    {
                        var reward = visit.HatRewards[id];
                        row.kind = "inspect";
                        row.label = Positions[slot] + " · " + reward.Name;
                        row.detail = reward.Description;
                        rows.Add(row);
                    }
                    else rows.Insert(pos++, row);
                }
            }
            if (root.Q<ShopPriceCounter>() is { } price)
            {
                var spin = rows.Find(r => r.element == "shop-recruit-draw");
                if (spin != null) spin.badge = $"每转一次 {price.Price:00} 金币";
            }
        }

        internal static bool Draw(NesCanvas c, VisualElement root, float time)
        {
            var run = AdventureFlow.Active;
            if (run?.Current is not { } visit) return false;
            int tick = (int)(time * 8);
            if (visit.Event == AdventureEventKind.HatTrick && root.Q<HatGameView>() is { Visit: { } hand } hats)
            {
                Tags(c, 0x23);
                Hats(c, hats, hand, tick);
            }
            else if (visit.Kind == NodeKind.TreasureChest && root.Q<TreasureChestView>() != null)
            {
                Tags(c, 0x27);
                bool shown = root.Q("chest-reward-0") != null;
                Chest(c, 128, 116, Brass, visit.TreasureOpened);
                if (shown)
                    for (int i = 0; i < visit.Rewards.Count; i++)
                    {
                        int x = 128 + (2 * i + 1 - visit.Rewards.Count) * 38;
                        Prize(c, visit.Rewards[i].Name, x, 84, tick);
                        Tag(c, x, visit.Rewards[i].Name, false);
                    }
                else
                {
                    Glint(c, 128, 105, tick);
                    Tag(c, 128, visit.Resolved ? "战利品已收下" : visit.TreasureOpened ? "宝箱已打开" : "宝箱", true);
                }
            }
            else if (visit.Event == AdventureEventKind.Auction && root.Q<AuctionTableView>() != null)
            {
                Tags(c, 0x15);
                for (int i = 0; i < 3; i++)
                {
                    int x = Slot(i);
                    bool checkedBox = i == run.AuctionInspected;
                    if (root.Q("auction-case-" + i)?.style.display == DisplayStyle.None) continue;
                    int color = run.AuctionKindAt(i) switch { 0 => Brass, 1 => 0x1a, _ => 0x13 };
                    Chest(c, x, 110, color, checkedBox);
                    if (checkedBox) Glint(c, x, 103, tick);
                    Tag(c, x, run.AuctionNameAt(i) + " " + run.AuctionPriceAt(i), checkedBox);
                }
            }
            else if (visit.Event == AdventureEventKind.Alchemist && root.Q("potion-table") != null)
            {
                Tags(c, 0x2c);
                for (int i = 0; i < visit.Potions.Count; i++)
                {
                    var bottle = root.Q("event-potion-" + i);
                    if (bottle == null) continue;
                    int x = Slot(i);
                    RetroItems.Draw(c, visit.Potions[i].Name, x - 16, 91 + ((tick / 3 + i) & 1), 2);
                    Glint(c, x + 8, 96, tick + i * 4);
                    Tag(c, x, bottle.tooltip.Split('·')[0].Trim(), false);
                }
            }
            else if (visit.ShopRecruitment is { } wheel && root.Q<ShopPriceCounter>() is { } price)
            {
                Wheel(c, root, wheel, price.Price, time);
            }
            else return false;
            return true;
        }

        private static int Slot(int index) => 52 + 76 * index;

        // Leave the set visible behind the props. Only the labels need an opaque backing.
        private static void Tags(NesCanvas c, int trim)
        {
            c.Rect(9, 125, 238, 20, Ink);
            c.Rect(11, 125, 234, 1, trim);
            c.Rect(11, 144, 234, 1, trim);
            for (int x = 13; x < 244; x += 8) c.Rect(x, 126, 5, 1, Brass);
        }

        private static void Tag(NesCanvas c, int x, string words, bool lit)
        {
            c.Text(x - c.Width(words) / 2, 129, words, lit ? Gold : White);
        }

        private static void Glint(NesCanvas c, int x, int y, int tick)
        {
            int r = Mathf.Abs((tick & 7) - 4);
            c.Rect(x - r, y, 2*r + 1, 1, Gold);
            c.Rect(x, y - r, 1, 2*r + 1, Gold);
            c.Pixel(x, y, White);
        }

        private static void Prize(NesCanvas c, string name, int x, int y, int tick)
        {
            if (!RetroItems.Draw(c, name, x - 8, y)) c.Text(x - 3, y, "?", Gold);
            Glint(c, x + 10, y + 1, tick);
        }

        private static void Hats(NesCanvas c, HatGameView hats, AdventureVisit visit, int tick)
        {
            float phase = hats.SwapProgress;
            if (phase >= 0 && visit.HatStep < visit.HatSwaps.Count)
            {
                var (first, second) = visit.HatSwaps[visit.HatStep];
                float t = Mathf.SmoothStep(0, 1, phase);
                int arc = Mathf.RoundToInt(18 * Mathf.Sin(Mathf.PI * phase));
                int distance = Mathf.RoundToInt((Slot(second) - Slot(first)) * t);
                Hat(c, Slot(first) + distance, 116 - arc);
                Hat(c, Slot(3 - first - second), 116);
                Hat(c, Slot(second) - distance, 116 + arc);
                return;
            }
            for (int slot = 0; slot < 3; slot++)
            {
                int id = visit.HatPositions[slot], x = Slot(slot);
                bool revealed = visit.Resolved || visit.HatStep == 0 && id == 0;
                if (revealed) Prize(c, visit.HatRewards[id].Name, x, 108, tick);
                int lift = !revealed ? 0 : visit.Resolved ? Mathf.RoundToInt(hats.RevealProgress * 20) : 20;
                Hat(c, x, (revealed ? 120 : 116) - lift);
                Tag(c, x, revealed ? visit.HatRewards[id].Name : Positions[slot], visit.PickedHat == slot || revealed && id == 0);
            }
        }

        private static void Hat(NesCanvas c, int x, int y)
        {
            c.Rect(x - 10, y - 15, 20, 15, Ink);
            c.Rect(x - 14, y - 3, 28, 4, Ink);
            c.Rect(x - 9, y - 14, 18, 2, 0x22);
            c.Rect(x - 8, y - 12, 16, 6, 0x02);
            c.Rect(x - 6, y - 12, 3, 6, 0x12);
            c.Rect(x - 7, y - 14, 6, 1, White);
            c.Rect(x - 8, y - 6, 16, 3, 0x16);
            c.Rect(x + 3, y - 6, 3, 3, Gold);
            c.Rect(x - 13, y - 2, 26, 1, 0x22);
        }

        private static void Chest(NesCanvas c, int x, int y, int tint, bool open)
        {
            int lid = y - (open ? 15 : 12);
            c.Rect(x - 16, lid, 32, y + 8 - lid, Ink);
            c.Rect(x - 15, lid + 1, 30, 7, tint);
            c.Rect(x - 14, lid + 2, 28, 1, White);
            c.Rect(x - 15, y - 3, 30, 10, tint);
            for (int side = -1; side <= 1; side += 2)
            {
                c.Rect(x + side*10 - 1, lid + 1, 2, 7, Gold);
                c.Rect(x + side*10 - 1, y - 3, 2, 10, Gold);
            }
            if (open) c.Rect(x - 13, y - 5, 26, 2, White);
            c.Rect(x - 15, y - 4, 30, 1, Gold);
            c.Rect(x - 3, y - 5, 6, 6, Gold);
            c.Rect(x - 1, y - 4, 2, 3, Ink);
        }

        private static void Wheel(NesCanvas c, VisualElement root, ShopRecruitment wheel, int price, float time)
        {
            // Eight portrait windows around the rim. A disabled spin button can
            // also mean insufficient funds; wait for the actual cast to arrive.
            var last = wheel.Candidates.Count == 0 ? null : wheel.Candidates[^1];
            bool spinning = last != null && root.Q("shop-recruit-actor-" + last.Id) == null;
            c.Window(79, 85, 98, 24, 0x27);
            c.Centre(91, $"转动 {price:00} 金币", Gold);
            for (int i = 0; i < wheel.Slots.Count; i++)
            {
                var candidate = wheel.Slots[i];
                if (candidate == null) continue;
                int x = 23 + i * 30;
                bool available = wheel.IsAvailable(candidate) || spinning && candidate == last;
                bool lit = spinning ? (int)(time * 16) % 8 == i : last == candidate;
                c.Window(x - 15, 112, 30, 35, lit ? Gold : available ? 0x21 : 0x00, lit ? 0x07 : Ink);
                if (available || lit) RetroCast.Draw(c, candidate.Id, candidate.Name, x, 141, 24, false, time);
                else c.Text(x - 3, 123, "-", 0x10);
            }
        }
    }
}
