using System;
using System.Collections.Generic;
using System.Linq;
using RaidPartyManager.Content;
using RaidPartyManager.Domain;
using RaidPartyManager.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    internal sealed class CharacterCodexView : VisualElement
    {
        private enum Chapter { Characters, Enemies, Equipment, Skills }

        private static readonly string[] Titles = { "角色", "敌人", "装备", "技能" };
        private static readonly string[] Keys = { "characters", "enemies", "equipment", "skills" };
        private static readonly Color Ink = new Color32(47, 31, 24, 255);
        private static readonly Color Brown = new Color32(103, 65, 43, 255);
        private static readonly Color Paper = new Color32(243, 219, 175, 255);
        private static readonly Color Binding = new Color32(57, 34, 30, 255);

        private readonly List<(Chapter Chapter, string Id, string Name, CharacterCodexEntry? Character, ItemCodexEntry? Item)> leaves = new();
        private readonly MemberView[] company;
        private readonly ScrollView left, right;
        private readonly Button close, contents, previous, next;
        private readonly Label pageNumber;
        private Chapter chapter;
        private int opened = -1;
        private IVisualElementScheduledItem turnAnimation;

        public static void Open(VisualElement host, Action closed, PartyRun party = null)
        {
            var view = new CharacterCodexView(Resources.Load<CharacterCodexAsset>("CharacterCodex"), closed, party);
            host.Add(view);
            GameAudio.Play(SoundCue.UiParchmentOpen, .4f);
            view.close.Focus();
        }

        private CharacterCodexView(CharacterCodexAsset catalog, Action closed, PartyRun party)
        {
            if (catalog != null)
            {
                foreach (var entry in catalog.Entries(CharacterCodexProgress.Characters)
                    .OrderBy(entry => entry.IsEnemy).ThenBy(entry => entry.Character.RosterNumber)
                    .ThenBy(entry => entry.Region).ThenBy(entry => entry.Character.Rank).ThenBy(entry => entry.Character.Name))
                    leaves.Add((entry.IsEnemy ? Chapter.Enemies : Chapter.Characters, entry.Character.Id, entry.Character.Name, entry, null));
                foreach (var entry in catalog.Items(CharacterCodexProgress.Items)
                    .OrderBy(entry => entry.Item is SkillBookDefinition).ThenBy(entry => entry.Item.Tier).ThenBy(entry => entry.Item.Name))
                    leaves.Add((entry.Item is SkillBookDefinition ? Chapter.Skills : Chapter.Equipment, entry.Item.Id, entry.Item.Name, null, entry));
            }
            company = party?.Members.ToArray() ?? Array.Empty<MemberView>();

            name = "character-codex";
            PrototypeStyle.Fill(this);
            style.backgroundColor = (Color)new Color32(7, 9, 14, 226);
            style.alignItems = Align.Center;
            style.justifyContent = Justify.Center;

            var book = new VisualElement { name = "codex-book" };
            book.style.width = Length.Percent(94);
            book.style.maxWidth = 1140;
            book.style.height = Length.Percent(92);
            book.style.maxHeight = 840;
            book.style.backgroundColor = Binding;
            book.style.paddingLeft = book.style.paddingRight = 12;
            book.style.paddingBottom = 6;
            PrototypeStyle.Outline(book, new Color32(152, 108, 63, 255), 12);
            Add(book);

            var header = BookBar(48);
            Write(header, "讨伐图鉴", 24, PrototypeStyle.Accent, bold: true);
            AddSpacer(header);
            close = PrototypeStyle.Button("×", "close-codex", Close);
            close.tooltip = "关闭图鉴";
            close.style.minWidth = 38;
            close.style.fontSize = 20;
            header.Add(close);
            book.Add(header);

            var spread = PrototypeStyle.Row("codex-spread");
            spread.style.flexGrow = 1;
            spread.style.minHeight = 0;
            book.Add(spread);
            left = Leaf("codex-left", catalog?.Paper);
            right = Leaf("codex-right", catalog?.Paper);
            spread.Add(left);
            spread.Add(right);
            book.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                bool narrow = evt.newRect.width < 620;
                spread.style.flexDirection = narrow ? FlexDirection.Column : FlexDirection.Row;
                left.style.marginRight = narrow ? 0 : 3;
                left.style.marginBottom = narrow ? 3 : 0;
            });

            var navigation = BookBar(45);
            contents = PrototypeStyle.Button("返回目录", "codex-contents", () => ShowContents(chapter));
            navigation.Add(contents);
            AddSpacer(navigation);
            previous = PrototypeStyle.Button("上一页", "codex-prev-page", () => Turn(-1));
            navigation.Add(previous);
            pageNumber = Write(navigation, "", 13, PrototypeStyle.Accent);
            pageNumber.name = "codex-page-number";
            pageNumber.style.marginLeft = pageNumber.style.marginRight = 10;
            next = PrototypeStyle.Button("下一页", "codex-next-page", () => Turn(1));
            navigation.Add(next);
            book.Add(navigation);
            RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Escape) { evt.StopPropagation(); Close(); }
                else if (evt.keyCode == KeyCode.LeftArrow) { evt.StopPropagation(); Turn(-1); }
                else if (evt.keyCode == KeyCode.RightArrow) { evt.StopPropagation(); Turn(1); }
            });

            ShowContents(Chapter.Characters);

            void Close()
            {
                RemoveFromHierarchy();
                closed?.Invoke();
            }
        }

        private void ShowContents(Chapter selected)
        {
            chapter = selected;
            opened = -1;
            ClearSpread();
            Write(left, "总目录", 28, Ink, bold: true);
            for (int i = 0; i < Titles.Length; i++)
            {
                var section = (Chapter)i;
                int count = leaves.Count(entry => entry.Chapter == section);
                var tab = PaperButton(Titles[i] + $"　{count}", "codex-chapter-" + Keys[i], () => ShowContents(section));
                if (section == chapter) tab.style.backgroundColor = (Color)new Color32(207, 164, 110, 255);
                left.Add(tab);
            }

            Write(right, Titles[(int)chapter] + "目录", 25, Ink, bold: true);
            string region = null;
            for (int i = 0; i < leaves.Count; i++)
            {
                var entry = leaves[i];
                if (entry.Chapter != chapter) continue;
                if (chapter == Chapter.Enemies && entry.Character is { } enemy && enemy.Region != region)
                {
                    region = enemy.Region;
                    Write(right, region, 14, Brown, bold: true);
                }
                int destination = i;
                right.Add(PaperButton(entry.Name, "codex-entry-" + entry.Id, () => ShowPage(destination)));
            }
            if (right.contentContainer.childCount == 1)
            {
                var empty = Write(right, "探索时见到的条目会收录到这里。", 15, Brown);
                empty.name = "codex-empty";
            }
            contents.SetEnabled(false);
            previous.SetEnabled(false);
            next.SetEnabled(leaves.Count > 0);
            pageNumber.text = "目录";
        }

        private void Turn(int direction)
        {
            int destination = opened >= 0 ? opened + direction : leaves.FindIndex(entry => entry.Chapter == chapter);
            if (opened < 0 && direction < 0) return;
            if (opened < 0 && destination < 0 && leaves.Count > 0) destination = 0;
            if (destination >= 0 && destination < leaves.Count)
            {
                ShowPage(destination);
                AnimateTurn(direction > 0 ? right : left, direction);
            }
        }

        private void ShowPage(int index)
        {
            var entry = leaves[index];
            chapter = entry.Chapter;
            opened = index;
            ClearSpread();

            Write(left, Titles[(int)chapter], 14, Brown, bold: true);
            var title = Write(left, entry.Name, 28, Ink, bold: true);
            title.name = "codex-name";
            if (entry.Character is { } character) CharacterPage(character);
            if (entry.Item is { } item) ItemPage(item);

            contents.SetEnabled(true);
            previous.SetEnabled(index > 0);
            next.SetEnabled(index + 1 < leaves.Count);
            pageNumber.text = $"{index + 1} / {leaves.Count}";
            if (panel?.focusController.focusedElement == null) contents.Focus();
        }

        private void CharacterPage(CharacterCodexEntry entry)
        {
            var character = entry.Character;
            bool melee = character.Reach == AttackReach.Melee ||
                character.Reach == AttackReach.Unspecified && character.Profession == Profession.Warrior;
            string reach = melee ? "近战" : "远程";
            string rank = character.Rank switch { EnemyRank.Boss => "首领", EnemyRank.Elite => "精英", _ => "普通敌人" };
            string profession = AdventureFlow.ProfessionName(character.Profession);
            Write(left, entry.IsEnemy ? $"{entry.Region} · {rank} · {reach}" : $"{profession} · {character.Stage} 阶 · {reach}", 15, Brown);
            var art = Artwork(entry.Portrait ?? entry.BattleSheet, 352);
            art.name = "codex-portrait";
            if (entry.Portrait == null && entry.BattleSheet != null)
                art.sourceRect = AnimationCels.RectFor(entry.BattleSheet, 0, 16, 4);
            left.Add(art);

            var stats = character.BaseStats;
            Write(right, "基础面板", 20, Ink, bold: true);
            var tiles = PrototypeStyle.Row("codex-stats");
            tiles.style.flexWrap = Wrap.Wrap;
            tiles.style.marginBottom = 16;
            right.Add(tiles);
            Stat("生命", "health", stats.Health);
            Stat("攻击", "attack", stats.Attack);
            Stat("防御", "defense", stats.Defense);
            Stat("特防", "special-defense", stats.SpecialDefense);

            Section("codex-biography", "背景介绍", entry.Biography);
            Section("codex-trait", "固有特性", string.IsNullOrWhiteSpace(character.TraitText) ? "无固有特性" : character.TraitText);
            if (company.FirstOrDefault(member => member.Character.Id == character.Id) is { Trait: not PlayerTrait.None } live)
                Section("codex-member-trait", "当前队员特性", PlayerMarket.Describe(live.Trait));
            string actions = character.EnemyBehavior is { } behavior
                ? string.Join("、", behavior.Actions.Select(action => action.Name))
                : string.Join("、", new[] { character.BasicAttack.Name, character.Skill?.Name }.Where(text => !string.IsNullOrWhiteSpace(text)));
            Section("codex-actions", "战斗招式", actions);

            void Stat(string name, string id, int value)
            {
                var tile = new VisualElement();
                tile.style.width = 62;
                tile.style.paddingTop = 6;
                tile.style.marginRight = tile.style.marginBottom = 6;
                tile.style.alignItems = Align.Center;
                PrototypeStyle.Outline(tile, new Color32(178, 129, 79, 255), 4);
                Write(tile, name, 12, Brown);
                Write(tile, value.ToString(), 19, Ink, bold: true).name = "codex-stat-" + id;
                tiles.Add(tile);
            }
        }

        private void ItemPage(ItemCodexEntry entry)
        {
            var item = entry.Item;
            string type = item is SkillBookDefinition ? "技能书" : item.IsPotion ? "药水" : "装备";
            Write(left, item.Tier >= 0 ? $"{type} · T{item.Tier}" : type, 15, Brown);
            var art = Artwork(entry.Icon, 232);
            art.name = "codex-item-art";
            left.Add(art);
            Section("codex-item-effect", "效果", string.IsNullOrWhiteSpace(item.Description)
                ? PrototypeText.BonusText(item.Bonus) : item.Description);
            if (item is SkillBookDefinition book)
                Section("codex-skill-rules", "学习条件与费用", EquipmentTooltip.SkillRules(book));
            if (item.BossExclusive)
                Section("codex-item-source", "来源", "首领专属掉落");
        }

        private void Section(string id, string heading, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            Write(right, heading, 18, Brown, bold: true);
            var paragraph = Write(right, text, 15, Ink);
            paragraph.name = id;
            paragraph.style.marginBottom = 16;
        }

        private void ClearSpread()
        {
            turnAnimation?.Pause();
            left.contentContainer.style.translate = right.contentContainer.style.translate = new Translate(0, 0);
            left.contentContainer.style.opacity = right.contentContainer.style.opacity = 1;
            left.Clear();
            right.Clear();
            left.scrollOffset = right.scrollOffset = Vector2.zero;
        }

        private void AnimateTurn(ScrollView side, int direction)
        {
            var paper = side.contentContainer;
            double started = Time.unscaledTimeAsDouble;
            paper.style.opacity = .52f;
            paper.style.translate = new Translate(direction * 18, 0);
            turnAnimation = paper.schedule.Execute(() =>
            {
                float t = Mathf.SmoothStep(0, 1, (float)((Time.unscaledTimeAsDouble - started) / .18));
                paper.style.opacity = Mathf.Lerp(.52f, 1, t);
                paper.style.translate = new Translate(direction * (1 - t) * 18, 0);
                if (t >= 1) turnAnimation.Pause();
            }).Every(16);
        }

        private static Image Artwork(Texture2D art, int height)
        {
            var image = new Image { image = art, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            image.style.height = height;
            image.style.flexShrink = 0;
            image.style.marginTop = 8;
            return image;
        }

        private static ScrollView Leaf(string name, Texture2D paper)
        {
            var leaf = new ScrollView { name = name };
            leaf.style.flexGrow = 1;
            leaf.style.flexBasis = 0;
            leaf.style.minHeight = leaf.style.minWidth = 0;
            leaf.style.backgroundColor = Paper;
            if (paper != null)
            {
                leaf.style.backgroundImage = paper;
                leaf.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            }
            leaf.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            leaf.contentContainer.style.paddingTop = leaf.contentContainer.style.paddingBottom = 16;
            leaf.contentContainer.style.paddingLeft = leaf.contentContainer.style.paddingRight = 23;
            return leaf;
        }

        private static Button PaperButton(string title, string name, Action clicked)
        {
            var button = PrototypeStyle.Button(title, name, clicked);
            button.style.color = Ink;
            button.style.backgroundColor = (Color)new Color32(231, 196, 145, 255);
            button.style.unityTextAlign = TextAnchor.MiddleLeft;
            button.style.minHeight = 35;
            button.style.marginBottom = 5;
            button.style.paddingLeft = 12;
            PrototypeStyle.Outline(button, new Color32(153, 108, 67, 255), 4);
            return button;
        }

        private static VisualElement BookBar(int height)
        {
            var bar = PrototypeStyle.Row();
            bar.style.height = height;
            bar.style.flexShrink = 0;
            bar.style.alignItems = Align.Center;
            bar.style.paddingLeft = bar.style.paddingRight = 8;
            return bar;
        }

        private static void AddSpacer(VisualElement row)
        {
            var spacer = new VisualElement();
            spacer.style.flexGrow = 1;
            row.Add(spacer);
        }

        private static Label Write(VisualElement parent, string text, int size, Color color, bool bold = false)
        {
            var label = PrototypeStyle.Text(text, size, color);
            label.style.marginBottom = 7;
            if (bold) label.style.unityFontStyleAndWeight = FontStyle.Bold;
            parent.Add(label);
            return label;
        }
    }
}
