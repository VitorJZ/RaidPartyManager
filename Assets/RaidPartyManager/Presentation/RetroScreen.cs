using System;
using System.Collections.Generic;
using System.Linq;
using RaidPartyManager.Domain;
using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    // One pad, one cursor. Commands refer to the current live game page, not
    // to coordinates on the original interface. All coordinates below are dots.
    internal sealed partial class RetroScreen
    {
        private const int Ink = 0x0f, Paper = 0x30, Cyan = 0x2c, Gold = 0x38, Grey = 0x10;
        private List<DeskControl> rows = new();
        private readonly List<string> notes = new();
        private readonly List<string> lines = new();
        private readonly List<(string Element, int Seat)> destinations = new();
        private string scene, edit, page, lastText, actor, item, caption, head;
        private (string id, bool super)[] march;
        private int index, leaf, to, lastWidth, floor;
        private DeskState state;
        private RetroCommands commands;
        private DeskControl backCommand;
        private DeskControl townExit;
        private bool exitYes;
        private BattlePrototype battle;
        private VisualElement root;
        private bool spent;
        private DeskControl Focus => index >= 0 && index < rows.Count ? rows[index] : null;
        private bool Title => page == "stage" && scene == "MainMenu";
        private bool Field => (page == "stage" && !Title) || page == "tavern-room";
        private bool reading;
        private bool Combat => Field && battle != null && state.battleStatus && rows.Count <= 3;
        private bool Settings => page == "run-settings";
        private bool CampEvolution => page == "camp-choice" && rows.Count > 0 && rows[0].preview;
        private int Count => Field || reading ? 4 : Title ? 6 : Settings ? 9 : 7;
        private int First => index / Count * Count;
        private int RowY => reading ? 150 : Field ? 164 : Title ? 151 : Settings ? 24 : 28;
        private int RowH => Settings ? Mathf.Clamp(156 / Math.Max(1, rows.Count - 1), 12, 16) :
            Field || CampEvolution ? 14 : Title ? (rows.Count >= 6 ? 12 : rows.Count > 4 ? 13 : 15) : 16;
        // Give item descriptions up to three unused command rows.
        private int SpareRows => page is "victory-rewards" or "defeat-ratings" or "shop-fusion-panel"
            ? Mathf.Clamp(Count - rows.Count, 0, 3) : 0;
        private int ModalDetailY => RowY + (Count - SpareRows) * RowH + 4;
        private int DetailLines => reading ? 8 : CampEvolution ? 6 : Field && Focus?.preview == true ? 4 :
            Field || cardTable != null ? 3 : Settings ? 1 : grid.Count > 0 ? 4 : 5 + SpareRows;
        private int Leaves => Math.Max(1, (lines.Count + DetailLines - 1) / DetailLines);

        internal void Scene(string name)
        {
            CloseHandbook();
            scene = name;
            march = null;
            state = null;
            page = null;
            root = null;
            battle = null;
            BindLog(null);
            BindCardTable(null);
            backCommand = null;
            rows.Clear();
            Reset();
        }

        private void Reset()
        {
            index = leaf = 0;
            townExit = null;
            pickedItemId = 0;
            storedCount = usedCount = 0;
            assignedSlot = null;
            loadoutHint = null;
            rejectedUntil = 0;
            destinations.Clear();
            edit = lastText = null;
        }

        internal void Sync(DeskState next, RetroCommands desk, VisualElement host, BattlePrototype fight)
        {
            if (page != next.page) Reset();
            var last = Focus;
            int previous = last?.id ?? 0;
            bool same = page == next.page;
            bool hadRoutes = rows.Exists(row => row.stop.HasValue);
            page = next.page;
            state = next;
            commands = desk;
            root = host;
            battle = fight;
            floor = AdventureFlow.Active?.Floor ?? 1;
            spent = false;
            finale = root.Q("campaign-finale");
            rows.Clear();
            notes.Clear();
            if (Title && (march == null || march.Length == 0))
                march = root.Query<VisualElement>().ToList()
                    .Where(e => e.name?.StartsWith("menu-walker-", StringComparison.Ordinal) == true)
                    .Select(e => (e.name.Substring(12), e.ClassListContains("super-walker"))).Take(6).ToArray();
            foreach (var control in state.controls)
            {
                if (control.id != 0) rows.Add(control);
                else if (control.ratings != null)
                    notes.Add(string.Join("  ", control.ratings.Select(r => r.label + " " + r.value)));
                else if (control.kind is "metric" or "goal") notes.Add(control.label + "  " + control.value);
                else if (!string.IsNullOrWhiteSpace(control.label) && control.label != state.title &&
                         !Settings && control.label != "—" && !notes.Contains(control.label))
                    notes.Add(control.label);
            }
            if (Field || Title)
            {
                var tools = rows.FindAll(r => r.toolbar || r.kind == "town-return" || r.label == "返回主菜单");
                // Keep local actions first, then the route signs in their original fork order.
                int editor = tools.FindIndex(r => r.toolbar && r.label == "队伍编辑");
                if (editor >= 0)
                    tools.InsertRange(editor, rows.FindAll(r => !r.toolbar &&
                        (IsRouteExit(r) || r.element is "finish-event" or "leave-wheel-event")));
                rows.RemoveAll(r => tools.Contains(r));
                rows.AddRange(tools);
                if (scene == "Town") notes.RemoveAll(s => s.EndsWith("· 城镇"));
                if (scene == "TalentMarket" && rows.Exists(r => r.kind == "candidate"))
                    rows = rows.OrderBy(r => r.kind == "candidate" ? 0 : 1).ToList();
                if (scene == "DockShop" && rows.Exists(r => r.kind == "hold"))
                    rows = rows.OrderBy(r => r.kind == "hold" ? 0 : 1).ToList();
                RetroEvents.Arrange(root, rows);
            }
            if ((page is "camp-choice" or "victory-rewards") && rows.Exists(r => r.preview))
                rows = rows.OrderBy(r => r.preview ? 0 : 1).ToList();
            BindCardTable(page is "tavern-blackjack-table" or "tavern-holdem-table" ? root.Q<TavernTable>(page) : null);
            if (cardTable != null) ArrangeTableRows();
            BindBackCommand();
            BindLog(Combat ? battle.DisplayCommentary : null);
            // The list refreshes while the prompt is open. Never substitute a different fork.
            if (townExit != null && !next.controls.Exists(r => r.id == townExit.id && r.label == townExit.label && !r.disabled))
                townExit = null;
            if (same)
            {
                // Equipping rebuilds the cells and may consume the clicked book.
                int keep = assignedSlot == null ? rows.FindIndex(r => r.id == previous) :
                    rows.FindIndex(r => r.kind == "slot" && r.element == assignedSlot);
                assignedSlot = null;
                if (keep < 0 && previous != 0)
                {
                    keep = rows.FindIndex(r => last.label == r.label && last.section == r.section && last.kind == r.kind);
                    if (keep < 0) Reset();
                }
                index = Mathf.Clamp(keep < 0 ? index : keep, 0, Math.Max(rows.Count - 1, 0));
            }
            var header = (state.top ?? Array.Empty<string>()).Take(2);
            head = string.IsNullOrEmpty(state.deadline) ? string.Join("  ", header)
                : string.Join(" ", header.Select(value => value.Trim().Replace(" ", "").Replace('　', ' ')));
            if (string.IsNullOrEmpty(head)) head = state.location;
            if (page == "loadout-popup") SyncLoadout();
            if (Field && state.top?.Length > 2) notes.AddRange(state.top.Skip(2));
            ArrangeGrid();
            if (!same && grid.Count > 0)
            {
                var first = rows.FindIndex(r => r.section == "member-tabs" && r.selected);
                index = first < 0 ? grid[0].I : first;
            }
            if (page == "starter-draft" && rows.Count == 6 && !rows[5].disabled &&
                (!same || last is { starter: not null, selected: false } && Focus?.selected == true))
                index = 5;
            // A held confirm after the first payout should point at the story
            // opportunity. Keep lane order and the corresponding digits intact.
            if ((!same || !hadRoutes) && floor == 1 && rows.Count >= 2 &&
                rows[0].stop?.Number == 2 && rows[1].story.HasValue && !rows[1].disabled)
                index = 1;
            Describe();
        }

        private static string Caption(DeskControl r)
        {
            string label = r.label ?? "";
            if (r.kind == "toggle") return label + (r.value == "1" ? "  ON" : "  OFF");
            if (r.kind == "candidate") return label + "  " + r.badge;
            if (r.kind == "select") return label + "  " + (r.detail ?? r.value);
            if (r.kind is "range" or "number" or "text" or "select") return label + "  " + r.value;
            return r.selected ? "* " + label : label;
        }

        private void Describe()
        {
            var r = Focus;
            CountOwned(r?.loot);
            reading = false;
            caption = r == null ? "" : Caption(r);
            actor = RetroCast.Match(caption);
            item = RetroItems.Match(caption);
            string info = r?.detail ?? "";
            if (actor == null && item == null && r?.kind is "portrait" or "candidate")
                actor = RetroCast.Match(info);
            if (r?.kind == "range") info = r.label + "   " + r.value + "%";
            if (r?.kind == "toggle") info = r.value == "1" ? "已开启" : "已关闭";
            if (r?.kind == "select") info = r.detail ?? r.value;
            if (r?.badge?.Length > 0 && r.kind != "candidate") info = r.badge + "  " + info;
            if (Units(caption) > 30 && r?.kind != "candidate") info = caption + "\n" + info;
            if (page == "victory-rewards")
            {
                var delivery = AdventureFlow.Active?.DeliveryNotice;
                string rule = r?.element?.StartsWith("claim-route-loot-") == true ? "loot-choice-count" :
                    r?.element?.StartsWith("claim-regular-loot-") == true ? "regular-loot-choice-count" : null;
                if (rule != null && root.Q<Label>(rule) is { } limit)
                {
                    string alternative = rule == "regular-loot-choice-count" && root.Q("hunt-dressing") != null
                        ? "，也可换包扎" : "";
                    info = limit.text.Replace(" ", "") + alternative + "\n" + info;
                }
                if (r?.element == "claim-gold") info = "领取 " + caption;
                if (!string.IsNullOrEmpty(delivery)) info = delivery + "\n" + info;
            }
            var text = r?.preview == true && (page is "camp-choice" or "shop-fusion-panel" || (Field && scene == "DockShop"))
                ? info.Trim() : (info + "\n" + string.Join("\n", notes)).Trim();
            if (page == "character-codex" && root.Q<Label>("codex-name") is {} name)
            {
                reading = true;
                caption = name.text;
                actor = name.userData as string ?? RetroCast.Match(caption);
                item = RetroItems.Match(caption);
                text = BookText();
            }
            if (cardTable != null) text = string.Join("\n", notes).Replace(" · ", " ").Replace('。', '\n');
            else if (grid.Count > 0) text = GridDescription(r);
            else if (r?.huntId != null) text = info;
            if (r?.element == "open-settings" && text == "设置") text = "";
            int width = reading ? 29 : Field || cardTable != null ? 36 : grid.Count > 0 ? 38 : actor != null || item != null ? 31 : 38;
            if (text == lastText && width == lastWidth) return;
            lastWidth = width;
            lastText = text;
            // Compact only the body. Keep the cost, profession, current owner,
            // price, recipe inputs and reward count beside the active command.
            if (r?.loot is { } offer && !string.IsNullOrEmpty(offer.Description) &&
                RetroItemNotes.Compact(offer) is { } shortText && Units(shortText) < Units(offer.Description))
                text = text.Replace(offer.Description, shortText);
            leaf = 0;
            lines.Clear();
            foreach (var raw in text.Split('\n'))
            {
                var part = raw.Trim();
                while (part.Length > 0)
                {
                    int count = Prefix(part, width);
                    lines.Add(part.Substring(0, count));
                    part = part.Substring(count).TrimStart();
                }
            }
        }

        private static int Units(string s)
        {
            int n = 0;
            if (s != null) foreach (char ch in s) n += ch < 128 ? 1 : 2;
            return n;
        }

        private static int Prefix(string s, int width)
        {
            int i = 0;
            while (i < s.Length && (width -= s[i] < 128 ? 1 : 2) >= 0) i++;
            return i;
        }

        private static string Fit(string s, int width)
        {
            if (s == null) return "";
            return Units(s) <= width ? s : s.Substring(0, Prefix(s, width - 2)) + "..";
        }

        private static bool IsRouteExit(DeskControl row) =>
            row.element is "route-node-current" or "route-next-floor" or "return-event-select" ||
            row.element?.StartsWith("route-choice-", StringComparison.Ordinal) == true;

        private void Run(DeskControl row, string value = "")
        {
            if (row == null || spent || row.disabled || row.id == 0) return;
            // A town with no onward signs can also leave via the back key.
            if (scene == "Town" && page == "stage" && IsRouteExit(row))
            {
                townExit = row;
                exitYes = false;
                GameAudio.Play(SoundCue.UiCardSelect, .43f);
                return;
            }
            if (row.kind is "range" or "select" or "slot") GameAudio.Play(SoundCue.UiHover,.40f);
            Submit(row, value);
        }

        private void Submit(DeskControl row, string value)
        {
            spent = true;
            commands.Execute(row.id, row.label, value);
        }

        private void AnswerTownExit(bool leave)
        {
            var exit = townExit;
            townExit = null;
            if (leave) Submit(exit, "");
            else GameAudio.Play(SoundCue.UiCancel, .4f);
        }

        private void Move(int delta)
        {
            if (rows.Count == 0) return;
            index = (index + delta + rows.Count) % rows.Count;
            GameAudio.Play(SoundCue.UiHover,.44f);
            leaf = 0;
            Describe();
        }

        private void Turn(int delta)
        {
            if (Combat) { BrowseLog(delta); return; }
            if (Leaves < 2) return;
            leaf = (leaf + delta + Leaves) % Leaves;
            GameAudio.Play(SoundCue.UiPageTurn,.40f);
        }

        private void Adjust(int delta)
        {
            var r = Focus;
            if (r?.kind == "range" && int.TryParse(r.value, out int n))
                Run(r, (n + delta * 5).ToString());
            else if (r?.choices?.Length > 0)
                Run(r, r.choices[(Array.IndexOf(r.choices, r.value) + delta + r.choices.Length) % r.choices.Length]);
        }

        private void Confirm()
        {
            var r = Focus;
            if (r?.disabled == true) { GameAudio.Play(SoundCue.UiRestricted,.45f); return; }
            if (page == "loadout-popup" && r != null)
            {
                if (IsLoadoutCell(r)) { PickLoadoutCell(r); return; }
                if (r.element == "open-employee-dossier") root.Q<CharacterEquipmentPopup>()?.DeselectSlotInRetro();
            }
            if (r == null || r.kind == "inspect") { Turn(1); return; }
            switch (r.kind)
            {
                case "move":
                    GameAudio.Play(SoundCue.UiCardSelect,.43f);
                    destinations.Clear();
                    for (int i = 1; i <= Rules.Positions * 2; i++)
                    {
                        string target = i > Rules.Positions ? "reserve-position-" + (i-Rules.Positions) : "edit-position-" + i;
                        if (target == r.section || root.Q(target) == null) continue;
                        var occupant = rows.Find(row => row.kind == "portrait" && row.section == target);
                        destinations.Add((target, occupant?.seat ?? i));
                    }
                    to = 0;
                    break;
                case "number": case "text": edit = r.value ?? ""; break;
                case "range": case "select": Adjust(1); break;
                case "toggle": Run(r, r.value == "1" ? "0" : "1"); break;
                default: Run(r); break;
            }
        }

        // Keep the command registered with the live UI, but leave navigation
        // to the back key and the side controls. Never hide a decision such
        // as cancelling a new game, abandoning a run or leaving a hand of cards.
        private void BindBackCommand()
        {
            if (cardTable != null)
            {
                backCommand = rows.Find(r => r.element is "tavern-keep-playing" or "tavern-stand-up");
                return;
            }
            static bool Parent(DeskControl r) => r.element is "codex-contents" or "chest-back" or "back-to-evolution-members";
            static bool Navigation(DeskControl r) => Parent(r) || r.kind is "page-close" or "town-return" or "trade-exit" ||
                r.label is "×" or "返回" or "关闭" or "收起" or "返回路线" ||
                r.element?.StartsWith("close-", StringComparison.Ordinal) == true ||
                r.element?.StartsWith("back-", StringComparison.Ordinal) == true;
            backCommand = rows.Find(r => !r.disabled && Parent(r)) ??
                rows.Find(r => !r.disabled && Navigation(r) && r.kind != "town-return") ??
                rows.Find(r => !r.disabled && r.kind == "town-return");
            rows.RemoveAll(Navigation);
            backCommand ??= rows.Find(r => !r.disabled && r.label == "取消") ??
                rows.Find(r => !r.disabled && r.label.StartsWith("返回", StringComparison.Ordinal)) ??
                rows.Find(r => r.element == "open-settings");
        }

        private void Back() => Run(backCommand);

        internal void Input(KeyCode key, char typed)
        {
            if (state == null || spent || finale != null) return;
            if (handbook != null)
            {
                if (!handbook.Press(key)) CloseHandbook();
                return;
            }
            if (key == KeyCode.H && edit == null)
            {
                OpenHandbook();
                return;
            }
            if (edit == null || Focus?.kind != "text")
                key = key switch
                {
                    KeyCode.UpArrow => KeyCode.PageUp, KeyCode.DownArrow => KeyCode.PageDown,
                    KeyCode.Q => KeyCode.Return, KeyCode.E => KeyCode.Escape,
                    _ => key
                };
            if (edit != null)
            {
                if (key == KeyCode.Escape) edit = null;
                else if (key is KeyCode.KeypadEnter or KeyCode.Return) { Run(Focus, edit); edit = null; }
                else if (key == KeyCode.Backspace && edit.Length > 0) edit = edit[..^1];
                else if (typed >= ' ' && (Focus?.kind == "text" || char.IsDigit(typed)) && Units(edit) < 28) edit += typed;
                return;
            }
            bool back = key is KeyCode.Escape or KeyCode.X or KeyCode.Backspace;
            bool enter = key is KeyCode.KeypadEnter or KeyCode.Return or KeyCode.Z or KeyCode.Space;
            if (deal != null)
            {
                if (back || enter) deal = null;
                if (!back) return;
            }
            int digit = Digit(key);
            int delta = key is KeyCode.W or KeyCode.A ? -1 :
                        key is KeyCode.S or KeyCode.D ? 1 : 0;
            if (townExit != null)
            {
                if (digit is 1 or 2) AnswerTownExit(digit == 2);
                else if (enter || back) AnswerTownExit(enter && exitYes);
                else if (delta != 0)
                {
                    exitYes = !exitYes;
                    GameAudio.Play(SoundCue.UiHover, .42f);
                }
            }
            else if (destinations.Count > 0)
            {
                if (digit > 0)
                {
                    if (digit > destinations.Count) return;
                    to = digit - 1;
                    enter = true;
                }
                to = (to + destinations.Count + delta) % destinations.Count;
                if (delta != 0) GameAudio.Play(SoundCue.UiHover,.42f);
                if (enter) Run(Focus, destinations[to].Element);
                if (enter || back) destinations.Clear();
            }
            else if (back) Back();
            else if (enter) Confirm();
            else if (key is KeyCode.LeftArrow or KeyCode.RightArrow) FlipPage(key == KeyCode.LeftArrow ? -1 : 1);
            else if (key is KeyCode.PageDown or KeyCode.PageUp) Turn(key == KeyCode.PageUp ? -1 : 1);
            else if (key is KeyCode.A or KeyCode.D)
            {
                if (grid.Count > 0) NavigateGrid(delta, true);
                else if (Adjustable) Adjust(delta);
                else FlipPage(delta);
            }
            else if (delta != 0 && grid.Count > 0) NavigateGrid(delta, false);
            else if (delta != 0) Move(delta);
            else if (digit > 0) ActivateNumber(digit);
        }

        internal void Click(int x, int y)
        {
            if (spent || finale != null) return;
            if (handbook != null)
            {
                if (!handbook.Click(x, y)) CloseHandbook();
                return;
            }
            if (deal != null) { deal = null; return; }
            if (townExit != null)
            {
                AnswerTownExit(ExitButton(true).Contains(new Vector2Int(x, y)));
                return;
            }
            if (destinations.Count > 0)
            {
                int pick = (y - 75) / 16;
                if (pick >= 0 && pick < destinations.Count) { to = pick; Input(KeyCode.Z, default); }
                else destinations.Clear();
                return;
            }
            if (edit != null) { Input(y > 117 ? KeyCode.Return : KeyCode.Escape, default); return; }
            if (y >= 223) return;
            if (grid.Count > 0) { ClickGrid(x, y); return; }
            if (Combat && x >= 90)
            {
                if (reviewPage >= 0 && x >= 173 && y >= 159 && y < 171)
                    BrowseLog(logPages.Count - 1 - reviewPage);
                else if (y >= 159) BrowseLog(x < 173 ? -1 : 1);
                return;
            }
            if (y >= RowY && y < RowY + RowH * Count)
            {
                int pick = First + (y - RowY) / RowH;
                if (pick >= rows.Count) return;
                bool again = pick == index;
                index = pick;
                Describe();
                if (Focus.kind is "range" or "select") Adjust(x < 128 ? -1 : 1);
                else if (again || Title || Focus.kind == "toggle" || page == "loadout-popup" && IsLoadoutCell(Focus) ||
                         page == "shop-fusion-panel" && Focus.element?.StartsWith("fuse-item-", StringComparison.Ordinal) == true) Confirm();
            }
            else Turn(x < 128 ? -1 : 1);
        }

        internal void Draw(NesCanvas c, float time)
        {
            c.Clear(Ink);
            if (state == null) return;
            if (finale != null) { Ending(c, time); return; }
            if (handbook != null) { handbook.Draw(c); return; }
            if (Field || Title)
            {
                var visit = AdventureFlow.Active?.Current;
                bool inBattle = battle != null && battle.isActiveAndEnabled && root.Q("battlefield") != null;
                bool arena = inBattle && RetroScenery.DrawArena(c, battle);
                bool eventScene = !arena && RetroScenery.DrawVisit(c, scene, visit, time);
                if (!arena && !eventScene) RetroScenery.Draw(c, scene, floor, time);
                if (Title) TitleCard(c, time);
                else if (inBattle)
                    RetroBattle.Draw(c, battle, root, time);
                else if (!RetroEvents.Draw(c, root, time)) Travel(c, time, eventScene);
            }
            if (deal != null && !deal.Advance(time)) deal = null;
            if (!Title) Hud(c);
            if (deal != null)
            {
                DrawCardTable(c);
                return;
            }
            if (grid.Count > 0) DrawGrid(c, time);
            else if (reading) DrawBook(c, time);
            else if (Title) c.Window(58, 146, 140, rows.Count >= 6 ? 81 : 74);
            else if (Field)
            {
                c.Window(0, 159, Combat ? 90 : 256, 64);
                if (Combat) DrawLog(c, time);
                if (townExit == null && lines.Count > 0 && (battle == null || Focus?.huntId != null)) Detail(c, time);
            }
            else if (Settings)
            {
                c.Window(0, 19, 256, 176);
                c.Window(0, 195, 256, 27, Cyan);
                c.Centre(202, Fit(lines.Count == 0 ? caption : lines[leaf], 38), Paper);
            }
            else
            {
                c.Window(0, 21, 256, ModalDetailY - 21);
                Detail(c, time);
            }
            if (grid.Count == 0) List(c, time);
            if (townExit != null) DrawTownExit(c);
            if (edit != null)
            {
                c.Window(10, 87, 236, 54, Cyan);
                c.Text(20, 96, edit + "_", Paper);
                c.Centre(119, Fit(Focus?.label, 34), Gold);
            }
            if (destinations.Count != 0)
            {
                c.Window(64, 50, 128, 29 + 16 * destinations.Count);
                c.Centre(56, "移动到", Cyan);
                for (int i = 0; i < destinations.Count; i++)
                {
                    int seat = destinations[i].Seat;
                    int y = 75 + i * 16;
                    c.Text(70, y, (i + 1).ToString(), Cyan);
                    if (to == i) Cursor(c, 82, y, Gold);
                    DrawSeat(c, 98, y-1, seat);
                    c.Text(128, y, seat > Rules.Positions ? "替补" : "出战", Paper);
                }
            }
        }

        private static RectInt ExitButton(bool yes) => new(yes ? 136 : 56, 108, 64, 22);

        private void DrawTownExit(NesCanvas c)
        {
            c.Window(32, 54, 192, 88, Cyan);
            c.Centre(66, "确定离开城镇吗？", Paper);
            c.Centre(85, Fit(townExit.label, 28), Cyan);
            for (int i = 0; i < 2; i++)
            {
                bool yes = i == 1;
                var button = ExitButton(yes);
                bool selected = exitYes == yes;
                int ink = selected ? Gold : Paper;
                c.Window(button.x, button.y, button.width, button.height, ink, selected ? 0x01 : Ink);
                c.Text(button.x + 7, button.y + 5, yes ? "2" : "1", Cyan);
                if (selected) Cursor(c, button.x + 17, button.y + 5, Gold);
                c.Text(button.x + 26, button.y + 5, yes ? "是" : "否", ink);
            }
        }

        private void Hud(NesCanvas c)
        {
            c.Rect(0, 0, 256, 16, Ink);
            if (page is "starter-draft" or "opening-kits")
            {
                DraftHeader(c);
                return;
            }
            // Reserve space for the countdown before fitting long event names or wallet text.
            int deadlineWidth = string.IsNullOrEmpty(state.deadline) ? 0 : Units(state.deadline) + 1;
            string header = deal?.Header ?? head;
            int titleWidth = Math.Min(19, 40 - deadlineWidth - Math.Min(15, Units(header)));
            string title = Fit(state.title == "经理人席" ? "讨伐路线" : state.title, titleWidth);
            c.Text(5, 2, title, Gold);
            c.Text(11 + c.Width(title), 2, state.deadline, Cyan);
            string extra = Fit(loadoutHint ?? header, 40 - Units(title) - deadlineWidth);
            c.Text(251 - c.Width(extra), 2, extra, loadoutHint == null ? Paper : Time.unscaledTime < rejectedUntil ? 0x26 : 0x2a);
            c.Rect(0, 15, 256, 1, 0x11);
        }

        private void TitleCard(NesCanvas c, float time)
        {
            const string name = "讨伐队经理";
            int start = (256 - c.Width(name)*3) / 2;
            for (int dy = -2; dy <= 2; dy+=2)
                for (int dx = -2; dx <= 2; dx+=2)
                    c.Text(start + dx, 21 + dy, name, Ink, 3);
            c.Text(start + 1, 23, name, 0x16, 3);
            c.Text(start, 20, name, 0x37, 3);
            c.Rect(47, 60, 162, 15, Ink);
            c.Centre(61, "RAID  PARTY  MANAGER", Paper);
            for (int i = 0; i < 2; i++)
            {
                int x = 54 + i*147;
                c.Rect(x-2,67,5,1,Gold);
                c.Rect(x,65,1,5,Gold);
            }
            if (march == null) return;
            for (int i = 0; i < march.Length; i++)
                RetroCast.Draw(c, march[i].id, null, 128 + (2*i - march.Length + 1)*18, 145, 30, false, time + i*.17f, walking:true, super:march[i].super);
        }

        private void Travel(NesCanvas c, float time, bool eventScene)
        {
            bool marked = false;
            foreach (var m in state.members)
            {
                if (string.IsNullOrEmpty(m.name)) continue;
                int x = 125 - (m.position - 1)*31;
                RetroCast.Draw(c, null, m.name, x, 145, 26, false, time + m.position*.19f,
                    walking:DockPlayhouse.Moving || scene == "EventSelect" && !eventScene);
                if (eventScene && actor == m.name)
                {
                    // Mark the actual companion instead of drawing a second copy in the air.
                    marked = true;
                    int y = 110 + ((int)(time * 3) & 1);
                    for (int i = 0; i < 6; i++)
                    {
                        c.Rect(x - 6 + i, y + i, 13 - 2*i, 2, Ink);
                        c.Rect(x - 5 + i, y + i, 11 - 2*i, 1, Gold);
                    }
                }
            }
            if (marked || actor == null && item == null) return;
            // Event props occupy the right of the stage. Show other choices as a small inset.
            if (eventScene)
            {
                c.Window(17, 84, 32, 34, Gold);
                if (actor != null) RetroCast.Draw(c, null, actor, 33, 114, 24, RetroCast.IsEnemy(actor), time);
                else RetroItems.Draw(c, caption, 25, 93);
            }
            else if (actor != null)
                RetroCast.Draw(c, null, actor, 201, 145, 32, RetroCast.IsEnemy(actor), time);
            else RetroItems.Draw(c, caption, 184, (int)(time*3)%2 == 0 ? 100 : 102, 2);
        }

        private static void Cursor(NesCanvas c, int x, int y, int color)
        {
            for (int i = 0; i < 6; i++) c.Rect(x+i,y+1+i,1,11-i*2,color);
        }

        private void List(NesCanvas c, float time)
        {
            for (int i = First; i < rows.Count && i < First + Count; i++)
            {
                var r = rows[i];
                int y = RowY + (i-First)*RowH;
                int ink = r.disabled ? Grey : i == index ? Gold : r.selected ? Cyan : Paper;
                int x = Title ? 96 : 30;
                if (page == "shop-fusion-panel" && r.selected)
                    c.Rect(5, y-1, 246, RowH, 0x0b);
                else if (i == index && !Title)
                    c.Rect(5, y-1, Combat ? 80 : 246, RowH, 0x01);
                if (townExit == null && edit == null && destinations.Count == 0)
                    c.Text(x - 22, y, (i - First + 1).ToString(), r.disabled ? Grey : i == index ? Gold : Cyan);
                if (i == index && townExit == null)
                    Cursor(c, x-13+((int)(time*4)&1), y, ink);
                string text = Caption(r);
                if (r.seat > 0)
                {
                    DrawSeat(c, x, y-1, r.seat);
                    x += 26;
                }
                if (!Title && !Field && RetroItems.Draw(c, text, x, y-2))
                    x += 19;
                int room = Title ? 16 : Combat ? 9 : (246-x)/6;
                if (r.kind == "range" && int.TryParse(r.value, out int volume))
                {
                    room = (141 - x) / 6;
                    for (int j = 0; j < 20; j++)
                        c.Rect(144+j*5, y+3, 4, 7, j * 5 < volume ? Cyan : 0x00);
                }
                c.Text(x, y, Fit(text, room), ink);
            }
        }

        private void Detail(NesCanvas c, float time)
        {
            int y = Field ? 22 : ModalDetailY;
            int h = Field ? 12+14*Math.Min(DetailLines, lines.Count) : 223-y;
            c.Window(Field ? 8 : 0, y, Field ? 240 : 256, h, Cyan);
            int x = Field ? 18 : 9;
            bool illustrated = !Field && (actor != null || item != null);
            if (illustrated)
            {
                if (item != null) RetroItems.Draw(c, caption, 8, y+21, 2);
                else RetroCast.Draw(c, null, actor, 23, y+54, 32, RetroCast.IsEnemy(actor), time);
                x = 49;
            }
            if (lines.Count == 0)
            {
                c.Text(x, y+10, Fit(caption, (248-x)/6), Gold);
                if (Focus?.disabled == true) c.Text(x, y+29, "当前无法使用", Grey);
            }
            for (int i = 0; i < DetailLines && i + leaf * DetailLines < lines.Count; i++)
                c.Text(x, y+5+i*14, lines[i + leaf*DetailLines], Focus?.preview == true && leaf == 0 && i == 0 ? Gold : Paper);
        }
    }
}
