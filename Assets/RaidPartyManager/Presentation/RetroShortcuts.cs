using System;
using System.Collections.Generic;
using UnityEngine;

namespace RaidPartyManager.Presentation
{
    internal sealed partial class RetroScreen
    {
        internal const int Wing = 85;
        internal bool Dealing => deal != null;
        private bool Adjustable => Focus?.kind is "range" or "select";
        private bool ListPages => grid.Count == 0 && rows.Count > Count;
        private bool SeatKeys => grid.Count > 0 && page is "party-editor" or "loadout-popup";
        private readonly List<(RectInt bounds, KeyCode key)> guideButtons = new(24);

        // A real page in an inventory or open book takes precedence over its text.
        // The codex contents, like other long menus, are paged locally.
        private DeskControl PageButton(int direction)
        {
            bool next = direction > 0;
            string name = page switch
            {
                "loadout-popup" => next ? "bag-next" : "bag-previous",
                "character-codex" when reading => next ? "codex-next-page" : "codex-prev-page",
                "party-editor" => next ? "reserve-next" : "reserve-prev",
                "crew-contract" => next ? "next-payments" : "previous-payments",
                _ => null
            };
            return name == null ? null : rows.Find(r => r.element == name);
        }

        private void FlipPage(int delta)
        {
            var target = PageButton(delta);
            if (target != null || PageButton(-delta) != null)
            {
                if (target != null && !target.disabled) Run(target);
                return;
            }
            if (ListPages)
            {
                int pages = (rows.Count + Count - 1) / Count;
                int first = ((index / Count + delta + pages) % pages) * Count;
                index = Math.Min(first + index % Count, rows.Count - 1);
                leaf = 0;
                Describe();
                GameAudio.Play(SoundCue.UiPageTurn, .40f);
            }
            else if (Combat || Leaves > 1) Turn(delta);
        }

        private static int Digit(KeyCode key)
        {
            int number = (int)key - (int)KeyCode.Alpha0;
            if (number is >= 1 and <= 9) return number;
            number = (int)key - (int)KeyCode.Keypad0;
            return number is >= 1 and <= 9 ? number : 0;
        }

        // Derive the legend and activation from the same post-sort, post-filter rows.
        // Never renumber a disabled action or use the wrong page's ID.
        private int NumberRow(int digit)
        {
            if (SeatKeys)
                return rows.FindIndex(r => r.seat == digit &&
                    (page == "party-editor" ? r.kind == "portrait" : r.section == "member-tabs"));
            if (grid.Count > 0) return digit <= grid.Count ? grid[digit - 1].I : -1;
            int row = First + digit - 1;
            return digit <= Count && row < rows.Count ? row : -1;
        }

        private void ActivateNumber(int digit)
        {
            int target = NumberRow(digit);
            if (target < 0) return;
            if (rows[target].disabled) { GameAudio.Play(SoundCue.UiRestricted, .4f); return; }
            index = target;
            leaf = 0;
            Describe();
            // Opening a description should start on its first page. A volume key
            // selects the slider so the player can decide which way to adjust it.
            if (Focus.kind is not ("inspect" or "range")) Confirm();
        }

        internal KeyCode GuideKey(int x, int y)
        {
            var point = new Vector2Int(x, y);
            foreach (var button in guideButtons)
                if (button.bounds.Contains(point)) return button.key;
            return KeyCode.None;
        }

        private static string ShortName(DeskControl r)
        {
            if (r.starter != null) return r.starter.Name;
            if (r.kind == "move") return "换位";
            if (r.element == "battle-speed") return "切换倍速";
            if (r.element == "open-character-loadout") return "装备技能";
            if (r.kind == "portrait")
                return r.label.Replace("打开", "").Replace("的面板和背包", "");
            string label = r.label;
            if (label.Length > 2 && label.StartsWith("购买", StringComparison.Ordinal)) label = label[2..].Trim();
            string text = label.Split('·', '\n')[0].Trim();
            return text.Length == 0 ? label : text;
        }

        private string BackLabel => backCommand?.element switch
        {
            "open-settings" => "设置",
            "return-event-select" when scene == "Town" => "离城",
            "codex-contents" => "目录",
            "tavern-stand-up" => "离桌",
            "tavern-keep-playing" => "取消",
            _ => backCommand?.kind switch { "trade-exit" => "退出交易", "town-return" => "回城", _ => "返回" }
        };

        internal void DrawGuides(NesCanvas c)
        {
            guideButtons.Clear();
            c.Clear(Ink);
            // Free text (e.g. the codex search) must accept the literal letters Q and E.
            if (state == null || finale != null || (edit != null && Focus?.kind == "text")) return;
            int y = 43;
            Heading(0, edit == null && handbook == null ? "" : "按键", Cyan);
            if (handbook != null)
            {
                Pair(KeyCode.W, KeyCode.S, "换行");
                Pair(KeyCode.A, KeyCode.D, "横移");
                if (handbook.Sheets > 1) Pair(KeyCode.LeftArrow, KeyCode.RightArrow, "翻页");
                if (handbook.Index || handbook.More) Single(KeyCode.Q, handbook.Index ? "打开" : "续读");
                Single(KeyCode.E, handbook.Index ? "返回" : "目录");
                Single(KeyCode.H, "关闭");
                Heading(Wing, "章节", Gold);
                for (int i = 0; i < Handbook.Names.Length; i++)
                    Number(i + 1, Handbook.Names[i], i == handbook.Chapter, false);
                return;
            }
            if (edit == null)
            {
                // Leave room for both the live fight readout and the page counter.
                Cap(14, 12, 16, "H", Gold);
                c.Text(36, 14, "帮助", Gold);
                guideButtons.Add((new RectInt(2, 10, Wing - 4, 20), KeyCode.H));
            }
            if (edit != null)
            {
                Single(KeyCode.Q, "提交");
                Single(KeyCode.E, "取消");
                return;
            }
            if (deal != null)
            {
                Single(KeyCode.Q, "跳过发牌");
                Single(KeyCode.E, BackLabel);
                return;
            }
            bool exit = townExit != null, move = destinations.Count != 0;
            if (exit || move)
            {
                Pair(KeyCode.W, KeyCode.S, "选择");
                Single(KeyCode.Q, "确认");
                Single(KeyCode.E, "取消");
                Heading(Wing, exit ? "离开城镇" : "移动到", Gold);
                int count = exit ? 2 : destinations.Count;
                for (int n = 0; n < count; n++)
                    Number(n+1, exit ? (n == 0 ? "否" : "是") : SeatLabel(destinations[n].Seat),
                        exit ? exitYes == (n == 1) : to == n, false);
                return;
            }

            var prev = PageButton(-1);
            var next = PageButton(1);
            bool nativePages = prev != null || next != null;
            if (rows.Count > 1)
                Pair(KeyCode.W, KeyCode.S, grid.Count > 0 ? "换行" : "选择");
            if (Combat)
                Pair(KeyCode.LeftArrow, KeyCode.RightArrow, "翻日志", LogPage > 0, LogPage + 1 < logPages.Count);
            else if (nativePages || ListPages || Leaves > 1)
                Pair(KeyCode.LeftArrow, KeyCode.RightArrow,
                    nativePages || ListPages ? "翻页" : "读说明",
                    !nativePages || prev?.disabled == false, !nativePages || next?.disabled == false);
            if (grid.Count > 0 || Adjustable)
                Pair(KeyCode.A, KeyCode.D, grid.Count > 0 ? "横移" : "调节");
            if (Focus != null)
                Single(KeyCode.Q, Focus.kind switch
                {
                    _ when Focus.starter != null => Focus.selected ? "撤下" : "选入",
                    _ when page == "opening-kits" => Focus.opening == null ? "整备" : "开战",
                    "move" => "换位", "toggle" or "select" => "切换", "portrait" => "查看",
                    "range" => "增加", "text" or "number" => "输入", "inspect" => "查看",
                    "slot" => "选槽位", _ => "确认"
                }, !Focus.disabled);
            if (backCommand != null) Single(KeyCode.E, BackLabel, !backCommand.disabled);

            bool titleDrawn = false;
            for (int n = 1; n <= 9; n++)
            {
                int target = NumberRow(n);
                if (target < 0) continue;
                if (!titleDrawn) Heading(Wing, SeatKeys ? "切换队员" : "数字快选", Gold);
                titleDrawn = true;
                var row = rows[target];
                Number(n, ShortName(row), target == index || row.selected, row.disabled);
            }
            if (!Combat && Leaves > 1)
                Counter(0, $"说明 {leaf + 1}/{Leaves}", Cyan);
            if (ListPages)
                Counter(Wing, $"选项 {First / Count + 1}/{(rows.Count + Count - 1) / Count}", Gold);
            if (Combat && rows.Count <= 2)
                battle.DisplayReadout?.Draw(c, Wing, Time.unscaledTime, battle.DisplayBoss, battle.DisplayRound);
            else if (Focus?.huntId != null && rows.Count <= 5)
                RetroBattleReadout.Preview(c, Wing, Focus.huntId, Time.unscaledTime);
            else if (page is "victory-rewards" or "defeat-ratings" && state.mvp is { } mvp)
                RetroBattleReadout.DrawMvp(c, Wing, mvp, rows.Count, Time.unscaledTime);
            if (!Combat && y <= 137 && Focus?.stop is { } stop && AdventureFlow.Active is { } journey)
                DrawItinerary(c, journey, stop, Focus.story);
            else if (!Combat && y <= 137 && Focus?.loot != null)
                DrawOwned(c);

            void Counter(int x, string label, int color)
            {
                c.Text(x + (Wing - c.Width(label)) / 2, 219, label, color);
            }

            void Heading(int x, string label, int color)
            {
                c.Text(x + (Wing - c.Width(label)) / 2, 17, label, color);
                c.Rect(x + 9, 33, Wing - 18, 1, 0x0c);
                c.Rect(x + 39, 32, 7, 3, color);
                c.Rect(x + 41, 30, 3, 7, color);
            }
            void Cap(int x, int top, int w, string label, int color)
            {
                c.Rect(x + 1, top, w - 2, 15, color);
                c.Rect(x, top + 1, w, 13, color);
                c.Rect(x + 1, top + 1, w - 2, 12, Ink);
                c.Text(x + (w - c.Width(label)) / 2, top + 1, label, color);
            }
            void Single(KeyCode key, string text, bool enabled = true)
            {
                Cap(12, y, 16, key.ToString(), enabled ? Cyan : Grey);
                c.Text(33, y + 1, Fit(text, 8), enabled ? Paper : Grey);
                if (enabled) guideButtons.Add((new RectInt(2, y - 1, Wing - 4, 18), key));
                y += 19;
            }
            void Pair(KeyCode a, KeyCode b, string text, bool left = true, bool right = true)
            {
                Cap(3, y, 16, a == KeyCode.LeftArrow ? "←" : a.ToString(), left ? Cyan : Grey);
                Cap(21, y, 16, b == KeyCode.RightArrow ? "→" : b.ToString(), right ? Cyan : Grey);
                c.Text(42, y + 1, text, Paper);
                if (left) guideButtons.Add((new RectInt(2, y - 1, 18, 18), a));
                if (right) guideButtons.Add((new RectInt(20, y - 1, 18, 18), b));
                y += 19;
            }
            void Number(int n, string label, bool chosen, bool disabled)
            {
                int top = 43 + 19 * (n - 1);
                int ink = disabled ? Grey : chosen ? Gold : Paper;
                if (chosen && !disabled) c.Rect(Wing + 1, top - 1, Wing - 2, 17, 0x01);
                Cap(Wing + 4, top, 14, n.ToString(), disabled ? Grey : Gold);
                c.Text(Wing + 21, top + 1, Fit(label, 10), ink);
                if (!disabled) guideButtons.Add((new RectInt(Wing + 1, top - 1, Wing - 2, 18), KeyCode.Alpha0 + n));
            }
        }
    }
}
