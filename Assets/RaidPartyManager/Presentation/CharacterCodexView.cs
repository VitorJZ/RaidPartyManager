using System;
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
    /// <summary>
    /// The company's hunting ledger: an oxblood-leather tome lit by a candle, its two parchment leaves turning
    /// from the contents to a dossier of every character, beast, piece of kit and war-skill the company has met.
    /// </summary>
    internal sealed class CharacterCodexView : VisualElement
    {
        private enum Chapter { Characters, Enemies, Equipment, Skills }

        private static readonly string[] Titles = { "角色", "敌人", "装备", "技能" };
        private static readonly string[] Keys = { "characters", "enemies", "equipment", "skills" };
        private static readonly string[] Icons = { "IconCharacters", "IconEnemies", "IconEquipment", "IconSkills" };
        private static readonly string[] Numerals = { "一", "二", "三", "四" };
        private static readonly string[] Blurbs =
        {
            "并肩同行的讨伐者", "盘踞各域的凶兽", "战利品与随身行装", "可修习的战技秘卷"
        };

        // Ink on parchment.
        private static readonly Color Ink = new Color32(47, 31, 24, 255);
        private static readonly Color InkSoft = new Color32(47, 31, 24, 235);
        private static readonly Color Brown = new Color32(103, 65, 43, 255);
        private static readonly Color BrownSoft = new Color32(103, 65, 43, 235);
        private static readonly Color BrownFaint = new Color32(103, 65, 43, 190);
        private static readonly Color Rule = new Color32(103, 65, 43, 42);
        private static readonly Color Wash = new Color32(103, 65, 43, 20);
        private static readonly Color Cinnabar = new Color32(146, 26, 32, 255);
        private static readonly Color Parchment = new Color32(236, 214, 174, 255);
        // Gilt lettering on the leather binding.
        private static readonly Color Gilt = new Color32(233, 203, 146, 255);
        private static readonly Color Leather = new Color32(43, 24, 18, 255);

        // Where the painted pages of CodexBook.png sit, as fractions of the book (measured on the 1448x1086 art).
        private const float BookAspect = 1448f / 1086f;
        private const float PageLeft = .088f, PageRight = .088f, PageTop = .146f, PageBottom = .132f;
        private const float Gutter = .024f;
        private const float FrameSliceFraction = .125f;

        private readonly List<(Chapter Chapter, string Id, string Name, CharacterCodexEntry? Character, ItemCodexEntry? Item)> leaves = new();
        private readonly List<(Button Card, VisualElement Frame)> cards = new();
        private readonly List<int> visibleIndices = new();
        private readonly Dictionary<string, int> numbers;
        private readonly MemberView[] company;
        private readonly ScrollView left, right;
        private readonly Button close, contents, previous, next;
        private readonly Label pageNumber;
        private readonly VisualElement bookWrap, book, spread, footer, gutter;
        private readonly VisualElement titleArt, titleShadow, titleFlourishLeft, titleFlourishRight;
        private readonly VisualElement scrollTrack, scrollThumb;
        private VisualElement turnShade;
        private Color ribbonColor = new Color32(184, 67, 60, 255);
        private readonly int[] totals = new int[4];
        private readonly int grandTotal;
        private readonly Texture2D paper;
        private readonly Texture2D titleTexture;
        private readonly Texture2D ribbonTexture;
        private readonly Texture2D bookCover;
        private readonly float frameSourceWidth;
        private readonly bool hasBookArt;
        private Chapter chapter;
        private int opened = -1;
        private string search = "";
        private bool narrow;
        private IVisualElementScheduledItem turnAnimation;
        private Font serifSource;
        private FontAsset serif;

        public static void Open(VisualElement host, Action closed, PartyRun party = null)
        {
            var view = new CharacterCodexView(Resources.Load<CharacterCodexAsset>("CharacterCodex"), closed, party);
            host.Add(view);
            GameAudio.Play(SoundCue.UiParchmentOpen, .4f);
            var tab = view.Q<Button>("codex-chapter-" + Keys[(int)view.chapter]);
            if (tab != null) tab.Focus();
            else
            {
                view.focusable = true;
                view.Focus();
            }
        }

        private CharacterCodexView(CharacterCodexAsset catalog, Action closed, PartyRun party)
        {
            paper = catalog?.Paper;
            titleTexture = Resources.Load<Texture2D>("Codex/CodexTitle");
            ribbonTexture = Resources.Load<Texture2D>("Codex/CodexBookmark");
            frameSourceWidth = Art("CodexFrame")?.width ?? 900;
            bool retro = RetroMode.Enabled;
            numbers = catalog != null ? new Dictionary<string, int>(catalog.StableNumbers(retro)) : new Dictionary<string, int>();
            if (catalog != null)
            {
                foreach (var entry in catalog.Entries(CharacterCodexProgress.Characters, retro)
                    .OrderBy(entry => entry.IsEnemy).ThenBy(entry => entry.Character.RosterNumber)
                    .ThenBy(entry => entry.Region).ThenBy(entry => entry.Character.Rank).ThenBy(entry => entry.Character.Name))
                    leaves.Add((entry.IsEnemy ? Chapter.Enemies : Chapter.Characters, entry.Character.Id, entry.Character.Name, entry, null));
                foreach (var entry in catalog.Items(CharacterCodexProgress.Items, retro)
                    .OrderBy(entry => entry.Item is SkillBookDefinition).ThenBy(entry => entry.Item.Tier).ThenBy(entry => entry.Item.Name))
                    leaves.Add((entry.Item is SkillBookDefinition ? Chapter.Skills : Chapter.Equipment, entry.Item.Id, entry.Item.Name, null, entry));
                totals[(int)Chapter.Characters] = catalog.TotalCharacters;
                totals[(int)Chapter.Enemies] = catalog.TotalEnemies;
                totals[(int)Chapter.Equipment] = catalog.TotalEquipment + (retro ? RetroBalance.Additions.Count : 0);
                totals[(int)Chapter.Skills] = catalog.TotalSkills;
                grandTotal = totals.Sum();
            }
            company = party?.Members.ToArray() ?? Array.Empty<MemberView>();
            MakeSerif();

            name = "character-codex";
            PrototypeStyle.Fill(this);
            pickingMode = PickingMode.Position;
            style.backgroundColor = new Color(.03f, .035f, .05f, 0);
            style.alignItems = Align.Center;
            style.justifyContent = Justify.Center;
            Animate(this, 260, "background-color");
            schedule.Execute(() => style.backgroundColor = new Color(.03f, .035f, .05f, .86f)).StartingIn(16);

            // A candle-lit stage behind the tome.
            var glow = new VisualElement { name = "codex-glow", pickingMode = PickingMode.Ignore };
            PrototypeStyle.Fill(glow);
            glow.style.backgroundImage = SettlementArt.Spotlight();
            glow.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            glow.style.unityBackgroundImageTintColor = new Color(1f, .72f, .42f, .30f);
            Add(glow);
            Add(Vignette());

            bookWrap = new VisualElement { name = "codex-book-wrap" };
            bookWrap.style.position = Position.Relative;
            Add(bookWrap);

            var dropShadow = new VisualElement { pickingMode = PickingMode.Ignore };
            PrototypeStyle.Fill(dropShadow);
            dropShadow.style.top = dropShadow.style.left = dropShadow.style.right = dropShadow.style.bottom = Length.Percent(0);
            dropShadow.style.translate = new Translate(0, 18);
            dropShadow.style.backgroundColor = new Color(0, 0, 0, .34f);
            dropShadow.style.borderTopLeftRadius = dropShadow.style.borderTopRightRadius =
                dropShadow.style.borderBottomLeftRadius = dropShadow.style.borderBottomRightRadius = 20;
            bookWrap.Add(dropShadow);
            var deepShadow = new VisualElement { pickingMode = PickingMode.Ignore };
            PrototypeStyle.Fill(deepShadow);
            deepShadow.style.translate = new Translate(0, 30);
            deepShadow.style.opacity = .5f;
            deepShadow.style.backgroundColor = new Color(0, 0, 0, .5f);
            deepShadow.style.borderTopLeftRadius = deepShadow.style.borderTopRightRadius =
                deepShadow.style.borderBottomLeftRadius = deepShadow.style.borderBottomRightRadius = 26;
            bookWrap.Add(deepShadow);

            book = new VisualElement { name = "codex-book" };
            PrototypeStyle.Fill(book);
            book.style.overflow = Overflow.Visible;
            var cover = Art("CodexBook");
            bookCover = cover;
            hasBookArt = cover != null;
            if (hasBookArt)
            {
                ChildrenInterface.Paint(book, cover);
                book.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                book.style.borderTopLeftRadius = book.style.borderTopRightRadius =
                    book.style.borderBottomLeftRadius = book.style.borderBottomRightRadius = 8;
            }
            else
            {
                book.style.backgroundColor = Leather;
                ChildrenInterface.Paint(book, paper);
                book.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                PrototypeStyle.Outline(book, new Color32(152, 108, 63, 255), 12);
            }
            bookWrap.Add(book);

            titleArt = TitlePlate(titleTexture, out titleShadow);
            titleFlourishLeft = Flourish(120, new Color(Gilt.r, Gilt.g, Gilt.b, .62f));
            titleFlourishRight = Flourish(120, new Color(Gilt.r, Gilt.g, Gilt.b, .62f));

            spread = PrototypeStyle.Row("codex-spread");
            spread.style.position = Position.Absolute;
            spread.style.alignItems = Align.Stretch;
            book.Add(spread);
            left = Leaf("codex-left", catalog?.Paper);
            gutter = new VisualElement { name = "codex-gutter", pickingMode = PickingMode.Ignore };
            right = Leaf("codex-right", catalog?.Paper);
            spread.Add(left);
            spread.Add(gutter);
            spread.Add(right);

            // A worn gilt scroll bar lies in the right page's outer margin while the list runs long.
            scrollTrack = new VisualElement { name = "codex-scroll-track", pickingMode = PickingMode.Position };
            scrollTrack.style.position = Position.Absolute;
            scrollTrack.style.width = 12;
            scrollTrack.style.display = DisplayStyle.None;
            var groove = new VisualElement { pickingMode = PickingMode.Ignore };
            groove.style.position = Position.Absolute;
            groove.style.top = groove.style.bottom = 0;
            groove.style.left = Length.Percent(50);
            groove.style.translate = new Translate(Length.Percent(-50), 0);
            groove.style.width = 4;
            groove.style.backgroundColor = new Color(103 / 255f, 65 / 255f, 43 / 255f, .28f);
            groove.style.borderTopLeftRadius = groove.style.borderBottomLeftRadius =
                groove.style.borderTopRightRadius = groove.style.borderBottomRightRadius = 2;
            scrollTrack.Add(groove);
            scrollThumb = new VisualElement { name = "codex-scroll-thumb", pickingMode = PickingMode.Ignore };
            scrollThumb.style.position = Position.Absolute;
            scrollThumb.style.left = Length.Percent(50);
            scrollThumb.style.translate = new Translate(Length.Percent(-50), 0);
            scrollThumb.style.width = 7;
            scrollThumb.style.backgroundColor = new Color(0.72f, 0.55f, 0.29f, .9f);
            scrollThumb.style.borderTopWidth = scrollThumb.style.borderRightWidth =
                scrollThumb.style.borderBottomWidth = scrollThumb.style.borderLeftWidth = 1;
            scrollThumb.style.borderTopColor = scrollThumb.style.borderRightColor =
                scrollThumb.style.borderBottomColor = scrollThumb.style.borderLeftColor = new Color(0.28f, 0.17f, 0.08f, .8f);
            scrollThumb.style.borderTopLeftRadius = scrollThumb.style.borderBottomLeftRadius =
                scrollThumb.style.borderTopRightRadius = scrollThumb.style.borderBottomRightRadius = 3;
            scrollTrack.Add(scrollThumb);
            book.Add(scrollTrack);
            scrollTrack.RegisterCallback<PointerDownEvent>(evt =>
            {
                scrollTrack.CapturePointer(evt.pointerId);
                DragScroll(evt.localPosition.y);
                evt.StopPropagation();
            });
            scrollTrack.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (scrollTrack.HasPointerCapture(evt.pointerId)) DragScroll(evt.localPosition.y);
            });
            scrollTrack.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (scrollTrack.HasPointerCapture(evt.pointerId)) scrollTrack.ReleasePointer(evt.pointerId);
            });
            right.verticalScroller.valueChanged += _ => UpdateScrollHint();
            right.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                LayoutCards();
                UpdateScrollHint();
            });
            right.contentContainer.RegisterCallback<GeometryChangedEvent>(_ => UpdateScrollHint());

            footer = new VisualElement { name = "codex-footer", pickingMode = PickingMode.Ignore };
            footer.style.position = Position.Absolute;
            footer.style.justifyContent = Justify.Center;
            footer.style.alignItems = Align.Center;
            book.Add(footer);
            pageNumber = PrototypeStyle.Text("", 12, Gilt);
            pageNumber.name = "codex-page-number";
            pageNumber.style.letterSpacing = 2;
            pageNumber.style.textShadow = new TextShadow { color = new Color(0, 0, 0, .7f), offset = new Vector2(0, 1), blurRadius = 2 };
            footer.Add(pageNumber);
            book.Add(titleShadow);
            book.Add(titleArt);
            book.Add(titleFlourishLeft);
            book.Add(titleFlourishRight);
            contents = SideBookmark("返回目录", "codex-contents", () => ShowContents(chapter), true);
            previous = SideBookmark("上一页", "codex-prev-page", () => Turn(-1), true);
            close = SideBookmark("收起", "close-codex", Close, false);
            next = SideBookmark("下一页", "codex-next-page", () => Turn(1), false);
            book.Add(contents);
            book.Add(previous);
            book.Add(close);
            book.Add(next);

            RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Escape) { evt.StopPropagation(); Close(); }
                else if (evt.target is VisualElement target &&
                    (target is TextField || target.GetFirstAncestorOfType<TextField>() != null)) return;
                else if (evt.keyCode == KeyCode.LeftArrow) { evt.StopPropagation(); Turn(-1); }
                else if (evt.keyCode == KeyCode.RightArrow) { evt.StopPropagation(); Turn(1); }
            });
            RegisterCallback<GeometryChangedEvent>(_ => Fit());
            RegisterCallback<DetachFromPanelEvent>(evt =>
            {
                if (evt.target != this) return;
                if (serif != null) UnityEngine.Object.Destroy(serif);
                if (serifSource != null) UnityEngine.Object.Destroy(serifSource);
            });

            ShowContents(Chapter.Characters);

            // The tome is laid on the table: a short settle from below once its size is known.
            book.style.opacity = 0;
            book.style.scale = new Scale(new Vector2(.975f, .975f));
            book.style.translate = new Translate(0, 16);
            bookWrap.schedule.Execute(() =>
            {
                Animate(book, 320, "opacity", "scale", "translate");
                book.style.opacity = 1;
                book.style.scale = new Scale(Vector2.one);
                book.style.translate = new Translate(0, 0);
            }).StartingIn(30);

            void Close()
            {
                RemoveFromHierarchy();
                closed?.Invoke();
            }
        }

        private void Fit()
        {
            if (float.IsNaN(layout.width) || layout.width <= 0) return;
            float availableWidth = layout.width * .95f, availableHeight = layout.height * .93f;
            float width = Mathf.Min(availableWidth, availableHeight * BookAspect, 1180f, layout.width - 180f);
            narrow = width < 720;
            float height;
            if (narrow)
            {
                // Leave room for the side tabs even when the leaves stack vertically.
                width = Mathf.Min(availableWidth, layout.width - 60f, availableHeight * .75f, 640f);
                height = Mathf.Min(availableHeight, width * 1.7f);
            }
            else
                height = width / BookAspect;
            bookWrap.style.width = width;
            bookWrap.style.height = height;

            // The title is stamped in gilt on the top leather band, framed by flourishes.
            float titleHeight = Mathf.Clamp(height * .068f, 34, 58);
            float titleWidth = width * .34f;
            if (titleTexture != null)
            {
                float aspect = titleTexture.width / (float)titleTexture.height;
                titleWidth = titleHeight * aspect;
                if (titleWidth > width * .42f)
                {
                    titleWidth = width * .42f;
                    titleHeight = titleWidth / aspect;
                }
            }
            float titleTop = height * PageTop * .5f - titleHeight / 2;
            foreach (var art in new[] { titleArt, titleShadow })
            {
                art.style.width = titleWidth;
                art.style.height = titleHeight;
                art.style.left = (width - titleWidth) / 2;
                art.style.top = titleTop;
            }
            titleShadow.style.translate = new Translate(0, Mathf.Max(1.5f, height * .0026f));
            float flankWidth = Mathf.Clamp(width * .11f, 60, 130);
            float flankHeight = flankWidth * 60f / 600f;
            float flankGap = Mathf.Max(10, width * .018f);
            foreach (var (flank, side) in new[] { (titleFlourishLeft, -1f), (titleFlourishRight, 1f) })
            {
                flank.style.position = Position.Absolute;
                flank.style.marginTop = flank.style.marginBottom = 0;
                flank.style.width = flankWidth;
                flank.style.height = flankHeight;
                flank.style.top = titleTop + titleHeight / 2 - flankHeight / 2;
                flank.style.left = width / 2 + side * (titleWidth / 2 + flankGap) - (side < 0 ? flankWidth : 0);
            }

            spread.style.left = width * PageLeft;
            spread.style.right = width * PageRight;
            spread.style.top = height * PageTop;
            spread.style.bottom = height * PageBottom;
            gutter.style.width = narrow ? 0 : width * Gutter;
            spread.style.flexDirection = narrow ? FlexDirection.Column : FlexDirection.Row;
            left.style.marginBottom = narrow ? Mathf.Max(2, height * .008f) : 0;
            float clearance = Mathf.Clamp(height * .024f, 16, 30);
            foreach (var page in new[] { left, right })
            {
                page.contentContainer.style.paddingTop = clearance;
            }

            float foot = Mathf.Clamp(height * .058f, 30, 48);
            footer.style.left = width * .09f;
            footer.style.right = width * .09f;
            footer.style.bottom = height * .062f;
            footer.style.height = foot;
            pageNumber.style.fontSize = Mathf.Round(Mathf.Clamp(height * .02f, 13, 16));
            pageNumber.text = opened >= 0
                ? (narrow ? $"{opened + 1} / {leaves.Count}" : $"第 {opened + 1} 页 · 共 {leaves.Count} 页")
                : "目录";

            float tabHeight = narrow ? 30f : Mathf.Clamp(height * .055f, 32f, 38f);
            float tabLength = narrow ? 76f : Mathf.Clamp(tabHeight * 3.7f, 120f, 140f);
            float exposed = narrow ? Mathf.Min(26f, (layout.width - width) / 2 - 4f) : tabLength - 30f;
            FitBookmark(contents, true, tabLength, tabHeight, exposed, height * .47f);
            FitBookmark(previous, true, tabLength, tabHeight, exposed, height * .77f);
            FitBookmark(close, false, tabLength, tabHeight, exposed, height * .16f);
            FitBookmark(next, false, tabLength, tabHeight, exposed, height * .77f);

            if (narrow)
            {
                book.style.backgroundImage = StyleKeyword.None;
                book.style.backgroundColor = Leather;
                book.style.borderTopWidth = book.style.borderRightWidth =
                    book.style.borderBottomWidth = book.style.borderLeftWidth = 1;
                book.style.borderTopColor = book.style.borderRightColor =
                    book.style.borderBottomColor = book.style.borderLeftColor = new Color(Gilt.r, Gilt.g, Gilt.b, .35f);
                book.style.borderTopLeftRadius = book.style.borderTopRightRadius =
                    book.style.borderBottomLeftRadius = book.style.borderBottomRightRadius = 10;
            }
            else if (hasBookArt)
            {
                ChildrenInterface.Paint(book, bookCover);
                book.style.backgroundColor = Color.clear;
                book.style.borderTopWidth = book.style.borderRightWidth =
                    book.style.borderBottomWidth = book.style.borderLeftWidth = 0;
                book.style.borderTopLeftRadius = book.style.borderTopRightRadius =
                    book.style.borderBottomLeftRadius = book.style.borderBottomRightRadius = 8;
            }
            else
            {
                book.style.backgroundColor = Leather;
                ChildrenInterface.Paint(book, paper);
                book.style.borderTopLeftRadius = book.style.borderTopRightRadius =
                    book.style.borderBottomLeftRadius = book.style.borderBottomRightRadius = 12;
            }

            // Flat parchment leaves only when the painted book cannot show its pages (narrow fallback).
            ApplyLeafBackground(left);
            ApplyLeafBackground(right);
            right.schedule.Execute(() =>
            {
                LayoutCards();
                UpdateScrollHint();
            }).StartingIn(1);
        }

        private void ApplyLeafBackground(ScrollView leaf)
        {
            bool painted = !narrow && hasBookArt;
            if (painted) leaf.style.backgroundImage = StyleKeyword.None;
            else ChildrenInterface.Paint(leaf, paper);
            if (painted)
            {
                leaf.style.backgroundColor = Color.clear;
                leaf.style.borderTopLeftRadius = leaf.style.borderTopRightRadius =
                    leaf.style.borderBottomLeftRadius = leaf.style.borderBottomRightRadius = 0;
            }
            else
            {
                leaf.style.backgroundColor = Parchment;
                leaf.style.borderTopLeftRadius = leaf.style.borderTopRightRadius =
                    leaf.style.borderBottomLeftRadius = leaf.style.borderBottomRightRadius = 6;
                leaf.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            }
        }

        private void ShowContents(Chapter selected)
        {
            if (selected != chapter) search = "";
            chapter = selected;
            opened = -1;
            ClearSpread();

            var heading = Write(left, "总目录", 25, Ink, bold: true, serif: true);
            heading.style.alignSelf = Align.Center;
            heading.style.letterSpacing = 6;
            heading.style.marginBottom = 2;
            var stroke = Flourish(130);
            stroke.style.alignSelf = Align.Center;
            left.Add(stroke);
            int found = leaves.Count;
            string tally = grandTotal > 0 ? $"已收录 {found} · 共 {grandTotal} 条记载" : $"已收录 {found} 条记载";
            var sub = Write(left, tally, 14, Brown);
            sub.style.alignSelf = Align.Center;
            sub.style.letterSpacing = 1;
            sub.style.marginTop = 4;
            sub.style.marginBottom = 18;

            for (int i = 0; i < Titles.Length; i++)
                left.Add(ChapterTab((Chapter)i));

            var tail = Flourish(96);
            tail.style.alignSelf = Align.Center;
            tail.style.marginTop = 8;
            left.Add(tail);
            var credo = Write(left, "讨伐队书记官 谨录", 12, BrownFaint);
            credo.style.alignSelf = Align.Center;
            credo.style.letterSpacing = 3;
            credo.style.marginTop = -2;
            var hint = Write(left, "探索途中遇见的人与物，会自行添入此册。", 13, BrownSoft);
            hint.style.marginTop = 6;
            hint.style.alignSelf = Align.Center;
            hint.style.letterSpacing = 1;

            var title = Write(right, Titles[(int)chapter], 22, Ink, bold: true, serif: true);
            title.style.letterSpacing = 4;
            var blurb = Write(right, Blurbs[(int)chapter], 14, BrownSoft);
            blurb.style.letterSpacing = 1;
            blurb.style.marginTop = -2;
            right.Add(Divider());

            var searchRow = PrototypeStyle.Row("codex-search-row");
            searchRow.style.alignItems = Align.Center;
            searchRow.style.marginTop = 4;
            searchRow.style.marginBottom = 10;
            right.Add(searchRow);
            searchRow.Add(new VisualElement { name = "company-ledger", pickingMode = PickingMode.Ignore });
            var searchLabel = Write(searchRow, "检索", 13, Brown, serif: true);
            searchLabel.style.marginBottom = 0;
            searchLabel.style.marginRight = 8;
            var searchField = new TextField { name = "codex-search", value = search };
            searchField.AddToClassList("toy-paper");
            searchField.style.flexGrow = 1;
            searchField.style.minWidth = 0;
            searchField.style.height = 28;
            searchField.style.color = Ink;
            searchField.style.fontSize = 14;
            searchField.style.backgroundColor = new Color(Brown.r, Brown.g, Brown.b, .08f);
            searchField.style.borderBottomWidth = 1;
            searchField.style.borderBottomColor = new Color(Brown.r, Brown.g, Brown.b, .4f);
            var input = searchField.Q("unity-text-input");
            if (input != null)
            {
                input.style.backgroundColor = Color.clear;
                input.style.color = Ink;
                input.style.fontSize = 14;
            }
            searchRow.Add(searchField);

            var results = new VisualElement { name = "codex-results" };
            right.Add(results);
            searchField.RegisterValueChangedCallback(evt =>
            {
                search = evt.newValue ?? "";
                ShowResults(results);
            });
            ShowResults(results);

            SetNavEnabled(contents, false);
            SetNavEnabled(previous, false);
            pageNumber.text = "目录";
            if (panel != null) left.Q<Button>("codex-chapter-" + Keys[(int)chapter])?.Focus();
        }

        private void ShowResults(VisualElement results)
        {
            results.Clear();
            cards.Clear();
            visibleIndices.Clear();
            string term = search.Trim();
            string region = null;
            VisualElement grid = null;
            for (int i = 0; i < leaves.Count; i++)
            {
                var entry = leaves[i];
                if (entry.Chapter != chapter || term.Length > 0 &&
                    entry.Name.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0 &&
                    (entry.Character is not { } character || character.Region == null ||
                        character.Region.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0)) continue;
                if (grid == null)
                {
                    grid = new VisualElement { name = "codex-cards" };
                    grid.style.flexDirection = FlexDirection.Row;
                    grid.style.flexWrap = Wrap.Wrap;
                    grid.style.alignItems = Align.FlexStart;
                    grid.style.marginTop = 4;
                    results.Add(grid);
                }
                if (chapter == Chapter.Enemies && entry.Character is { } enemy && enemy.Region != region)
                {
                    region = enemy.Region;
                    if (!string.IsNullOrEmpty(region)) grid.Add(RegionHeading(region));
                }
                visibleIndices.Add(i);
                grid.Add(EntryCard(i, entry));
            }
            if (visibleIndices.Count == 0)
                EmptyChapter(results, chapter, term.Length > 0);
            SetNavEnabled(next, visibleIndices.Count > 0);
            right.scrollOffset = Vector2.zero;
            right.schedule.Execute(() =>
            {
                LayoutCards();
                UpdateScrollHint();
            }).StartingIn(16);
        }

        private void Turn(int direction)
        {
            int destination = opened >= 0 ? opened + direction :
                direction > 0 && visibleIndices.Count > 0 ? visibleIndices[0] : -1;
            if (destination >= 0 && destination < leaves.Count)
            {
                ShowPage(destination);
                AnimateTurn(direction > 0 ? right : left, direction);
            }
        }

        private void ShowPage(int index)
        {
            var entry = leaves[index];
            if (entry.Chapter != chapter) search = "";
            chapter = entry.Chapter;
            opened = index;
            ClearSpread();

            var kicker = Write(left, $"第{Numerals[(int)chapter]}章 · {Titles[(int)chapter]}", 12, Brown);
            kicker.style.letterSpacing = 4;
            var title = Write(left, entry.Name, 30, Ink, bold: true, serif: true);
            title.name = "codex-name";
            if (entry.Character is {} figure) title.userData = figure.Character.Id;
            title.style.letterSpacing = 2;
            title.style.marginTop = 2;
            var stroke = Flourish(120);
            left.Add(stroke);
            if (entry.Character is { } character) CharacterPage(character);
            if (entry.Item is { } item) ItemPage(item);

            SetNavEnabled(contents, true);
            SetNavEnabled(previous, index > 0);
            SetNavEnabled(next, index + 1 < leaves.Count);
            pageNumber.text = narrow ? $"{index + 1} / {leaves.Count}" : $"第 {index + 1} 页 · 共 {leaves.Count} 页";
            if (panel?.focusController.focusedElement == null) contents.Focus();
            right.schedule.Execute(UpdateScrollHint).StartingIn(16);
        }

        private void CharacterPage(CharacterCodexEntry entry)
        {
            var character = entry.Character;
            bool melee = character.Reach == AttackReach.Melee ||
                character.Reach == AttackReach.Unspecified && character.Profession == Profession.Warrior;
            string reach = melee ? "近战" : "远程";
            string rank = character.Rank switch { EnemyRank.Boss => "首领", EnemyRank.Elite => "精英", _ => "普通敌人" };
            string profession = AdventureFlow.ProfessionName(character.Profession);
            var detail = Write(left, entry.IsEnemy ? $"{entry.Region} · {rank} · {reach}" : $"{profession} · {character.Stage} 阶 · {reach}",
                13, Brown);
            detail.style.letterSpacing = 1;

            var art = Artwork(entry.Portrait ?? entry.BattleSheet, 292);
            art.name = "codex-portrait";
            if (entry.Portrait == null && entry.BattleSheet != null)
                art.sourceRect = AnimationCels.RectFor(entry.BattleSheet, 0, 16, 4);
            left.Add(Framed(art, 260, 300));

            var stats = character.BaseStats;
            Write(right, "基础面板", 16, Brown, bold: true, serif: true).style.letterSpacing = 3;
            var tiles = PrototypeStyle.Row("codex-stats");
            tiles.style.marginBottom = 12;
            right.Add(tiles);
            Stat("生命", "health", stats.Health);
            Stat("攻击", "attack", stats.Attack);
            Stat("防御", "defense", stats.Defense);
            Stat("特防", "special-defense", stats.SpecialDefense);
            if (tiles.childCount > 0) tiles[tiles.childCount - 1].style.marginRight = 0;

            Section("codex-biography", "背景介绍", entry.Biography);
            Section("codex-trait", entry.IsEnemy ? "战斗机制" : "被动",
                string.IsNullOrWhiteSpace(character.TraitText) ? "无" : character.TraitText);
            if (company.FirstOrDefault(member => member.Character.Id == character.Id) is { Trait: not PlayerTrait.None } live)
                Section("codex-member-trait", "当前队员特性", live.TraitDescription);
            string actions = character.EnemyBehavior is { } behavior
                ? string.Join("、", behavior.Actions.Select(action => action.Name))
                : string.Join("、", new[] { character.BasicAttack.Name, character.Skill?.Name }.Where(text => !string.IsNullOrWhiteSpace(text)));
            if (entry.IsEnemy && character.PositionSlots > 1)
                actions += "\n" + BattleCharacterDetails.AttackPattern(character);
            Section("codex-actions", "战斗招式", actions);

            void Stat(string name, string id, int value)
            {
                var tile = new VisualElement { name = "codex-stat-tile-" + id };
                tile.AddToClassList("toy-paper");
                tile.style.flexGrow = 1;
                tile.style.flexBasis = 0;
                tile.style.minWidth = 0;
                tile.style.height = 64;
                tile.style.marginRight = 7;
                tile.style.marginBottom = 8;
                tile.style.justifyContent = Justify.Center;
                tile.style.alignItems = Align.Center;
                tile.style.backgroundColor = Wash;
                PrototypeStyle.Outline(tile, new Color32(103, 65, 43, 52), 3);
                var cap = Write(tile, name, 11, Brown);
                cap.style.letterSpacing = 3;
                cap.style.marginBottom = 1;
                var figure = Write(tile, value.ToString(), 21, Ink, bold: true, serif: true);
                figure.name = "codex-stat-" + id;
                figure.style.letterSpacing = 1;
                tiles.Add(tile);
            }
        }

        private void ItemPage(ItemCodexEntry entry)
        {
            var item = entry.Item;
            string type = item is SkillBookDefinition ? "技能书" : item.IsPotion ? "药水" : "装备";
            var detail = Write(left, item.Tier >= 0 ? $"{type} · T{item.Tier}" : type, 13, Brown);
            detail.style.letterSpacing = 1;
            var art = Artwork(entry.Icon, 208);
            art.name = "codex-item-art";
            left.Add(Framed(art, 218, 218));
            Section("codex-item-effect", "效果", string.IsNullOrWhiteSpace(item.Description)
                ? PrototypeText.BonusText(item.Bonus) : item.Description);
            if (item is SkillBookDefinition book)
                Section("codex-skill-rules", book.Requirement == SkillRequirement.Unlearnable ? "用途" : "学习条件与能量消耗", EquipmentTooltip.SkillRules(book));
            if (item.BossExclusive)
                Section("codex-item-source", "来源", "首领专属掉落");
            Section("codex-item-biography", "来历", entry.Biography);
        }

        private void Section(string id, string heading, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            var head = PrototypeStyle.Row();
            head.style.alignItems = Align.Center;
            head.style.marginTop = 4;
            head.AddToClassList("toy-paper");
            head.AddToClassList("company-section");
            var seal = new VisualElement { pickingMode = PickingMode.Ignore };
            seal.style.width = 3;
            seal.style.height = 12;
            seal.style.backgroundColor = Cinnabar;
            seal.style.marginRight = 7;
            head.Add(seal);
            var label = Write(head, heading, 15, Brown, bold: true, serif: true);
            label.style.letterSpacing = 2;
            label.style.marginBottom = 0;
            right.Add(head);
            var paragraph = Write(right, text, 14, InkSoft);
            paragraph.name = id;
            paragraph.style.marginTop = 5;
            paragraph.style.marginBottom = 17;
        }

        private void ClearSpread()
        {
            turnAnimation?.Pause();
            turnShade?.RemoveFromHierarchy();
            turnShade = null;
            left.contentContainer.style.translate = right.contentContainer.style.translate = new Translate(0, 0);
            left.contentContainer.style.opacity = right.contentContainer.style.opacity = 1;
            left.contentContainer.style.scale = right.contentContainer.style.scale = new Scale(Vector2.one);
            left.Clear();
            right.Clear();
            cards.Clear();
            left.scrollOffset = right.scrollOffset = Vector2.zero;
            UpdateScrollHint();
        }

        private void AnimateTurn(ScrollView side, int direction)
        {
            var paper = side.contentContainer;
            var other = (direction > 0 ? left : right).contentContainer;
            paper.style.transformOrigin = new TransformOrigin(
                Length.Percent(direction > 0 ? 0 : 100), Length.Percent(narrow ? 0 : 50));
            paper.style.scale = new Scale(narrow ? new Vector2(1, .12f) : new Vector2(.12f, 1));
            paper.style.opacity = .55f;
            other.style.opacity = .72f;

            var page = side.worldBound;
            var tome = book.worldBound;
            if (page.width > 0 && page.height > 0)
            {
                turnShade = new VisualElement { name = "codex-turn-shadow", pickingMode = PickingMode.Ignore };
                turnShade.style.position = Position.Absolute;
                turnShade.style.left = page.x - tome.x;
                turnShade.style.top = page.y - tome.y;
                turnShade.style.width = page.width;
                turnShade.style.height = page.height;
                var shade = turnShade;
                shade.generateVisualContent += context =>
                {
                    float w = shade.layout.width, h = shade.layout.height;
                    float span = w * .65f;
                    var dark = new Color32(43, 24, 14, 150);
                    var clear = new Color32(43, 24, 14, 0);
                    float x0 = direction > 0 ? 0 : w - span, x1 = direction > 0 ? span : w;
                    var c0 = direction > 0 ? dark : clear;
                    var c1 = direction > 0 ? clear : dark;
                    var mesh = context.Allocate(4, 6);
                    mesh.SetAllVertices(new[]
                    {
                        new Vertex { position = new Vector3(x0, 0, Vertex.nearZ), tint = c0 },
                        new Vertex { position = new Vector3(x1, 0, Vertex.nearZ), tint = c1 },
                        new Vertex { position = new Vector3(x0, h, Vertex.nearZ), tint = c0 },
                        new Vertex { position = new Vector3(x1, h, Vertex.nearZ), tint = c1 }
                    });
                    mesh.SetAllIndices(new ushort[] { 0, 1, 2, 1, 3, 2 });
                };
                book.Add(turnShade);
            }

            double started = Time.unscaledTimeAsDouble;
            turnAnimation = book.schedule.Execute(() =>
            {
                float t = Mathf.Clamp01((float)((Time.unscaledTimeAsDouble - started) / .34));
                float unfold = 1 - Mathf.Pow(1 - t, 3);
                paper.style.scale = new Scale(narrow ? new Vector2(1, Mathf.Lerp(.12f, 1, unfold)) :
                    new Vector2(Mathf.Lerp(.12f, 1, unfold), 1));
                paper.style.opacity = Mathf.Lerp(.55f, 1, unfold);
                other.style.opacity = Mathf.Lerp(.72f, 1, t);
                if (turnShade != null) turnShade.style.opacity = 1 - unfold;
                if (t < 1) return;
                turnAnimation.Pause();
                turnShade?.RemoveFromHierarchy();
                turnShade = null;
            }).Every(16);
            GameAudio.Play(SoundCue.UiPageTurn, .32f);
        }

        private Button ChapterTab(Chapter section)
        {
            int i = (int)section;
            bool selected = section == chapter;
            var button = new Button(() => ShowContents(section)) { name = "codex-chapter-" + Keys[i] };
            var style = button.style;
            style.backgroundColor = Color.clear;
            style.borderTopWidth = style.borderRightWidth = style.borderBottomWidth = style.borderLeftWidth = 0;
            style.height = 54;
            style.flexShrink = 0;
            style.marginBottom = 7;
            style.marginLeft = style.marginRight = 0;
            style.paddingLeft = style.paddingRight = 0;
            style.paddingTop = style.paddingBottom = 0;
            style.overflow = Overflow.Hidden;
            style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = 4;
            button.style.unityTextAlign = TextAnchor.MiddleLeft;
            Animate(button, 140, "background-color", "translate");

            var wash = new VisualElement { pickingMode = PickingMode.Ignore };
            PrototypeStyle.Fill(wash);
            wash.AddToClassList("toy-paper");
            wash.style.backgroundColor = Wash;
            wash.style.opacity = selected ? 1 : 0;
            Animate(wash, 140, "opacity");
            button.Add(wash);
            var seal = new VisualElement { pickingMode = PickingMode.Ignore };
            seal.style.position = Position.Absolute;
            seal.style.left = 0;
            seal.style.top = 9;
            seal.style.bottom = 9;
            seal.style.width = 3;
            seal.style.backgroundColor = Cinnabar;
            seal.style.opacity = selected ? 1 : 0;
            Animate(seal, 140, "opacity");
            button.Add(seal);

            var row = PrototypeStyle.Row();
            row.style.flexGrow = 1;
            row.style.alignItems = Align.Center;
            row.style.paddingLeft = 14;
            row.style.paddingRight = 12;
            button.Add(row);

            var iconTexture = Art(Icons[i]);
            if (iconTexture != null)
            {
                var tinted = new VisualElement { pickingMode = PickingMode.Ignore };
                tinted.style.width = tinted.style.height = 24;
                tinted.style.marginRight = 11;
                ChildrenInterface.Paint(tinted, iconTexture);
                tinted.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                CenterImage(tinted);
                tinted.style.unityBackgroundImageTintColor = selected ? Cinnabar : Brown;
                Animate(tinted, 140, "-unity-background-image-tint-color");
                row.Add(tinted);
            }

            var name = PrototypeStyle.Text(Titles[i], 18, selected ? Ink : InkSoft);
            name.style.unityFontStyleAndWeight = FontStyle.Bold;
            name.style.letterSpacing = 3;
            name.style.marginBottom = 0;
            if (serif != null) name.style.unityFontDefinition = FontDefinition.FromSDFFont(serif);
            row.Add(name);
            var spacer = new VisualElement();
            spacer.style.flexGrow = 1;
            row.Add(spacer);
            int found = leaves.Count(entry => entry.Chapter == section);
            var count = PrototypeStyle.Text(totals[i] > 0 ? $"{found} / {totals[i]}" : found.ToString(), 14, selected ? Cinnabar : Brown);
            count.style.letterSpacing = 1;
            count.style.marginBottom = 0;
            row.Add(count);
            var chevron = PrototypeStyle.Text("›", 16, selected ? Cinnabar : Brown);
            chevron.style.marginLeft = 8;
            chevron.style.marginBottom = 0;
            row.Add(chevron);

            var rule = new VisualElement { pickingMode = PickingMode.Ignore };
            rule.style.position = Position.Absolute;
            rule.style.left = 14;
            rule.style.right = 12;
            rule.style.bottom = 0;
            rule.style.height = 1;
            rule.style.backgroundColor = Rule;
            button.Add(rule);

            var ring = FocusRing(button, 4);
            void Light(bool lit)
            {
                bool on = lit || selected;
                wash.style.opacity = on ? 1 : 0;
                seal.style.opacity = on ? 1 : 0;
                button.style.translate = new Translate(lit ? 3 : 0, 0);
            }
            button.RegisterCallback<PointerEnterEvent>(_ => Light(true));
            button.RegisterCallback<PointerLeaveEvent>(_ => Light(false));
            button.RegisterCallback<FocusInEvent>(_ => { Light(true); ring.style.opacity = 1; });
            button.RegisterCallback<FocusOutEvent>(_ => { Light(false); ring.style.opacity = 0; });
            return button;
        }

        private Button EntryCard(int index, (Chapter Chapter, string Id, string Name, CharacterCodexEntry? Character, ItemCodexEntry? Item) entry)
        {
            var button = new Button(() => ShowPage(index)) { name = "codex-entry-" + entry.Id };
            var style = button.style;
            style.backgroundColor = Parchment;
            style.borderTopWidth = style.borderRightWidth = style.borderBottomWidth = style.borderLeftWidth = 0;
            style.width = Length.Percent(44);
            style.height = 96;
            style.marginLeft = 0;
            style.marginRight = 0;
            style.marginBottom = 0;
            style.paddingLeft = style.paddingRight = style.paddingTop = style.paddingBottom = 0;
            style.overflow = Overflow.Hidden;
            style.flexShrink = 0;
            style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = 4;
            style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50));
            Animate(button, 150, "scale", "translate");

            var glow = new VisualElement { pickingMode = PickingMode.Ignore };
            PrototypeStyle.Fill(glow);
            glow.style.backgroundImage = SettlementArt.Spotlight();
            glow.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            glow.style.unityBackgroundImageTintColor = new Color(1f, .82f, .5f, 1f);
            glow.style.opacity = 0;
            Animate(glow, 160, "opacity");
            button.Add(glow);

            Texture2D art = null;
            Rect? source = null;
            bool cover = false;
            if (entry.Character is { } who)
            {
                art = who.Portrait ?? who.BattleSheet;
                cover = who.Portrait != null;
                if (who.Portrait == null && who.BattleSheet != null)
                    source = AnimationCels.RectFor(who.BattleSheet, 0, 16, 4);
            }
            else if (entry.Item is { } item)
                art = item.Icon;
            if (art != null)
            {
                var image = new Image
                {
                    image = art, pickingMode = PickingMode.Ignore,
                    scaleMode = cover ? ScaleMode.ScaleAndCrop : ScaleMode.ScaleToFit
                };
                if (source.HasValue) image.sourceRect = source.Value;
                image.style.position = Position.Absolute;
                image.style.left = image.style.right = Length.Percent(13);
                image.style.top = Length.Percent(11);
                image.style.bottom = Length.Percent(40);
                button.Add(image);
            }
            else
            {
                var glyph = new VisualElement { pickingMode = PickingMode.Ignore };
                glyph.style.position = Position.Absolute;
                glyph.style.left = glyph.style.right = Length.Percent(30);
                glyph.style.top = glyph.style.bottom = Length.Percent(30);
                ChildrenInterface.Paint(glyph, Art(Icons[(int)entry.Chapter]));
                glyph.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                CenterImage(glyph);
                glyph.style.unityBackgroundImageTintColor = new Color(Brown.r, Brown.g, Brown.b, .45f);
                button.Add(glyph);
            }

            var plate = new VisualElement { pickingMode = PickingMode.Ignore };
            plate.AddToClassList("toy-inset");
            plate.style.position = Position.Absolute;
            plate.style.left = plate.style.right = Length.Percent(12);
            plate.style.bottom = Length.Percent(12);
            plate.style.height = Length.Percent(28);
            plate.style.backgroundColor = (Color)new Color32(28, 17, 11, 205);
            plate.style.flexDirection = FlexDirection.Column;
            plate.style.justifyContent = Justify.Center;
            plate.style.alignItems = Align.Center;
            var plateTop = new VisualElement { pickingMode = PickingMode.Ignore };
            plateTop.style.position = Position.Absolute;
            plateTop.style.left = plateTop.style.right = 0;
            plateTop.style.top = 0;
            plateTop.style.height = 1;
            plateTop.style.backgroundColor = new Color(Gilt.r, Gilt.g, Gilt.b, .35f);
            plate.Add(plateTop);
            var name = PrototypeStyle.Text(entry.Name, 14, new Color(1f, .93f, .8f));
            name.style.marginBottom = 0;
            name.style.letterSpacing = 1;
            name.style.whiteSpace = WhiteSpace.NoWrap;
            name.style.unityTextAlign = TextAnchor.MiddleCenter;
            if (serif != null) name.style.unityFontDefinition = FontDefinition.FromSDFFont(serif);
            plate.Add(name);
            var sub = PrototypeStyle.Text(CardSubtitle(entry), 12, new Color(1f, .9f, .76f, 1f));
            sub.style.marginBottom = 0;
            sub.style.letterSpacing = 1;
            sub.style.whiteSpace = WhiteSpace.NoWrap;
            sub.style.unityTextAlign = TextAnchor.MiddleCenter;
            plate.Add(sub);
            button.Add(plate);

            int stable = 0;
            if (entry.Character is { } numbered) numbers.TryGetValue(numbered.Character.Id, out stable);
            else if (entry.Item is { } numberedItem) numbers.TryGetValue("item:" + numberedItem.Item.Id, out stable);
            var badge = PrototypeStyle.Text(stable > 0 ? "No." + stable.ToString("00") : "", 10, new Color(1f, .93f, .8f));
            if (stable > 0) badge.AddToClassList("toy-coral");
            badge.pickingMode = PickingMode.Ignore;
            badge.style.position = Position.Absolute;
            badge.style.left = Length.Percent(15);
            badge.style.top = Length.Percent(12);
            badge.style.marginBottom = 0;
            badge.style.paddingLeft = badge.style.paddingRight = 4;
            badge.style.paddingTop = badge.style.paddingBottom = 1;
            badge.style.backgroundColor = (Color)new Color32(28, 17, 11, 163);
            badge.style.letterSpacing = 1;
            button.Add(badge);

            var frame = new VisualElement { pickingMode = PickingMode.Ignore };
            PrototypeStyle.Fill(frame);
            var frameArt = Art("CodexFrame");
            if (frameArt != null)
            {
                ChildrenInterface.Paint(frame, frameArt);
                int slice = Mathf.RoundToInt(frameArt.width * FrameSliceFraction);
                frame.style.unitySliceLeft = frame.style.unitySliceRight = slice;
                frame.style.unitySliceTop = frame.style.unitySliceBottom = slice;
            }
            else
                PrototypeStyle.Outline(frame, new Color32(103, 65, 43, 120), 4);
            button.Add(frame);
            var ring = FocusRing(button, 4);
            cards.Add((button, frame));

            button.RegisterCallback<PointerEnterEvent>(_ => Light(true));
            button.RegisterCallback<PointerLeaveEvent>(_ => Light(false));
            button.RegisterCallback<FocusInEvent>(_ => { Light(true); ring.style.opacity = 1; });
            button.RegisterCallback<FocusOutEvent>(_ => { Light(false); ring.style.opacity = 0; });
            return button;

            void Light(bool lit)
            {
                button.style.scale = new Scale(Vector2.one * (lit ? 1.02f : 1f));
                button.style.translate = new Translate(0, lit ? -3 : 0);
                glow.style.opacity = lit ? .38f : 0;
                name.style.color = lit ? new Color(1f, .97f, .87f) : new Color(1f, .93f, .8f);
            }
        }

        private static string CardSubtitle((Chapter Chapter, string Id, string Name, CharacterCodexEntry? Character, ItemCodexEntry? Item) entry)
        {
            if (entry.Character is { } character)
            {
                var definition = character.Character;
                if (entry.Chapter != Chapter.Enemies)
                    return $"{AdventureFlow.ProfessionName(definition.Profession)} · {definition.Stage} 阶";
                return definition.Rank switch
                {
                    EnemyRank.Boss => "首领",
                    EnemyRank.Elite => "精英",
                    _ => "普通敌人"
                };
            }
            if (entry.Item is { } item)
            {
                var definition = item.Item;
                string kind = definition is SkillBookDefinition ? "技能书" : definition.IsPotion ? "药水" : "装备";
                return definition.Tier >= 0 ? $"{kind} · T{definition.Tier}" : kind;
            }
            return "";
        }

        private VisualElement RegionHeading(string region)
        {
            var row = PrototypeStyle.Row();
            row.style.flexBasis = Length.Percent(100);
            row.style.alignItems = Align.Center;
            row.style.marginTop = 10;
            row.style.marginBottom = 6;
            var l1 = new VisualElement { pickingMode = PickingMode.Ignore };
            l1.style.flexGrow = 1;
            l1.style.height = 1;
            l1.style.backgroundColor = Rule;
            row.Add(l1);
            var label = PrototypeStyle.Text(region, 12, Brown);
            label.style.letterSpacing = 4;
            label.style.marginLeft = label.style.marginRight = 8;
            label.style.marginBottom = 0;
            row.Add(label);
            var l2 = new VisualElement { pickingMode = PickingMode.Ignore };
            l2.style.flexGrow = 1;
            l2.style.height = 1;
            l2.style.backgroundColor = Rule;
            row.Add(l2);
            return row;
        }

        private void EmptyChapter(VisualElement page, Chapter section, bool filtered)
        {
            var empty = new VisualElement();
            empty.style.alignItems = Align.Center;
            empty.style.marginTop = 36;
            page.Add(empty);
            var iconTexture = Art(Icons[(int)section]);
            if (iconTexture != null)
            {
                var mark = new VisualElement { pickingMode = PickingMode.Ignore };
                mark.style.width = mark.style.height = 92;
                mark.style.marginBottom = 12;
                ChildrenInterface.Paint(mark, iconTexture);
                mark.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                CenterImage(mark);
                mark.style.unityBackgroundImageTintColor = new Color(Brown.r, Brown.g, Brown.b, .14f);
                empty.Add(mark);
            }
            var heading = Write(empty, filtered ? "未找到相符条目" : "本章尚未收录", 18, InkSoft, bold: true, serif: true);
            heading.style.letterSpacing = 3;
            var hint = Write(empty, filtered ? "试试其他名称或地区。" : "探索时见到的条目会收录到这里。", 14, BrownSoft);
            hint.name = "codex-empty";
            hint.style.letterSpacing = 1;
        }

        private VisualElement Framed(Image art, int width, int height)
        {
            var frame = new VisualElement { name = "codex-art-frame" };
            frame.style.width = width;
            frame.style.height = height;
            frame.style.alignSelf = Align.Center;
            frame.style.flexShrink = 0;
            frame.style.marginTop = 10;
            frame.style.marginBottom = 12;
            var frameArt = Art("CodexFrame");
            if (frameArt != null)
            {
                ChildrenInterface.Paint(frame, frameArt);
                int slice = Mathf.RoundToInt(frameArt.width * FrameSliceFraction);
                frame.style.unitySliceLeft = frame.style.unitySliceRight = slice;
                frame.style.unitySliceTop = frame.style.unitySliceBottom = slice;
                frame.style.unitySliceScale = Mathf.Min(width, height) / (float)frameArt.width;
                frame.style.unityBackgroundImageTintColor = Color.white;
            }
            else
            {
                frame.style.backgroundColor = new Color(Brown.r, Brown.g, Brown.b, .10f);
                frame.AddToClassList("toy-paper");
                PrototypeStyle.Outline(frame, new Color32(103, 65, 43, 90), 4);
            }
            var matte = new VisualElement { pickingMode = PickingMode.Ignore };
            matte.style.position = Position.Absolute;
            matte.style.left = matte.style.right = Length.Percent(15);
            matte.style.top = matte.style.bottom = Length.Percent(15);
            matte.style.backgroundColor = new Color(.235f, .157f, .094f, .10f);
            frame.Add(matte);
            art.style.position = Position.Absolute;
            art.style.left = art.style.right = Length.Percent(15);
            art.style.top = art.style.bottom = Length.Percent(15);
            art.style.marginTop = art.style.marginBottom = 0;
            art.style.width = StyleKeyword.Auto;
            art.style.height = StyleKeyword.Auto;
            frame.Add(art);
            return frame;
        }

        /// <summary>Two registered layers of white brushwork: a drop shadow and the gilt face.</summary>
        private static VisualElement TitlePlate(Texture2D titleTexture, out VisualElement shadow)
        {
            shadow = new VisualElement { name = "codex-title-shadow", pickingMode = PickingMode.Ignore };
            var face = new VisualElement { name = "codex-title", pickingMode = PickingMode.Ignore };
            foreach (var layer in new[] { shadow, face })
            {
                layer.style.position = Position.Absolute;
                if (titleTexture != null)
                {
                    ChildrenInterface.Paint(layer, titleTexture);
                    layer.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                    CenterImage(layer);
                }
            }
            shadow.style.unityBackgroundImageTintColor = new Color(0f, 0f, 0f, .62f);
            face.style.unityBackgroundImageTintColor = new Color(1f, .92f, .74f, 1f);
            if (titleTexture == null)
            {
                var label = PrototypeStyle.Text("讨伐图鉴", 26, Gilt);
                label.pickingMode = PickingMode.Ignore;
                PrototypeStyle.Fill(label);
                label.style.unityTextAlign = TextAnchor.MiddleCenter;
                label.style.unityFontStyleAndWeight = FontStyle.Bold;
                label.style.letterSpacing = 12;
                face.Add(label);
                shadow.style.backgroundColor = Color.clear;
            }
            return face;
        }

        private Button SideBookmark(string text, string id, Action clicked, bool onLeft)
        {
            var button = new Button(clicked) { name = id, tooltip = text };
            var style = button.style;
            style.position = Position.Absolute;
            style.paddingLeft = style.paddingRight = style.paddingTop = style.paddingBottom = 0;
            style.marginLeft = style.marginRight = style.marginTop = style.marginBottom = 0;
            style.borderTopWidth = style.borderRightWidth = style.borderBottomWidth = style.borderLeftWidth = 0;
            style.backgroundColor = Color.clear;
            style.overflow = Overflow.Visible;
            Animate(button, 180, "scale", "translate");

            var glow = new VisualElement { name = "codex-bookmark-glow", pickingMode = PickingMode.Ignore };
            PrototypeStyle.Fill(glow);
            glow.style.left = glow.style.right = -12;
            glow.style.top = glow.style.bottom = -8;
            glow.style.backgroundImage = SettlementArt.Spotlight();
            glow.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            glow.style.unityBackgroundImageTintColor = new Color(1f, .82f, .48f, 1f);
            glow.style.opacity = 0;
            Animate(glow, 160, "opacity");
            button.Add(glow);

            var shadow = new VisualElement { name = "codex-ribbon-shadow", pickingMode = PickingMode.Ignore };
            shadow.style.position = Position.Absolute;
            ChildrenInterface.Paint(shadow, ribbonTexture);
            shadow.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            CenterImage(shadow);
            shadow.style.unityBackgroundImageTintColor = new Color(0f, 0f, 0f, .38f);
            shadow.style.translate = new Translate(3, 4);
            shadow.style.display = ribbonTexture != null ? DisplayStyle.Flex : DisplayStyle.None;
            button.Add(shadow);

            var silk = new VisualElement { name = "codex-ribbon", pickingMode = PickingMode.Ignore };
            silk.style.position = Position.Absolute;
            if (ribbonTexture != null)
            {
                ChildrenInterface.Paint(silk, ribbonTexture);
                silk.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                silk.style.unityBackgroundImageTintColor = new Color(.92f, .9f, .88f);
                CenterImage(silk);
            }
            else
            {
                silk.generateVisualContent += context => DrawRibbon(context, silk);
            }
            button.Add(silk);

            var label = PrototypeStyle.Text(text, 16, new Color(1f, .94f, .82f));
            label.name = "codex-bookmark-label";
            label.pickingMode = PickingMode.Ignore;
            label.style.position = Position.Absolute;
            label.style.top = label.style.bottom = 0;
            label.style.marginBottom = 0;
            label.style.letterSpacing = 2;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.textShadow = new TextShadow { color = new Color(0, 0, 0, .8f), offset = new Vector2(0, 1), blurRadius = 2 };
            if (serif != null) label.style.unityFontDefinition = FontDefinition.FromSDFFont(serif);
            button.Add(label);

            button.RegisterCallback<PointerEnterEvent>(_ => Dress(true));
            button.RegisterCallback<PointerLeaveEvent>(_ => Dress(false));
            button.RegisterCallback<FocusInEvent>(_ => Dress(true));
            button.RegisterCallback<FocusOutEvent>(_ => Dress(false));
            return button;

            void Dress(bool lit)
            {
                button.style.translate = new Translate(lit ? (onLeft ? -6 : 6) : 0, 0);
                button.style.scale = new Scale(Vector2.one * (lit ? 1.03f : 1f));
                glow.style.opacity = lit ? .4f : 0;
                shadow.style.translate = lit ? new Translate(4, 5) : new Translate(3, 4);
                silk.style.unityBackgroundImageTintColor = lit
                    ? new Color(1f, .97f, .92f) : new Color(.92f, .9f, .88f);
                label.style.color = lit ? Color.white : new Color(1f, .94f, .82f);
                ribbonColor = lit ? new Color32(178, 38, 42, 255) : new Color32(184, 67, 60, 255);
                silk.MarkDirtyRepaint();
            }
        }

        private void FitBookmark(Button button, bool onLeft, float length, float thickness, float exposed, float top)
        {
            button.style.width = length;
            button.style.height = thickness;
            button.style.top = top;
            button.style.left = onLeft ? -exposed : StyleKeyword.Auto;
            button.style.right = onLeft ? StyleKeyword.Auto : -exposed;
            foreach (var layer in new[] { button.Q("codex-ribbon-shadow"), button.Q("codex-ribbon") })
            {
                layer.style.width = thickness;
                layer.style.height = length;
                layer.style.left = (length - thickness) / 2;
                layer.style.top = (thickness - length) / 2;
                layer.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50));
                layer.style.rotate = new Rotate(onLeft ? 90 : -90);
            }
            var label = button.Q<Label>("codex-bookmark-label");
            label.style.fontSize = narrow ? 12 : 16;
            label.style.width = narrow ? length : exposed + 8;
            label.style.left = onLeft ? 0 : StyleKeyword.Auto;
            label.style.right = onLeft ? StyleKeyword.Auto : 0;
        }

        private void DrawRibbon(MeshGenerationContext context, VisualElement ribbon)
        {
            var rect = ribbon.contentRect;
            if (rect.width <= 0 || rect.height <= 0) return;
            float width = rect.width, height = rect.height, notch = Mathf.Max(6, height * .09f);
            var pen = context.painter2D;
            pen.fillColor = ribbonColor;
            pen.BeginPath();
            pen.MoveTo(new Vector2(0, 0));
            pen.LineTo(new Vector2(width, 0));
            pen.LineTo(new Vector2(width, height - notch));
            pen.LineTo(new Vector2(width / 2, height));
            pen.LineTo(new Vector2(0, height - notch));
            pen.ClosePath();
            pen.Fill();
            pen.strokeColor = new Color(1f, .93f, .78f, .30f);
            pen.lineWidth = 1;
            pen.BeginPath();
            pen.MoveTo(new Vector2(3, 3));
            pen.LineTo(new Vector2(3, height - notch - 3));
            pen.MoveTo(new Vector2(width - 3, 3));
            pen.LineTo(new Vector2(width - 3, height - notch - 3));
            pen.Stroke();
            pen.strokeColor = new Color(0f, 0f, 0f, .32f);
            pen.BeginPath();
            pen.MoveTo(new Vector2(0, 8));
            pen.LineTo(new Vector2(width, 8));
            pen.Stroke();
        }

        private static void SetNavEnabled(Button button, bool enabled)
        {
            button.SetEnabled(enabled);
            button.style.display = enabled ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static VisualElement Divider()
        {
            var row = PrototypeStyle.Row();
            row.style.alignItems = Align.Center;
            row.style.marginTop = 2;
            row.style.marginBottom = 6;
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.style.flexGrow = 1;
            line.style.height = 1;
            line.style.backgroundColor = Rule;
            row.Add(line);
            var dot = new VisualElement { pickingMode = PickingMode.Ignore };
            dot.style.width = dot.style.height = 5;
            dot.style.marginLeft = 6;
            dot.style.rotate = new Rotate(45);
            dot.style.backgroundColor = new Color(Brown.r, Brown.g, Brown.b, .5f);
            row.Add(dot);
            return row;
        }

        private VisualElement Flourish(int width, Color? tint = null)
        {
            var flourish = new VisualElement { pickingMode = PickingMode.Ignore };
            flourish.style.width = width;
            flourish.style.height = width * 60f / 600f;
            flourish.style.marginTop = 2;
            flourish.style.marginBottom = 8;
            var texture = Art("CodexFlourish");
            if (texture != null)
            {
                ChildrenInterface.Paint(flourish, texture);
                flourish.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                CenterImage(flourish);
                flourish.style.unityBackgroundImageTintColor = tint ?? new Color(Brown.r, Brown.g, Brown.b, .55f);
            }
            else
            {
                var line = new VisualElement { pickingMode = PickingMode.Ignore };
                line.style.position = Position.Absolute;
                line.style.left = line.style.right = 0;
                line.style.top = Length.Percent(50);
                line.style.height = 1;
                line.style.backgroundColor = Rule;
                flourish.Add(line);
            }
            return flourish;
        }

        private static ScrollView Leaf(string name, Texture2D paper)
        {
            var leaf = new ScrollView { name = name, pickingMode = PickingMode.Position };
            leaf.style.flexGrow = 1;
            leaf.style.flexBasis = 0;
            leaf.style.minHeight = leaf.style.minWidth = 0;
            leaf.style.overflow = Overflow.Hidden;
            leaf.style.backgroundColor = Color.clear;
            if (paper != null)
            {
                ChildrenInterface.Paint(leaf, paper);
                leaf.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            }
            leaf.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            leaf.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            leaf.contentContainer.style.paddingTop = leaf.contentContainer.style.paddingBottom = 10;
            leaf.contentContainer.style.paddingLeft = leaf.contentContainer.style.paddingRight = 26;
            return leaf;
        }

        private static Image Artwork(Texture2D art, int height)
        {
            var image = new Image { image = art, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            image.style.height = height;
            image.style.flexShrink = 0;
            image.style.marginTop = 8;
            return image;
        }

        private static Texture2D Art(string file) => Resources.Load<Texture2D>("Codex/" + file);

        private static void CenterImage(VisualElement element)
        {
            var center = new BackgroundPosition { keyword = BackgroundPositionKeyword.Center };
            element.style.backgroundPositionX = center;
            element.style.backgroundPositionY = center;
        }

        private Label Write(VisualElement parent, string text, int size, Color color, bool bold = false, bool serif = false)
        {
            var label = PrototypeStyle.Text(text, size, color);
            label.style.marginBottom = 7;
            if (bold) label.style.unityFontStyleAndWeight = FontStyle.Bold;
            if (serif && this.serif != null) label.style.unityFontDefinition = FontDefinition.FromSDFFont(this.serif);
            parent.Add(label);
            return label;
        }

        private static VisualElement FocusRing(VisualElement parent, int radius)
        {
            var ring = new VisualElement { pickingMode = PickingMode.Ignore };
            PrototypeStyle.Fill(ring);
            ring.style.borderTopWidth = ring.style.borderRightWidth = ring.style.borderBottomWidth = ring.style.borderLeftWidth = 2;
            ring.style.borderTopColor = ring.style.borderRightColor = ring.style.borderBottomColor = ring.style.borderLeftColor = Cinnabar;
            ring.style.borderTopLeftRadius = ring.style.borderTopRightRadius =
                ring.style.borderBottomLeftRadius = ring.style.borderBottomRightRadius = radius;
            ring.style.opacity = 0;
            Animate(ring, 120, "opacity");
            parent.Add(ring);
            return ring;
        }

        /// <summary>Sizes every card and its nine-sliced frame in one pass, from the right page's width.</summary>
        private void LayoutCards()
        {
            if (cards.Count == 0) return;
            var content = right.contentContainer;
            float contentWidth = content.layout.width - content.resolvedStyle.paddingLeft - content.resolvedStyle.paddingRight;
            if (float.IsNaN(contentWidth) || contentWidth <= 0) return;
            int columns = contentWidth < 230 ? 1 : 2;
            float gap = Mathf.Max(8, contentWidth * .04f);
            float cardWidth = columns == 1
                ? contentWidth - gap * 2 - 1
                : (contentWidth - gap * 2) / 2 - 1;
            float cardHeight = cardWidth * 1.18f;
            foreach (var (card, frame) in cards)
            {
                card.style.width = cardWidth;
                card.style.height = cardHeight;
                card.style.marginLeft = columns == 1 ? gap : 0;
                card.style.marginRight = gap;
                card.style.marginBottom = gap;
                if (frame.style.backgroundImage.value.texture != null)
                    frame.style.unitySliceScale = cardWidth / frameSourceWidth;
            }
        }

        /// <summary>Keeps the gilt scroll thumb in the right page's margin, sized to the current list.</summary>
        private void UpdateScrollHint()
        {
            if (scrollTrack == null || right == null || book == null) return;
            float viewport = right.layout.height;
            float content = right.contentContainer.layout.height;
            float max = content - viewport;
            bool overflow = viewport > 0 && !float.IsNaN(max) && max > 6;
            scrollTrack.style.display = overflow ? DisplayStyle.Flex : DisplayStyle.None;
            if (!overflow) return;
            var page = right.worldBound;
            var tome = book.worldBound;
            if (float.IsNaN(page.x) || page.height <= 0) return;
            float trackHeight = Mathf.Max(40, page.height - 16);
            scrollTrack.style.left = page.xMax - tome.x - 14;
            scrollTrack.style.top = page.y - tome.y + 8;
            scrollTrack.style.height = trackHeight;
            float thumbHeight = Mathf.Clamp(trackHeight * (viewport / Mathf.Max(1, content)), 30, trackHeight);
            scrollThumb.style.height = thumbHeight;
            float ratio = Mathf.Clamp01(right.scrollOffset.y / Mathf.Max(1, max));
            scrollThumb.style.top = (trackHeight - thumbHeight) * ratio;
        }

        private void DragScroll(float y)
        {
            float viewport = right.layout.height;
            float content = right.contentContainer.layout.height;
            float max = Mathf.Max(0, content - viewport);
            float trackHeight = scrollTrack.layout.height;
            float thumbHeight = scrollThumb.layout.height;
            float span = Mathf.Max(1, trackHeight - thumbHeight);
            float ratio = Mathf.Clamp01((y - thumbHeight / 2) / span);
            // Move the thumb with the finger now; the scroller value catches up next frame.
            scrollThumb.style.top = (trackHeight - thumbHeight) * ratio;
            right.scrollOffset = new Vector2(0, ratio * max);
        }

        private void MakeSerif()
        {
            if (Application.platform == RuntimePlatform.WebGLPlayer) return;
            string name = Array.Find(Font.GetOSInstalledFontNames(), font => font == "Songti SC" ||
                font == "STSong" || font == "SimSun" || font == "Noto Serif CJK SC" || font == "Source Han Serif SC");
            if (name == null) return;
            serifSource = Font.CreateDynamicFontFromOSFont(name, 32);
            serif = serifSource == null ? null : FontAsset.CreateFontAsset(serifSource);
        }

        private static void Animate(VisualElement element, int milliseconds, params string[] properties)
        {
            var names = new List<StylePropertyName>();
            foreach (string property in properties) names.Add(new StylePropertyName(property));
            element.style.transitionProperty = names;
            element.style.transitionDuration = new List<TimeValue> { new(milliseconds, TimeUnit.Millisecond) };
            element.style.transitionTimingFunction = new List<EasingFunction> { new(EasingMode.EaseOutCubic) };
        }

        private static VisualElement Vignette()
        {
            var vignette = new VisualElement { name = "codex-vignette", pickingMode = PickingMode.Ignore };
            PrototypeStyle.Fill(vignette);
            vignette.generateVisualContent += context =>
            {
                float width = vignette.layout.width, height = vignette.layout.height;
                if (width <= 0 || height <= 0) return;
                var clear = new Color32(6, 9, 15, 0);
                var mesh = context.Allocate(8, 12);
                mesh.SetAllVertices(new[]
                {
                    V(0, 0, new Color32(6, 9, 15, 135)), V(width, 0, new Color32(6, 9, 15, 135)),
                    V(0, height * .22f, clear), V(width, height * .22f, clear),
                    V(0, height * .84f, clear), V(width, height * .84f, clear),
                    V(0, height, new Color32(6, 9, 15, 185)), V(width, height, new Color32(6, 9, 15, 185))
                });
                mesh.SetAllIndices(new ushort[] { 0, 1, 2, 1, 3, 2, 4, 5, 6, 5, 7, 6 });
            };
            return vignette;

            static Vertex V(float x, float y, Color32 tint) => new()
                { position = new Vector3(x, y, UnityEngine.UIElements.Vertex.nearZ), tint = tint };
        }
    }
}
