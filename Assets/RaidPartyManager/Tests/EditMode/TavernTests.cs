using System;
using System.Linq;
using NUnit.Framework;
using RaidPartyManager.Domain;
using RaidPartyManager.Run;

namespace RaidPartyManager.Tests
{
    public sealed class TavernTests
    {
        private static PartyRun Wallet(int gold)
        {
            var character = new CharacterDefinition("guest", "guest", Profession.Warrior, Personality.Frank, new Stats(1, 0, 0, 6), 1,
                new ActionDefinition("basic", "basic", ActionKind.Attack, TargetRule.FrontEnemy, 0));
            var party = new PartyRun(new[] { new PartyMemberStart("guest", character, 1, 6) }, Array.Empty<EquipmentDefinition>(), false);
            party.AddGold(gold);
            return party;
        }

        [Test]
        public void BlackjackDebitsTheBetAndPaysEachOutcomeExactlyOnce()
        {
            var results = new System.Collections.Generic.HashSet<TableResult>();
            for (int seed = 0; seed < 80; seed++)
            {
                var party = Wallet(12);
                var games = new TavernGames(party, new Random(seed));
                Assert.That(games.DealBlackjack(13), Is.False);
                Assert.That(games.DealBlackjack(3), Is.True);
                if (games.ActiveGame.HasValue)
                {
                    Assert.That(party.Gold, Is.EqualTo(9));
                    Assert.That(games.Blackjack.VisibleDealer.Count, Is.EqualTo(1));
                    Assert.That(games.Blackjack.DealerTotal, Is.Null);
                    Assert.That(games.DealHoldem(), Is.False);
                    while (games.ActiveGame.HasValue && games.Blackjack.PlayerTotal < 17)
                        Assert.That(games.PlayBlackjack(BlackjackAction.Hit), Is.True);
                    if (games.ActiveGame.HasValue)
                        Assert.That(games.PlayBlackjack(BlackjackAction.Stand), Is.True);
                }
                var result = games.Blackjack.Result;
                results.Add(result);
                Assert.That(party.Gold, Is.EqualTo(result == TableResult.Win ? 15 : result == TableResult.Draw ? 12 : 9));
                Assert.That(games.Blackjack.VisibleDealer.Count, Is.GreaterThanOrEqualTo(2));
                Assert.That(games.PlayBlackjack(BlackjackAction.Stand), Is.False);
            }
            Assert.That(results, Is.EquivalentTo(new[] { TableResult.Win, TableResult.Loss, TableResult.Draw }));
        }

        [Test]
        public void HoldemDebitsOnlyCommittedGoldAndSettlesThePotOnce()
        {
            var party = Wallet(500);
            var games = new TavernGames(party, new Random(37));
            for (int i = 0; i < 12; i++)
            {
                int opening = party.Gold;
                Assert.That(games.DealHoldem(), Is.True);
                Assert.That(games.Holdem.ButtonSeat, Is.EqualTo((i + 3) % TavernHoldem.SeatCount));
                for (int turns = 0; games.ActiveGame.HasValue; turns++)
                {
                    var hand = games.Holdem;
                    Assert.That(turns, Is.LessThan(12));
                    for (int opponent = 0; opponent < TavernHoldem.SeatCount - 1; opponent++)
                        Assert.That(hand.Opponent(opponent).Revealed, Is.Empty);
                    Assert.That(party.Gold, Is.EqualTo(opening - hand.PlayerCommitted));
                    var action = i % 5 == 0 && hand.ToCall > 0 ? PokerAction.Fold :
                        i % 2 != 0 && hand.ToRaise > 0 ? hand.AggressiveAction : hand.ToCall > 0 ? PokerAction.Call : PokerAction.Check;
                    Assert.That(games.PlayHoldem(action), Is.True);
                }
                var result = games.Holdem;
                Assert.That(result.Pot, Is.Zero);
                Assert.That(result.PlayerCommitted, Is.InRange(0, TavernGames.MaximumStake));
                Assert.That(result.PlayerPayout, Is.InRange(0, result.SettledPot));
                Assert.That(party.Gold, Is.EqualTo(opening - result.PlayerCommitted + result.PlayerPayout));
                if (i % 2 == 0 && i % 5 != 0)
                {
                    Assert.That(result.Board.Count, Is.EqualTo(5));
                    Assert.That(result.PlayerHand, Is.Not.Null);
                    var opponents = Enumerable.Range(0, TavernHoldem.SeatCount - 1).Select(result.Opponent).ToArray();
                    Assert.That(opponents.Where(seat => !seat.Folded).Select(seat => seat.Revealed.Count),
                        Is.All.EqualTo(2));
                    var visible = result.Player.Concat(result.Board).Concat(opponents.SelectMany(seat => seat.Revealed)).ToArray();
                    Assert.That(visible.Select(card => (card.Rank, card.Suit)).Distinct().Count(), Is.EqualTo(visible.Length));
                }
                Assert.That(games.PlayHoldem(PokerAction.Check), Is.False);
            }
        }

        [Test]
        public void HoldemSplitsAMultiwayPotWithoutPayingFoldedSeats()
        {
            var party = Wallet(25000);
            var games = new TavernGames(party, new Random(317));
            for (int round = 0; round < 400; round++)
            {
                Assert.That(games.DealHoldem(), Is.True);
                while (games.ActiveGame.HasValue)
                    Assert.That(games.PlayHoldem(games.Holdem.ToCall == 0 ? PokerAction.Check : PokerAction.Call), Is.True);
                var game = games.Holdem;
                if (game.Result != TableResult.Draw || game.WinningSeats.Count < 3) continue;
                int split = game.WinningSeats.Count;
                int playerOrder = Array.IndexOf(game.WinningSeats.ToArray(), 0);
                Assert.That(game.PlayerPayout, Is.EqualTo(game.SettledPot / split + (playerOrder < game.SettledPot % split ? 1 : 0)));
                Assert.That(game.WinningSeats.Where(seat => seat > 0).Any(seat => game.Opponent(seat - 1).Folded), Is.False);
                return;
            }
            Assert.Fail("The seeded sequence should contain a share of a three- or four-way pot.");
        }

        [Test]
        public void WalletLimitsTheTableAndFailedWritesRollBackTheHand()
        {
            var party = Wallet(2);
            var games = new TavernGames(party, new Random(45));
            Assert.That(games.DealHoldem(() => false), Is.False);
            Assert.That(party.Gold, Is.EqualTo(2));
            Assert.That(games.ActiveGame, Is.Null);
            Assert.That(games.DealHoldem(), Is.True);
            var hand = games.Holdem;
            Assert.That((party.Gold, hand.ToCall, hand.ToRaise), Is.EqualTo((1, 1, 0)));
            Assert.That(games.LeaveTable(() => false), Is.False);
            Assert.That(games.Holdem, Is.SameAs(hand));
            Assert.That(party.Expenses, Is.Empty);
            Assert.That(games.LeaveTable(), Is.True);
            Assert.That(games.Holdem.Result, Is.EqualTo(TableResult.Loss));
            Assert.That(party.Gold, Is.EqualTo(1));
            Assert.That(party.Expenses.Single().Amount, Is.EqualTo(1));
            Assert.That(games.CanDealHoldem, Is.False);
        }
    }
}
