using System.Collections.Generic;
using System.Linq;
using RaidPartyManager.Domain;
using UnityEngine;
using UnityEngine.UIElements;
using FusionRecipe = RaidPartyManager.Run.PartyRun.FusionRecipe;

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
            title.name = "shop-fusion-title";
            title.AddToClassList("company-heading");
            title.style.flexGrow = 1;
            header.Add(title);
            header.Add(PrototypeStyle.Button("关闭", "shop-close-fusion", CloseCounter));
            fusionPanel.Add(header);

            var recipes = new ScrollView { name = "shop-fusion-recipes" };
            recipes.style.flexGrow = 1;
            recipes.style.flexBasis = 0;
            recipes.style.minHeight = 0;
            recipes.style.marginTop = 8;
            fusionPanel.Add(recipes);
            var preview = new ScrollView { name = "shop-fusion-preview" };
            preview.style.maxHeight = Length.Percent(35);
            preview.style.marginTop = 6;
            fusionPanel.Add(preview);
            var notice = PrototypeStyle.Text("", 13, PrototypeStyle.Muted);
            notice.name = "shop-fusion-status";
            fusionPanel.Add(notice);
            var confirm = PrototypeStyle.Button("确认合成", "shop-confirm-fusion", null, true);
            var selected = new List<FusionRecipe>();
            var rows = new Dictionary<FusionRecipe, Button>();
            var names = party.Members.ToDictionary(member => member.Id, member => member.Character.Name);
            confirm.clicked += Fuse;
            fusionPanel.Add(confirm);
            root.Add(fusionPanel);
            RefreshRecipes();

            string Place(string wearer, int slot) => wearer == null ? "背包" : $"{names[wearer]}的第{slot + 1}装备栏";

            string Destination(FusionRecipe recipe)
            {
                var worn = recipe.Pair.FirstOrDefault(m => m.WearerId != null);
                return worn.WearerId == null || recipe.Pair[0].Item.Definition is SkillBookDefinition
                    ? "共享背包" : Place(worn.WearerId, worn.Slot);
            }

            string Materials(FusionRecipe recipe)
            {
                var first = recipe.Pair[0];
                var second = recipe.Pair[1];
                if (first.WearerId == null && second.WearerId == null &&
                    first.Item.Definition.Id == second.Item.Definition.Id)
                    return $"{first.Item.Definition.Name}×2";
                return string.Join("＋", recipe.Pair.Select(m => m.WearerId == null ? m.Item.Definition.Name :
                    $"{m.Item.Definition.Name}（{Place(m.WearerId, m.Slot)}）"));
            }

            void RefreshRecipes()
            {
                selected.Clear();
                rows.Clear();
                recipes.Clear();
                UpdateSelection();
                bool shortOfGold = false;
                foreach (var recipe in party.FusionRecipes())
                {
                    var item = recipe.Pair[0].Item.Definition;
                    var other = recipe.Pair[1].Item.Definition;
                    int fee = recipe.Fee;
                    if (Gold < fee) { shortOfGold = true; continue; }
                    var product = recipe.Product;
                    var row = PrototypeStyle.Button("", "fuse-item-" + item.Id, () =>
                    {
                        if (!selected.Remove(recipe))
                        {
                            selected.RemoveAll(recipe.ConflictsWith);
                            selected.Add(recipe);
                        }
                        UpdateSelection();
                    });
                    rows.Add(recipe, row);
                    var catalyst = item.Id == other.Id ? "" : "＋" + other.Name;
                    string effect = EquipmentTooltip.RetroDescription(product);
                    string detail = effect + "\n消耗 " + Materials(recipe) + "\n放入" + Destination(recipe);
                    if (other.Effect == EquipmentEffect.SilkSac) detail += "\n血丝囊每批限选一项";
                    RetroCommands.Describe(row, detail,
                        caption: $"{product.Name}{catalyst}  {fee}金币");
                    RetroCommands.DescribeInRetro(row, detail);
                    RetroCommands.InspectItem(row, product);
                    row.AddToClassList("toy-inset");
                    row.AddToClassList("company-offer");
                    row.style.flexDirection = FlexDirection.Row;
                    row.style.alignItems = Align.Center;
                    row.style.minHeight = 44;
                    row.Add(Icon(product, 32));
                    var label = PrototypeStyle.Text(product.Name, 14);
                    label.style.flexGrow = 1;
                    row.Add(label);
                    if (catalyst.Length > 0) row.Add(PrototypeStyle.Text(catalyst, 12));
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
            }

            void UpdateSelection()
            {
                HideTooltip();
                foreach (var entry in rows)
                {
                    bool chosen = selected.Contains(entry.Key);
                    var row = entry.Value;
                    row.EnableInClassList("fusion-selected", chosen);
                    PrototypeStyle.Outline(row, chosen ? PrototypeStyle.Accent : PrototypeStyle.Edge, 4);
                    row.EnableInClassList("toy-button", chosen);
                    row.EnableInClassList("toy-inset", !chosen);
                }

                preview.Clear();
                preview.style.display = DisplayStyle.None;
                notice.text = "";
                int count = selected.Count;
                preview.EnableInClassList("fusion-selection-preview", count > 0);
                confirm.style.display = count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                long total = selected.Sum(r => (long)r.Fee);
                title.text = count == 0 ? "合成器 · 可多选" : $"合成器 {count}件 {total}金";
                confirm.SetEnabled(count > 0 && total <= Gold);
                if (count == 0) return;
                confirm.text = $"确认合成 {count} 件 · {total} 金币";
                if (total > Gold) notice.text = $"还差 {total - Gold} 金币，请减少合成项目。";
                var details = new List<string>();
                if (notice.text.Length > 0) details.Add(notice.text);
                for (int i = count - 1; i >= 0; i--)
                {
                    var recipe = selected[i];
                    var product = recipe.Product;
                    details.Add($"{product.Name} · {recipe.Fee}金币\n{EquipmentTooltip.RetroDescription(product)}");
                    Preview(product, "放入" + Destination(recipe), Materials(recipe));
                }
                RetroCommands.DescribeInRetro(confirm, string.Join("\n", details));
            }

            void Preview(EquipmentDefinition item, string caption, string materials = null)
            {
                preview.style.display = DisplayStyle.Flex;
                var line = PrototypeStyle.Row();
                line.AddToClassList("toy-inset");
                line.style.alignItems = Align.Center;
                line.style.paddingTop = line.style.paddingBottom = 6;
                line.style.paddingLeft = line.style.paddingRight = 8;
                line.Add(Icon(item, 40));
                var body = new VisualElement();
                body.style.flexGrow = 1;
                body.style.flexBasis = 0;
                body.Add(PrototypeStyle.Text($"{item.Name} · {caption}", 14, PrototypeStyle.Accent));
                var description = PrototypeStyle.Text(EquipmentTooltip.RetroDescription(item), 13);
                description.name = "shop-fusion-effect";
                body.Add(description);
                if (materials != null) body.Add(PrototypeStyle.Text("消耗 " + materials, 12, PrototypeStyle.Muted));
                line.Add(body);
                preview.Add(line);
                preview.scrollOffset = Vector2.zero;
            }

            void Fuse()
            {
                if (selected.Count == 0 || !stage.CounterReady || stage.FocusedCounter != ShopStage.Counter.Fusion) return;
                bool fused = adventure != null ? party.TryFuseBatch(selected, out var results) :
                    party.TryFuseBatchFromWallet(selected, coins, out results, out int fee) &&
                    SpendTestCoins(fee, "合成 · " + string.Join("、", results.Select(i => i.Definition.Name)));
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
                var destinations = selected.Select(Destination).ToArray();
                RefreshRecipes();
                title.text = $"合成器 · 已合成{results.Length}件";
                for (int i = 0; i < results.Length; i++)
                    Preview(results[i].Definition, "已放入" + destinations[i]);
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

        private void CloseFusion()
        {
            if (fusionPanel == null) return;
            HideTooltip();
            fusionPanel.RemoveFromHierarchy();
            fusionPanel = null;
        }
    }
}
