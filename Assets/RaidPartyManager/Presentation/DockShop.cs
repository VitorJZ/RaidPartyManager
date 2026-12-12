using System;
using System.Collections.Generic;
using System.Linq;
using RaidPartyManager.Content;
using RaidPartyManager.Run;
using RaidPartyManager.Domain;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    [RequireComponent(typeof(UIDocument))]
    public sealed partial class DockShop : MonoBehaviour
    {
        private const float CelebrationDuration = 1.05f;
        private const float PurchaseHoldSeconds = .55f;
        internal static bool RecruitmentWheelVisible { get; set; } = false;
        private static PartyRun standalonePriceOwner;
        private static int standaloneRecruitPrice = ShopRecruitment.StartingPrice;

        private sealed class Offer
        {
            public EquipmentDefinition Item;
            public Texture2D Icon;
            public int Index;
            public AdventureShopOffer Record;
            public int Price => Record.Price;
            public VisualElement View;
            public Label PriceTag;
            public VisualElement HoldFill;
            public bool Sold;
        }

        [SerializeField] private EncounterAsset encounter;
        [SerializeField] private EquipmentAsset[] stockPool = Array.Empty<EquipmentAsset>();
        [SerializeField] private Texture2D backdrop;
        [SerializeField] private Texture2D merchantReactions;
        [SerializeField] private ServiceStageArt stageArt;

        private readonly System.Random random = new System.Random();
        private readonly List<Offer> offers = new List<Offer>();
        private VisualElement root;
        private ShopStage stage;
        private VisualElement stockLayer;
        private VisualElement counterBackdrop;
        private readonly Button[] counterVisits = new Button[3];
        private Label closeUpHint;
        private RunTopBar topBar;
        private PartyRun party;
        private Label feedback;
        private Font localFont;
        private FontAsset localFontAsset;
        private EncounterData content;
        private int coins;
        private readonly List<GoldExpense> standaloneExpenses = new();
        private Offer hovered;
        private Offer heldOffer;
        private double holdStarted;
        private Vector2 holdOrigin;
        private int pointerId = -1;
        private EquipmentTooltip tooltip;
        private double celebrationUntil;
        private double feedbackUntil;
        private AdventureRun adventure;
        private ShopRecruitment recruitment;
        private Button recruitmentButton;


        private bool isWheelEvent;
        private int Gold => adventure?.Party.Gold ?? coins;

        private void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            PrototypeStyle.ApplySystemFont(root, out localFont, out localFontAsset);
            content = encounter.ToData();
            adventure = AdventureFlow.ForScene("DockShop");
            isWheelEvent = adventure?.AtRecruitmentWheel == true;
            party = adventure?.Party ?? BattlePrototype.GetPlaySession(content);
            coins = 999;
            standaloneExpenses.Clear();
            hovered = null;
            celebrationUntil = 0;
            stage = new ShopStage(transform, root, stageArt, backdrop, merchantReactions, adventure,
                isWheelEvent ? StageVenue.Outdoors : StageVenue.Interior);
            stage.ShowCompany(party, content);
            if (isWheelEvent || RecruitmentWheelVisible) PrepareRecruitment();
            Render();
            if (!isWheelEvent)
            {
                var catalogue = stockPool.Where(item => item != null).Select(item => item.ToDefinition()).Concat(content.SkillBooks);
                DisplayStock(adventure?.Current.Stock ?? AdventureShopOffer.DrawAtRate(catalogue, random, () => party.ShopPricePercent));
            }
        }

        private void DisplayStock(IReadOnlyList<AdventureShopOffer> stock)
        {
            CharacterCodexProgress.RecordItems(stock.Select(offer => offer.Item));
            CancelPurchaseHold();
            HideTooltip();
            hovered = null;
            offers.Clear();
            stockLayer.Clear();
            stage.ClearTableStock();
            int gear = 0, books = 0;
            for (int i = 0; i < stock.Count; i++)
            {
                var record = stock[i];
                var offer = new Offer { Index = i, Item = record.Item, Icon = content.IconFor(record.Item.Id),
                    Record = record, Sold = record.Sold };
                offers.Add(offer);
                int tableSlot = offer.Item is SkillBookDefinition ? books++ : gear++;
                stage.SetTableItem(i, tableSlot, offer.Item, offer.Icon, offer.Sold);
                var view = BuildOffer(offer);
                stockLayer.Add(view);
                if (!offer.Sold) stage.PlaceOffer(view, offer.PriceTag, i);
            }
        }

        private void OnDisable()
        {
            CloseSale();
            CloseFusion();
            CloseRecruitment();
            recruitTargets.Clear();
            recruitActorLayer = null;
            recruitment = null;
            CancelPurchaseHold();
            HideTooltip();
            root.UnregisterCallback<PointerMoveEvent>(OnPointerMove);
            root.UnregisterCallback<PointerUpEvent>(OnPointerUp);
            root.UnregisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
            root.UnregisterCallback<PointerCancelEvent>(OnPointerCancel);
            root.UnregisterCallback<PointerLeaveEvent>(OnPointerLeave);
            root.UnregisterCallback<KeyDownEvent>(OnKeyDown);
            stage?.Dispose();
            PrototypeStyle.ClearDocument(root, localFont, localFontAsset);
        }

        private void Render()
        {
            root.Clear();
            root.style.overflow = Overflow.Hidden;
            root.style.backgroundColor = Color.clear;
            root.style.color = PrototypeStyle.Ink;
            root.focusable = true;

            if (!isWheelEvent) AddGoodsCounter();

            topBar = new RunTopBar(root, party, content, OpenEditor, "open-shop-editor",
                () => Gold, "shop-gold", expenseOverride: adventure == null ? standaloneExpenses : null);
            if (adventure != null) AdventureFlow.AddServiceNavigation(root, topBar, () => stage.WideView, ReturnFromPhone);
            else root.Add(new StageSignMask(HangingSign.Exit("leave-shop", () => PrototypeSceneMenu.OpenStandalone("MainMenu"))));
            RunTopBar.PlaceAtTop(root, topBar);
            stage.MountShopSigns(root);

            if (recruitment != null) RenderRecruitmentEntry();

            if (isWheelEvent)
            {
                var title = PrototypeStyle.Text(AdventureFlow.EventName(AdventureEventKind.RecruitmentWheel), 21, PrototypeStyle.Accent);
                title.name = "wheel-event-title";
                title.AddToClassList("toy-inset");
                title.AddToClassList("company-chip");
                title.style.position = Position.Absolute;
                title.style.top = RunTopBar.Height + 10;
                title.style.left = 18;
                title.style.unityTextOutlineColor = (Color)new Color32(35, 23, 20, 255);
                title.style.unityTextOutlineWidth = 1f;
                title.pickingMode = PickingMode.Ignore;
                root.Add(title);
            }
            else
            {
                AddGoodsControls();
                var title = AdventureWidgets.PlaceHeading("商店", 24, "adventure-ship");
                title.name = "shop-heading";
                title.AddToClassList("phone-interface");
                title.style.position = Position.Absolute;
                title.style.top = RunTopBar.Height + 8;
                title.style.left = 28;
                root.Add(title);
            }

            feedback = PrototypeStyle.Text("", 17, PrototypeStyle.Accent);
            feedback.name = "shop-feedback";
            feedback.AddToClassList("toy-inset");
            feedback.style.position = Position.Absolute;
            feedback.style.bottom = Length.Percent(AudienceForeground.ClearancePercent);
            feedback.style.left = Length.Percent(15);
            feedback.style.right = Length.Percent(15);
            feedback.style.display = DisplayStyle.None;
            feedback.style.backgroundColor = new Color(0.05f, 0.06f, 0.065f, 0.92f);
            feedback.style.paddingTop = feedback.style.paddingBottom = 8;
            PrototypeStyle.Middle(feedback);
            feedback.pickingMode = PickingMode.Ignore;
            root.Add(feedback);

            root.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            root.RegisterCallback<PointerUpEvent>(OnPointerUp);
            root.RegisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
            root.RegisterCallback<PointerCancelEvent>(OnPointerCancel);
            root.RegisterCallback<PointerLeaveEvent>(OnPointerLeave);
            root.RegisterCallback<KeyDownEvent>(OnKeyDown);
            RefreshExpression();
        }

        private void AddGoodsCounter()
        {
            counterBackdrop = new VisualElement { name = "shop-counter-background" };
            PrototypeStyle.Fill(counterBackdrop);
            counterBackdrop.style.display = DisplayStyle.None;
            ImmersiveDesk.Action(counterBackdrop, () => "离开柜台", CloseCounter, () => stage.CounterFocused);
            counterBackdrop.RegisterCallback<PointerDownEvent>(OnBackgroundDown);
            root.Add(counterBackdrop);

            stockLayer = new VisualElement { name = "shop-stock", pickingMode = PickingMode.Ignore };
            PrototypeStyle.Fill(stockLayer);
            root.Add(stockLayer);

            counterVisits[0] = CounterButton("装备", "shop-counter", ShopStage.Counter.Equipment);
            counterVisits[1] = CounterButton("技能书", "shop-books-counter", ShopStage.Counter.Books);
            counterVisits[2] = CounterButton("合成器", "shop-fusion-counter", ShopStage.Counter.Fusion);
        }

        private Button CounterButton(string text, string name, ShopStage.Counter counter)
        {
            var button = PrototypeStyle.Button(text, name, () => OpenCounter(counter));
            ImmersiveDesk.ShowWhen(button, () => CanOpenCounter(counter));
            button.style.justifyContent = Justify.FlexEnd;
            button.style.paddingBottom = 8;
            button.style.marginTop = button.style.marginBottom = 0;
            button.style.backgroundColor = Color.clear;
            button.style.unityFontStyleAndWeight = FontStyle.Bold;
            button.style.unityTextOutlineColor = (Color)new Color32(35, 23, 20, 255);
            button.style.unityTextOutlineWidth = 1f;
            PrototypeStyle.Outline(button, Color.clear, 0);
            ImmersiveDesk.Illustrate(button, Resources.Load<Texture2D>(counter switch
            {
                ShopStage.Counter.Equipment => "Codex/IconEquipment",
                ShopStage.Counter.Books => "Codex/IconSkills",
                _ => "EquipmentQualityGold"
            }));
            stage.PlaceCounterVisit(button, counter);
            root.Add(button);
            return button;
        }

        private void AddGoodsControls()
        {
            closeUpHint = PrototypeStyle.Text("长按购买 · 点击空白返回", 15, PrototypeStyle.Accent);
            closeUpHint.name = "shop-counter-hint";
            closeUpHint.style.position = Position.Absolute;
            closeUpHint.style.left = Length.Percent(30);
            closeUpHint.style.right = Length.Percent(30);
            closeUpHint.style.top = RunTopBar.Height + 10;
            closeUpHint.AddToClassList("rpm-caption");
            closeUpHint.AddToClassList("toy-inset");
            closeUpHint.style.paddingTop = closeUpHint.style.paddingBottom = 6;
            closeUpHint.style.display = DisplayStyle.None;
            PrototypeStyle.Middle(closeUpHint);
            closeUpHint.pickingMode = PickingMode.Ignore;
            root.Add(closeUpHint);
            sellEntry = PrototypeStyle.Button("出售背包物品", "shop-sell", OpenSale);
            sellEntry.style.position = Position.Absolute;
            sellEntry.style.right = 14;
            sellEntry.style.top = RunTopBar.Height + 10;
            sellEntry.style.display = DisplayStyle.None;
            root.Add(sellEntry);
        }

        private static void DescribeRetroBook(VisualElement view, EquipmentDefinition item)
        {
            if (item is SkillBookDefinition book)
                ImmersiveDesk.DescribeInRetro(view, EquipmentTooltip.RetroDescription(book));
        }

        private VisualElement BuildOffer(Offer offer)
        {
            var view = new VisualElement { name = $"shop-offer-{offer.Index}", pickingMode = PickingMode.Ignore };
            offer.View = view;
            view.style.alignItems = Align.Center;
            if (offer.Sold)
            {
                view.style.display = DisplayStyle.None;
                return view;
            }
            var price = PrototypeStyle.Text($"{offer.Price} 金币", 13, new Color32(58,36,19,255));
            offer.PriceTag = price;
            price.name = "shop-item-price";
            price.pickingMode = PickingMode.Ignore;
            price.style.position = Position.Absolute;
            price.style.whiteSpace = WhiteSpace.NoWrap;
            price.style.paddingLeft = price.style.paddingRight = 0;
            price.style.paddingTop = price.style.paddingBottom = 0;
            price.style.unityTextAlign = TextAnchor.MiddleCenter;
            price.style.unityFontStyleAndWeight = FontStyle.Bold;
            view.Add(price);
            offer.HoldFill = AddHoldProgress(price, "shop-hold-progress");
            view.RegisterCallback<PointerEnterEvent>(_ => { if (CanInspect(offer) && heldOffer == null) Hover(offer); });
            view.RegisterCallback<PointerLeaveEvent>(_ => { if (heldOffer == null && hovered == offer) Hover(null); });
            ImmersiveDesk.Illustrate(view, offer.Icon, offer.Item.Description);
            DescribeRetroBook(view, offer.Item);
            ImmersiveDesk.Action(view, () => $"购买{offer.Item.Name} · {offer.Price} 金币", () => Purchase(offer),
                () => !offer.Sold && stage.CounterFocused && IsCounterOffer(offer) && saleWindow == null, "hold",
                enabled: () => CanInspect(offer));
            view.RegisterCallback<PointerDownEvent>(evt => BeginPurchaseHold(evt, offer));
            return view;
        }

        private static VisualElement AddHoldProgress(VisualElement parent, string name)
        {
            var track = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            track.style.position = Position.Absolute;
            track.style.left = track.style.right = 0;
            track.style.bottom = -5;
            track.style.height = 4;
            track.AddToClassList("rpm-inset");
            track.style.display = DisplayStyle.None;
            var fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.style.height = Length.Percent(100);
            fill.style.backgroundColor = PrototypeStyle.Accent;
            track.Add(fill);
            parent.Add(track);
            return fill;
        }

        private bool IsCounterOffer(Offer offer) =>
            stage.FocusedCounter == (offer.Item is SkillBookDefinition ? ShopStage.Counter.Books : ShopStage.Counter.Equipment);

        private bool CanInspect(Offer offer) => stage.CounterReady && IsCounterOffer(offer);

        private void ReturnFromPhone(Action leave)
        {
            CloseSale();
            CloseRecruitment();
            CloseCounter();
            if (stage.WideView)
                leave();
            else
            {
                IVisualElementScheduledItem wait = null;
                wait = root.schedule.Execute(() =>
                {
                    if (!stage.WideView) return;
                    wait.Pause();
                    leave();
                }).Every(16);
            }
        }

        private bool CanOpenCounter(ShopStage.Counter counter) =>
            stage.CounterAvailable(counter) && recruitmentWindow == null && saleWindow == null && replacementPanel == null;

        private void OpenCounter(ShopStage.Counter counter)
        {
            if (!CanOpenCounter(counter)) return;
            ReleaseHeldRecruit();
            CancelPurchaseHold();
            Hover(null);
            CloseFusion();
            stage.FocusCounter(counter);
            counterBackdrop.style.display = DisplayStyle.Flex;
            counterVisits[(int)counter].style.display = DisplayStyle.None;
            if (counter == ShopStage.Counter.Fusion) OpenFusion();
            root.Focus();
        }

        private void CloseCounter()
        {
            CancelPurchaseHold();
            Hover(null);
            CloseFusion();
            stage.CounterFocused = false;
            counterBackdrop.style.display = DisplayStyle.None;
            closeUpHint.style.display = DisplayStyle.None;
        }

        private void OnBackgroundDown(PointerDownEvent evt)
        {
            if (evt.button != 0 || !stage.CounterFocused || recruitmentWindow != null) return;
            CloseCounter();
            evt.StopPropagation();
        }

        private void BeginPurchaseHold(PointerDownEvent evt, Offer offer)
        {
            if (evt.button != 0 || !CanInspect(offer) || !offer.View.enabledInHierarchy ||
                offer.Sold || heldOffer != null || !offer.View.worldBound.Contains(evt.position))
                return;

            hovered = offer;
            heldOffer = offer;
            pointerId = evt.pointerId;
            holdOrigin = evt.position;
            holdStarted = Time.unscaledTimeAsDouble;
            offer.HoldFill.style.width = Length.Percent(0);
            offer.HoldFill.parent.style.display = DisplayStyle.Flex;
            HideTooltip();
            root.Focus();
            root.CapturePointer(pointerId);
            RefreshExpression();
            evt.StopPropagation();
        }

        private void OnCaptureOut(PointerCaptureOutEvent evt)
        {
            if (evt.pointerId == pointerId) CancelPurchaseHold();
        }

        private void OnPointerCancel(PointerCancelEvent evt)
        {
            if (evt.pointerId == pointerId) CancelPurchaseHold();
        }

        private void OnPointerLeave(PointerLeaveEvent evt)
        {
            if (heldOffer == null) Hover(null);
        }

        private void OnKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode != KeyCode.Escape) return;
            if (saleWindow != null) { CloseSale(); evt.StopPropagation(); }
            else if (replacementPanel != null) { CloseRecruitSelection(); evt.StopPropagation(); }
            else if (recruitmentWindow != null) CloseRecruitment();
            else if (recruitHeld != null) ReleaseHeldRecruit();
            else if (stage.CounterFocused) CloseCounter();
        }

        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (heldOffer != null)
            {
                if (evt.pointerId != pointerId) return;
                var position = (Vector2)evt.position;
                if ((position - holdOrigin).sqrMagnitude > 18 * 18 || !heldOffer.View.worldBound.Contains(position))
                    CancelPurchaseHold();
                evt.StopPropagation();
                return;
            }
            if (saleWindow == null && stage.CounterReady && stockLayer.enabledInHierarchy)
                Hover(offers.FirstOrDefault(offer => !offer.Sold && CanInspect(offer) && offer.View.worldBound.Contains(evt.position)));
        }

        private void OnPointerUp(PointerUpEvent evt)
        {
            if (evt.button != 0 || evt.pointerId != pointerId) return;
            CancelPurchaseHold();
            evt.StopPropagation();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused) return;
            CancelPurchaseHold();
            ReleaseHeldRecruit();
        }

        private void Purchase(Offer offer)
        {
            if (offer.Sold)
                return;
            if (Gold < offer.Price)
            {
                GameAudio.Play(SoundCue.UiRestricted);
                ShowFeedback("金币不足");
                return;
            }
            if (adventure != null)
            {
                if (!adventure.Buy(offer.Index)) { ShowFeedback("这次购买未能完成"); return; }
            }
            else
            {
                party.AddEquipment(offer.Item);
                SpendTestCoins(offer.Price, "购买 · " + offer.Item.Name);
            }
            offer.Sold = true;
            TheatreAudience.Discuss(AudienceTopic.Purchase);
            GameAudio.Play(SoundCue.ShopCheckout);
            GameAudio.Play(SoundCue.ShopkeeperChuckle, .39f);
            stage.SellTableItem(offer.Index);
            offer.View.style.display = DisplayStyle.None;
            hovered = null;
            HideTooltip();
            RefreshGold();
            celebrationUntil = Time.unscaledTimeAsDouble + CelebrationDuration;
            RefreshExpression();
            ShowFeedback("已放入共享背包");
        }

        private void Hover(Offer offer)
        {
            if (hovered == offer)
                return;
            hovered = offer;
            HideTooltip();
            RefreshExpression();
            if (offer == null || offer.Sold || heldOffer != null)
                return;
            tooltip = new EquipmentTooltip(offer.Item, offer.Icon);
            tooltip.Query<VisualElement>().ForEach(element => element.pickingMode = PickingMode.Ignore);
            tooltip.ShowAbove(root, offer.View);
        }

        private void RefreshExpression()
        {
            if (isWheelEvent) return;
            var offer = heldOffer ?? hovered;
            var remaining = Mathf.Clamp01((float)((celebrationUntil - Time.unscaledTimeAsDouble) / CelebrationDuration));
            var face = remaining > 0 ? ShopStage.Expression.Laugh : offer == null ? ShopStage.Expression.Idle :
                offer.Item.Tier == 1 ? ShopStage.Expression.Delighted : ShopStage.Expression.Happy;
            stage.SetMerchant(face, Time.unscaledTime, remaining);
        }

        private void Update()
        {
            stage.FrameCamera();
            stage.UpdateCamera(Time.unscaledDeltaTime);
            if (recruitment != null) UpdateRecruitment(Time.unscaledDeltaTime);
            stage.PoseShopSigns(root);
            if (feedback != null && Time.unscaledTimeAsDouble >= feedbackUntil)
                feedback.style.display = DisplayStyle.None;
            if (isWheelEvent) return;
            for (int i = 0; i < counterVisits.Length; i++)
            {
                var counter = (ShopStage.Counter)i;
                var button = counterVisits[i];
                bool available = stage.CounterAvailable(counter) && saleWindow == null;
                button.style.display = available ? DisplayStyle.Flex : DisplayStyle.None;
                if (available) stage.PlaceCounterVisit(button, counter);
            }

            bool ready = stage.CounterReady;
            bool buying = ready && stage.FocusedCounter != ShopStage.Counter.Fusion && saleWindow == null;
            closeUpHint.style.display = buying ? DisplayStyle.Flex : DisplayStyle.None;
            sellEntry.style.display = buying ? DisplayStyle.Flex : DisplayStyle.None;
            if (fusionPanel != null) fusionPanel.style.display = ready ? DisplayStyle.Flex : DisplayStyle.None;
            foreach (var offer in offers)
            {
                if (offer.Sold) continue;
                stage.PlaceOffer(offer.View, offer.PriceTag, offer.Index);
                offer.View.pickingMode = CanInspect(offer) ? PickingMode.Position : PickingMode.Ignore;
            }
            if (heldOffer != null)
            {
                if (!ready || !heldOffer.View.enabledInHierarchy) CancelPurchaseHold();
                else
                {
                    float progress = (float)(Time.unscaledTimeAsDouble - holdStarted) / PurchaseHoldSeconds;
                    heldOffer.HoldFill.style.width = Length.Percent(Mathf.Clamp01(progress) * 100);
                    if (progress >= 1)
                    {
                        var offer = heldOffer;
                        CancelPurchaseHold();
                        Purchase(offer);
                    }
                }
            }
            RefreshExpression();
        }

        private void CancelPurchaseHold()
        {
            if (heldOffer == null) return;
            heldOffer.HoldFill.parent.style.display = DisplayStyle.None;
            heldOffer = null;
            hovered = null;
            int captured = pointerId;
            pointerId = -1;
            if (root.HasPointerCapture(captured)) root.ReleasePointer(captured);
            RefreshExpression();
        }

        private void HideTooltip()
        {
            tooltip?.RemoveFromHierarchy();
            tooltip = null;
        }

        private void ShowFeedback(string message)
        {
            feedback.text = message;
            feedback.style.display = DisplayStyle.Flex;
            feedbackUntil = Time.unscaledTimeAsDouble + 3;
        }

        private void RefreshGold()
        {
            topBar.Refresh();
            foreach (var offer in offers.Where(offer => !offer.Sold))
                offer.PriceTag.text = $"{offer.Price} 金币";
        }

        private void RefreshRecruitmentButton()
        {
            recruitmentButton.text = recruitment.Signed ? "本次招募已完成" : "角色招募";
            recruitmentButton.SetEnabled(!recruitment.Signed && !stage.RecruitmentSpinning);
            recruitmentButton.style.display = recruitmentWindow == null && !stage.RecruitmentDropping ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private bool SpendTestCoins(int price) => SpendTestCoins(price, "招募转盘");

        private bool SpendTestCoins(int price, string reason)
        {
            if (coins < price) return false;
            coins -= price;
            if (price > 0) standaloneExpenses.Add(new GoldExpense { Day = Math.Max(1, party.Day), Reason = reason, Amount = price });
            return true;
        }

        private bool SignRecruit(CharacterDefinition candidate, string replacedMemberId = null, int days = 12,
            PerformanceBonuses terms = default, long? signingFee = null)
        {
            bool signed = adventure != null ? adventure.SignShopRecruit(candidate.Id, replacedMemberId, days, terms, signingFee) :
                recruitment.TrySign(candidate.Id, replacedMemberId);
            if (!signed) return false;
            TheatreAudience.React(AudienceDecision.Care, $"选{candidate.Name}入队");
            GameAudio.Play(SoundCue.CompanionJoin);
            if (adventure == null) BattlePrototype.MarkPartyEdited();
            else if (isWheelEvent) AdventureFlow.AutoSaveResolvedVisit(adventure);
            CloseRecruitment();
            stage.ClearRecruitCast();
            recruitTargets.Clear();
            recruitActorLayer.Clear();
            restoredCompany = false;
            RefreshRecruitmentButton();
            RefreshGold();
            ShowFeedback($"{candidate.Name} 加入了讨伐队");
            return true;
        }

        private void OpenEditor()
        {
            if (!ImmersiveRoom.Active)
            {
                CloseSale();
                CloseRecruitment();
                if (fusionPanel != null) CloseCounter();
            }
            CancelPurchaseHold();
            topBar.EditParty(() => stage.ShowCompany(party, content), edited: adventure == null ? BattlePrototype.MarkPartyEdited : null);
        }

    }
}
