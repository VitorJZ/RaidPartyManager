using System.Linq;
using RaidPartyManager.Content;
using RaidPartyManager.Domain;
using RaidPartyManager.Run;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class TavernRoom : MonoBehaviour
    {
        [SerializeField] private AdventureContentAsset assets;
        [SerializeField] private ServiceStageArt stageArt;

        private AdventureRun run;
        private TavernGames games;
        private TavernStage stage;
        private CharacterDefinition[] opponents;
        private RunTopBar bar;
        private VisualElement root, room;
        private Font localFont;
        private FontAsset localFontAsset;
        private readonly Button[] seats = new Button[2];
        private TavernGame? target;
        private bool moving;

        private void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            PrototypeStyle.ApplySystemFont(root, out localFont, out localFontAsset);
            run = AdventureFlow.TownFacilityRun(assets, "Tavern");
            games = run.OpenTavern();
            var content = assets.Encounter;
            opponents = games.OpponentIds.Select(id => content.CharacterCatalog.First(character => character.Id == id)).ToArray();
            stage = new TavernStage(transform, root, stageArt, run, content, opponents);
            GameAudio.SetScene("Tavern", run);
            room = new VisualElement { name = "tavern-content", pickingMode = PickingMode.Ignore };
            room.AddToClassList("phone-interface");
            PrototypeStyle.Fill(room);
            root.style.backgroundColor = Color.clear;
            root.Add(room);
            bar = new RunTopBar(root, run.Party, assets.Encounter);
            RunTopBar.PlaceAtTop(root, bar);
            if (games.ActiveGame is TavernGame active) Sit(active);
            else ShowRoom();
        }

        private void OnDisable()
        {
            stage?.Dispose();
            stage = null;
            PrototypeStyle.ClearDocument(root, localFont, localFontAsset);
        }

        private void Update()
        {
            if (stage == null) return;
            stage.Tick(Time.unscaledDeltaTime);
            if (moving && stage.Framed) FinishMove();
            for (int i = 0; i < seats.Length; i++)
                if (seats[i]?.panel != null) stage.PlaceSeat(seats[i], i);
        }

        private void ShowRoom()
        {
            room.Clear();
            var view = new VisualElement { name = "tavern-room", pickingMode = PickingMode.Ignore };
            PrototypeStyle.Fill(view);
            room.Add(view);
            var heading = AdventureWidgets.PlaceHeading($"{run.RegionName} · 酒馆", 25, "adventure-ship");
            heading.name = "tavern-heading";
            heading.pickingMode = PickingMode.Ignore;
            heading.style.position = Position.Absolute;
            heading.style.left = 28;
            heading.style.top = RunTopBar.Height + 10;
            view.Add(heading);
            for (int i = 0; i < seats.Length; i++)
            {
                var game = (TavernGame)i;
                var seat = seats[i] = new Button(() => Sit(game))
                {
                    name = i == 0 ? "tavern-seat-blackjack" : "tavern-seat-holdem",
                    text = i == 0 ? "21 点" : "德州扑克"
                };
                seat.style.backgroundColor = Color.clear;
                seat.style.color = PrototypeStyle.Ink;
                seat.style.unityFontStyleAndWeight = FontStyle.Bold;
                seat.style.unityTextAlign = TextAnchor.LowerCenter;
                seat.style.fontSize = 23;
                seat.style.paddingBottom = 4;
                seat.style.marginLeft = seat.style.marginRight = seat.style.marginTop = seat.style.marginBottom = 0;
                seat.style.textShadow = new TextShadow { color = Color.black, offset = new Vector2(0, 2), blurRadius = 3 };
                PrototypeStyle.Outline(seat, Color.clear, 8);
                var hover = new Color(.97f, .77f, .43f, .12f);
                seat.RegisterCallback<PointerEnterEvent>(_ => seat.style.backgroundColor = hover);
                seat.RegisterCallback<PointerLeaveEvent>(_ => seat.style.backgroundColor = Color.clear);
                view.Add(seat);
                stage.PlaceSeat(seat, i);
            }
            if (run.QuestActive)
            {
                var legacy = PrototypeStyle.Button("旧委托", "tavern-legacy-commission", ShowLegacyCommission);
                legacy.style.position = Position.Absolute;
                legacy.style.top = RunTopBar.Height + 11;
                legacy.style.right = 24;
                view.Add(legacy);
            }
            AdventureFlow.AddServiceNavigation(view, bar);
        }

        private void Sit(TavernGame game)
        {
            if (moving || target.HasValue || DockPlayhouse.Moving && games.ActiveGame != game) return;
            Move(game);
        }

        private void Move(TavernGame? game)
        {
            target = game;
            stage.Aim(game);
            stage.Display(game, games);
            if (RetroMode.Enabled)
            {
                FinishMove();
                return;
            }
            moving = true;
            room.Clear();
            var transition = new VisualElement { name = "tavern-transition", pickingMode = PickingMode.Ignore };
            PrototypeStyle.Fill(transition);
            room.Add(transition);
        }

        private void FinishMove()
        {
            moving = false;
            if (target is TavernGame game) ShowTable(game);
            else ShowRoom();
        }

        private void ShowTable(TavernGame game)
        {
            room.Clear();
            var view = new TavernTable(game, games, opponents, SaveWager, Refresh, () => Move(null));
            room.Add(view);
            view.FocusAction();
        }

        private bool SaveWager() => run.IsInspection || AdventureFlow.AutoSave(run);

        private void Refresh()
        {
            stage.Display(target, games);
            bar.Refresh();
        }

        private void ShowLegacyCommission()
        {
            if (!run.QuestActive || moving || DockPlayhouse.Moving) return;
            room.Clear();
            var board = new QuestBoard($"{run.RegionName} · 旧委托", ShowRoom);
            board.style.top = RunTopBar.Height;
            room.Add(board);
            board.Accepted(run.Commission, run.QuestProgress, run.TownQuestGold, () =>
            {
                string title = run.Commission.Title;
                if (!bar.CollectReward(board.Q("quest-payout"), run.ClaimCommission)) return;
                TheatreAudience.React(AudienceDecision.Gain, $"领到「{title}」的赏金");
                ShowRoom();
            });
        }
    }
}
