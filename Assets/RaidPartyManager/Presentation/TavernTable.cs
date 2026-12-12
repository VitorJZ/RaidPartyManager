using System;
using System.Collections.Generic;
using System.Linq;
using RaidPartyManager.Domain;
using RaidPartyManager.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    internal sealed class TavernTable : VisualElement
    {
        private readonly TavernGames games;
        private readonly TavernGame table;
        private readonly IReadOnlyList<CharacterDefinition> opponents;
        private readonly Func<bool> persist;
        private readonly Action changed, leave;
        private readonly VisualElement actions;
        private bool confirmingLeave;
        private string error;
        internal TavernGames Games => games;
        internal IReadOnlyList<CharacterDefinition> Opponents => opponents;

        internal TavernTable(TavernGame table, TavernGames games, IReadOnlyList<CharacterDefinition> opponents,
            Func<bool> persist, Action changed, Action leave)
        {
            this.table = table;
            this.games = games;
            this.opponents = opponents;
            this.persist = persist;
            this.changed = changed;
            this.leave = leave;
            name = table == TavernGame.Blackjack ? "tavern-blackjack-table" : "tavern-holdem-table";
            PrototypeStyle.Fill(this);
            AddToClassList("phone-page");
            pickingMode = PickingMode.Ignore;

            actions = new VisualElement();
            actions.AddToClassList("toy-inset");
            actions.style.position = Position.Absolute;
            actions.style.bottom = Length.Percent(5);
            actions.style.left = actions.style.right = Length.Percent(5);
            actions.style.maxWidth = 840;
            actions.style.marginLeft = actions.style.marginRight = StyleKeyword.Auto;
            actions.style.paddingTop = actions.style.paddingBottom = 8;
            actions.style.paddingLeft = actions.style.paddingRight = 11;
            actions.AddToClassList("adventure-tavern");
            Add(actions);
            Draw();
        }

        internal void FocusAction() => actions.Q<Button>(className: "tavern-primary")?.Focus();

        private void RunAction(Func<bool> play)
        {
            if (play())
            {
                error = null;
                changed();
            }
            else error = "这一手未能保存，金币与牌局已恢复。";
            Draw();
            FocusAction();
        }

        private void Draw()
        {
            actions.Clear();
            var main = PrototypeStyle.Row();
            main.style.justifyContent = Justify.SpaceBetween;
            main.style.alignItems = Align.Center;
            var title = PrototypeStyle.Text(table == TavernGame.Blackjack ? "21 点" : "德州扑克", 19, PrototypeStyle.Accent);
            title.name = "tavern-table-heading";
            main.Add(title);
            main.Add(Control("离桌", "tavern-stand-up", RequestLeave));
            actions.Add(main);

            if (confirmingLeave)
            {
                Note("离桌将结束这一手。你已下注的金币会按弃牌结算。");
                var row = Buttons();
                row.Add(Control("继续打牌", "tavern-keep-playing", () => { confirmingLeave = false; error = null; Draw(); FocusAction(); }, true));
                row.Add(Control("确认离桌", "tavern-confirm-leave", FinishLeaving));
            }
            else if (table == TavernGame.Blackjack) DrawBlackjack();
            else DrawHoldem();
            if (error != null) Note(error, PrototypeStyle.Enemy);
        }

        private void RequestLeave()
        {
            if (!games.ActiveGame.HasValue)
            {
                leave();
                return;
            }
            confirmingLeave = true;
            Draw();
            FocusAction();
        }

        private void FinishLeaving()
        {
            if (games.LeaveTable(persist))
            {
                changed();
                leave();
            }
            else
            {
                error = "离桌结算未能保存，请重试。";
                Draw();
            }
        }

        private void DrawBlackjack()
        {
            var game = games.Blackjack;
            bool playing = game is { Result: TableResult.Playing };
            if (game != null)
            {
                var hands = PrototypeStyle.Row();
                hands.style.flexWrap = Wrap.Wrap;
                hands.Add(new CardRow(game.DealerTotal is int total ? $"庄家 · {total} 点" : "庄家", game.VisibleDealer, playing ? 1 : 0));
                hands.Add(new CardRow($"你 · {game.PlayerTotal} 点", game.Player, 0));
                actions.Add(hands);
                int stake = games.BlackjackStake;
                if (playing) Note($"本局下注 {stake} 金币", PrototypeStyle.Accent);
                else Note(game.Result switch
                {
                    TableResult.Win => $"你赢了，赢得 {stake} 金币。",
                    TableResult.Draw => $"平局，退回 {stake} 金币。",
                    _ => $"{(game.PlayerTotal > 21 ? "爆牌" : "庄家获胜")}，输掉 {stake} 金币。"
                }, ResultColor(game.Result));
            }
            else Note("与说书人一对一。A 可算 1 或 11 点，庄家达到 17 点停牌，胜局按 1:1 赔付。");

            var controls = Buttons();
            if (playing)
            {
                controls.Add(Control("要牌", "tavern-blackjack-hit", () => RunAction(() => games.PlayBlackjack(BlackjackAction.Hit, persist)), true));
                controls.Add(Control("停牌", "tavern-blackjack-stand", () => RunAction(() => games.PlayBlackjack(BlackjackAction.Stand, persist))));
            }
            else
            {
                foreach (int stake in new[] { 1, 3, 5, 10 })
                {
                    var button = Control($"下注 {stake} 金币", $"tavern-blackjack-deal-{stake}",
                        () => RunAction(() => games.DealBlackjack(stake, persist)), stake == 1);
                    button.SetEnabled(games.CanDealBlackjack(stake));
                    controls.Add(button);
                }
                if (games.Balance < 1) Note("至少需要 1 金币才能发牌。");
            }
        }

        private void DrawHoldem()
        {
            var game = games.Holdem;
            bool playing = game is { Result: TableResult.Playing };
            if (game == null)
            {
                Note(string.Join("、", opponents.Select(opponent => opponent.Name)));
                Note($"小盲 1、大盲 2。每轮可加注一次，单局最多投入 {TavernGames.MaximumStake} 金币。");
            }
            else
            {
                string stage = playing ? StreetName(game.Street) : "结算";
                int pot = playing ? game.Pot : game.SettledPot;
                Note($"{stage} · 底池 {pot} 金币 · 你已下注 {game.PlayerCommitted}{SeatLabel(game, 0)}", PrototypeStyle.Accent);
                var hands = PrototypeStyle.Row();
                hands.style.flexWrap = Wrap.Wrap;
                for (int i = 0; i < opponents.Count; i++)
                {
                    var other = game.Opponent(i);
                    string caption = opponents[i].Name + SeatLabel(game, i + 1);
                    if (game.WinningSeats.Contains(i + 1)) caption += " · 获胜";
                    if (other.Action is PokerAction move)
                        caption += $" · {StreetName(other.ActionStreet)}{ActionName(move)}";
                    hands.Add(new CardRow(HandTitle(caption, other.Hand), other.Revealed, other.Hand.HasValue || other.Folded ? 0 : 2));
                }
                actions.Add(hands);
                var player = PrototypeStyle.Row();
                player.style.flexWrap = Wrap.Wrap;
                if (game.Board.Count > 0) player.Add(new CardRow("公共牌", game.Board, 0));
                player.Add(new CardRow(HandTitle("你", game.PlayerHand), game.Player, 0));
                actions.Add(player);
                if (!playing)
                    Note(game.Result switch
                    {
                        TableResult.Win => $"你赢了，赢得 {game.PlayerPayout - game.PlayerCommitted} 金币。",
                        TableResult.Draw => $"并列获胜，分得底池中的 {game.PlayerPayout} 金币。",
                        _ => game.PlayerCommitted == 0 ? "你没有赢得底池。" : $"你没有赢得底池，本局投入 {game.PlayerCommitted} 金币。"
                    }, ResultColor(game.Result));
            }

            var controls = Buttons();
            if (playing)
            {
                int call = game.ToCall;
                if (call > 0) controls.Add(Control("弃牌", "tavern-holdem-fold", () => Move(PokerAction.Fold)));
                controls.Add(Control(call == 0 ? "过牌" : $"跟注 {call} 金币", "tavern-holdem-pass",
                    () => Move(call == 0 ? PokerAction.Check : PokerAction.Call), true));
                if (game.ToRaise > 0)
                {
                    var action = game.AggressiveAction;
                    string caption = action == PokerAction.Raise ? $"加注（付 {game.ToRaise} 金币）" : $"下注 {game.ToRaise} 金币";
                    controls.Add(Control(caption, "tavern-holdem-raise", () => Move(action)));
                }
            }
            else
            {
                var deal = Control(game == null ? "付盲注并发牌" : "付盲注，再来一局", "tavern-holdem-deal",
                    () => RunAction(() => games.DealHoldem(persist)), true);
                deal.SetEnabled(games.CanDealHoldem);
                controls.Add(deal);
                if (games.Balance < TavernHoldem.BigBlind) Note("至少需要 2 金币才能入局。");
            }

            void Move(PokerAction action) => RunAction(() => games.PlayHoldem(action, persist));
        }

        private VisualElement Buttons()
        {
            var row = PrototypeStyle.Row();
            row.style.flexWrap = Wrap.Wrap;
            row.style.marginTop = 3;
            actions.Add(row);
            return row;
        }

        private void Note(string text, Color? color = null) => actions.Add(PrototypeStyle.Text(text, 14, color ?? PrototypeStyle.Muted));

        private static Button Control(string text, string id, Action act, bool primary = false)
        {
            var button = PrototypeStyle.Button(text, id, act, primary);
            if (primary) button.AddToClassList("tavern-primary");
            button.style.minHeight = 29;
            button.style.fontSize = 14;
            button.style.paddingLeft = button.style.paddingRight = 10;
            return button;
        }

        private static Color ResultColor(TableResult result) => result == TableResult.Loss ? PrototypeStyle.Enemy : PrototypeStyle.Accent;

        private static string SeatLabel(TavernHoldem game, int seat) => seat == game.SmallBlindSeat ? " · 小盲" :
            seat == game.BigBlindSeat ? " · 大盲" : seat == game.ButtonSeat ? " · 庄位" : "";

        internal static string StreetName(PokerStreet street) => street switch
        {
            PokerStreet.Preflop => "翻牌前", PokerStreet.Flop => "翻牌", PokerStreet.Turn => "转牌", _ => "河牌"
        };

        internal static string ActionName(PokerAction action) => action switch
        {
            PokerAction.Fold => "弃牌", PokerAction.Check => "过牌", PokerAction.Call => "跟注",
            PokerAction.Bet => "下注", _ => "加注"
        };

        private static string HandTitle(string title, PokerHand? hand)
        {
            if (!hand.HasValue) return title;
            return $"{title} · {HandName(hand.Value)}";
        }

        internal static string HandName(PokerHand hand) => hand switch
        {
            PokerHand.Pair => "一对", PokerHand.TwoPair => "两对", PokerHand.ThreeOfAKind => "三条",
            PokerHand.Straight => "顺子", PokerHand.Flush => "同花", PokerHand.FullHouse => "葫芦",
            PokerHand.FourOfAKind => "四条", PokerHand.StraightFlush => "同花顺", _ => "高牌"
        };

        internal sealed class CardRow : Label
        {
            internal string DeskText => text;

            internal CardRow(string title, IReadOnlyList<PlayingCard> cards, int hidden)
            {
                var names = cards.Select(CardText).Concat(Enumerable.Repeat("盖牌", hidden));
                text = $"{title}　{string.Join("  ", names)}";
                style.color = PrototypeStyle.Ink;
                style.fontSize = 14;
                style.marginRight = 12;
            }

            internal static string Rank(int rank) => rank switch
                { 14 => "A", 13 => "K", 12 => "Q", 11 => "J", _ => rank.ToString() };
            internal static string Suit(CardSuit suit) => suit switch
                { CardSuit.Clubs => "♣", CardSuit.Diamonds => "♦", CardSuit.Hearts => "♥", _ => "♠" };
            private static string CardText(PlayingCard card) => Rank(card.Rank) + Suit(card.Suit);
        }
    }
}
