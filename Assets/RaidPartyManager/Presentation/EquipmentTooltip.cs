using RaidPartyManager.Domain;
using UnityEngine;
using UnityEngine.UIElements;
using static RaidPartyManager.Presentation.PrototypeText;

namespace RaidPartyManager.Presentation
{
    internal sealed class EquipmentTooltip : VisualElement
    {
        public const float Width = 208f;

        internal static string Kind(EquipmentDefinition item) =>
            item is SkillBookDefinition ? "技能书" : item.IsPotion ? "药水" : "装备";

        public EquipmentTooltip(EquipmentDefinition item, Texture2D texture, bool showScroll = true, bool disabled = false)
        {
            CharacterCodexProgress.RecordItem(item);
            name = "equipment-tooltip";
            style.position = Position.Absolute;
            style.width = Width;
            style.paddingTop = style.paddingBottom = 10;
            style.paddingLeft = style.paddingRight = 11;
            style.backgroundColor = (Color)new Color32(32, 34, 45, 255);
            pickingMode = PickingMode.Ignore;
            PrototypeStyle.Outline(this, PrototypeStyle.Accent, 7);

            var art = new EquipmentIcon(item, texture, showScroll, disabled) { name = "equipment-tooltip-art" };
            art.style.height = 87;
            art.style.flexGrow = 0;
            art.style.backgroundColor = PrototypeStyle.Inset;
            PrototypeStyle.Outline(art, PrototypeStyle.Edge, 4);
            Add(art);

            var title = PrototypeStyle.Text(disabled ? item.Name + " · 本场失效" : item.Name, 16, PrototypeStyle.Accent);
            title.name = "equipment-tooltip-name";
            title.pickingMode = PickingMode.Ignore;
            title.style.marginTop = 5;
            title.style.paddingBottom = 4;
            title.style.borderBottomWidth = 1;
            title.style.borderBottomColor = PrototypeStyle.Edge;
            Add(title);

            var description = PrototypeStyle.Text(EffectText(item), 13);
            description.name = "equipment-tooltip-description";
            description.pickingMode = PickingMode.Ignore;
            description.style.marginTop = 5;
            Add(description);
            if (item is SkillBookDefinition book)
            {
                var rules = PrototypeStyle.Text(SkillRules(book), 12, PrototypeStyle.Muted);
                rules.name = "skill-book-requirements";
                rules.style.marginTop = 6;
                Add(rules);
                if (book.Cost > Rules.DefaultEnergy) Add(PrototypeStyle.Text("从第2回合起，每回合开始时，若能量上限低于已学技能的最高能量消耗，当前能量和能量上限各+1，最多8点。", 12, PrototypeStyle.Accent));
            }
        }

        private static string EffectText(EquipmentDefinition item) =>
            string.IsNullOrWhiteSpace(item.Description) ? BonusText(item.Bonus) : item.Description;

        internal static string RetroDescription(EquipmentDefinition item) =>
            item is SkillBookDefinition book ? SkillRules(book) + "\n" + EffectText(book) : EffectText(item);

        internal static string SkillRules(SkillBookDefinition book)
        {
            if (book.Requirement == SkillRequirement.Unlearnable) return "合成专用";
            var requirement = book.Requirement switch
            {
                SkillRequirement.Mage => "法师", SkillRequirement.Support => "后勤",
                SkillRequirement.Archer => "射手", SkillRequirement.Melee => "近战",
                SkillRequirement.NonSupport => "后勤以外", SkillRequirement.Warrior => "战士", _ => "不限职业"
            };
            return $"{requirement} · {SkillCost(book)}";
        }

        internal static string SkillCost(SkillBookDefinition book) => book.SpendsAllEnergy
            ? $"消耗全部剩余能量（至少{book.Cost}点）" : $"消耗{book.Cost}点能量";

        public void ShowAbove(VisualElement root, VisualElement anchor)
        {
            const float margin = 6f;
            const float gap = 7f;
            float width = Mathf.Clamp(root.layout.width - 2 * margin, 0, Width);
            style.width = width;
            void Follow(GeometryChangedEvent _) => Place();
            RegisterCallback<GeometryChangedEvent>(Follow);
            anchor.RegisterCallback<GeometryChangedEvent>(Follow);
            RegisterCallback<DetachFromPanelEvent>(_ => anchor.UnregisterCallback<GeometryChangedEvent>(Follow));
            root.Add(this);
            Place();

            void Place()
            {
                var bounds = root.WorldToLocal(anchor.worldBound);
                float height = float.IsNaN(layout.height) ? 0f : layout.height;
                float top = bounds.yMin - gap - height;
                if (top < margin && bounds.yMax + gap + height <= root.layout.height - margin)
                    top = bounds.yMax + gap;
                style.left = Mathf.Clamp(bounds.center.x - width * 0.5f, margin, Mathf.Max(margin, root.layout.width - width - margin));
                style.top = Mathf.Clamp(top, margin, Mathf.Max(margin, root.layout.height - height - margin));
            }
        }
    }
}
