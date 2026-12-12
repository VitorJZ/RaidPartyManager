using System;
using System.Collections.Generic;
using System.Linq;

namespace RaidPartyManager.Run
{
    public enum CardSuit { Clubs, Diamonds, Hearts, Spades }

    public readonly struct PlayingCard
    {
        public int Rank { get; }
        public CardSuit Suit { get; }

        internal PlayingCard(int rank, CardSuit suit)
        {
            Rank = rank;
            Suit = suit;
        }
    }

    internal sealed class TavernDeck
    {
        private readonly PlayingCard[] cards = new PlayingCard[52];
        private int next;

        internal TavernDeck(Random random)
        {
            for (int i = 0; i < cards.Length; i++)
                cards[i] = new PlayingCard(2 + i % 13, (CardSuit)(i / 13));
            for (int i = cards.Length - 1; i > 0; i--)
            {
                int other = random.Next(i + 1);
                (cards[other], cards[i]) = (cards[i], cards[other]);
            }
        }

        internal PlayingCard Draw() => cards[next++];
    }

    public enum TavernGame { Blackjack, Holdem }
    public enum BlackjackAction { Hit, Stand }

    [Serializable]
    public sealed class TavernHandCheckpoint
    {
        public TavernGame Game;
        public int Seed, Stake;
        public int ButtonSeat, NextButtonSeat;
        public bool Forfeited;
        public int[] Actions;
    }

    public sealed class TavernGames
    {
        public const int MaximumStake = 20;
        private readonly PartyRun party;
        private readonly Random random;
        private TavernHandCheckpoint saved;
        public TavernBlackjack Blackjack { get; private set; }
        public TavernHoldem Holdem { get; private set; }
        public TavernGame? ActiveGame => Blackjack is { Result: TableResult.Playing } ? TavernGame.Blackjack :
            Holdem is { Result: TableResult.Playing } ? TavernGame.Holdem : null;
        public int Balance => party.Gold;
        public int BlackjackStake => Blackjack == null ? 0 : saved.Stake;
        public IReadOnlyList<string> OpponentIds { get; internal set; } = Array.Empty<string>();
        private int HoldemLimit => Math.Min(MaximumStake, Balance);

        public TavernGames(PartyRun party, Random random = null)
        {
            this.party = party ?? throw new ArgumentNullException(nameof(party));
            this.random = random ?? new Random();
        }

        public bool CanDealBlackjack(int stake) =>
            !ActiveGame.HasValue && stake is > 0 and <= MaximumStake && Balance >= stake;

        public bool CanDealHoldem => !ActiveGame.HasValue && HoldemLimit >= TavernHoldem.BigBlind;

        public bool DealBlackjack(int stake, Func<bool> persist = null) =>
            CanDealBlackjack(stake) && Start(TavernGame.Blackjack, stake, persist);

        public bool DealHoldem(Func<bool> persist = null) =>
            CanDealHoldem && Start(TavernGame.Holdem, HoldemLimit, persist);

        private bool Start(TavernGame game, int stake, Func<bool> persist)
        {
            int button = saved?.NextButtonSeat ?? TavernHoldem.SeatCount - 1;
            return Apply(new TavernHandCheckpoint
            {
                Game = game, Seed = random.Next(), Stake = stake, Actions = Array.Empty<int>(),
                ButtonSeat = button, NextButtonSeat = game == TavernGame.Holdem ? (button + 1) % TavernHoldem.SeatCount : button
            }, persist);
        }

        public bool PlayBlackjack(BlackjackAction action, Func<bool> persist = null) =>
            ActiveGame == TavernGame.Blackjack && Enum.IsDefined(typeof(BlackjackAction), action) && Move((int)action, persist);

        public bool PlayHoldem(PokerAction action, Func<bool> persist = null) =>
            ActiveGame == TavernGame.Holdem && Holdem.CanAct(action) && Move((int)action, persist);

        public bool LeaveTable(Func<bool> persist = null) => !ActiveGame.HasValue || Apply(Next(forfeit: true), persist);

        private bool Move(int action, Func<bool> persist) => Apply(Next(action: action), persist);

        private TavernHandCheckpoint Next(int? action = null, bool forfeit = false) => new()
        {
            Game = saved.Game, Seed = saved.Seed, Stake = saved.Stake, ButtonSeat = saved.ButtonSeat,
            NextButtonSeat = saved.NextButtonSeat, Actions = action.HasValue ? saved.Actions.Append(action.Value).ToArray() : saved.Actions,
            Forfeited = forfeit
        };

        private bool Apply(TavernHandCheckpoint next, Func<bool> persist)
        {
            var (blackjack, holdem) = Replay(next);
            int alreadyPaid = ActiveGame == TavernGame.Blackjack ? BlackjackStake :
                ActiveGame == TavernGame.Holdem ? Holdem.PlayerCommitted : 0;
            int total = holdem?.PlayerCommitted ?? next.Stake;
            bool settled = (blackjack?.Result ?? holdem.Result) != TableResult.Playing;
            int payout = holdem?.PlayerPayout ?? (blackjack.Result switch
            {
                TableResult.Win => 2 * total, TableResult.Draw => total, _ => 0
            });

            var previous = (saved, Blackjack, Holdem);
            (saved, Blackjack, Holdem) = (next, blackjack, holdem);
            bool accepted = false;
            try
            {
                accepted = party.TryTavernGold(total - alreadyPaid, settled ? Math.Max(0, total - payout) : 0,
                    Math.Min(payout, total), Math.Max(0, payout - total), next.Game == TavernGame.Blackjack ? "酒馆 · 21 点" : "酒馆 · 德州扑克", persist);
                return accepted;
            }
            finally
            {
                if (!accepted) (saved, Blackjack, Holdem) = previous;
            }
        }

        internal bool HasPlayed => saved != null;

        internal TavernHandCheckpoint Capture() => saved == null ? null : Next(forfeit: saved.Forfeited);

        internal static TavernGames Restore(PartyRun party, TavernHandCheckpoint saved)
        {
            var games = new TavernGames(party) { saved = saved };
            (games.Blackjack, games.Holdem) = Replay(saved);
            return games;
        }

        private static (TavernBlackjack, TavernHoldem) Replay(TavernHandCheckpoint hand)
        {
            if (hand == null || hand.Stake is < 1 or > MaximumStake || hand.Actions == null || hand.Actions.Length > 24)
                throw new ArgumentException("Invalid tavern hand.");

            var random = new Random(hand.Seed);
            if (hand.Game == TavernGame.Blackjack)
            {
                var game = new TavernBlackjack(random);
                foreach (int action in hand.Actions)
                {
                    bool played = action switch
                    {
                        (int)BlackjackAction.Hit => game.Hit(), (int)BlackjackAction.Stand => game.Stand(), _ => false
                    };
                    if (!played) throw new ArgumentException("Invalid blackjack action.");
                }
                if (hand.Forfeited && !game.Forfeit()) throw new ArgumentException("Invalid blackjack forfeit.");
                return (game, null);
            }

            if (hand.Game != TavernGame.Holdem || hand.Stake < TavernHoldem.BigBlind ||
                hand.ButtonSeat is < 0 or >= TavernHoldem.SeatCount || hand.NextButtonSeat is < 0 or >= TavernHoldem.SeatCount)
                throw new ArgumentException("Invalid hold'em hand.");
            var holdem = new TavernHoldem(random, hand.ButtonSeat, hand.Stake);
            foreach (int action in hand.Actions)
                if (!holdem.Act((PokerAction)action)) throw new ArgumentException("Invalid hold'em action.");
            if (hand.Forfeited && !holdem.Forfeit()) throw new ArgumentException("Invalid hold'em forfeit.");
            return (null, holdem);
        }
    }

    public enum TableResult { Playing, Win, Loss, Draw }

    public sealed class TavernBlackjack
    {
        private readonly TavernDeck deck;
        private readonly List<PlayingCard> player = new();
        private readonly List<PlayingCard> dealer = new();
        public IReadOnlyList<PlayingCard> Player { get; }
        private readonly IReadOnlyList<PlayingCard> dealerCards;
        private readonly IReadOnlyList<PlayingCard> openCard;
        public int PlayerTotal => Total(player);
        public int? DealerTotal => Result == TableResult.Playing ? null : Total(dealer);
        public TableResult Result { get; private set; }

        internal TavernBlackjack(Random random)
        {
            deck = new TavernDeck(random);
            Player = player.AsReadOnly();
            player.Add(deck.Draw());
            dealer.Add(deck.Draw());
            player.Add(deck.Draw());
            dealer.Add(deck.Draw());
            bool playerNatural = PlayerTotal == 21;
            bool dealerNatural = Total(dealer) == 21;
            Result = playerNatural && dealerNatural ? TableResult.Draw :
                playerNatural ? TableResult.Win : dealerNatural ? TableResult.Loss : TableResult.Playing;
            dealerCards = dealer.AsReadOnly();
            openCard = Array.AsReadOnly(new[] { dealer[0] });
        }

        public IReadOnlyList<PlayingCard> VisibleDealer =>
            Result == TableResult.Playing ? openCard : dealerCards;

        internal bool Hit()
        {
            if (Result != TableResult.Playing) return false;
            player.Add(deck.Draw());
            if (PlayerTotal > 21) Result = TableResult.Loss;
            else if (PlayerTotal == 21) Stand();
            return true;
        }

        internal bool Stand()
        {
            if (Result != TableResult.Playing) return false;
            int dealerTotal = Total(dealer);
            while (dealerTotal < 17)
            {
                dealer.Add(deck.Draw());
                dealerTotal = Total(dealer);
            }
            Result = dealerTotal > 21 || PlayerTotal > dealerTotal ? TableResult.Win :
                PlayerTotal < dealerTotal ? TableResult.Loss : TableResult.Draw;
            return true;
        }

        internal bool Forfeit()
        {
            if (Result != TableResult.Playing) return false;
            Result = TableResult.Loss;
            return true;
        }

        internal static int Total(IEnumerable<PlayingCard> hand)
        {
            int total = 0;
            bool ace = false;
            foreach (var card in hand)
            {
                ace |= card.Rank == 14;
                total += card.Rank == 14 ? 1 : Math.Min(card.Rank, 10);
            }
            return ace && total <= 11 ? total + 10 : total;
        }
    }
}
