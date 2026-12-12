using System;
using System.Collections.Generic;
using System.Linq;
using RaidPartyManager.Domain;
using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    internal sealed partial class RetroScreen
    {
        private VisualElement finale;
        // Each live bag cell has its own command ID, even for identical items.
        private int pickedItemId;
        private string assignedSlot;
        private string loadoutHint;
        private float rejectedUntil;

        private static bool IsLoadoutCell(DeskControl row) => row.kind == "slot" || row.section == "pack-items";
        private static bool IsBookCell(DeskControl row) => row.element.StartsWith("book-cell-", StringComparison.Ordinal);

        private void SyncLoadout()
        {
            var item = rows.Find(r => r.section == "pack-items" && r.id == pickedItemId);
            var slot = rows.Find(r => r.kind == "slot" && r.selected);
            if (item == null) pickedItemId = 0;
            else item.selected = true;
            if (item == null && slot == null) { loadoutHint = null; return; }
            if (Time.unscaledTime < rejectedUntil) return;
            if (item != null) loadoutHint = IsBookCell(item) ? "请选择技能槽" : "请选择装备槽";
            else loadoutHint = slot.section == "learned" ? "请选择技能书" : "请选择装备";
        }

        private void PickLoadoutCell(DeskControl row)
        {
            var popup = root.Q<CharacterEquipmentPopup>();
            if (popup == null) return;
            rejectedUntil = 0;
            bool fromBag = row.section == "pack-items";
            var item = fromBag ? row : rows.Find(r => r.id == pickedItemId);
            var slot = fromBag ? rows.Find(r => r.kind == "slot" && r.selected) : row;
            if (slot == null)
            {
                pickedItemId = pickedItemId == row.id ? 0 : row.id;
                GameAudio.Play(SoundCue.UiCardSelect, .43f);
                return;
            }
            if (item == null || (slot.section == "learned") != IsBookCell(item))
            {
                // Selecting a different slot type opens the matching backpack tab.
                pickedItemId = 0;
                if (slot.selected) popup.DeselectSlotInRetro();
                else Run(slot);
                return;
            }
            spent = true;
            if (popup.TryAssignInRetro(item.element, slot.element))
            {
                pickedItemId = 0;
                assignedSlot = slot.element;
            }
            else
            {
                loadoutHint = slot.section == "learned" ? "无法学习此技能" : "无法穿戴此装备";
                rejectedUntil = Time.unscaledTime + 1.5f;
                GameAudio.Play(SoundCue.UiRestricted, .45f);
            }
        }

        // The cursor and selection have their own markers so neither hides ownership.
        private static readonly int[] SeatColors = { 0x21, 0x2b, 0x38, 0x23, 0x26, 0x25, 0x2c, 0x27, 0x29, 0x32 };
        private static int SeatColor(int seat) => SeatColors[(seat - 1) % SeatColors.Length];
        private static string SeatLabel(int seat) => seat <= Rules.Positions ? "阵" + seat : "备" + (seat - Rules.Positions);

        private static void DrawSeat(NesCanvas c, int x, int y, int seat)
        {
            if (seat == 0) { c.Text(x+8, y+1, "-", Grey); return; }
            int color = SeatColor(seat);
            c.Rect(x+1, y, 20, 14, color);
            c.Rect(x, y+1, 22, 12, color);
            c.Text(x+2, y+1, SeatLabel(seat), Ink);
        }

        private readonly List<Cell> grid = new();
        private readonly struct Cell
        {
            internal readonly int I, X, Y, W, H;
            internal readonly string Text;
            internal int Middle => X + W/2;
            internal Cell(int i, int x, int y, int w, int h, string text)
            {
                I=i; X=x; Y=y; W=w; H=h; Text=text;
            }
        }

        // Keep the actual action IDs even when two commands share a single line.
        // A new or unknown layout always gets the scrollable command window.
        private void ArrangeGrid()
        {
            grid.Clear();
            if (rows.Count == 0) return;
            if (cardTable != null) { ArrangeTableGrid(); return; }
            void Put(DeskControl r, int x, int y, int w, int h, string label = "")
                => grid.Add(new Cell(rows.IndexOf(r), x, y, w, h, label));

            if (page == "party-editor")
            {
                var members = rows.Where(r => r.kind == "portrait").OrderBy(r => r.seat).ToArray();
                if (members.Length > 6) return;
                for (int i = 0; i < members.Length; i++)
                {
                    var member = members[i];
                    string name = member.label.Replace("打开", "").Replace("的面板和背包", "");
                    var stats = state.members.Find(m => m.position == member.seat);
                    string hp = stats == null ? "" : "  HP " + stats.hp + "/" + stats.maxHp;
                    Put(member, 7, 22+i*19, 187, 18, name + hp);
                    var move = rows.Find(r => r.kind == "move" && r.section == member.section);
                    if (move != null) Put(move, 196, 22+i*19, 52, 18, "换位");
                }
                foreach (var r in rows.Where(r => r.kind is not ("move" or "portrait")))
                    Put(r, 7, 136, 241, 16, r.label);
                if (rows.Count - grid.Count != 0 || grid.Count(g => g.Y == 136) > 1) grid.Clear();
            }
            else if (page == "starter-draft" && rows.Count == 6)
            {
                for (int i=0;i<4;i++)
                {
                    var r = rows[i];
                    Put(r, 7 + (i%2)*122, 24 + i/2*53, 120, 49, r.label.Split('·')[0].Trim());
                }
                Put(rows[4], 7, 134, 120, 17, rows[4].label);
                Put(rows[5], 129, 134, 120, 17, rows[5].label);
            }
            else if (page == "loadout-popup")
            {
                int n=0, tab=0, slot=0, pageButton=0, bagIndex=0, book=0;
                int width = 240 / Math.Max(1, rows.Count(r => r.kind == "slot"));
                if (width < 18) return;
                foreach (var r in rows)
                {
                    if (r.section == "member-tabs") Put(r, 8 + 40*n++, 22, 38, 17);
                    else if (r.section == "detail-tabs")
                        Put(r, 8 + 120*tab++, 41, 118, 16, r.label);
                    else if (r.kind == "slot") Put(r, 8 + width*slot++, 60, width-1, 20);
                    else if (r.kind == "unequip") Put(r, 8 + width*(slot-1), 80, width-1, 13, "卸");
                    else if (r.section == "pack-tabs") Put(r, 8 + 58*book++, 94, 55, 16, r.label);
                    else if (r.section == "pack") Put(r, 146 + 52*pageButton++, 94, 51, 16, r.label);
                    else if (r.section == "pack-items")
                    {
                        Put(r, 8 + bagIndex%8*30, 112 + bagIndex/8*20, 28, 19);
                        bagIndex++;
                    }
                }
                if (n>6 || tab>2 || bagIndex>16 || pageButton>2 || book>2) grid.Clear();
            }
            if (grid.Count != rows.Count) grid.Clear();
        }

        private string GridDescription(DeskControl r)
        {
            if (page == "party-editor")
            {
                if (r.kind == "move") return r.label + "\n选择一个出战位置或替补席。";
                if (r.kind != "portrait") return "选择队员查看装备和技能。\n移到右列可以调整站位。";
                var member = state.members.Find(m => m.position == r.seat);
                if (member == null) return r.label;
                return member.name + "   能量 " + member.energy + "/" + member.capacity +
                    "\n装备  " + Join(member.equipment) + "\n技能  " + Join(member.skills);

                static string Join(string[] list)
                {
                    var text = string.Join("、", (list ?? Array.Empty<string>()).Where(s => s != "空槽"));
                    return text.Length == 0 ? "无" : text;
                }
            }
            if (page == "starter-draft")
            {
                var tokens = r.label.Split('·');
                if (index >= 4 || tokens.Length < 3) return string.Join("  ", notes);
                return tokens[2].Trim().Replace("攻击 ", "攻").Replace("防御 ", "防")
                    .Replace("特防 ", "特").Replace("生命 ", "HP") + "\n" + string.Join("·", tokens.Skip(3)).Trim();
            }
            if (r.kind is "item" or "inspect" or "slot" or "unequip")
                return (r.seat > 0 ? SeatLabel(r.seat) + "  " : "") + r.label + "\n" + r.detail;
            var active = rows.Find(t => t.section == "member-tabs" && t.selected)?.label;
            if (r.section == "member-tabs" && !r.selected) return "切换队员  " + r.label;
            if (root.Q("party-guide-hint") != null && !FirstRunGuide.Prepared)
                return "选中物品和对应槽位即可装配。\n先选哪一个都可以，按 Q 确定。\n按 E 可返回队伍编辑。";
            if (state.controls.Exists(s => s.kind == "ratings"))
                return string.Join("\n", state.controls.Where(t => t.section is "dossier-thoughts" or "dossier-goals")
                    .Select(t => t.label + (t.kind == "goal" ? "  " + t.value : "")));
            string stats = string.Join("  ", state.controls.Where(t => t.kind == "note" &&
                t.section == "profile" && !t.label.StartsWith("被动")).Select(t => t.label));
            string text = string.Join("\n", state.controls.Where(t => t.kind == "note" &&
                (t.label.StartsWith("特性") || t.label.StartsWith("被动"))).Select(t => t.label));
            return active + "\n" + stats + "\n" + text;
        }

        private void NavigateGrid(int delta, bool horizontal)
        {
            var from = grid.Find(cell => cell.I == index);
            var group = grid.Where(g => g.Y == from.Y).OrderBy(g => g.X).ToList();
            if (horizontal && group.Count > 1)
                index = group[(group.IndexOf(from)+delta+group.Count)%group.Count].I;
            else if (horizontal) { Turn(delta); return; }
            else
            {
                var linesY = grid.Select(cell => cell.Y).Distinct().OrderBy(y => y).ToList();
                int destY = linesY[(linesY.IndexOf(from.Y)+delta+linesY.Count)%linesY.Count];
                index = grid.Where(g => g.Y == destY).OrderBy(g => Math.Abs(g.Middle-from.Middle)).First().I;
            }
            leaf=0;
            GameAudio.Play(SoundCue.UiHover,.44f);
            Describe();
        }

        private void ClickGrid(int x, int y)
        {
            if (cardTable != null ? y >= TableInfoY && y < TableOptionsY : y >= 155)
            {
                Turn(x < 128 ? -1 : 1);
                return;
            }
            foreach (var cell in grid)
            {
                if (x < cell.X || x >= cell.X+cell.W || y < cell.Y || y >= cell.Y+cell.H) continue;
                bool again = index == cell.I;
                index = cell.I;
                Describe();
                if (again || IsLoadoutCell(Focus) || Focus.kind is "portrait" or "move" or "inspect" ||
                    Focus.section is "detail-tabs" or "member-tabs" or "pack" or "pack-tabs") Confirm();
                return;
            }
        }

        private void DrawGrid(NesCanvas c, float time)
        {
            if (cardTable != null) DrawCardTable(c);
            else c.Window(0, 16, 256, 141);
            foreach (var tile in grid)
            {
                var r = rows[tile.I];
                bool here = tile.I == index;
                int paper = r.disabled ? Grey : here ? Gold : r.selected ? 0x2a : Paper;
                int ink = here ? 0x01 : r.selected ? 0x0b : Ink;
                int y = tile.Y, x = tile.X, mid = tile.Middle;
                c.Rect(x,y,tile.W,tile.H,ink);
                if (page == "starter-draft" && tile.I < 4)
                {
                    string who = RetroCast.Match(r.label);
                    RetroCast.Draw(c, null, who, x+22, y+40, 31, false, time);
                    c.Text(x+43,y+9,Fit(tile.Text,12),paper);
                    var parts = r.label.Split('·');
                    if (parts.Length > 1) c.Text(x+43,y+27,Fit(parts[1].Trim(), 11),r.selected?Gold:Cyan);
                    if (r.selected) c.Text(x+100,y+27,"*",Gold);
                    if (here) Cursor(c,x+1,y+18,Gold);
                }
                else if (r.section == "member-tabs")
                {
                    DrawSeat(c, x+10, y+1, r.seat);
                    if (r.selected) c.Rect(x+10,y+16,22,1,Paper);
                    if (here) Cursor(c,x+1,y+2,Gold);
                }
                else if (r.kind == "slot" || r.section == "pack-items")
                {
                    int line = here ? Gold : r.selected ? 0x2a : r.seat > 0 ? SeatColor(r.seat) : r.section == "learned" ? 0x27 : Grey;
                    c.Rect(x,y,tile.W,tile.H,line);
                    int m = here ? 2 : 1;
                    c.Rect(x+m,y+m,tile.W-2*m,tile.H-2*m,here ? 0x11 : 0x0c);
                    if (!RetroItems.Draw(c, r.label, mid-8,y+2))
                        c.Text(mid-3,y+4,r.section == "learned" ? "S" : "-",line);
                    if (r.seat > 0)
                    {
                        if (tile.W >= 26) c.Rect(x+tile.W-5, y+3, 3, tile.H-6, SeatColor(r.seat));
                        else c.Rect(x+tile.W-1, y+3, 1, tile.H-6, SeatColor(r.seat));
                    }
                    if (here && tile.W >= 26) Cursor(c, x+1, y+3, Gold);
                    if (r.selected) c.Rect(x+2,y,tile.W-4,2,0x2a);
                }
                else
                {
                    int off = r.kind == "portrait" ? 55 : tile.W > 40 ? 11 : 0;
                    string title = Fit(tile.Text,(tile.W-off)/6);
                    if (r.kind == "portrait")
                    {
                        RetroCast.Draw(c, null, RetroCast.Match(r.label), x+19,y+17,17,false,time);
                        DrawSeat(c, x+29, y+2, r.seat);
                    }
                    int left = r.kind == "portrait" ? x+off : mid-c.Width(title)/2;
                    c.Text(left,y+(tile.H-12)/2,title,paper);
                    if (here && tile.W >= 30) Cursor(c,x+2,y+(tile.H-12)/2,Gold);
                }
            }
            if (cardTable != null) return;
            if (page == "loadout-popup")
            {
                var chart = state.controls.Find(t => t.kind == "ratings");
                if (chart != null)
                {
                    for (int i=0; i<chart.ratings.Length && i<6;i++)
                    {
                        int x=9+i%2*120, y=62+i/2*15;
                        var stat=chart.ratings[i];
                        c.Text(x,y,Fit(stat.label,10),Paper);
                        for (int k=0;k<5;k++) c.Rect(x+63+k*9,y+2,7,8,k<stat.value?0x2a:0x00);
                    }
                    int metric=0;
                    foreach (var t in state.controls)
                    {
                        if (t.kind != "metric") continue;
                        c.Text(9+metric%2*120,108+metric/2*15,Fit(t.label+" "+t.value,19),Cyan);
                        metric++;
                    }
                }
                else
                {
                    var p = state.controls.Find(r => r.kind=="note" && r.section=="pack" && r.label.Contains("/"));
                    if (p != null) c.Text(120,96,Fit(p.label,4),Grey);
                }
            }
            c.Window(0,157,256,66,Cyan);
            int accent = Focus.seat > 0 ? SeatColor(Focus.seat) : Gold;
            for (int i=0; i<4 && i+leaf*4<lines.Count; i++)
                c.Text(9,162+i*14,lines[i+leaf*4],i==0?accent:Paper);
            if (Leaves>1) c.Text(216,210,(leaf+1)+"/"+Leaves,Cyan);
        }

        private string BookText()
        {
            var words = state.controls.Where(r => r.kind == "note").Select(r => r.label).ToList();
            int at = words.IndexOf("基础面板");
            if (at >= 0 && at+8 < words.Count)
            {
                string stats = words[at+1]+words[at+2]+"  "+words[at+3]+words[at+4]+"\n"+
                               words[at+5]+words[at+6]+"  "+words[at+7]+words[at+8];
                words.RemoveRange(at,9);
                words.Insert(at,stats);
            }
            return string.Join("\n",words.Where(s => s != caption));
        }

        private void DrawBook(NesCanvas c, float time)
        {
            c.Window(0,17,256,122,Cyan);
            c.Window(0,143,256,79);
            c.Rect(66,22,1,110,Cyan);
            if (actor != null) RetroCast.Draw(c,actor,actor,34,84,48,RetroCast.IsEnemy(actor),time);
            else if (item != null) RetroItems.Draw(c,caption,11,36,3);
            string name = Fit(caption,16);
            int split = Prefix(name,8);
            c.Text(10,91,name.Substring(0,split),Gold);
            c.Text(10,106,name.Substring(split),Gold);
            for (int i=0; i<8 && i+leaf*8<lines.Count; i++)
                c.Text(72,22+i*14,lines[i+leaf*8],i==0?Gold:Paper);
            if (Leaves>1) c.Text(210,132,(leaf+1)+"/"+Leaves,Gold);
        }

        private void PartyHealth(NesCanvas c)
        {
            c.Window(90, 159, 166, 64, Cyan);
            foreach (var member in state.members)
            {
                if (string.IsNullOrEmpty(member.name)) continue;
                int y = 164 + (member.position - 1) * 14;
                int hp = Math.Max(0, member.hp);
                int ink = hp == 0 ? Grey : hp * 4 <= member.maxHp ? 0x26 : Paper;
                c.Text(97, y, member.position.ToString(), SeatColor(member.position));
                c.Text(109, y, Fit(member.name, 12), hp == 0 ? Grey : Paper);
                string value = $"HP {hp}/{member.maxHp}";
                c.Text(249 - c.Width(value), y, value, ink);
            }
        }

        private void Ending(NesCanvas c, float time)
        {
            RetroScenery.Draw(c,"MainMenu",1,time);
            c.Window(15,40,226,96,Gold);
            c.Centre(53,"讨伐成功",Gold,2);
            c.Centre(90,"感谢游玩",Paper,2);
            var award=finale.Q("audience-award-caption");
            if (award == null) return;
            c.Window(0,148,256,88);
            int y=155;
            foreach (var line in award.Query<Label>().ToList())
            {
                string text=line.text;
                while (!string.IsNullOrEmpty(text) && y<222)
                {
                    int n=Prefix(text,38);
                    c.Centre(y,text.Substring(0,n),y==155?Gold:Paper);
                    text=text.Substring(n);
                    y+=15;
                }
            }
        }
    }
}
