using System;
using System.Collections.Generic;
using RaidPartyManager.Domain;
using UnityEngine;

namespace RaidPartyManager.Presentation
{
    internal sealed partial class RetroScreen
    {
        private Handbook handbook;
        private BattlePrototype readingBattle;

        private void OpenHandbook()
        {
            handbook = new Handbook(this);
            if (battle != null && battle.BeginReadingHelp()) readingBattle = battle;
            GameAudio.Play(SoundCue.UiCardSelect, .38f);
        }

        internal void CloseHandbook()
        {
            if (readingBattle != null) readingBattle.EndReadingHelp();
            readingBattle = null;
            handbook = null;
        }

        // A local reader. It cannot call any of the game commands behind it.
        private sealed partial class Handbook
        {
            internal static readonly string[] Names =
                { "当前", "战斗", "状态", "性格", "特性", "员工", "装备", "技能", "旅程" };
            private static readonly string[] Icons =
                { "回春铃", "冲城盾击", "盛气药水", "合奏乐谱", "蜂刺徽针", "接力指环", "铆钉圆盾", "群星合鸣", "积雨石" };
            private static readonly string[] Captions =
            {
                "手边的物品、队员与场上变化", "行动顺序、伤害与连击",
                "状态图标、叠加与解除", "十种口吻，同一件心事",
                "每种特性的条件和效果", "六项属性、业绩和目标",
                "穿戴、合成与已见装备", "能量、学书与已见技能",
                "行程、交易和队员成长"
            };

            private const int Columns = 2, SheetSize = 6, BodyHeight = 6;
            private sealed class Topic
            {
                internal string Name, Body, Tag, Icon;
                internal StatusKind? Status;
                internal CharacterDefinition Unit;
            }

            private readonly List<Topic>[] chapters = Array.ConvertAll(Names, _ => new List<Topic>());
            private readonly int[] bookmarks = new int[Names.Length];
            private readonly List<(string text, int ink)> copy = new();
            internal bool Index { get; private set; }
            internal int Chapter { get; private set; }
            private List<Topic> List => chapters[Chapter];
            private int TopicIndex => bookmarks[Chapter];
            private int Sheet => TopicIndex / SheetSize;
            internal int Sheets => Index ? 1 : (List.Count + SheetSize - 1) / SheetSize;
            private int paragraph;
            private int Parts => Math.Max(1, (copy.Count + BodyHeight - 1) / BodyHeight);
            internal bool More => !Index && Parts > 1;

            internal Handbook(RetroScreen owner)
            {
                Capture(owner);
                bool contextual = chapters[0].Count > 0;
                RulesAndControls();
                ConditionsAndCrew();
                Catalogue(owner);
                Index = !contextual;
                if (contextual) Select(0);
            }

            private void Add(int chapter, string name, string body, string tag = null, string icon = null,
                StatusKind? status = null) =>
                chapters[chapter].Add(new Topic { Name = name, Body = body, Tag = tag, Icon = icon, Status = status });

            private void Open(int chapter)
            {
                Chapter = chapter;
                Index = false;
                Select(bookmarks[chapter]);
            }

            private void Select(int row)
            {
                bookmarks[Chapter] = row;
                paragraph = 0;
                copy.Clear();
                foreach (string raw in List[row].Body.Split('\n'))
                {
                    bool aside = raw.StartsWith("※", StringComparison.Ordinal);
                    string line = raw.Trim();
                    while (line.Length != 0)
                    {
                        int n = Prefix(line, 38);
                        // Keep punctuation with the preceding character and keep numbers intact.
                        if (n < line.Length)
                        {
                            if ("。，、！？）」。%".IndexOf(line[n]) >= 0) n--;
                            while (n > 1 && char.IsDigit(line[n]) && char.IsDigit(line[n-1])) n--;
                        }
                        copy.Add((line.Substring(0, n), aside ? Cyan : Paper));
                        line = line.Substring(n).TrimStart();
                    }
                }
            }

            private void Turn(int delta)
            {
                int next = (Sheet + delta + Sheets) % Sheets;
                Select(Math.Min(next * SheetSize + TopicIndex % SheetSize, List.Count - 1));
            }

            internal bool Press(KeyCode key)
            {
                if (key == KeyCode.H) return false;
                if (key is KeyCode.E or KeyCode.Escape or KeyCode.X or KeyCode.Backspace)
                {
                    if (Index) return false;
                    Index = true;
                    return true;
                }
                int n = key >= KeyCode.Alpha1 && key <= KeyCode.Alpha9 ? key - KeyCode.Alpha1 :
                    key >= KeyCode.Keypad1 && key <= KeyCode.Keypad9 ? key - KeyCode.Keypad1 : -1;
                if (n >= 0) { Open(n); return true; }
                if (key is KeyCode.Return or KeyCode.KeypadEnter or KeyCode.Z or KeyCode.Q or KeyCode.Space)
                {
                    if (Index) Open(Chapter);
                    else if (More) paragraph = (paragraph + 1) % Parts;
                    return true;
                }
                int change = key switch
                {
                    KeyCode.W => Index ? -3 : -Columns,
                    KeyCode.S => Index ? 3 : Columns,
                    KeyCode.A => -1, KeyCode.D => 1, _ => 0
                };
                int page = key switch
                {
                    KeyCode.LeftArrow or KeyCode.UpArrow or KeyCode.PageUp => -1,
                    KeyCode.RightArrow or KeyCode.DownArrow or KeyCode.PageDown => 1, _ => 0
                };
                if (Index)
                    Chapter = (Chapter + change + page + Names.Length) % Names.Length;
                else if (page != 0 && Sheets > 1) Turn(page);
                else if (key is KeyCode.W or KeyCode.S)
                {
                    // The last shelf may hold only a left-hand entry.
                    int rows = (List.Count + Columns - 1) / Columns;
                    int row = (TopicIndex / Columns + change / Columns + rows) % rows;
                    Select(Math.Min(row * Columns + TopicIndex % Columns, List.Count - 1));
                }
                else if (change != 0) Select((TopicIndex + change + List.Count) % List.Count);
                return true;
            }

            internal bool Click(int x, int y)
            {
                if (y < 25 && x >= 185) return Press(KeyCode.E);
                if (Index)
                {
                    if (x >= 5 && x < 251 && y >= 32 && y < 212)
                        Open((y - 32) / 60 * 3 + (x - 5) / 82);
                    return true;
                }
                if (y >= 28 && y < 91)
                {
                    int i = Sheet * SheetSize + (y - 28) / 21 * Columns + (x < 128 ? 0 : 1);
                    if (i < List.Count) Select(i);
                }
                else if (y >= 219 && Sheets > 1 && (x < 70 || x >= 186)) Turn(x < 70 ? -1 : 1);
                else if (More && y >= 96) Press(KeyCode.Q);
                return true;
            }

            internal void Draw(NesCanvas c)
            {
                // At 256 x 240, every rule fits in the same six-line reading area.
                c.Rect(0, 0, 256, 24, 0x01);
                RetroItems.Draw(c, "破晓前奏", 6, 4);
                c.Text(27, 5, "讨伐手册", Gold);
                c.Text(89, 5, Index ? "目录" : $"{Chapter+1}  {Names[Chapter]}", Paper);
                c.Text(195, 5, Index ? "H 关闭" : "E 目录", Cyan);
                c.Rect(0,23,256,1,0x11);
                if (Index)
                {
                    for (int i = 0; i < Names.Length; i++)
                    {
                        int x = 5 + 82*(i%3), y = 32 + 60*(i/3);
                        bool here = i == Chapter;
                        c.Window(x, y, 80, 56, here ? Gold : 0x11, here ? 0x01 : Ink);
                        c.Text(x + 6,y + 6,(i+1).ToString(),here ? Gold : Grey);
                        RetroItems.Draw(c, Icons[i], x + 24, y + 3, 2);
                        c.Text(x + 28,y + 36,Names[i],here ? Gold : Paper);
                    }
                    c.Centre(219,Captions[Chapter],Cyan);
                    return;
                }

                int first = Sheet * SheetSize;
                for (int k = 0; k < SheetSize && first+k < List.Count; k++)
                {
                    int x = 4 + (k%Columns)*125, y = 28 + (k/Columns)*21;
                    int i = first + k;
                    bool here = i == TopicIndex;
                    if (here)
                    {
                        c.Rect(x, y, 123, 19, 0x01);
                        Cursor(c, x + 2, y + 3, Gold);
                    }
                    c.Text(x+14, y+3, Fit(List[i].Name, 17), here ? Gold : Paper);
                }
                var entry = List[TopicIndex];
                c.Window(2, 94, 252, 123, 0x11);
                if (entry.Unit is { } hero)
                    RetroCast.Draw(c, hero.Id, hero.Name, 17, 117, 17, false, 0, super: hero.IsSuper);
                else if (entry.Status is { } status) RetroBattle.DrawReferenceSymbol(c, status, 10, 102);
                else RetroItems.Draw(c, entry.Icon ?? Icons[Chapter], 9, 101);
                string title = Fit(entry.Name, 25);
                c.Text(30,103,title,Gold);
                if (entry.Tag != null)
                {
                    int space = 244 - 35 - c.Width(title);
                    string note = Fit(entry.Tag, Math.Max(2, space / 6));
                    c.Text(244-c.Width(note),103,note,Cyan);
                }
                c.Rect(10,120,236,1,0x0c);
                for (int i = 0; i < BodyHeight; i++)
                {
                    int j = paragraph * BodyHeight + i;
                    if (j >= copy.Count) break;
                    c.Text(12, 124 + i*15, copy[j].text, copy[j].ink);
                }
                if (Sheets > 1)
                {
                    c.Text(7,222,"← 上页",Cyan);
                    c.Text(202,222,"下页 →",Cyan);
                }
                c.Centre(222,More ? $"Q 续读 {paragraph+1}/{Parts}" : $"{Sheet+1} / {Sheets}",More ? Gold : Grey);
            }
        }
    }
}
