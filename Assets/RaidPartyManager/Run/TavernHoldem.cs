using System;
using System.Collections.Generic;
using System.Linq;

namespace RaidPartyManager.Run
{
    public enum PokerStreet { Preflop, Flop, Turn, River }
    public enum PokerAction { Fold, Check, Call, Bet, Raise }
    public enum PokerHand { HighCard, Pair, TwoPair, ThreeOfAKind, Straight, Flush, FullHouse, FourOfAKind, StraightFlush }

    public readonly struct PokerOpponent
    {
        public bool Folded { get; }
        public PokerAction? Action { get; }
        public PokerStreet ActionStreet { get; }
        public PokerHand? Hand { get; }
        public IReadOnlyList<PlayingCard> Revealed { get; }

        internal PokerOpponent(bool folded, PokerAction? action, PokerStreet street, PokerHand? hand, IReadOnlyList<PlayingCard> cards)
        {
            (Folded, Action, ActionStreet, Hand) = (folded, action, street, hand);
            Revealed = hand.HasValue ? cards : Array.Empty<PlayingCard>();
        }
    }

    public sealed class TavernHoldem
    {
        public const int SeatCount = 4;
        private const int SmallBlind = 1;
        public const int BigBlind = 2;
        private readonly Random random;
        private readonly TavernDeck deck;
        private readonly List<PlayingCard> board = new();
        private readonly Seat[] seats;
        private int actor, currentBet;
        private bool raised;

        private sealed class Seat
        {
            internal IReadOnlyList<PlayingCard> Hole;
            internal int Reserve, Wager;
            internal bool Folded, Pending;
            internal PokerAction? Action;
            internal PokerStreet ActionStreet;
            internal PokerHand? Hand;
        }

        public IReadOnlyList<PlayingCard> Player => seats[0].Hole;
        public IReadOnlyList<PlayingCard> Board { get; }
        public int PlayerCommitted { get; private set; }
        public int PlayerPayout { get; private set; }
        public int Pot { get; private set; }
        public int SettledPot { get; private set; }
        public IReadOnlyList<int> WinningSeats { get; private set; } = Array.Empty<int>();
        public int ButtonSeat { get; }
        public int SmallBlindSeat => (ButtonSeat + 1) % SeatCount;
        public int BigBlindSeat => (ButtonSeat + 2) % SeatCount;
        public PokerStreet Street { get; private set; }
        public TableResult Result { get; private set; }
        public PokerHand? PlayerHand => seats[0].Hand;
        public int ToCall => Result == TableResult.Playing ? currentBet - seats[0].Wager : 0;
        public PokerAction AggressiveAction => currentBet == 0 ? PokerAction.Bet : PokerAction.Raise;
        public int ToRaise => Result == TableResult.Playing && CanRaise(0) ? ToCall + BetSize : 0;

        private int BetSize => Street < PokerStreet.Turn ? BigBlind : 2 * BigBlind;

        internal TavernHoldem(Random random, int button, int limit)
        {
            this.random = random;
            deck = new TavernDeck(random);
            ButtonSeat = button;
            var firstCards = Enumerable.Range(0, SeatCount).Select(_ => deck.Draw()).ToArray();
            seats = new Seat[SeatCount];
            for (int i = 0; i < SeatCount; i++)
            {
                int seat = (SmallBlindSeat + i) % SeatCount;
                seats[seat] = new Seat
                {
                    Hole = Array.AsReadOnly(new[] { firstCards[i], deck.Draw() }), Reserve = limit, Pending = true
                };
            }
            Board = board.AsReadOnly();
            Pay(SmallBlindSeat, SmallBlind);
            Pay(BigBlindSeat, BigBlind);
            currentBet = BigBlind;
            actor = (BigBlindSeat + 1) % SeatCount;
            PlayOpponents();
        }

        public PokerOpponent Opponent(int index)
        {
            var seat = seats[index + 1];
            return new PokerOpponent(seat.Folded, seat.Action, seat.ActionStreet, seat.Hand, seat.Hole);
        }

        internal bool CanAct(PokerAction action) => Result == TableResult.Playing && actor == 0 && (action switch
        {
            PokerAction.Fold or PokerAction.Call => ToCall > 0,
            PokerAction.Check => ToCall == 0,
            PokerAction.Bet => currentBet == 0 && ToRaise > 0,
            PokerAction.Raise => currentBet > 0 && ToRaise > 0,
            _ => false
        });

        internal bool Act(PokerAction action)
        {
            if (!CanAct(action)) return false;
            Play(action);
            PlayOpponents();
            return true;
        }

        internal bool Forfeit()
        {
            if (Result != TableResult.Playing) return false;
            seats[0].Folded = true;
            Settle(Array.Empty<int>());
            return true;
        }

        private void Pay(int index, int amount)
        {
            var seat = seats[index];
            seat.Reserve -= amount;
            seat.Wager += amount;
            Pot += amount;
            if (index == 0) PlayerCommitted += amount;
        }

        private bool CanRaise(int index)
        {
            int target = currentBet + BetSize;
            return !raised && seats[index].Reserve + seats[index].Wager >= target &&
                seats.All(seat => seat.Folded || seat.Reserve + seat.Wager >= target);
        }

        private void Play(PokerAction action)
        {
            var seat = seats[actor];
            seat.Action = action;
            seat.ActionStreet = Street;
            seat.Pending = false;

            if (action == PokerAction.Fold)
                seat.Folded = true;
            else if (action is PokerAction.Bet or PokerAction.Raise)
            {
                raised = action == PokerAction.Raise;
                currentBet += BetSize;
                Pay(actor, currentBet - seat.Wager);
                for (int i = 0; i < SeatCount; i++)
                    seats[i].Pending = i != actor && !seats[i].Folded;
            }
            else if (action == PokerAction.Call)
                Pay(actor, currentBet - seat.Wager);

            var remaining = SeatOrder(ButtonSeat).Where(index => !seats[index].Folded).ToArray();
            if (remaining.Length == 1)
                Settle(remaining);
            else if (!FindPending(actor))
                NextStreet();
        }

        private static IEnumerable<int> SeatOrder(int after)
        {
            for (int offset = 1; offset <= SeatCount; offset++)
                yield return (after + offset) % SeatCount;
        }

        private bool FindPending(int after)
        {
            foreach (int index in SeatOrder(after))
            {
                if (!seats[index].Pending) continue;
                actor = index;
                return true;
            }
            return false;
        }

        private void NextStreet()
        {
            while (Street < PokerStreet.River)
            {
                Street++;
                deck.Draw(); // Burn one card before each street.
                int count = Street == PokerStreet.Flop ? 3 : 1;
                for (int i = 0; i < count; i++) board.Add(deck.Draw());

                currentBet = 0;
                raised = false;
                foreach (var seat in seats)
                {
                    seat.Wager = 0;
                    seat.Pending = !seat.Folded && seat.Reserve > 0;
                }
                if (FindPending(ButtonSeat)) return;
            }

            int best = -1;
            var winners = new List<int>();
            foreach (int index in SeatOrder(ButtonSeat))
            {
                var seat = seats[index];
                if (seat.Folded) continue;
                var value = PokerHandValue.Best(seat.Hole.Concat(board));
                seat.Hand = value.Category;
                if (value.Score < best) continue;
                if (value.Score > best) winners.Clear();
                best = value.Score;
                winners.Add(index);
            }
            Settle(winners);
        }

        private void Settle(IReadOnlyList<int> winners)
        {
            SettledPot = Pot;
            WinningSeats = Array.AsReadOnly(winners.ToArray());
            int share = -1;
            for (int i = 0; i < winners.Count; i++)
                if (winners[i] == 0) share = i;
            if (share >= 0)
                PlayerPayout = Pot / winners.Count + (share < Pot % winners.Count ? 1 : 0);
            Result = share < 0 ? TableResult.Loss : winners.Count == 1 ? TableResult.Win : TableResult.Draw;
            Pot = 0;
        }

        private void PlayOpponents()
        {
            while (Result == TableResult.Playing && actor != 0)
            {
                var seat = seats[actor];
                int call = currentBet - seat.Wager;
                var hand = seat.Hole;
                var category = Street == PokerStreet.Preflop ? PokerHand.HighCard :
                    PokerHandValue.Best(hand.Concat(board)).Category;
                bool strong = Street == PokerStreet.Preflop
                    ? hand[0].Rank == hand[1].Rank || Math.Min(hand[0].Rank, hand[1].Rank) >= 11
                    : category >= PokerHand.TwoPair;
                bool weak = Street == PokerStreet.Preflop
                    ? hand[0].Suit != hand[1].Suit && Math.Max(hand[0].Rank, hand[1].Rank) < 11
                    : category == PokerHand.HighCard;
                int roll = random.Next(100);
                if (CanRaise(actor) && (strong && roll < 44 || roll < 5))
                    Play(currentBet == 0 ? PokerAction.Bet : PokerAction.Raise);
                else if (call == 0)
                    Play(PokerAction.Check);
                else
                    Play(weak && call > 1 && roll >= 66 ? PokerAction.Fold : PokerAction.Call);
            }
        }
    }

    internal readonly struct PokerHandValue
    {
        internal PokerHand Category { get; }
        internal int Score { get; }

        private PokerHandValue(PokerHand category, params int[] ranks)
        {
            Category = category;
            int score = (int)category;
            for (int i = 0; i < 5; i++)
                score = score * 15 + (i < ranks.Length ? ranks[i] : 0);
            Score = score;
        }

        internal static PokerHandValue Best(IEnumerable<PlayingCard> cards)
        {
            var hand = cards.ToArray();
            var best = default(PokerHandValue);
            // Seven cards contain 21 five-card combinations, including hands that play the board.
            for (int i = 0; i < hand.Length - 4; i++)
            for (int j = i + 1; j < hand.Length - 3; j++)
            for (int k = j + 1; k < hand.Length - 2; k++)
            for (int m = k + 1; m < hand.Length - 1; m++)
            for (int n = m + 1; n < hand.Length; n++)
            {
                var value = ScoreFive(new[] { hand[i], hand[j], hand[k], hand[m], hand[n] });
                if (value.Score > best.Score) best = value;
            }
            return best;
        }

        private static PokerHandValue ScoreFive(PlayingCard[] hand)
        {
            var ranks = hand.Select(card => card.Rank).OrderByDescending(rank => rank).ToArray();
            var groups = ranks.GroupBy(rank => rank).OrderByDescending(group => group.Count()).ToArray();
            var ordered = groups.Select(group => group.Key).ToArray();
            bool flush = hand.All(card => card.Suit == hand[0].Suit);
            int straight = groups.Length != 5 ? 0 : ranks[0] - ranks[4] == 4 ? ranks[0] :
                ranks[0] == 14 && ranks[1] == 5 && ranks[4] == 2 ? 5 : 0;
            if (flush && straight > 0) return new PokerHandValue(PokerHand.StraightFlush, straight);
            if (groups[0].Count() == 4) return new PokerHandValue(PokerHand.FourOfAKind, ordered);
            if (groups[0].Count() == 3 && groups[1].Count() == 2) return new PokerHandValue(PokerHand.FullHouse, ordered);
            if (flush) return new PokerHandValue(PokerHand.Flush, ranks);
            if (straight > 0) return new PokerHandValue(PokerHand.Straight, straight);
            if (groups[0].Count() == 3) return new PokerHandValue(PokerHand.ThreeOfAKind, ordered);
            if (groups[0].Count() == 2)
                return new PokerHandValue(groups[1].Count() == 2 ? PokerHand.TwoPair : PokerHand.Pair, ordered);
            return new PokerHandValue(PokerHand.HighCard, ranks);
        }
    }
}
