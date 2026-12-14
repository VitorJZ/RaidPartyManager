using System.Collections.Generic;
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
    public sealed partial class TalentMarket : MonoBehaviour
    {
        private const string NoCandidates = "本次挂牌的队员已全部签约。";
        [SerializeField] private AdventureContentAsset assets;
        [SerializeField] private ServiceStageArt stageArt;
        private TalentMarketStage stage;
        private AdventureRun run;
        private VisualElement root;
        private RunTopBar topBar;
        private (Button Entry, Label Price)[] marketTargets;
        private Label profile;
        private Button profileAnchor, brokerBubble;
        private MarketDialogue dialogue;
        private bool returnRequested;
        private Font font;
        private FontAsset fontAsset;

        private void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            PrototypeStyle.ApplySystemFont(root, out font, out fontAsset);
            run = AdventureFlow.TownFacilityRun(assets, "TalentMarket");
            var candidates = run.Current.Recruits.Where(c => c.CanSuperTrain || run.Party.Members.All(m => m.Character.Id != c.Id)).ToArray();
            CharacterCodexProgress.Record(candidates);
            stage = new TalentMarketStage(transform, root, stageArt, candidates, assets.ForPlay(), run.InGraveyard, run.InCapital);
            returnRequested = false;
            root.style.backgroundColor = Color.clear;
            marketTargets = new (Button Entry, Label Price)[candidates.Length];
            topBar = new RunTopBar(root, run.Party, assets.ForPlay(), () => topBar.EditParty(topBar.Refresh), "open-market-editor");
            RunTopBar.PlaceAtTop(root, topBar);
            BuildMarket(candidates);
        }

        private void Update()
        {
            stage.FrameCamera();
            stage.Animate(Time.unscaledTime);
            if (trainerButton != null) stage.PlaceTrainer(trainerButton);
            for (int i = 0; i < marketTargets.Length; i++)
            {
                var (entry, price) = marketTargets[i];
                if (entry != null) stage.PlaceCandidate(entry, price, i);
            }
            if (brokerBubble != null)
            {
                var head = stage.BrokerHead;
                brokerBubble.style.left = Mathf.Clamp(head.x * root.layout.width - 71, 4, Mathf.Max(4, root.layout.width - 146));
                brokerBubble.style.top = Mathf.Max(RunTopBar.Height + 4, (1 - head.y) * root.layout.height - 42);
            }
            if (profileAnchor != null) PlaceProfile();
            if (returnRequested && !stage.HasDepartures) Leave();
        }

        private void OnDisable()
        {
            stage?.Dispose();
            PrototypeStyle.ClearDocument(root, font, fontAsset);
        }

        private void Leave()
        {
            returnRequested = !RetroMode.Enabled && stage.HasDepartures;
            if (!returnRequested) topBar.WhenRewardsArrive(AdventureFlow.ReturnFromNode);
        }

        private void BuildMarket(IReadOnlyList<CharacterDefinition> candidates)
        {
            var overlay = new VisualElement { name = "town-talent-market" };
            PrototypeStyle.Fill(overlay);
            var panel = new VisualElement { pickingMode = PickingMode.Ignore };
            PrototypeStyle.Fill(panel);
            overlay.Add(panel);
            var header = PrototypeStyle.Row();
            // The heading spans the return sign, but only the sign takes input.
            header.pickingMode = PickingMode.Ignore;
            header.style.position = Position.Absolute; header.style.top = RunTopBar.Height + 8;
            header.style.left = header.style.right = Length.Percent(10);
            header.style.alignItems = Align.Center;
            var title = AdventureWidgets.PlaceHeading("人才市场", 24, "adventure-map");
            header.style.justifyContent = Justify.SpaceBetween;
            title.AddToClassList("rpm-caption");
            title.AddToClassList("market-title");
            header.Add(title);

            var empty = PrototypeStyle.Text(NoCandidates, 15, PrototypeStyle.Accent);
            empty.style.display = candidates.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            empty.style.position = Position.Absolute;
            empty.style.top = RunTopBar.Height + 52;
            empty.style.left = Length.Percent(10);
            empty.AddToClassList("rpm-caption");
            empty.AddToClassList("toy-inset");
            empty.AddToClassList("company-chip");
            empty.pickingMode = PickingMode.Ignore;
            profile = PrototypeStyle.Text("", 15, PrototypeStyle.Ink);
            profile.name = "market-candidate-profile";
            profile.enableRichText = true;
            profile.style.position = Position.Absolute;
            profile.style.paddingLeft = profile.style.paddingRight = 12;
            profile.style.paddingTop = profile.style.paddingBottom = 8;
            profile.AddToClassList("rpm-caption");
            profile.AddToClassList("toy-inset");
            profile.pickingMode = PickingMode.Ignore;
            PrototypeStyle.Outline(profile, PrototypeStyle.Edge, 4);
            HideProfile();
            for (int i = 0; i < candidates.Count; i++)
            {
                int index = i;
                var c = candidates[i];
                var trait = run.Party.TalentFor(c);
                var training = run.Party.TownCandidateTraining(c);
                var stats = c.BaseStats + training.Bonus;
                int signingPrice = run.TownRecruitPrice(c);
                int pricePercent = run.TownRecruitPricePercent(c);
                bool isSpecial = pricePercent < 100;
                string special = isSpecial ? $"{pricePercent / 10} 折特惠" : "";
                string trainingInfo = training.Sessions > 0
                    ? $"已训练 {training.Sessions}/{CampTraining.Limit} 次 · {training.Describe()}\n" : "";
                int expectedWage = run.Party.ContractsEnabled
                    ? CrewContract.ExpectedWage(c, trait, trainingSessions: training.Sessions) : 0;
                string details = $"{AdventureFlow.ProfessionName(c.Profession)}　{c.Stage} 阶　" +
                    $"攻击 {stats.Attack}　防御 {stats.Defense}　特防 {stats.SpecialDefense}　生命 {stats.Health}\n" + trainingInfo +
                    (run.Party.ContractsEnabled ? $"期望日薪 {expectedWage} 金币\n" : "") +
                    (string.IsNullOrEmpty(c.TraitText) ? "" : ProfileLine("被动：" + c.TraitText, PrototypeStyle.Passive) + "\n") +
                    ProfileLine(PlayerMarket.Describe(trait), PrototypeStyle.Trait) + "\n" +
                    ProfileLine("性格：" + EmployeeVoice.For(c.Personality).Name, PrototypeStyle.Personality);
                string info = c.Name + "　" + details + (isSpecial ? $"\n{special} · {signingPrice} 金币" : "");
                var entry = PrototypeStyle.Button("", "town-recruit-" + c.Id, () => {
                    if (run.Party.Members.Count >= PartyRun.RosterLimit)
                    {
                        ShowProfile(marketTargets[index].Entry, info + "\n队伍人数已满。");
                        return;
                    }
                    HideProfile();
                    VisualElement panel = null;
                    void Close() => panel.RemoveFromHierarchy();
                    if (run.Party.ContractsEnabled)
                        panel = ContractPanel.Negotiate(c, run.Party.ContractDay, trait, signingPrice, null, expectedWage,
                            EmployeeAttributes.Starting, (days, terms, fee) => Recruit(days, terms, fee), Close);
                    else
                    {
                        panel = ContractPanel.Sheet("招募队员", out var paper, Close);
                        panel.name = "market-recruit-confirmation";
                        string offer = isSpecial ? $"{special}，" : "";
                        var quote = ContractPanel.Text($"{offer}花费 {signingPrice} 金币招募{c.Name}。", 17);
                        quote.AddToClassList("toy-paper");
                        quote.AddToClassList("company-slip");
                        paper.Add(quote);
                        var confirm = PrototypeStyle.Button("确认招募", "confirm-market-recruit", () =>
                        {
                            if (Recruit(0, default, null)) Close();
                        }, true);
                        confirm.SetEnabled(run.Party.Gold >= signingPrice);
                        paper.Add(confirm);
                    }
                    overlay.Add(panel);

                    bool Recruit(int days, PerformanceBonuses terms, long? fee)
                    {
                        if (!run.ChooseTownRecruit(c.Id, days, terms, fee)) return false;
                        GameAudio.Play(SoundCue.CompanionJoin);
                        TheatreAudience.Discuss(AudienceTopic.Recruit);
                        stage.BeginDeparture(index, Time.unscaledTime);
                        marketTargets[index].Entry.RemoveFromHierarchy();
                        marketTargets[index].Price.RemoveFromHierarchy();
                        marketTargets[index] = default;
                        topBar.Refresh();
                        if (marketTargets.All(target => target.Entry == null)) empty.style.display = DisplayStyle.Flex;
                        return true;
                    }
                });
                RetroCommands.InspectApplicant(entry, c, trait);
                RetroCommands.Describe(entry, details,
                    tone: isSpecial ? "special" : null, caption: c.Name,
                    badge: isSpecial ? $"{special} · {signingPrice} 金币" : $"{signingPrice} 金币");
                entry.tooltip = $"{c.Name} · {signingPrice} 金币\n{info}";
                entry.style.backgroundColor = Color.clear;
                PrototypeStyle.Outline(entry, Color.clear, 0);
                var price = PrototypeStyle.Text($"{(isSpecial ? "特价" : "价格")} {signingPrice}", 13, pricePercent switch
                {
                    10 => new Color32(140, 21, 28, 255),
                    50 => new Color32(141, 50, 18, 255),
                    _ => new Color32(65, 38, 21, 255)
                });
                price.name = "town-price-" + c.Id;
                price.pickingMode = PickingMode.Ignore;
                price.style.unityTextAlign = TextAnchor.MiddleCenter;
                price.style.unityFontStyleAndWeight = FontStyle.Bold;
                price.style.whiteSpace = WhiteSpace.NoWrap;
                marketTargets[i] = (entry, price);
                stage.PlaceCandidate(entry, price, i);
                entry.RegisterCallback<PointerEnterEvent>(evt =>
                {
                    if (evt.pointerType == UnityEngine.UIElements.PointerType.mouse) ShowProfile(entry, info);
                });
                entry.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    if (profileAnchor == entry) HideProfile();
                });
                panel.Add(entry);
                panel.Add(price);
            }
            brokerBubble = PrototypeStyle.Button("要做比交易吗？", "market-broker", () =>
            {
                if (dialogue != null || !run.BrokerOpen) return;
                HideProfile();
                stage.ShowBroker(false);
                overlay.style.display = DisplayStyle.None;
                topBar.style.display = DisplayStyle.None;
                dialogue = new MarketDialogue(run, topBar.Refresh, () =>
                {
                    dialogue.RemoveFromHierarchy();
                    dialogue = null;
                    stage.ShowBroker(true);
                    overlay.style.display = DisplayStyle.Flex;
                    topBar.style.display = DisplayStyle.Flex;
                    UpdateBrokerBubble();
                    topBar.Refresh();
                });
                root.Add(dialogue);
            });
            brokerBubble.style.position = Position.Absolute;
            brokerBubble.AddToClassList("toy-paper");
            brokerBubble.style.width = 142;
            brokerBubble.style.height = 34;
            brokerBubble.style.backgroundColor = (Color)new Color32(255, 241, 212, 255);
            brokerBubble.style.color = (Color)new Color32(70, 38, 44, 255);
            PrototypeStyle.Outline(brokerBubble, new Color32(123, 84, 58, 255), 14);
            var tail = new VisualElement { pickingMode = PickingMode.Ignore };
            tail.style.position = Position.Absolute;
            tail.style.width = tail.style.height = 8;
            tail.style.bottom = -5;
            tail.style.left = Length.Percent(46);
            tail.style.rotate = new Rotate(new Angle(45));
            tail.style.backgroundColor = brokerBubble.style.backgroundColor;
            brokerBubble.Add(tail);
            UpdateBrokerBubble();
            panel.Add(brokerBubble);
            AddTrainerEntry(panel, overlay);
            AdventureFlow.AddTownReturnSign(panel, "close-town-recruit", Leave, () => dialogue == null);
            panel.Add(header);
            panel.Add(empty);
            panel.Add(profile);
            root.Insert(0, overlay);
        }

        private void UpdateBrokerBubble()
        {
            brokerBubble.text = run.BrokerOpen ? "要做比交易吗？" : "今天收摊啦。";
            brokerBubble.SetEnabled(run.BrokerOpen);
        }

        private static string ProfileLine(string text, Color color) =>
            $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{text}</color>";

        private void ShowProfile(Button anchor, string info)
        {
            profileAnchor = anchor;
            profile.text = info;
            profile.style.display = DisplayStyle.Flex;
            PlaceProfile();
        }

        private void HideProfile()
        {
            profileAnchor = null;
            profile.style.display = DisplayStyle.None;
        }

        private void PlaceProfile()
        {
            const float margin = 8;
            var bounds = root.WorldToLocal(profileAnchor.worldBound);
            float width = Mathf.Max(0, Mathf.Min(330, root.layout.width - margin * 2));
            profile.style.width = width;
            profile.style.left = Mathf.Clamp(bounds.center.x - width * .5f, margin,
                Mathf.Max(margin, root.layout.width - width - margin));
            profile.style.bottom = root.layout.height - bounds.yMin + margin;
        }
    }
}
