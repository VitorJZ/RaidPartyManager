using System;
using System.Collections.Generic;
using RaidPartyManager.Run;

namespace RaidPartyManager.Presentation
{
    // A presentation-only sequence, built from two committed hands. All timings are 60 Hz frames.
    // Seats 0 and 1 are the player and dealer in blackjack. Poker adds two opponents and the board.
    internal sealed class RetroDeal
    {
        internal const int Board = TavernHoldem.SeatCount;
        internal const int Travel = 11, Flip = 12, Muck = 10, Wager = 16;
        internal readonly string Header;
        internal int Frame { get; private set; } = -1;
        internal int Length { get; private set; }
        internal string Caption { get; private set; }
        internal int Paid { get; private set; }
        private readonly Dictionary<(int seat, int index), (int launch, int flip)> cards = new();
        private readonly Dictionary<int, int> folds = new();
        private readonly List<(int at, string caption)> beats = new();
        private readonly float start;

        private RetroDeal(float time, string header) => (start, Header) = (time, header);

        private void Slide(int seat, int index, int at, bool show, string caption)
        {
            cards[(seat, index)] = (at, show ? at + Travel : -1);
            beats.Add((at, caption));
            Length = Math.Max(Length, at + Travel + (show ? Flip : 0) + 4);
        }

        private void Reveal(int seat, int index, int at, string caption)
        {
            cards[(seat, index)] = (Card(seat, index).launch, at);
            beats.Add((at, caption));
            Length = Math.Max(Length, at + Flip + 5);
        }

        internal static RetroDeal Blackjack(TavernBlackjack before, TavernBlackjack hand, float time, string header)
        {
            var deal = new RetroDeal(time, header);
            if (before?.Result != TableResult.Playing)
            {
                for (int i = 0; i < 4; i++)
                    deal.Slide(i % 2, i / 2, i * 6, i != 3, "发牌");
            }
            else if (hand.Player.Count > before.Player.Count)
                deal.Slide(0, hand.Player.Count - 1, 0, true, "要牌");

            if (hand.Result != TableResult.Playing)
            {
                deal.Reveal(1, 1, deal.Length, "庄家翻牌");
                for (int i = 2; i < hand.VisibleDealer.Count; i++)
                    deal.Slide(1, i, deal.Length, true, "庄家补牌");
            }
            return deal;
        }

        internal static RetroDeal Holdem(TavernHoldem before, TavernHoldem hand, float time, string header)
        {
            var deal = new RetroDeal(time, header);
            bool opening = before?.Result != TableResult.Playing;
            if (opening)
            {
                // Two clockwise passes starting at the small blind, just like the deck.
                for (int i = 0; i < 2 * TavernHoldem.SeatCount; i++)
                {
                    int seat = (hand.SmallBlindSeat + i) % TavernHoldem.SeatCount;
                    deal.Slide(seat, i / TavernHoldem.SeatCount, i * 5, seat == 0, "发底牌");
                }
            }
            else if (hand.PlayerCommitted > before.PlayerCommitted)
            {
                deal.Paid = hand.PlayerCommitted - before.PlayerCommitted;
                var move = deal.Paid == before.ToCall ? PokerAction.Call : before.AggressiveAction;
                deal.beats.Add((0, $"{TavernTable.ActionName(move)} {deal.Paid} 金币"));
                deal.Length = Wager;
            }

            // All-in or folding can resolve several streets in one command. A seat that
            // folds on the river must still have both card backs during the flop.
            int dealt = opening ? 0 : before.Board.Count;
            for (var street = opening ? PokerStreet.Preflop : before.Street; street <= hand.Street; street++)
            {
                int at = deal.Length;
                int count = street switch { PokerStreet.Preflop => 0, PokerStreet.Flop => 3, PokerStreet.Turn => 4, _ => 5 };
                for (; dealt < Math.Min(count, hand.Board.Count); dealt++, at += 7)
                    deal.Slide(Board, dealt, at, true, TavernTable.StreetName(street));
                at = deal.Length;
                for (int seat = 1; seat < TavernHoldem.SeatCount; seat++)
                {
                    var other = hand.Opponent(seat - 1);
                    if (!other.Folded || other.ActionStreet != street || !opening && before.Opponent(seat - 1).Folded) continue;
                    deal.folds.Add(seat, at);
                    deal.beats.Add((at, "弃牌"));
                    deal.Length = at + Muck;
                }
            }
            for (int seat = 1; seat < TavernHoldem.SeatCount; seat++)
            {
                int count = hand.Opponent(seat - 1).Revealed.Count;
                int at = deal.Length;
                for (int i = 0; i < count; i++)
                    deal.Reveal(seat, i, at + i * 4, "摊牌");
            }
            return deal.Length == 0 ? null : deal;
        }

        internal (int launch, int flip) Card(int seat, int index) =>
            cards.TryGetValue((seat, index), out var step) ? step : (-1, -1);

        internal int FoldFrame(int seat) => folds.TryGetValue(seat, out int at) ? Frame - at : Muck;

        // Only count cards already on the felt. Slide an existing hand aside as a new card arrives.
        internal int LayoutX(int seat, int slot, int count, int centre)
        {
            int n = count;
            int elapsed = Travel;
            while (n > 2)
            {
                int launch = Card(seat, n - 1).launch;
                if (launch < 0) break;
                if (Frame >= launch) { elapsed = Math.Min(Travel, Frame - launch); break; }
                n--;
            }
            int x = CardX(centre, slot, n);
            if (elapsed == Travel || slot >= n - 1) return x;
            return x + (CardX(centre, slot, n - 1) - x) * (Travel - elapsed) / Travel;
        }

        internal static int CardX(int centre, int index, int count)
        {
            int stride = Math.Min(22, 180 / count);
            return centre - ((count - 1) * stride + 16) / 2 + stride * index;
        }

        internal bool Advance(float time)
        {
            int previous = Frame;
            Frame = Math.Max(0, (int)((time - start) * 60));
            if (Frame >= Length) return false;
            foreach (var (at, caption) in beats)
                if (previous < at && at <= Frame)
                {
                    Caption = caption;
                    GameAudio.Play(at == 0 && Paid > 0 ? SoundCue.ShopCheckout : SoundCue.UiPageTurn, .23f);
                }
            return true;
        }
    }
}
