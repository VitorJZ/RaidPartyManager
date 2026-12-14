using System;
using System.Collections.Generic;

namespace RaidPartyManager.Presentation
{
    internal sealed partial class RetroScreen
    {
        // The bottom-right window fits four rows of twelve full-width glyphs.
        // Wrap once per spoken line, independent of the command cursor and tooltips.
        private const int LogRows = 4, LogWidth = 24;
        private IReadOnlyList<(string Text, TellerMood Mood)> logSource;
        private readonly List<(string[] Lines, TellerMood Mood)> logPages = new();
        private int logged, livePage, reviewPage = -1;
        private float nextLogPage;
        private int LogPage => reviewPage >= 0 ? reviewPage : livePage;

        private void BindLog(IReadOnlyList<(string Text, TellerMood Mood)> source)
        {
            if (ReferenceEquals(logSource, source)) return;
            logSource = source;
            logPages.Clear();
            logged = livePage = 0;
            reviewPage = -1;
        }

        private void BrowseLog(int delta)
        {
            int page = LogPage + delta;
            if (page < 0 || page >= logPages.Count) return;
            // Stay on the selected entry as new lines arrive. Reaching the end resumes live tracking.
            reviewPage = page == logPages.Count - 1 ? -1 : page;
            if (reviewPage < 0) livePage = page;
            GameAudio.Play(SoundCue.UiPageTurn, .40f);
        }

        private static int LogBreak(string text)
        {
            int cut = Prefix(text, LogWidth);
            if (cut == text.Length) return cut;
            // Prefer a clause boundary if it costs no extra line. For example,
            // "盯住吞灯海蛾， / 只剩3点生命了！" keeps the amount intact.
            int width = Units(text);
            int minimum = Math.Max(LogWidth / 2, (width - 1) % LogWidth + 1);
            for (int i = cut; i > 0; i--)
                if ("，。！？、：；".Contains(text[i - 1]) && Units(text[..i]) >= minimum)
                {
                    cut = i;
                    break;
                }
            while (cut > 1 && ("，。！？、：；」）…".Contains(text[cut]) ||
                   "「（".Contains(text[cut - 1]) ||
                   char.IsDigit(text[cut - 1]) && (char.IsDigit(text[cut]) || "点层次名倍%".Contains(text[cut]))))
                cut--;
            return cut;
        }

        private void WrapLog(string text, TellerMood mood)
        {
            var rows = new List<string>(LogRows);
            foreach (var paragraph in text.Split('\n'))
            {
                string part = paragraph.Trim();
                while (part.Length > 0)
                {
                    int cut = LogBreak(part);
                    rows.Add(part[..cut]);
                    part = part[cut..].TrimStart();
                }
            }
            if (rows.Count <= LogRows)
            {
                logPages.Add((rows.ToArray(), mood));
                return;
            }
            // Keep a long skill explanation in readable chunks, including its final clause.
            for (int start = 0; start < rows.Count;)
            {
                int left = rows.Count - start;
                int count = left == LogRows + 1 ? LogRows - 1 : Math.Min(left, LogRows);
                logPages.Add((rows.GetRange(start, count).ToArray(), mood));
                start += count;
            }
        }

        private void DrawLog(NesCanvas c, float time)
        {
            while (logSource != null && logged < logSource.Count)
            {
                var line = logSource[logged++];
                if (battle != null && battle.DisplayingVerdict) reviewPage = -1;
                livePage = logPages.Count;
                WrapLog(line.Text, line.Mood);
                nextLogPage = time + 2f;
            }
            if (livePage + 1 < logPages.Count && time >= nextLogPage)
            {
                livePage++;
                nextLogPage = time + 2f;
            }

            c.Window(90, 159, 166, 64, Cyan);
            c.Rect(99, 159, 56, 11, Ink);
            c.Text(103, 158, "战斗日志", Gold);
            int page = LogPage;
            if (page >= logPages.Count) return;
            string badge = reviewPage >= 0 ? $"回看 {page+1}/{logPages.Count}" :
                page + 1 < logPages.Count ? "说书人…" : "说书人";
            int left = 244 - c.Width(badge);
            c.Rect(left-4, 159, 248-left, 11, Ink);
            c.Text(left, 158, badge, reviewPage >= 0 ? Gold : Cyan);

            int y = 171;
            var current = logPages[page];
            // Only include the preceding line if it fits in full.
            if (page > 0 && logPages[page-1].Lines.Length + current.Lines.Length <= LogRows)
                Write(logPages[page-1].Lines, Grey, 0x00);
            Write(current.Lines, Paper, current.Mood switch
            {
                TellerMood.Warn or TellerMood.Wince => 0x26,
                TellerMood.Cheer or TellerMood.Relief => 0x2a,
                TellerMood.Surprise or TellerMood.Rally => Gold,
                _ => Cyan
            });

            void Write(string[] lines, int ink, int accent)
            {
                for (int i = 0; i < 4; i++) c.Rect(96+i, y+2+i, 1, 7-i*2, accent);
                foreach (var row in lines)
                {
                    c.Text(103, y, row, ink);
                    y += 12;
                }
            }
        }
    }
}
