using System;
using System.Collections.Generic;
using static RaidPartyManager.Presentation.RetroItems.Dye;

namespace RaidPartyManager.Presentation
{
    // One 16x16 cell per piece. The equipment silhouettes and 7x7 book seals below are
    // independent of the larger Unity illustrations. Decode once and retain palette indices.
    internal static class RetroItems
    {
        private const byte Air = 255, Ink = 0x0f, White = 0x30;
        internal enum Dye { Gold, Steel, Ice, Flame, Blood, Leaf, Jade, Blue, Violet, Pink, Wood, Ash }
        private static readonly byte[,] Ramp =
        {
            { 0x17, 0x27, 0x37 }, { 0x00, 0x10, 0x30 }, { 0x1c, 0x2c, 0x3c },
            { 0x16, 0x27, 0x38 }, { 0x06, 0x16, 0x26 }, { 0x09, 0x1a, 0x29 },
            { 0x0b, 0x2b, 0x3b }, { 0x01, 0x11, 0x21 }, { 0x03, 0x13, 0x23 },
            { 0x05, 0x15, 0x25 }, { 0x07, 0x17, 0x27 }, { 0x0f, 0x2d, 0x10 }
        };
        private static readonly Dictionary<string, byte[]> Tiles = new(StringComparer.Ordinal);
        private static readonly byte[] Prism = { 0x21, 0x2c, 0x3b, 0x30, 0x33, 0x24, 0x23, 0x32 };

        static RetroItems()
        {
            Equipment();
            Books();
        }

        // A menu caption can contain a verb, quality prefix, price or a second item.
        // Use the earliest complete name, never a fuzzy match on a common single word.
        internal static string Match(string label) => Match(label, out _);
        private static string Match(string label, out int first)
        {
            first = int.MaxValue;
            if (string.IsNullOrEmpty(label)) return null;
            if (Tiles.ContainsKey(label)) { first = 0; return label; }
            string found = null;
            foreach (var name in Tiles.Keys)
            {
                int pos = label.IndexOf(name, StringComparison.Ordinal);
                if (pos < 0 || pos >= first) continue;
                found = name;
                first = pos;
                if (pos == 0) break;
            }
            return found;
        }

        internal static bool Draw(NesCanvas c, string label, int x, int y, int scale = 1)
        {
            string name = Match(label, out int pos);
            if (name == null || scale < 1) return false;
            var tile = Tiles[name];
            bool gold = pos >= 2 && label[pos - 2] == '高' && label[pos - 1] == '级';
            bool gem = pos >= 2 && label[pos - 2] == '终' && label[pos - 1] == '极';
            for (int row = 0; row < 16; row++)
            for (int col = 0; col < 16; col++)
            {
                int color = tile[row * 16 + col];
                if (gold || gem)
                {
                    bool edge = row is 0 or 15 || col is 0 or 15;
                    if (edge) color = gem ? Prism[((row + col) / 2) & 7] : row == 0 || col == 0 ? 0x38 : 0x27;
                    else if (color == Air)
                        color = gem ? ((row + col) / 3 % 2 == 0 ? 0x12 : 0x13) : row + col < 12 ? 0x27 : 0x17;
                    if (row == 2 && col >= 12 || col == 13 && row <= 3)
                        color = row == 2 && col == 13 ? gem ? 0x13 : 0x17 : White;
                }
                if (color != Air) c.Rect(x + col * scale, y + row * scale, scale, scale, color);
            }
            return true;
        }

        // Each mask is centred inside a one-pixel key line. 123 = base metal, abc = inlay,
        // ascending from shadow to light. + = white glint, # = ink. Separate rows with /.
        private static void Gear(string name, Dye metal, Dye inlay, string rows, string badge = null, int badgeY = 0)
        {
            var tile = new byte[256];
            Array.Fill(tile, Air);
            Stamp(tile, metal, inlay, rows, 0);
            if (badge != null) Stamp(tile, metal, inlay, badge, badgeY);
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                int i = 16 * y + x;
                if (tile[i] != Air) continue;
                if (x > 0 && Paint(i - 1) || x < 15 && Paint(i + 1) ||
                    y > 0 && Paint(i - 16) || y < 15 && Paint(i + 16)) tile[i] = Ink;
            }
            Tiles.Add(name, tile);
            bool Paint(int i) => tile[i] != Ink && tile[i] != Air;
        }

        private static void Stamp(byte[] tile, Dye metal, Dye inlay, string rows, int top)
        {
            var lines = rows.Split('/');
            int widest = 0;
            foreach (var line in lines) widest = Math.Max(widest, line.Length);
            int x = (16 - widest) / 2, y = top == 0 ? (16 - lines.Length) / 2 : top;
            foreach (var line in lines)
            {
                int p = y++ * 16 + x;
                foreach (char bit in line)
                {
                    if (bit != '.') tile[p] = bit switch
                    {
                        '#' => Ink, '+' => White,
                        >= 'a' and <= 'c' => Ramp[(int)inlay, bit - 'a'],
                        _ => Ramp[(int)metal, bit - '1']
                    };
                    p++;
                }
            }
        }

        private static void Equipment()
        {
            Gear("积雨石", Steel, Ice,
                "......3/....33+32/.....321/.3....c...3/.....c+b/....c++bb/...cb+bbbb/..3cbbbbba2/..3cbbbaaa1/.32bbaaabc11/.321abbcca21/..232aaaa21/...2333321/.....121");
            Gear("蜂刺徽针", Gold, Ice,
                "..cc......cc/.c+bc....c+bc/.cbbb.33.bbbc/..cba3221abc/...a3#33#1a/.33.322221.33/..1.######.1/...33222221/...########/...33222221/....######/.....321/......2/......1");
            Gear("引火灯", Gold, Flame,
                "....333/...32.21/...21.21/..3333321/.3+3332221/..2...c.1/..2..bc.1/..2.cbb.1/..2bc+ba1/..2bc+ba1/..2abbba1/.3+3333221/.222222111/...11111");
            Gear("回春铃", Gold, Pink,
                ".....22/.cc.3+31.cc/.cbba2abbbc/..aa333aaa/..33+33221/..3+332221/..3+322221/.33+2222211/.3222221111/33+333333221/222222222111/....#33#/.....21");
            Gear("荆棘盾扣", Steel, Leaf,
                "......c/.b...cb...b/.cb.3333.bc/..b3+3322b/..33bcba21/..3bc33ba1/cb3b32#ba21bc/.b3ab2#ba21b/..21abbaa1/..b21aaa1b/.cb.2221.bc/.b...11...b/.....ba/.....a");
            Gear("裂冰锤", Ice, Wood,
                "......3..33/....32+33231/...3++3+32231/..33232333221/...322322221/....32+2221/.....22321/....cb.11/...cb/...ba/..cb/.cba/.ba/aa");
            Gear("试饮酒桶", Wood, Gold,
                "...cccccc/..c3++332c/.c33222221b/.3221221211/c+ccccccccbb/bbbbbbbbbbba/332212212111/3322c+cb2111/3222cabc2111/32212bb12111/ccccccccccbb/bbbbbbbbbbba/.2212212111/..11111111");
            Gear("战歌鼓", Blood, Gold,
                ".cc........cc/.cb....cc..cb/..ba..c++cba/...bacccbbc/..cccccccccc/.c3++++33332c/c333333332221b/bcccccccccccca/b3b332bb223b1a/b3bb3b22b2bb1a/b3b2b2222b2b1a/b222222222211a/.cccccccccccb/..aaaaaaaaaa");
            Gear("铆钉圆盾", Wood, Steel,
                "....cccccc/..cc+33333cc/.c3333cc3322c/.c3c22bb222cb/c+3222#122222b/c3222cccc1222b/c3c2c+cccb12cb/c221ccccbb122b/c221bccbbb122b/c2221bbbb1222b/.b2c2111122cb/.b2222bb2221b/..bb221122bb/....bbbbbb");
            Gear("碎盾风铃", Steel, Blue,
                ".....33/....3..3/....2332/...cccccc/..c+ccacbb/.c+ccb.abb1/.bbbba.aaa1/33332...2221/..3...3..2/..3..3...2/.3+2.3..321/..2.3+2..1/.....2/.....1");
            Gear("唤雷音叉", Gold, Blue,
                ".33......33/.+3..c...+3/.32.cb...32/.32cb....32/.32cccc..32/.32..cb..32/..32cb..32/...32..32/....3332/.....32/....c+cb/....bccb/.....21/.....21");
            Gear("合奏乐谱", Violet, Gold,
                ".3333...3333/3++++3.3++++3/3+++++3+++++2/3++ccc3++cc+2/3++b++3+++b+2/3++b++3+++b+2/3+cb++3++cb+2/3+ba++3++ba+2/3+++++3+++++2/3222223222222/.11111211111/......a");
            Gear("接力指环", Gold, Leaf,
                ".....cc/....c++c/...3bccb3/..3+3bb322/.3322..1221/332......221/32....cc..21/32...cb...21/221.c+ccc.21/.221..cb.22/..221cb.22/...222222/....1111");
            Gear("追星飞梭", Blue, Gold,
                "..........33../.........3+3../..c.....3+31../.c+c...3+321../..c...3+32a1../.....3+3ca1/...3333cccb1/..3++c++ca1/.3232bcba21/....3ba121/...331.21/..33..11/.3...1/3");
            // The two original kit assets live beside the encounters, outside the Equipment folder.
            Gear("狂战士之印", Blood, Gold,
                "c....33....c/bc..3333..cb/bbcc3221ccbb/.ab33cc22ba/.32b3cb2b21/3322bbba2221/33ba2bb2ab21/33bccbbcbb21/.21bb22bb11/..2b2aa2b1/..abb22bba/....b22b/....2111");
            Gear("精钢壁垒", Steel, Blue,
                "....3333/..333b+333/3+33bcbb2332/33cbccbbbab2/3bccb33bbb11/3cbc3332bb11/3cbb3221bb11/3cbbb21bba11/.3cbbbbba11/.31cbbba211/..32cba211/...32a211/....3211/.....21");
            Gear("魔导水晶", Violet, Ice,
                ".....3/....3+2/...3+322/..3+3c221/.33c3b2211/3+ccbba2112/223bbba1112/.21baa1121/..2111112/...21112/....212/.....2");
            Gear("八卦", Steel, Ash,
                "....33333/..33..#..33/.3..33311..3/.3.3+33311.3/3.3+3#33111.3/3.333333111.3/..333311111../3.331111111.3/3.33111+111.3/.3.3111#11.3/.3..31111..3/..33..#..33/....33333");
            Gear("打狗棒", Leaf, Gold,
                ".........cc/........c+b/.........ba/........32/.......331/......3b2/.....3ba/....332/...332/..3b2/.3ba/.32/21/1");
            Gear("摄政星仪", Gold, Ice,
                ".....b....32/..233b32.32/.32.....321/32....332.1/3....cc2..1/2...c+bba.2/2..3bbbaa.2/1332.aa..31/23......32/....23221/....131/..3322221/.322222211");
            Gear("吞金兽", Gold, Blood,
                ".32......23/.3223333221/.2333322221/33333bb22221/32##3322##21/32c+3232c+21/233122221211/.2333112221/..3##bb##3/3.3#.cb.#2.2/233#....#221/.3221111221");
            Gear("冷魂圣匣", Ice, Steel,
                "....c3333b/...bc3++32b/..b23+33221b/.bc232332211a/..b231b3121a/..bc3211121a/..bcb3+32b1a/..b23.31.21a/..b23.31.21a/..b23233211a/..b2312211a/...b32211a/....b22ba/.....ba");
            Gear("反击的号角", Gold, Blood,
                "33/3+2......33/3+2......321/.332....3b21/.3322..3bba1/..3b333bb321/..bb3223221/...3322221/....11111/.....ba/.....a");
            Gear("绯红沙漏", Gold, Blood,
                ".3+3333332/32222222221/.31.....21/.31cbbba21/..31bba21/...31a21/....321/....311/...31b21/..31.b.21/.31.cbb.21/.31cbbba21/3+333333222/.222222211");
            Gear("余热炉心", Ash, Flame,
                "...3333333/..322222221/.3211bc11221/3321.ccc.1232/321.bcccba122/321.b+ccba122/.21.bb+bba12/..21.bccba12/.3311baa11232/.233223322221/..222222221/..33..33..3");
            Gear("鹰眼石", Jade, Gold,
                "....333333/...3++33221/..33+3222221/.3311ccbb1121/131cb+b#bbc11/31cbb###bbba1/11abbb#bbb111/.211aaab1121/..221111121/...2111111/....11111");
            Gear("余响圣杯", Gold, Ice,
                "3+3333333332/322222222221/3#33c++c22#1/3233cbba2121/.2333ba2211/..23322211/...232211/....3211/....3211/....3211/...33221/..33332221/.3222222211");
            Gear("元素石英", Ice, Pink,
                "......3+/.....3+2/...b.332...3/..bcb3221.32/..bcba221332/3.bcba221321/32bbaa211221/332ba1122211/.222aaa2211/..12322211/...111111");
            Gear("精灵护符", Jade, Gold,
                "....bbb/....b.b/3...bcb...3/33...b...32/333.3b3.332/.3333c3322/..223bb21/..3bb+bb21/.3ba3c2ab21/3a.3cb22.a21/...3bb21/....321/.....2");
            Gear("永恒之火", Flame, Gold,
                "......3/.....32/....332.3/..2.322.31/.22.322.31/13233222221/13233322221/12b3+3b2221/.1bc+cb211/..1bbb111/...33322/..3222221");
            Gear("处刑者面具", Ash, Blood,
                "...333333/..33222221/.3322222121/332222222211/322111111221/31.cb11bc.21/311aa11aa111/.2111221111/..21211211/..21211211/...211211/....1111");
            Gear("无面王冠", Gold, Violet,
                ".....3/....3+2/3...332...3/33.33222.32/33232222221/23232cb2121/.332c+ba21/.322bbaa11/.332333221/.222222211/.22.2..2.1");
            Gear("初始之火", Flame, Gold,
                "......3/.....31/....321/...331/..3321.21/..3322221/.332332221/.32b+32221/.12b+cb221/..1bbb211/...11111/..cbbbbba/...aaaaa");
            Gear("贪心之手", Gold, Jade,
                "...31.31/..332.21.31/.3+32.21.21/.3322.21.21/.3322222221/..3222bb221.31/..322cbba21321/..322c+bba2221/...22bbb22111/....3322211/....bbbbaa/....333221");
            Gear("守护者之旗", Gold, Blue,
                ".3+/..3/..2ccccbbbb/..2cbbbbbbba/..2cb+bbbaaa/..2cb++++ba/..2cbb++ba/..2cb+bbba/..2cbbaaaaa/..2.aaa...aa/..2/..2/..2/.321");
            Gear("封港信笛", Gold, Ice,
                "..........33/.........3+2/........3b21/.......3ba1/......3#21/.....3321/....3#21/...3321/..3#21/.3321.b/.221..c/..1..cbb/.....ba");
            Gear("断首冠冕", Steel, Blood,
                ".....+/.3...3...3/.33.333.32/..3323322/3.233b221.3/33.3cbc2.32/233cbcba321/..2.bba.2/.33..a.22/.33233222/.22122111/..a....a/.......a");
            Gear("传国玉玺", Jade, Gold,
                "...33322/..3+31221/..332.322/..3233321/...23321/..ccbbaa/.333333322/3+333322221/322cbbbba21/322baaaba21/322bbbbb211/12222221111/.aaaaaaaaa");
            Gear("洞察图腾", Wood, Ice,
                "3...333...3/33.33221.32/32333322221/.311ccc112/.31c+bbb11/.31bb#bb11/.321aba121/..3211121/..3222221/..3#323#1/..3221221/.332222221/.222111111");
            Gear("绝缘灵珠", Violet, Ice,
                "....33333/..333++3221/.332+3322211/.33cbba22221/332cbbb111221/33bcbca112211/322c+bba11211/3222bbaa11211/.2222ba11111/.12222b11111/..112221111/....11111");
            Gear("生命吊坠", Gold, Jade,
                "32........22/..32....32/...32..32/....3221/....3221/..33c33cb2/.32cccbbbb1/.32c+cbbaa1/.322cbbaa21/..322bba21/...322221/....3211/.....11");
            Gear("狮王金雕", Gold, Flame,
                "...33..33/.3323333221/332333332221/323333322221/233223322121/332#3332#221/332333222221/23233aa32221/1323.11.3221/.1223333221/..12222211/...122211/....1111");
            Gear("独狼石雕", Steel, Ice,
                ".3........3/.33......32/.333....332/.3233333321/332233332221/132bb332bb21/.3223332221/..32233221/...332321/....3##1/....2221/...322221/..22222211");
            Gear("传话筒", Blood, Steel,
                ".........bb/........bcb/......bbccb/....bbcccbba/.233bcccbbba/3322bccbbbba/3222bcccbbba/.2111abbccba/..bba...bba/..bcba...ba/..bba/..aba");
            Gear("摇钱树枝", Wood, Gold,
                ".........cc/..cb....c+bb/.c+bb...babb/.babb...bbba/..ba...32../...32.32..cb/...3322..c+bb/....32332babb/....321..bba/...321/.3321/.21/11");
            Gear("噬月獠牙", Steel, Blood,
                ".a..aaaa/.bcbbbbba/.b33333321/..3+333322/..3+332221/...3322221/....322211/....32221/....3221/...3321/..332/..32/.31");
            Gear("浑浊的水", Steel, Wood,
                "....bbbb/....baaa/...333332/....3..2/....3..2/...33..22/..3+....21/.3+bbccccb1/.3+ccbbbab1/.3bbbbbbba1/.2bbbbabaa1/..22aaaa21/...211111");
            Gear("万能药瓶", Jade, Pink,
                "....ccc/....bba/...3+332/...32.21/...32.21/..3333321/.33+bca221/.33.bbb.21/332bb+bb221/322.bbb.121/3222aba1111/.222222111/..1111111");
            Gear("祖传毒方", Gold, Leaf,
                ".3+333333332/32.3333333.21/.2.3aaabba.1/..33abbb21/..33a#a#b1/..33abbba1/..33.b.b21/..33333321/..33aaaa21/..33...321/.3333333322/32.2222222.1/.2111111111");
            Gear("末班调压阀", Steel, Blood,
                ".....bbbb/..bbbaaaabbb/..ba..ba..ba/..bbbbbbbbba/.....3+21/....332221/....322211/...33333321/3+.33bbbb21.3/33233bccba222/32233bbbb2111/22.22222111.2/....11111");
            Gear("反叛者耳坠", Gold, Pink,
                "....332/..33...2/..32..11/...321/....32/....32/...3cb2/..3c+ba2/.3cbbaa21/3cbbaa21/.3baa21/..3a21/...21");
            Gear("寻人启事", Gold, Ash,
                "3+3333333332/33#3#####321/333333333321/3333bbb33321/333bccc33321/333bccc33321/3333bbb33321/333bbbbb3321/33bbbbbbb321/333333333321/33#33#3###21/322222222211");
            Gear("红绳", Blood, Gold,
                "....3322/...32..22/..321..321/.321....221/.31......21/.321....221/..322cb221/..3cbbcb21/.321baa221/32..321..21/2...221...2/....321/....21");
            Gear("蓝祭祀面具", Blue, Gold,
                ".c...cc...c/3bb33bb33bb2/3+bb3222bb21/1333bccb2221/.31cb22bc11/.31#+22+#11/.32ab22ba11/.3332bb2221/..b3b22b2a/..b3b22b2a/...b3222a/....baab");
            Gear("红水晶吊坠", Gold, Blood,
                "3...........2/.3.........2/..32.....32/...32...32/....33221/.....321/....3cbb2/...3ccbbb2/..3c+cbbaa1/..3ccbbbaa1/...3cbbaa1/....3baa1/.....3a1");
            Gear("猩红玫瑰", Blood, Leaf,
                "...333332/.3322113221/332332122211/321323221121/322211332221/.1223222211/..11122111/..c.cbbba..c/.ccb.bba.ccb/..ccbba.ccba/...bbbbbba/....ba/....a");
            Gear("短弓", Wood, Gold,
                ".cc/..b32/...332/....b32/.....332/.....c#321/.....3..321/....32...321/...32....332/..32......cb/.32........ba/32..........b/2..........a");
            Gear("血丝囊", Blood, Steel,
                ".....b.b/....bcbaa/....bbbba/...c23332b/..c2233322b/.c232312322b/.b221231132b/b21121231212b/b21211213122b/.b121223122b/..ba11111ab/...bbbbbaa");
            Gear("感电棱镜", Violet, Ice,
                "......3/.....332/....3+c22/....3cc21/...3cbba21/..3cbcba21/..3cabcba21/.3cbaacba21/.3cbabcbaa21/3cbaabcbaaa21/3bbbbcbbbbba2/3111121111112");
            Gear("隐匿披风", Ash, Blue,
                "....3333/...3bccba/..3bbccba2/..3bbaaba2/..3ba11aa2/.3321bc2122/.3222ba2122/.3221221122/332212211122/322112211122/321112221112/31.1211111.2/3...1..11..2");
            Gear("岩石铠甲", Steel, Gold,
                "..332....32/33322322332221/3+332332233221/33213122131221/21.33322322.11/...232bb221/...323aa321/...23322221/...32212221/..3323222221/..3221112211/...211..111");
            Gear("奇怪的种子", Wood, Leaf,
                "......cbbb/.....ccbb/...b.bba/..ccbba/....ba/...3332/..3+3322/.3+332221/3322322221/3223212221/3222211221/.22221111/..111111");
            Gear("沉灯霜链", Ice, Steel,
                "cc.........cc/bcc.......ccb/.bbc.....cbb/..abc...cba/...abcbcba/....ababa/....33333/...32bcb23/...3bcccb2/...3b+ccb2/...3bcbba2/...3222222/....11211/......2");
            Gear("荆棘熊掌", Wood, Steel,
                "..c..c..c/.c32.32.32.c/.32.32.32.32/.21.21.21.21/....33332/..333333221/.3322cb22221/3322cbcbb221/332bbababb21/.3222b22221/.122222111/...111111");
            Gear("雷神之眼", Gold, Violet,
                ".3...3...3/.33.332.32/..3333322/.3ccccccba/3cbcb#bbbba/3cbb###bbba/.3abb#bbba/..3333322/....3cb/....cb/...cbcca/....bb/....b");
            Gear("古树根茎", Wood, Leaf,
                "..cc....cc/...cb..cba/...3cbb32/..3323332/..32213221/...3213221/...2323221/..3321321/..32113222/.321.232.21/32..321...21/2..31..21..1/..31....22");
            Gear("双生契印", Blood, Ice,
                "...332...ccb/..3++2..c++ba/..3222..cbbba/...21....bba/..3322..c+bba/.33222bcccbbb/332222bcbbbba/212211bccbaaa/..3112..ccb/..2.12..b.a/.21..1..b.aa");
            Gear("祈风铃", Gold, Ice,
                ".......32/......321/.....321/....33222/...3+33322/..3+3332221/..332222211/..322222211/.33222111221/3322222222111/.....cb/.....bba/.....bba/......a");
            Gear("疾风手套", Blue, Ice,
                ".....32.32/...3232.32/..33232.32/..32232.32.21/..32222221.21/..33ccc222221/c.33bbb22221/ccb222222211/.bbccc22211/..abbbb211/...333221/...222111");
            Gear("巫医玩偶", Wood, Pink,
                "...333332/..33233221/..32#22#21/..32#22#21/..33211221/....2221/32.33bb21.32/13332bba2221/.1112aba211/....3221/...332221/..321..221/..21....11");
            Gear("狼王的赤瞳", Blood, Gold,
                "3..........2/.33......22/..33333222/.33cbcbb221/333cb#bb2221/33cb###bb221/13cb###bb211/.13bc#bba21/..122bba21/....1221/.....11");
            Gear("醉仙葫芦", Wood, Blood,
                "....3321/....2211/...332221/..3+332221/..33222221/...322211/...ccbbba/..33bbbba2/.3+33322221/3+333cbc2221/3332ccbbc221/3222cbbba221/.2222aaa111/..11111111");

            const string ring = "............/............/............/...322222.../..33211221../.32......21./32........21/32........21/31........21/32........21/.32......21./..322...221/....222221/.....1111";
            Gear("火焰戒指", Gold, Flame, ring, "...b./..cb./b.cb./bccba/abbba/.aaa.", 1);
            Gear("圣愈戒指", Gold, Jade, ring, ".bbb./.b+b./b+++b/.b+b./.bbb.", 1);
            Gear("寒冰戒指", Steel, Ice, ring, "b..b..b/.b.b.b./..bcb../bc+++cb/..bcb../.b...b.", 1);
            Gear("雷电戒指", Gold, Violet, ring, "..cccb/.ccb../c++++b/...cb./..cb../.c....", 1);

            const string vial = "...2222/...1111/..3++++2/...3..1/...3..1/..3+..21/.3+....21/3+ccbbbb21/3cbbbbbbb1/3cbbbbbba1/3bbbbbaaa1/2bbbbbaaa1/.22222211/..111111";
            Gear("贪婪药水", Gold, Gold, vial, ".ccc./ca.ac/c.c.c/ca.ac/.ccc.", 8);
            Gear("净化药水", Steel, Jade, vial, "..+../..+../+++++/..+../..+..", 8);
            Gear("坚毅药水", Gold, Blue, vial, "+++++/+...+/+...+/.+.+./..+..", 8);
            Gear("迅捷药水", Steel, Ice, vial, "++..+/..+.+/..++./.+.+./+...+", 8);
            Gear("荆棘药水", Gold, Leaf, vial, "+.+.+/+.+.+/+.+.+/.+++./..+..", 8);
            Gear("盛气药水", Steel, Blood, vial, "..+../.+++./+.+.+/..+../..+..", 8);
        }

        private static void Book(string name, Dye cover, Dye seal, string badge)
        {
            const string binding = ".333333333332/3+21111111112/3311111111112/2311111111112/2311111111112/2311111111112/2311111111112/2311111111112/2311111111112/2311111111112/2311111111112/3+33333333332/21+++++++++31/.211111112211";
            Gear(name, cover, seal, binding, badge, 4);
        }

        private static void Books()
        {
            Book("冲城盾击", Blue, Gold, "cccccc./bccccb./bcb+cb./bcbccb./.bbbb../..bb.../...b...");
            Book("破晓前奏", Blood, Gold, "...+.../.c...c./...c.../..ccc../bcccccb/......./ccccccc");
            Book("群星合鸣", Violet, Ice, ".+...+./..c.c../c..c..c/.cc+cc./...c.../..c.c../.+...+.");
            Book("彗星贯射", Blue, Flame, ".....cc/.....cc/....cb./...cb../.ccbc../c++c.../.cc....");
            Book("疾风二拍", Wood, Jade, "c..c.../.c..c../..c..c./...c..c/..c..c./.c..c../c..c...");
            Book("战争咆哮", Blood, Flame, ".b...b./bbc.cbb/bbc+ccb/.bcbcb./.c.#.c./..b.b../...b...");
            Book("熊熊烈火", Blood, Flame, "...c.../..cb.b./.ccb.bb/.c+b.cb/bc+cccb/bb++ccb/.bbbbb.");
            Book("极度冰点", Blue, Ice, "b..c..b/.b.c.b./..b+b../ccc+ccc/..b+b../.b.c.b./b..c..b");
            Book("阳光普照", Wood, Gold, "...c.../.b...b./..ccc../c.c+c.c/..ccc../.b...b./...c...");
            Book("坚如磐石", Blue, Steel, "..ccc../.c++bc./c++cbbc/c.c.bbc/cc.bcc./.bcccb./..bbb..");
            Book("妙手回春", Leaf, Jade, ".b.c.b./...+.../..+++../.+++++./..+++../...+.../.b...b.");
            Book("万箭齐发", Jade, Gold, ".c.c.c./cc.c.cc/.c.c.c./.b.c.b./.b.b.b./b.b.b.b/.b.b.b.");
            Book("星陨术", Violet, Flame, ".....cc/...bcb./.bcbc.c/.ccc.cb/c++cb../ccc.b../.bb....");
            Book("横扫千军", Blood, Steel, "......c/....cc./..ccc../.c++cb./b++cb.b/ccbb.../.bb....");
            Book("闪电鞭", Violet, Gold, "....ccc/...cc../..cc.../.ccccc./....c../..bc.../cc.....");
            Book("毒瘴爆发", Leaf, Pink, ".b...b./..ccc../.ccccc./bcc#ccb/.#ccc#./..b.b../.b...b.");
            Book("血肉盛宴", Blood, Pink, ".bb.bb./bccbccc/bc++ccc/bccbccb/.bbbbc./..bbb../...b...");
            Book("闪身步", Blue, Jade, "c..ccc./....c.c/.c.c.c./..cccb./cc..cc./.....c./..ccc..");
            Book("金钟罩", Wood, Gold, "...c.../..cbc../.ccbbc./.c.bbb./.c.bbb./ccccccc/...b...");
            Book("火眼金睛", Blood, Gold, "...b.../.b.b.b./..ccc../cc+#bcc/.ccbbc./..bbb../...b...");
            Book("猩红收割", Blood, Steel, "..cccc./.c...cc/c.....c/.....cc/..cccc./.c..b../c...b..");
            Book("英雄赞歌", Blue, Gold, ".cccccc/.c....c/.c....c/.c....c/cc..ccc/cc..ccc/.....b.");
            Book("震慑八方", Wood, Flame, "c..c..c/.b...b./..b+b../c.+++.c/..b+b../.b...b./c..c..c");
            Book("裂地震击", Blood, Gold, "..cc.../..c..../.ccccc./.c..c../...cc../cc.c.cc/..b.b..");
            Book("穿云箭", Jade, Steel, "....ccc/.....cc/....c.c/.ccc.../c.c.cc./.c...../b......");
            Book("钩月箭", Violet, Gold, "...c.cc/..c..cc/.c..c../.c.c.../.bc..../.cbbb.c/c..bbb.");
            Book("双人掩护", Blue, Gold, ".cc.cc./.cc.cc./......./cccbccc/bc.b.cb/.cb.bc./..b.b..");
            Book("拔毒急救", Leaf, Gold, ".cc..c./.cc..c./....ccc/.bb..c./b..b.c./bccb.../.bb....");
            Book("冻港回潮", Blue, Ice, "..+..b./.+++..b/..+..b./.bb..../bbcccbb/.b.c.bb/bbcbbb.");
            Book("铜墙反震", Wood, Gold, ".c.c.c./.ccccc./.b.+.b./cb+++bc/.b.+.b./..bbb../...b...");
            Book("守夜灯火", Blue, Flame, "..ccc../.c...c./..ccc../.b.c.b./.bc+cb./.bbbbb./..ccc..");
            Book("攻城矢", Jade, Gold, "....ccb/..ccbbb/...cbbb/..cc..c/.cc...c/cc..b../cb...b.");
            Book("铁壁接管", Blue, Steel, "ccc.ccc/cbcbc.c/c.bcb.c/cbcbc.c/c.bcb.c/.c.c.c./..cbc..");
            Book("未结工钱", Wood, Gold, "..ccc../.bbbbc./bb++bbc/bc++bbc/bbccbbc/.bbbbb./..bbb..");
            Book("雷暴裁决", Violet, Ice, ".bb.cc./bccccc./bbbcbbb/..cc.../.ccccc./...cc../..c....");
            Book("封港连炮", Blue, Gold, "bcc.bcc/cbc.cbc/bbb.bbb/.b...b./bcccccb/c.b.b.c/bb...bb");
            Book("深水翻涌", Blue, Ice, "....bb./...b++b/..b+b.b/.b++b../bcbc.bb/cbbbccc/bccbbb.");
            Book("终葬敕令", Blood, Gold, "..ccc../...c.../ccccccc/...c.../.b.c.b./.bbbbb./b.b.b.b");
            Book("长夜守祷", Blue, Jade, "..ccc../.c...c./..ccc../...+.../b.+++.b/b..+..b/.bb.bb.");
            Book("清轨通令", Wood, Steel, ".b...b./cccbccc/.b.c.b./.b.+.b./.b.c.b./cccbccc/b.....b");
            Book("子午过境", Violet, Gold, "...c.../..ccc../.b.c.b./cc.c.cc/.b.c.b./..ccc../...c...");
            Book("全员退火", Jade, Ice, ".c...c./ccc.ccc/.c...c./..bbb../.bcccb./..bbb../ccccccc");
            Book("饮鸩强袭", Leaf, Pink, "..ccc../...b.../..b.b../.cbbbc./.cb#bc./..bbb../..b.b..");
            Book("嗜血追猎", Blood, Pink, "c.....c/cc.b.cc/.c.b.c./..bcb../.bc+cb./.bcccb./..bbb..");
            Book("狂怒反扑", Blood, Gold, "c.c.c.c/b.b.b.b/.b...b./..ccc../.c++bc./c++bbbc/.bbbbb.");
            Book("猩红蛛网", Blood, Steel, "c..c..c/.ccccc./.c.c.c./ccccccc/.c.c.c./.ccccc./c..c..c");
            Book("噬月之吻", Violet, Pink, "..b.b../.bcccb./ccccccc/.b...b./..bbb../.c...c./.c...c.");
            Book("亡者归途", Blue, Jade, "..ccc../...c.../.cc+cc./...c.../.b.c.b./b..c..b/bbb.bbb");
            Book("双生共猎", Violet, Ice, "cc..ccc/c.c..cc/...cc../..cc.../.c..cc./c...c.c/cc...cc");
            Book("终焉预言", Violet, Flame, ".ccccc./..b.b../..bbb../...+.../..b.b../..bcb../.ccccc.");
        }
    }
}
