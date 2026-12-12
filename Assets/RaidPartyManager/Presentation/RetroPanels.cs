using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    internal sealed partial class RetroScreen
    {
        private VisualElement finale;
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
            void Put(DeskControl r, int x, int y, int w, int h, string label = "")
                => grid.Add(new Cell(rows.IndexOf(r), x, y, w, h, label));

            if (page == "party-editor")
            {
                var members = rows.Where(r => r.kind == "portrait")
                    .OrderBy(r => r.section, StringComparer.Ordinal).ToArray();
                if (members.Length > 6) return;
                for (int i = 0; i < members.Length; i++)
                {
                    var member = members[i];
                    string tag = member.section.StartsWith("reserve-") ? "备" : "阵";
                    int pos = member.section[^1] - '0';
                    string name = member.label.Replace("打开", "").Replace("的面板和背包", "");
                    var stats = tag == "阵" ? state.members.Find(m => m.position == pos) : null;
                    string hp = stats == null ? "" : "  HP " + stats.hp + "/" + stats.maxHp;
                    Put(member, 7, 22+i*19, 187, 18, tag + pos + " " + name + hp);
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
                    if (r.section == "member-tabs") Put(r, 8 + 40*n++, 22, 38, 17, n.ToString());
                    else if (r.section == "detail-tabs" || r.label is "关闭" or "返回")
                        Put(r, 8 + 82*tab++, 41, 80, 16, r.label);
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
                if (n>6 || tab>3 || bagIndex>16 || pageButton>2 || book>2) grid.Clear();
            }
            if (grid.Count != rows.Count) grid.Clear();
        }

        private string GridDescription(DeskControl r)
        {
            if (page == "party-editor")
            {
                if (r.kind == "move") return r.label + "\n选择一个出战位置或替补席。";
                if (r.kind != "portrait") return "选择队员查看装备和技能。\n移到右列可以调整站位。";
                var member = state.members.Find(m => m.position == r.section[^1]-'0' && !r.section.StartsWith("reserve-"));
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
                return r.label + "\n" + (r.detail ?? (r.kind == "slot" ? "确定后到下方背包选择物品。" : ""));
            var active = rows.Find(t => t.section == "member-tabs" && t.selected)?.label;
            if (r.section == "member-tabs" && !r.selected) return "切换队员  " + r.label;
            if (root.Q("party-guide-hint") != null && !FirstRunGuide.Prepared)
                return "选中银色装备槽或金色技能槽，\n按 Z 再到背包选择物品。\n按 X 可返回队伍编辑。";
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
            if (y >= 155) { Turn(x < 128 ? -1 : 1); return; }
            foreach (var cell in grid)
            {
                if (x < cell.X || x >= cell.X+cell.W || y < cell.Y || y >= cell.Y+cell.H) continue;
                bool again = index == cell.I;
                index = cell.I;
                Describe();
                if (again || Focus.kind is "slot" or "portrait" or "move" or "inspect" ||
                    Focus.section is "detail-tabs" or "member-tabs" or "pack" or "pack-tabs") Confirm();
                return;
            }
        }

        private void DrawGrid(NesCanvas c, float time)
        {
            c.Window(0, 16, 256, 141);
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
                else if (r.kind == "slot" || r.section == "pack-items")
                {
                    int line = here ? 0x38 : r.selected ? 0x2a : r.section == "learned" ? 0x27 : 0x10;
                    c.Rect(x,y,tile.W,tile.H,line);
                    int m = here ? 2 : 1;
                    c.Rect(x+m,y+m,tile.W-2*m,tile.H-2*m,here ? 0x11 : 0x0c);
                    if (!RetroItems.Draw(c, r.label, mid-8,y+2))
                        c.Text(mid-3,y+4,r.section == "learned" ? "S" : "-",line);
                    if (here && tile.W >= 26) Cursor(c, x+1, y+3, Gold);
                }
                else
                {
                    int off = r.kind == "portrait" ? 29 : tile.W > 40 ? 11 : 0;
                    string title = Fit(tile.Text,(tile.W-off)/6);
                    if (r.kind == "portrait")
                        RetroCast.Draw(c, null, RetroCast.Match(r.label), x+19,y+17,17,false,time);
                    int left = r.kind == "portrait" ? x+off : mid-c.Width(title)/2;
                    c.Text(left,y+(tile.H-12)/2,title,paper);
                    if (here && tile.W >= 30) Cursor(c,x+2,y+(tile.H-12)/2,Gold);
                }
            }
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
            for (int i=0; i<4 && i+leaf*4<lines.Count; i++)
                c.Text(9,162+i*14,lines[i+leaf*4],i==0?Gold:Paper);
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

        // The storyteller has three flat inks and a black silhouette, including
        // her hat. A talk cycle and blink are driven by the live commentary.
        private static readonly string[] Narrator =
        {
            "     ######     ","    #rr+++r#    ","    #rrr++r#    ","    #++++++#    ",
            "  ###rrrrrr###  "," #++++++++++++# ","  ##rrr+rrrr##  ","  #rr+++++rrr#  ",
            "  #r+o#oo#o+r#  ","  #r+oooooo+r#  ","  #rr#oooo#rr#  ","   ###+oo+###   ",
            "    #r++++r#    ","   #r++rr++r#   ","   #rr+oo+rr#   ","  #rr+#++#+rr#  ",
            "  #oo#rrrr#oo#  ","   ##r+rr+r##   ","   #r+rrrr+r#   ","  #rr++++++rr#  ",
            "  ############  ","    #++##++#    ","    ########    "
        };

        private static void Teller(NesCanvas c,int x,int feet,float time,bool standing)
        {
            int tick=(int)(time*7);
            int scale=standing?1:2;
            int y=feet-(standing?23:12)*scale-((tick/4)&1);
            for(int j=0;j<(standing?23:12);j++)
            for(int i=0;i<16;i++)
            {
                char dot=Narrator[j][i];
                if(dot==' ') continue;
                if(j==8 && tick%25==2 && i is 6 or 9) dot='o';
                if(j==10 && !standing && tick%2==1 && i is 7 or 8) dot='#';
                c.Rect(x+(i-8)*scale,y+j*scale,scale,scale,
                    dot switch { 'r'=>0x16, '+'=>0x27, 'o'=>0x37, _=>Ink });
            }
        }

        private void Commentary(NesCanvas c,float time)
        {
            c.Window(90,159,166,64,Cyan);
            if (string.IsNullOrWhiteSpace(narrator))
            {
                Teller(c,116,203,time,false);
                c.Text(142,175,"讨伐队",Gold);
                c.Text(142,193,Fit(state.top?.LastOrDefault(),16),Paper);
                return;
            }
            int pos = 0;
            for (int i=0;i<4 && pos<narrator.Length;i++)
            {
                string rest=narrator.Substring(pos);
                int n=Prefix(rest,25);
                c.Text(98,164+i*14,i==3?Fit(rest,25):rest.Substring(0,n),i==0?Gold:Paper);
                pos+=n;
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
