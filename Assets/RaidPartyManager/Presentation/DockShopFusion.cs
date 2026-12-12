using System.Linq;
using RaidPartyManager.Domain;
using RaidPartyManager.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    public sealed partial class DockShop
    {
        private VisualElement fusionPanel;

        private void OpenFusion()
        {
            fusionPanel = PrototypeStyle.Panel();
            fusionPanel.name = "shop-fusion-panel";
            fusionPanel.style.position = Position.Absolute;
            fusionPanel.style.top = RunTopBar.Height + 18;
            fusionPanel.style.bottom = Length.Percent(AudienceForeground.ClearancePercent + 2);
            fusionPanel.style.left = Length.Percent(3);
            fusionPanel.style.width = Length.Percent(43);
            fusionPanel.style.maxWidth = 510;
            fusionPanel.style.display = DisplayStyle.None;
            var header = PrototypeStyle.Row();
            header.style.alignItems = Align.Center;
            header.Add(new VisualElement { name = "company-fusion-cog", pickingMode = PickingMode.Ignore });
            var title = PrototypeStyle.Text("合成器", 23, PrototypeStyle.Accent);
            title.AddToClassList("company-heading");
            title.style.flexGrow = 1;
            header.Add(title);
            header.Add(PrototypeStyle.Button("关闭", "shop-close-fusion", CloseCounter));
            fusionPanel.Add(header);

            var recipes = new ScrollView { name = "shop-fusion-recipes" };
            recipes.style.flexGrow = 1;
            recipes.style.minHeight = 0;
            recipes.style.marginTop = 8;
            fusionPanel.Add(recipes);
            var preview = PrototypeStyle.Row("shop-fusion-preview");
            preview.style.alignItems = Align.Center;
            preview.style.marginTop = 6;
            fusionPanel.Add(preview);
            var notice = PrototypeStyle.Text("", 13, PrototypeStyle.Muted);
            notice.name = "shop-fusion-status";
            fusionPanel.Add(notice);
            var confirm = PrototypeStyle.Button("确认合成", "shop-confirm-fusion", null, true);
            string selected = null;
            string[] selectedIds = null;
            string destination = null;
            confirm.clicked += Fuse;
            fusionPanel.Add(confirm);
            root.Add(fusionPanel);
            RefreshRecipes();

            void ClearSelection()
            {
                HideTooltip();
                selected = null;
                selectedIds = null;
                destination = null;
                confirm.style.display = DisplayStyle.None;
                confirm.SetEnabled(false);
                notice.text = "";
                Preview(null, "");
            }

            void RefreshRecipes(EquipmentDefinition crafted = null, string placed = null)
            {
                ClearSelection();
                recipes.Clear();
                bool shortOfGold = false;
                var names = party.Members.ToDictionary(member => member.Id, member => member.Character.Name);
                foreach (var recipe in party.FusionRecipes())
                {
                    var pair = recipe.Pair;
                    var item = pair[0].Item.Definition;
                    int fee = recipe.Fee;
                    if (Gold < fee) { shortOfGold = true; continue; }
                    var product = item.WithQuality(recipe.Quality);
                    var row = PrototypeStyle.Button("", "fuse-item-" + item.Id, null);
                    row.clicked += () =>
                    {
                        // Two recipes for the same product can use different catalysts.
                        bool cancel = RetroMode.Enabled && !ImmersiveRoom.Active && row.ClassListContains("retro-fusion-selected");
                        foreach (var other in recipes.Query<Button>().ToList())
                        {
                            other.EnableInClassList("retro-fusion-selected", !cancel && other == row);
                            bool chosen = !cancel && other.name == row.name;
                            PrototypeStyle.Outline(other, chosen ? PrototypeStyle.Accent : PrototypeStyle.Edge, 4);
                            other.EnableInClassList("toy-button", chosen);
                            other.EnableInClassList("toy-inset", !chosen);
                        }
                        if (cancel)
                        {
                            ClearSelection();
                            return;
                        }
                        selected = item.Id;
                        selectedIds = pair.Select(material => material.Item.Id).ToArray();
                        var worn = pair.FirstOrDefault(material => material.WearerId != null);
                        destination = worn.WearerId == null || item is SkillBookDefinition ? "共享背包" : Place(worn.WearerId, worn.Slot);
                        var sources = pair.Select(material => Place(material.WearerId, material.Slot));
                        HideTooltip();
                        Preview(product, "合成后放入" + destination);
                        notice.text = $"消耗{item.Name}＋{pair[1].Item.Definition.Name}（{string.Join("、", sources)}）";
                        confirm.text = $"确认合成 · {fee} 金币";
                        confirm.style.display = DisplayStyle.Flex;
                        confirm.SetEnabled(true);
                    };
                    DescribeRetroBook(row, product);
                    row.AddToClassList("toy-inset");
                    row.AddToClassList("company-offer");
                    row.style.flexDirection = FlexDirection.Row;
                    row.style.alignItems = Align.Center;
                    row.style.minHeight = 44;
                    row.Add(Icon(product, 32));
                    var label = PrototypeStyle.Text(product.Name, 14);
                    label.style.flexGrow = 1;
                    row.Add(label);
                    if (item.Id != pair[1].Item.Definition.Id) row.Add(PrototypeStyle.Text(pair[1].Item.Definition.Name, 12));
                    row.Add(PrototypeStyle.Text($"{fee} 金币", 13, PrototypeStyle.Accent));
                    row.RegisterCallback<PointerEnterEvent>(_ => ShowProduct());
                    row.RegisterCallback<PointerLeaveEvent>(_ => HideTooltip());
                    row.RegisterCallback<FocusInEvent>(_ => ShowProduct());
                    row.RegisterCallback<FocusOutEvent>(_ => HideTooltip());
                    recipes.Add(row);

                    void ShowProduct()
                    {
                        HideTooltip();
                        tooltip = new EquipmentTooltip(product, content.IconFor(product.Id));
                        tooltip.Query<VisualElement>().ForEach(element => element.pickingMode = PickingMode.Ignore);
                        tooltip.ShowAbove(root, row);
                    }
                }
                notice.text = recipes.contentContainer.childCount > 0 ? "" : shortOfGold
                    ? "已凑齐材料，金币不足。" : "暂无可合成的物品。";
                if (crafted != null) Preview(crafted, "已放入" + placed);

                string Place(string wearer, int slot) => wearer == null ? "背包" : $"{names[wearer]}的第{slot + 1}装备栏";
            }

            void Preview(EquipmentDefinition item, string caption)
            {
                preview.Clear();
                preview.EnableInClassList("toy-inset", item != null);
                if (item == null) return;
                preview.Add(Icon(item, 48));
                var text = PrototypeStyle.Text($"{item.Name} · {caption}", 14, PrototypeStyle.Accent);
                text.style.flexShrink = 1;
                preview.Add(text);
            }

            void Fuse()
            {
                if (selected == null || !stage.CounterReady || stage.FocusedCounter != ShopStage.Counter.Fusion) return;
                EquipmentInstance result;
                bool fused = adventure != null ? party.TryFuse(selected, out result, selectedIds) :
                    FuseFromStandaloneWallet(selected, selectedIds, out result);
                if (!fused)
                {
                    RefreshRecipes();
                    notice.text = "材料或金币已变化，请重新选择。";
                    return;
                }
                GameAudio.Play(SoundCue.ForgeComplete);
                stage.PlayFusion();
                TheatreAudience.Discuss(AudienceTopic.Fusion);
                celebrationUntil = Time.unscaledTimeAsDouble + CelebrationDuration;
                RefreshGold();
                RefreshRecipes(result.Definition, destination);
            }
        }

        private EquipmentIcon Icon(EquipmentDefinition item, int size)
        {
            var icon = new EquipmentIcon(item, content.IconFor(item.Id));
            icon.style.height = icon.style.width = size;
            icon.style.flexGrow = icon.style.flexShrink = 0;
            icon.style.marginRight = 8;
            return icon;
        }

        private bool FuseFromStandaloneWallet(string id, string[] expectedIds, out EquipmentInstance result)
        {
            if (!party.TryFuseFromWallet(id, coins, out result, out int fee, expectedIds)) return false;
            return SpendTestCoins(fee, "合成 · " + result.Definition.Name);
        }

        private void CloseFusion()
        {
            if (fusionPanel == null) return;
            HideTooltip();
            fusionPanel.RemoveFromHierarchy();
            fusionPanel = null;
        }
    }
}
