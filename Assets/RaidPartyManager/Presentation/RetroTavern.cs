using System;
using System.Collections.Generic;
using System.Linq;
using RaidPartyManager.Run;

namespace RaidPartyManager.Presentation
{
    internal sealed partial class RetroScreen
    {
        private const int TableInfoY = 120, TableOptionsY = 167;
        private const int Felt = 0x0c;
        private TavernTable cardTable;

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
            if (page == "tavern-blackjack-table")
                DrawBlackjack(c, cardTable.Games.Blackjack);
            else
                DrawHoldem(c, cardTable.Games.Holdem);

            c.Window(0, TableInfoY, 256, TableOptionsY - TableInfoY, Cyan);
            for (int i = 0; i < DetailLines && leaf * DetailLines + i < lines.Count; i++)
                c.Text(9, TableInfoY + 4 + 13 * i, lines[leaf * DetailLines + i], i == 0 ? Gold : Paper);
            if (Leaves > 1) c.Text(229, TableInfoY + 30, (leaf + 1) + "/" + Leaves, Cyan);
            c.Window(0, TableOptionsY, 256, 223 - TableOptionsY);
        }

        private static void DrawBlackjack(NesCanvas c, TavernBlackjack game)
        {
            Hand(16, "庄家", game?.DealerTotal, game?.VisibleDealer, game?.Result == TableResult.Playing, Paper);
            Hand(68, "你的手牌", game?.PlayerTotal, game?.Player, false, Gold);

            void Hand(int y, string label, int? total, IReadOnlyList<PlayingCard> cards, bool hidden, int ink)
            {
                c.Window(0, y, 256, 52, ink, Felt);
                c.Text(10, y + 11, label, ink);
                c.Text(10, y + 29, total.HasValue ? total + " 点" : hidden ? "盖牌" : "待发牌", Paper);
                c.Rect(64, y + 7, 1, 38, 0x1c);
                DrawHand(c, 156, y + 14, cards, hidden ? 1 : 0, 2);
            }
        }

        private void DrawHoldem(NesCanvas c, TavernHoldem game)
        {
            for (int i = 0; i < cardTable.Opponents.Count; i++)
            {
                int x = i * 85, seat = i + 1;
                var other = game?.Opponent(i) ?? default;
                bool winner = game != null && game.WinningSeats.Contains(seat);
                string badge = winner ? "胜" : game?.SmallBlindSeat == seat ? "小" :
                    game?.BigBlindSeat == seat ? "大" : game?.ButtonSeat == seat ? "庄" : "";
                c.Window(x, 16, 85, 58, winner ? Gold : Paper, Felt);
                if (badge.Length > 0)
                {
                    c.Rect(x + 4, 19, 14, 14, winner ? Gold : Cyan);
                    c.Text(x + 5, 20, badge, Ink);
                }
                string name = cardTable.Opponents[i].Name;
                c.Text(x + 20, 20, Fit(name, 10), other.Folded ? Grey : Paper);
                if (other.Folded) c.Text(x + 25, 39, "已弃牌", Grey);
                else DrawHand(c, x + 42, 34, other.Revealed, game != null && !other.Hand.HasValue ? 2 : 0, 2);
                string status = other.Hand is PokerHand hand ? TavernTable.HandName(hand) :
                    other.Action is PokerAction move ? TavernTable.StreetName(other.ActionStreet) + TavernTable.ActionName(move) : "";
                c.Text(x + 42 - c.Width(status) / 2, 58, status, winner ? Gold : Cyan);
            }
            c.Window(0, 74, 156, TableInfoY - 74, Cyan, Felt);
            c.Text(60, 78, "公共牌", Cyan);
            DrawHand(c, 78, 92, game?.Board, 0, 5);
            c.Window(156, 74, 100, TableInfoY - 74, Gold, Felt);
            string player = game?.PlayerHand is PokerHand rank ? "你 " + TavernTable.HandName(rank) : "你的手牌";
            c.Text(206 - c.Width(player) / 2, 78, player, Gold);
            DrawHand(c, 206, 92, game?.Player, 0, 2);
        }

        private static void DrawHand(NesCanvas c, int centre, int y, IReadOnlyList<PlayingCard> cards, int hidden, int slots)
        {
            int visible = cards?.Count ?? 0;
            int count = Math.Max(slots, visible + hidden);
            // A long blackjack hand can contain eleven cards. Keep every rank and suit visible.
            int stride = Math.Min(22, 180 / count);
            int left = centre - ((count - 1) * stride + 16) / 2;
            for (int i = 0; i < count; i++)
            {
                int x = left + stride * i;
                bool empty = i >= visible + hidden;
                c.Rect(x, y + 1, 16, 21, empty ? 0x1c : Paper);
                c.Rect(x + 1, y, 14, 23, empty ? 0x1c : Paper);
                if (empty) c.Rect(x + 1, y + 1, 14, 21, Felt);
                else if (i >= visible)
                {
                    c.Rect(x + 1, y + 1, 14, 21, 0x05);
                    for (int row = 0; row < 5; row++)
                        for (int col = 0; col < 3; col++)
                            c.Rect(x + 2 + col * 4 + row % 2, y + 2 + row * 4, 2, 2, 0x25);
                }
                else
                {
                    var card = cards[i];
                    int ink = card.Suit is CardSuit.Diamonds or CardSuit.Hearts ? 0x16 : Ink;
                    string rank = TavernTable.CardRow.Rank(card.Rank);
                    c.Text(x + 8 - c.Width(rank) / 2, y, rank, ink);
                    c.Text(x + 2, y + 10, TavernTable.CardRow.Suit(card.Suit), ink);
                }
            }
        }
    }
}
