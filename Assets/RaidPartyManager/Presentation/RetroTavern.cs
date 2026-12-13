using System;
using System.Collections.Generic;
using System.Linq;
using RaidPartyManager.Run;
using UnityEngine;

namespace RaidPartyManager.Presentation
{
    internal sealed partial class RetroScreen
    {
        private const int TableInfoY = 120, TableOptionsY = 167;
        private const int Felt = 0x0c;
        private TavernTable cardTable;
        private TavernBlackjack blackjack;
        private TavernHoldem holdem;
        private RetroDeal deal;
        private readonly List<(int x, int y, int age)> flying = new();

        private void BindCardTable(TavernTable table)
        {
            // The run publishes a new hand only after a successful action. Re-reading the same
            // page, opening settings or restoring a save must not deal the cards again.
            var nextBlackjack = table?.name == "tavern-blackjack-table" ? table.Games.Blackjack : null;
            var nextHoldem = table?.name == "tavern-holdem-table" ? table.Games.Holdem : null;
            if (table != cardTable) deal = null;
            else if (nextBlackjack != null && nextBlackjack != blackjack)
                deal = RetroDeal.Blackjack(blackjack, nextBlackjack, Time.unscaledTime, head);
            else if (nextHoldem != null && nextHoldem != holdem)
                deal = RetroDeal.Holdem(holdem, nextHoldem, Time.unscaledTime, head);
            (cardTable, blackjack, holdem) = (table, nextBlackjack, nextHoldem);
        }

        private void ArrangeTableRows()
        {
            // Put the default play before folding or leaving, including after a new deal.
            if (rows.Exists(r => r.element == "tavern-keep-playing"))
                rows.RemoveAll(r => r.element == "tavern-stand-up");
            rows = rows.OrderBy(r => r.element == "tavern-holdem-pass" ? 0 :
                r.toolbar || r.element == "tavern-stand-up" ? 2 : 1).ToList();
        }

        private void ArrangeTableGrid()
        {
            int moves = rows.FindIndex(r => r.toolbar || r.element == "tavern-stand-up");
            if (moves < 0) moves = rows.Count;
            int height = moves > 2 ? 16 : 24;
            for (int i = 0; i < rows.Count; i++)
            {
                bool tools = i >= moves;
                int first = tools ? moves : i / 2 * 2;
                int count = tools ? rows.Count - first : Math.Min(2, moves - first);
                int line = tools ? (moves + 1) / 2 : i / 2;
                int width = 244 / count;
                string label = rows[i].element == "run-wallet" ? "账单" : rows[i].label;
                grid.Add(new Cell(i, 6 + (i - first) * width, TableOptionsY + 4 + line * height, width - 1, height - 1, label));
            }
        }

        private void DrawCardTable(NesCanvas c)
        {
            flying.Clear();
            if (page == "tavern-blackjack-table")
                DrawBlackjack(c, blackjack);
            else
                DrawHoldem(c, holdem);

            if (deal != null) { DrawDeal(c); return; }
            c.Window(0, TableInfoY, 256, TableOptionsY - TableInfoY, Cyan);
            for (int i = 0; i < DetailLines && leaf * DetailLines + i < lines.Count; i++)
                c.Text(9, TableInfoY + 4 + 13 * i, lines[leaf * DetailLines + i], i == 0 ? Gold : Paper);
            c.Window(0, TableOptionsY, 256, 223 - TableOptionsY);
        }

        private void DrawBlackjack(NesCanvas c, TavernBlackjack game)
        {
            Hand(1, 16, "庄家", game?.DealerTotal, game?.VisibleDealer, game?.Result == TableResult.Playing, Paper);
            Hand(0, 68, "你的手牌", game?.PlayerTotal, game?.Player, false, Gold);

            void Hand(int seat, int y, string label, int? total, IReadOnlyList<PlayingCard> cards, bool hidden, int ink)
            {
                c.Window(0, y, 256, 52, ink, Felt);
                int shown = DrawHand(c, seat, 156, y + 14, cards, hidden ? 1 : 0, 2);
                if (deal != null)
                {
                    hidden = seat == 1 && shown < 2;
                    total = hidden || shown == 0 ? null : TavernBlackjack.Total(cards.Take(shown));
                }
                c.Text(10, y + 11, label, ink);
                c.Text(10, y + 29, total.HasValue ? total + " 点" : hidden ? "盖牌" : "待发牌", Paper);
                c.Rect(64, y + 7, 1, 38, 0x1c);
            }
        }

        private void DrawHoldem(NesCanvas c, TavernHoldem game)
        {
            for (int i = 0; i < cardTable.Opponents.Count; i++)
            {
                int x = i * 85, seat = i + 1;
                var other = game?.Opponent(i) ?? default;
                bool winner = deal == null && game != null && game.WinningSeats.Contains(seat);
                int fold = deal?.FoldFrame(seat) ?? RetroDeal.Muck;
                bool gone = other.Folded && fold >= RetroDeal.Muck;
                string badge = winner ? "胜" : game?.SmallBlindSeat == seat ? "小" :
                    game?.BigBlindSeat == seat ? "大" : game?.ButtonSeat == seat ? "庄" : "";
                c.Window(x, 16, 85, 58, winner ? Gold : Paper, Felt);
                if (badge.Length > 0)
                {
                    c.Rect(x + 4, 19, 14, 14, winner ? Gold : Cyan);
                    c.Text(x + 5, 20, badge, Ink);
                }
                string name = cardTable.Opponents[i].Name;
                c.Text(x + 20, 20, Fit(name, 10), gone ? Grey : Paper);
                if (gone) c.Text(x + 25, 39, "已弃牌", Grey);
                else DrawHand(c, seat, x + 42, 34, other.Revealed, game != null && !other.Hand.HasValue ? 2 : 0, 2);
                string status = deal != null ? "" : other.Hand is PokerHand hand ? TavernTable.HandName(hand) :
                    other.Action is PokerAction move ? TavernTable.StreetName(other.ActionStreet) + TavernTable.ActionName(move) : "";
                c.Text(x + 42 - c.Width(status) / 2, 58, status, winner ? Gold : Cyan);
            }
            c.Window(0, 74, 156, TableInfoY - 74, Cyan, Felt);
            c.Text(60, 78, "公共牌", Cyan);
            DrawHand(c, RetroDeal.Board, 78, 92, game?.Board, 0, 5);
            c.Window(156, 74, 100, TableInfoY - 74, Gold, Felt);
            string player = deal == null && game?.PlayerHand is PokerHand rank ? "你 " + TavernTable.HandName(rank) : "你的手牌";
            c.Text(206 - c.Width(player) / 2, 78, player, Gold);
            DrawHand(c, 0, 206, 92, game?.Player, 0, 2);
        }

        private int DrawHand(NesCanvas c, int seat, int centre, int y, IReadOnlyList<PlayingCard> cards, int hidden, int slots)
        {
            int visible = cards?.Count ?? 0;
            int count = Math.Max(slots, visible + hidden);
            int shown = 0;
            for (int i = 0; i < count; i++)
            {
                int x = deal != null && blackjack != null ? deal.LayoutX(seat, i, count, centre) :
                    RetroDeal.CardX(centre, i, count);
                var (launch, flip) = deal?.Card(seat, i) ?? (-1, -1);
                int age = launch < 0 ? RetroDeal.Travel : deal.Frame - launch;
                if (i >= visible + hidden || age < RetroDeal.Travel)
                {
                    if (age >= 0 && age < RetroDeal.Travel) flying.Add((x, y, age));
                    if (slots == 5 || count <= 2)
                    {
                        Outline(c, x, y, 0x1c);
                        c.Rect(x + 1, y + 1, 14, 21, Felt);
                    }
                    continue;
                }
                int fold = deal?.FoldFrame(seat) ?? RetroDeal.Muck;
                if (fold is >= 0 and < RetroDeal.Muck)
                {
                    int left = x + (centre - 8 - x) * fold / RetroDeal.Muck;
                    BackOfCard(c, left, y + fold);
                    c.SqueezeX(left, y + fold, 16, 23, 16 - fold, Felt);
                    continue;
                }
                int turn = flip < 0 ? RetroDeal.Flip : deal.Frame - flip;
                const int edge = RetroDeal.Flip / 2;
                if (i >= visible || turn <= edge) BackOfCard(c, x, y);
                else
                {
                    var card = cards[i];
                    Outline(c, x, y, Paper);
                    int ink = card.Suit is CardSuit.Diamonds or CardSuit.Hearts ? 0x16 : Ink;
                    string rank = TavernTable.CardRow.Rank(card.Rank);
                    c.Text(x + 8 - c.Width(rank) / 2, y, rank, ink);
                    c.Text(x + 2, y + 10, TavernTable.CardRow.Suit(card.Suit), ink);
                    if (turn >= RetroDeal.Flip) shown++;
                }
                if (turn is >= 0 and < RetroDeal.Flip)
                {
                    int width = Math.Max(2, 16 * Math.Abs(turn - edge) / edge);
                    c.SqueezeX(x, y, 16, 23, width, Felt);
                    if (turn == edge) c.Rect(x + 7, y, 2, 23, Gold);
                }
                else if (flip >= 0 && turn is >= RetroDeal.Flip and < RetroDeal.Flip + 4)
                {
                    int dx = turn - RetroDeal.Flip;
                    int sx = x + 15 + dx;
                    c.Rect(sx - 2, y + 2, 5, 1, Gold);
                    c.Rect(sx, y, 1, 5, Gold);
                    c.Pixel(sx, y + 2, Paper);
                }
            }
            return shown;
        }

        private static void Outline(NesCanvas c, int x, int y, int color)
        {
            c.Rect(x, y + 1, 16, 21, color);
            c.Rect(x + 1, y, 14, 23, color);
        }

        private static void BackOfCard(NesCanvas c, int x, int y)
        {
            Outline(c, x, y, Paper);
            c.Rect(x + 1, y + 1, 14, 21, 0x05);
            for (int row = 0; row < 5; row++)
                for (int col = 0; col < 3; col++)
                    c.Rect(x + 2 + col * 4 + row % 2, y + 2 + row * 4, 2, 2, 0x25);
            for (int dy = -4; dy <= 4; dy++)
            {
                int half = 5 - Math.Abs(dy);
                c.Rect(x + 8 - half, y + 11 + dy, 2 * half, 1, 0x05);
                if (half > 1) c.Rect(x + 9 - half, y + 11 + dy, 2 * half - 2, 1, Gold);
            }
            c.Rect(x + 7, y + 10, 2, 3, 0x05);
        }

        private static void Chip(NesCanvas c, int x, int y, int rim)
        {
            c.Rect(x + 2, y + 2, 8, 6, Ink);
            c.Rect(x, y + 1, 12, 5, Ink);
            c.Rect(x + 1, y + 1, 10, 4, rim);
            c.Rect(x + 3, y, 6, 6, rim);
            c.Rect(x + 5, y, 2, 1, Paper);
            c.Rect(x + 5, y + 5, 2, 1, Paper);
            c.Rect(x + 1, y + 2, 2, 2, Paper);
            c.Rect(x + 9, y + 2, 2, 2, Paper);
        }

        private void DrawDeal(NesCanvas c)
        {
            c.Window(0, TableInfoY, 256, 223 - TableInfoY, Cyan, Felt);
            c.Centre(132, deal.Caption, Gold);
            // The shoe sits between two rows of chips. Draw flying backs last, across panel borders.
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 3; i++)
                {
                    int x = 122 + side * (36 + i * 15);
                    int rim = i == 0 ? 0x16 : i == 1 ? 0x11 : 0x27;
                    for (int n = 0; n < 3 - i; n++) Chip(c, x, 171 - 3 * n, rim);
                }
            }
            const int shoeX = 120, shoeY = 151;
            for (int k = 6; k >= 0; k -= 2) Outline(c, shoeX, shoeY + k, k % 4 == 0 ? Paper : Grey);
            BackOfCard(c, shoeX, shoeY);
            if (deal.Paid > 0)
            {
                for (int i = 0; i < Math.Min(deal.Paid, 3); i++)
                {
                    int t = Math.Clamp(deal.Frame - i * 2, 0, RetroDeal.Wager - 4);
                    Chip(c, 158 - 6 * t, 162 - 3 * i + t * (12 - t) * 2 / 3, 0x27);
                }
            }
            for (int i = 0; i < 16; i++)
                c.Rect(81 + 6 * i, 198, 4, 3, i * deal.Length <= 16 * deal.Frame ? Gold : 0x1c);

            foreach (var (x, y, age) in flying)
            {
                const int length = RetroDeal.Travel;
                int remaining = length - age;
                int dx = (shoeX - x) * remaining * remaining / (length * length);
                int dy = (shoeY - y) * remaining * remaining / (length * length);
                int lift = 4 * age * remaining / (length * length / 5);
                Outline(c, x + dx + 1, y + dy + 2, Ink);
                BackOfCard(c, x + dx, y + dy - lift);
            }
        }
    }
}
