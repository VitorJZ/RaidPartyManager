using System;

namespace RaidPartyManager.Presentation
{
    internal static partial class RetroCast
    {
        private enum Hero
        {
            None,
            CampGuard, KindleGuard, EmberBrawler, ValiantSoldier, Vanguard,
            TwilightKnight, HeavyWarrior, HeavyBulwark, ShieldCommander, GreenRanger,
            ForestStalker, StarChaser, SilverArcher, EclipseArcher, GloomWatcher,
            StarMage, StarfireMage, Chronomancer, ArcaneApprentice, CalamityChanter,
            VoidWeaver, DawnHealer, DivinePriest, FallenAcolyte, GoldHunter,
            RelicHunter, GildedMerchant, RadiantMixer, MistAlchemist, FateWeaver,
            Apocalypse, Chant, IntelligenceOfficer, TianGong, DiSha,
            DeepSeaWhisper, WhiteFeatherArcher, GraveGardener, RotBloomWitch, AbyssKeeper,
            StarWeaver,
        }

        private ref partial struct Doll
        {

            // Four inks per doll. Clothing and hair are layered separately so a
            // trailing braid, scarf or train can lag behind the body by one cel.
            private void DrawHero(Hero h)
            {
                int y = bob;
                int wind = walking ? step / 2 : sway;
                int lean = push / 2;
                int hand = walking ? (step == 1 ? -1 : step == 3 ? 1 : 0) : 0;
                Back(h, y, wind);
                if (h != Hero.DeepSeaWhisper)
                {
                    int stride = attacking ? 1 : hand * 2;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        int toe = s * (2 + stride);
                        int lift = walking && step == 1 + s ? 1 : 0;
                        Line(s * 2, 17 + y, toe, 21 - lift, Black);
                        Line(s * 2 + 1, 17 + y, toe + 1, 21 - lift, Base);
                        Draw(toe, 20 - lift, "ab/aa/aaa");
                    }
                }
                Outfit(h, y);
                Head(h, lean, y);
                Gear(h, 8 + push + hand, 15 + y - (attacking ? 1 : 0));
            }

            private void Back(Hero h, int y, int wind)
            {
                int x = -11 - wind;
                switch (h)
                {
                    case Hero.CampGuard: case Hero.EmberBrawler: case Hero.GoldHunter:
                    case Hero.GildedMerchant: case Hero.CalamityChanter:
                        Draw(x, 10 + y - wind, "..bb......./bb.bbb...bbb/.bbbbbbbbb/..bb..bbb/...b");
                        if (h == Hero.EmberBrawler || h == Hero.CalamityChanter)
                            Draw(x, 13 + y + wind, ".......bbb/.....bbb/..bbbbb/bbbb..b/.b");
                        break;
                    case Hero.KindleGuard: case Hero.TwilightKnight: case Hero.Vanguard:
                    case Hero.HeavyWarrior: case Hero.ShieldCommander: case Hero.StarMage:
                    case Hero.StarChaser: case Hero.MistAlchemist: case Hero.GloomWatcher:
                    case Hero.ArcaneApprentice: case Hero.StarfireMage: case Hero.VoidWeaver:
                        Draw(x+1, 11+y, ".......aaa/.....aaaab/....aabaab/...aabaaba/..aabbaaa/.aaabbaaa/aaabb.aa/aab..aa/a...aa");
                        if (h is Hero.TwilightKnight or Hero.HeavyWarrior or Hero.StarfireMage)
                            Draw(x,13+y+wind,"......++++/....++++ab/...+++aaa/.+++aab/+++aab/++.aa/+");
                        break;
                    case Hero.Chronomancer: case Hero.ForestStalker: case Hero.ValiantSoldier:
                    case Hero.GraveGardener: case Hero.Chant:
                        Draw(x,10+y+wind, ".......bbb/..bbbbbbba/.bbbaaaaaa/bbaaaaaaa/aaabbaa/aab..a/a");
                        break;
                    case Hero.GreenRanger:
                        Draw(-8,8+y,"+.+.+/.b.b./.aba/..aa/..ab/..aba/...aa/...ab");
                        break;
                    case Hero.RelicHunter: case Hero.IntelligenceOfficer:
                        Draw(-7-wind,13+y,"....aaa/...aaaa/..aaaaa/..aaaa/.aaaaa/.a.aa/a..a/..a");
                        break;
                    case Hero.DeepSeaWhisper:
                        Draw(x-1,6+y-wind,"b.......bb/.bb..bbb+b/..bbbbbb/...bbb");
                        Draw(-11, 15+y, "..........b++b/++.........bb+a/.++b.......abba/.+bbba...abbba/bb..baaaabba/...abb+++ba/..bbaaaa");
                        if (walking) Draw(-12,19+wind,"....+.........++/..+++....++++++b/++bb++++++bbbaa/bbaabbbbbbaa");
                        break;
                    case Hero.FallenAcolyte:
                        for (int side=-1;side<=1;side+=2)
                            Draw(side*4,7+y-wind,"......ab/....aab/..aabba/.abbaaa/abaaaab/aaa.a.a/aa..a/a",side);
                        break;
                }

                switch (h)
                {
                    case Hero.GreenRanger: case Hero.ForestStalker: case Hero.StarChaser:
                        Draw(-7-wind,6+y,"..aaaa/..abaa/..aba/.aba/.aa/aa/a");
                        if (h == Hero.StarChaser) Draw(x, 5+y+wind, "aaa.....aa/..aaaaaaa/....aaa");
                        break;
                    case Hero.SilverArcher: case Hero.EclipseArcher: case Hero.GloomWatcher:
                    case Hero.RotBloomWitch: case Hero.DeepSeaWhisper:
                        Draw(-6,6+y,"..bbbbbbbb/..b+bbbbbbb/.bb+bbbbbb+b/.bbbbbbbbbbb/bbba.....bbb/bba......abb/bb........b/b");
                        if (h == Hero.SilverArcher) break;
                        Draw(x,8+y+wind,"......bb/.....b+b/....b+bb/...b+bb/.bbbbb/bbb.b/b..bb/..b");
                        if (h is Hero.DeepSeaWhisper or Hero.RotBloomWitch)
                            Draw(x,11+y-wind,"........b/......b+b/.....bbb/...bbb/.bb.b/b..b");
                        break;
                    case Hero.DawnHealer: case Hero.DivinePriest: case Hero.FallenAcolyte:
                    case Hero.FateWeaver: case Hero.Chant:
                        Draw(-7,7+y,"..bbbbbbbbbb/.b+bbbbbbbb+b/.+bbbbbbbbb+b/bbbaaaaaabbbb/b+bb......b+b/.bbb......bbb/bb+b......b+bb/bbbb.......bb/.bb.........b");
                        Draw(x+1,10+y+wind,".....bb/....b+b/....bbb/..bbb+b/.b+bbb/bbb.bb/.b.b");
                        break;
                    case Hero.TianGong: case Hero.DiSha: case Hero.WhiteFeatherArcher:
                    case Hero.AbyssKeeper: case Hero.StarWeaver:
                        Draw(-6,6+y,"..aaaaaaaa/.aaaaaaaaaa/.abaaaaaaaba/abaaaaaaaaba/abaaa....aaa/aaaa......aa/aaaa......aba/aba........aa/aaa.........a/aa");
                        Draw(x,8+y+wind,".......aa/......aaa/.....abaa/....abaa/...abaa/..aaaab/.aaaaa/aa..a/a..a");
                        if (h is Hero.TianGong or Hero.StarWeaver)
                            Draw(x,5+y-wind,"a......aa/.aaa..aaa/...aaaaa/.....aa");
                        break;
                }
            }

            private void Outfit(Hero h, int y)
            {
                // Draw from the hem upwards. Each cut has its own moving edge.
                switch (h)
                {
                    case Hero.DawnHealer: case Hero.FateWeaver: case Hero.TianGong:
                    case Hero.WhiteFeatherArcher: case Hero.StarWeaver: case Hero.Chant:
                    case Hero.DivinePriest: case Hero.Apocalypse:
                        Draw(-6,15+y,h switch {
                            Hero.DivinePriest => "....aaab+/...+aaab+../..++aaab++/.++baaab++/.++baaaab++/++baabbab+++/+..bb++bb..+",
                            Hero.FateWeaver => "....aaaa/...aabaa/..aabbaa/.aabba+aa/aabba++aa/abba++++aa/bba.+++..aa",
                            Hero.Chant => "....+++a/...b+++a/..ab+++ba/..a++++ba/.aa++b+++a/aab++b+++a/a.+++++++",
                            Hero.Apocalypse => "....++ba/...++baa/..++ba++/..aba++++/.aba++++b/aaa++b+b/aa.+++b",
                            Hero.StarWeaver => "....bb+b/...bb+bbb/..bb+bb+b/.bb+bb+bbb/bb+bb+bb+b/bbbbbb+bbb/b..bbbbb.bb",
                            _ => "....++++/...b+++b/..b++++b+/.b++b+++b/.++b++++b+/++b++b++b++/.+++++++++"
                        });
                        Draw(-4,12+y,".++bbb++/++b+++b++/+b+++++b+/+.+b+ba.+/..abbba");
                        if (h == Hero.DawnHealer) Draw(-4,12+y,".aa+++aa/+ab+++baa/..ab+ba/..aa+aa/..aabaa/..ab+ba/..a+++a/.a+++++a");
                        if (h == Hero.Chant) Draw(-5,12+y,"aaaa+++aaa/aab++b++aa/ab++++++b/aa..+++/.abbbab");
                        if (h == Hero.Apocalypse) Draw(-4,12+y,".......aa/......aa/....aaa/..aaab/.aab");
                        if (h == Hero.StarWeaver) Draw(-6,13+y,"..b+....++.b/.b+bb...b+b/b+bb..aba.b/bb...bbb..bb/b...bb.....b");
                        if (h == Hero.FateWeaver || h == Hero.DivinePriest)
                            Draw(-3,13+y,".a++baa/.babaa/..aaba/..bbba");
                        if (h == Hero.WhiteFeatherArcher) Draw(-5,13+y,".++++a..+/+++ba.++b/++ba....++/++a.abb.+");
                        break;
                    case Hero.AbyssKeeper: case Hero.DiSha: case Hero.RotBloomWitch:
                    case Hero.FallenAcolyte: case Hero.EclipseArcher:
                        Draw(-5,12+y,".aaaaabbaa/aaabbbaaaa/aaabbabaa/a.aaabaa.a/..bbaaba/..aabaaa/.aabaaaaa");
                        Draw(-8-sway,16+y,h switch {
                            Hero.FallenAcolyte => "......aabbba/.....abbaaab/....abb.aaaa/...abb..aaaa/..aab....aba/.aaa......ab/a..........a",
                            Hero.EclipseArcher => "......aaabbb/.....aabbaa/...aaabb..aa/.aaabb.a/aabb....a/ab",
                            Hero.AbyssKeeper => "......abbaa/.....abbbbaa/....aabbbbaaa/...aabbbabbaa/..aabbbbabbaa/.aabbabbbabbaa/aaabbbbbaaaaab",
                            Hero.DiSha => "......bbbba/.....bbbaaaa/...bbbaaabba/.bbbaaaabaaba/bbaaaabbaabaa/aa...aa..aba/a.........a",
                            _ => "......bbaaa/.....bbaaaaa/...abbaaaaba/..aabbaababa/aaaabaabaabaa/.aabbaabaaaaa/...aaabaaaaa"
                        });
                        break;
                    case Hero.DeepSeaWhisper:
                        Draw(-4,12+y,".++bb+++./++b++b+++/+..b+++bb/..abbbb+ba/..ab++bbba/....abb");
                        break;
                    case Hero.KindleGuard: case Hero.TwilightKnight: case Hero.Vanguard:
                    case Hero.HeavyWarrior: case Hero.HeavyBulwark: case Hero.ShieldCommander:
                    case Hero.CampGuard:
                        Draw(-6,12+y,"..bbbaaaabbb/.b++bbabb++bb/b+baaa+baaaab/baa#a+++a#aa/aab#baaaab#b/.ab.abbba.b/..aaab#baa/..aab..aaa");
                        if (h == Hero.TwilightKnight)
                            Draw(-7,11+y,"...bb..aaaa/.bb++baaaabb/b+ab++baab++b/baabbb+bb++ab/.aaa.++++aaab/.....b++b/.....abbb");
                        if (h is Hero.HeavyWarrior or Hero.ShieldCommander)
                            Draw(-5,12+y,".+++...++++/++bb++b++b+/+baab+b++bb/.aa.b+b++a/....aabbaa/....b+++b/....b+++b/....+bbb+");
                        if (h is Hero.CampGuard or Hero.KindleGuard)
                            Draw(-3,12+y,"bbbbbbb/abbbbb/..bab/..b+ba/..bbb");
                        break;
                    case Hero.RadiantMixer: case Hero.MistAlchemist:
                        Draw(-5,12+y,".++bb++++/++ba#ab+++/++aaaaba++/+.aabbba../..abaaba/..aabbaa/.aaaaaaba/.aabaaaba");
                        if (h == Hero.RadiantMixer) Draw(-6,14+y,".++.......+/+++......++/+++......++/++........++/++........++/+..........+");
                        Draw(-2,15+y,h==Hero.MistAlchemist ? "bbabab/aa+a+a/aababa" : "bbbaba/aaaaba/baaaaa");
                        break;
                    default:
                        Draw(-4,12+y,".aaaaaa/aaabaaba/aaabaaaab/a.aaaba.a/..bb+bb/.aabaaab/.aaa.aaa");
                        switch(h)
                        {
                            case Hero.GraveGardener: Draw(-5,12+y,".b++++++b/.++aa#a++b/b+aaa#aa+b/bbaaa+aa.b/.b.bbbba.b");break;
                            case Hero.IntelligenceOfficer: Draw(-2,12+y,"a++baa/aa+ba/aa+aa/aab#a/ab#aa");break;
                            case Hero.RelicHunter: Draw(-4,13+y,"bbb....b/++ab..b./ab..bb/.a.bbab/.bbbaaa/.baabaa/.aaaaaaa/.a...aaa");break;
                            case Hero.Chronomancer: Draw(-5,12+y,".+++++++/++b+++b++/++bb+bbb+/++aabbba+/..ab+bbb/..aa#aaa");break;
                            case Hero.StarfireMage: Draw(-4,13+y,"++baab++/++baab++/+aabba+/..abbb/..baaba/.baaaba/.baa.ab/baaa.ab");break;
                            case Hero.StarMage: case Hero.GreenRanger: case Hero.ForestStalker:
                            case Hero.GloomWatcher: case Hero.EmberBrawler: case Hero.GoldHunter:
                            case Hero.GildedMerchant: case Hero.StarChaser: case Hero.ArcaneApprentice:
                                Draw(-5,12+y,".bbbbbbbbb/bbbaabbba/aba.bbb/.a..ab");
                                break;
                            case Hero.SilverArcher: Draw(-4,13+y,"aaabaa/baaaba/aabba/.aabbb/..aaaa/.aaaaaaa/..bb.aa");break;
                        }
                        break;
                }
            }

            private void Head(Hero h, int x, int y)
            {
                Draw(x-4,y+5,"..aaaaaa/.aa++++++/aa++++++++/aa++++++++/aa++++++++/a+++++++++/..+++++++/...+++++");
                // Separate fringe tiles let promoted pairs share a hair colour,
                // without turning everybody in a profession into the same helmet.
                Draw(x-5,y+2,h switch
                {
                    Hero.CampGuard => "....bbbb/..bbb++bbb/.bb++bbbbbb/abbbaabbabb/abbaaabbbab/abaabb.ba.b/aaab+.b...b/aab/a.a",
                    Hero.KindleGuard => "......b../..b.bbbb.b/.bbbbbbbbbb/abb++bbbbbab/bbaaababbab/abaaaabb.ba/aabba.b...b/.aa.a",
                    Hero.EmberBrawler => "...a..aa/a.aaaaaa.a/.aabaabaaaa/aaabaabaaba/.aaaaaabaaa/aaaaba.a.ab/.aa.a..a..a/a.a",
                    Hero.ValiantSoldier => ".....bbb/...bb++bbb/..b++bbbbbb/.bbbbbbabbba/.ababb.bbab/.abbb..b.b./.abb...b/.ab",
                    Hero.Vanguard => "....bbbbb/..bb+++bbb/.bb+bbbbbbb/.bbbabbabbb/bbbabb.bbba/bbaba...abb/aba....b..b/abb/a.b",
                    Hero.TwilightKnight => "....b.bbb/..bbb+++bb/.bbb++bbbbb/bbbbbbbabbb/.bbbabba.bb/ababbba..bb/abb.b....b/bbb/.ab",
                    Hero.HeavyWarrior => "....aaaaa/..aabbaaaa/.aabaaabbaa/aaabaabbaaa/aaaaa..aaaa/aaab......a/aaa/.aa",
                    Hero.HeavyBulwark => ".....aa.a/..aaaaaaa/aaabaaabaaa/.aabaabaaaa/aaaaaabaa.a/aaaba.aa..a/.aaa..a...a/.aa",
                    Hero.ShieldCommander => "..a.aa..a/..aaaaaaa./.aaaabbaaaa/aabbaaaaaaa/.aaaabaa.ba/aaa......a/.aa/.aa",
                    Hero.GreenRanger => ".....aaaa/..aaabaaaa/.aabbaabaaa/aaabaabaaba/aaaba.aabaa/aaaaa..aba./aaa.a..aa.a/aa..a..a..a/.a",
                    Hero.ForestStalker => "....aa.aa/..aaaaaaaba/.aaabbaaaaa/aabbbbaaaaa/aaaabaa.aba/aaaaa....ba/aaba..a...a/aaa/aa",
                    Hero.StarChaser => "......a.aa/...aaaaaaa/.aaaabbaaaa/aabbbaaaaaa/.aaabaab.aa/aaaaaba..a./aaaba.a...a/.aa.a/aa",
                    Hero.SilverArcher => "....bbbbb/...b++++bb/..b++bbbbbb/.bbbbb+bbbbb/.babb.bbb.b/abb.b..b..b/.bb....b..b/.bb/.bb",
                    Hero.EclipseArcher => "....bbbb/..bb++++bb/.bb++bbbbbb/bbbbbbb+bbb/bbbabbbbbbb/bbbb.bb.bbb/bbb..b...bb/bab/.bb",
                    Hero.GloomWatcher => "....bbbbbb/..bb++++bbb/.b++bbbbbbb/bbbbbabbbbb/bbbbbbbabbb/bb.bbb.bb.b/bb.bb..b..b/bb.b...b/bb",
                    Hero.StarMage => ".....aa/...aaaaaaa/.aaaaaabaaa/.abaaaaabaa/aaaabaa.baa/aaabb.aaa.a/.aa...aa..a/.a",
                    Hero.StarfireMage => "....aa..a/.a.aaaaaaa/.aaaabbaaaa/aaabbaa.aaa/.aaaa....aa/.aa.a.....a/.aa......a/.a",
                    Hero.Chronomancer => "....aaaaa/..aaabbaaa/.aabbaaaaaa/aaabaa.aaaa/aaaaa...aba/.aaaa....aa/.a.a......a/.aa",
                    Hero.ArcaneApprentice => "....aaaaa/..aaabbaaa/.aabbaabaaa/aaabaaabaab/aaaaaabaabaa/aaaba.aaaaa/aaa.a.aa..a/aa...a../.aa",
                    Hero.CalamityChanter => ".....aaa/..aaaaaaa.a/.aabbaaaaaa/aaabaabaaab/aaaba.abbaa/aaaaa..aaba/aaba...a..a/aaa....a/aa",
                    Hero.VoidWeaver => ".....aaaa/..aaaaaaab/.aaabbaaaaa/aaabbaabaaaa/baaaaabaaaa/aaabaab.aaa/aaa.aa..ba./aaa.a...a/aa..a",
                    Hero.DawnHealer => "....bbbbb/..bb++bbbb/.bb++bbb+bb/bbbbbabbbbb/bbabb..bbbb/.bbb....bbb/bbb......bb/.bb/.b",
                    Hero.DivinePriest => "....bbbb/...b++++bb/..bb++bbbbb/.bbbbbbbbbb/bbbaabbabbb/bbabbb..bab/bbb.b.....b/bb..b/bbb",
                    Hero.FallenAcolyte => "....bbbb/..bbb++bbb/.bb++bbbbbb/bbbbbbbbbbb/bbabbbabbbb/bbbbba.bbbb/bab.b...bbb/bb..b/bbb",
                    Hero.GoldHunter => "....aaaa/..aabaaaaa/.aabbaaaaaa/.aaaababaaa/aaaaaabaaaa/.aaaaa.a.aa/aaa.a..a..a/.aa.a/aa",
                    Hero.RelicHunter => "...aa..a./.aabbaaaa.a/aaaba.abaaa/.aaaabbaaaa/aaabaaaa.a./.aaa....aa/aaaa....a.a/.aa/aa",
                    Hero.GildedMerchant => "....aa.aa/.a.aaaaaaa/.aaabbaaaaa/aaabbaaabaaa/.aaaaa.aaaa/aaaa....aa./.aa.....a.a/.a",
                    Hero.RadiantMixer => "...bb.bbb/..bbb++bbb/.bb++bbbbbb/bbbbaabaabb/.baaaa#aaaa/bbbb.b.b.bb/bb..b..b..b/.b",
                    Hero.MistAlchemist => "....bbb.b/.bbbb+bbb.b/..bb+++bbbb/.b+bbbbbbbbb/bbaaaaaaaba/bbbbbb.b.bb/.bb..b....b/.bb",
                    Hero.FateWeaver => "....bbbbb/..bbb+++bb/.bb++bbbbbb/bbbbbabbbbb/bbbbb..bbbb/bbbb....bbb/bbb......bb/bb/bbb",
                    Hero.Apocalypse => "....bbbbb/..bbb++bbb/.bb++bbbabb/.bbbbbbabbb/abbbb..bbb./.bbb...ab.b/.ab.....b.b/.bb",
                    Hero.Chant => "...bbbbb/..bb++bbbb/.b++bbb+bbb/bbbbbaabbbb/bbbba...bbb/bbba....abb/bbb......bb/bbb/.bb",
                    Hero.IntelligenceOfficer => "....aa.aa/..aaaaaaaa/.aaaaabbaaa/.aabbaaaaaa/aaaa...a.aa/.aa....a..a/.aa....a/.a",
                    Hero.DeepSeaWhisper => ".....bbbb/...bb++++bb/..b++bbbbbbb/.b+bbbbabbb/bbbbabbbabb/bbb.bbb...b/bb.bb.....b/bb.b/bb",
                    Hero.GraveGardener => ".....aaaa/...aaaaaaa/..aaaaaaaaa/.aaaabbbbbbb/abab++++++b/..++++b+++./.++b...+..+/.++.......+/.++",
                    Hero.RotBloomWitch => "....bbbb/..bbb+++bb/.bbb++bbbbb/bb+bbbbbbbb/bbbabbbbbbb/bbbb..bb.ab/bbb....b..b/bb.....b/bb",
                    Hero.DiSha => "....aaaa/..aaabbaaa/.aabbaaaaaa/aaabaaaaaaa/aaaaaaaaaaa/bbbbaaaaaaa/aaabbbbbbba/aaa......aa/aaa",
                    Hero.AbyssKeeper => "....aaaaa/..aaaabbaa/.aaabaaaaaa/aaabaaaaaaa/aaaaababaaa/aaaab.aaaba/aaaa...a..a/aaa...a/.aa",
                    Hero.WhiteFeatherArcher => ".....aaaa/..aaabbaaa/.aabbaaaaaa/aaabaaabaaa/aaaaa.aaaba/aaaa..aa.aa/aaba..a...a/aaa..a/aaa",
                    Hero.TianGong => "....aaaaa/..aaabbbaa/.aabbaaaaaa/aaabaaaaaaa/aaaaabbbaba/aaaaabbbbbb/aaa.......a/aaa/.aa",
                    _ => "....aaaa/..aaabaaaa/.aabbaaaaaa/aaabbaaaaaa/aaaab..abaa/aaaab...aba/aaab.....aa/aaa/aa"
                });

                if (blink) Draw(x-1,y+10,"##..##");
                else Draw(x,y+9,"#...#/#...#");
                switch (h)
                {
                    case Hero.HeavyWarrior:
                        Draw(x-3,y+8,"aa.aa..aa/a/a/aaa.aaa.a/aaa.++.aa/.aaaaaaa/..abaa");
                        break;
                    case Hero.HeavyBulwark: case Hero.ShieldCommander: case Hero.EmberBrawler:
                        Draw(x,y+8,"a....a/.a"); break;
                    case Hero.IntelligenceOfficer:
                        Draw(x-2,y+8,"a.bb..bb/.b#b.b#b/..bb..bb");break;
                    case Hero.RadiantMixer: case Hero.MistAlchemist:
                        Draw(x-3,y+4,".aa..aa/a+baa+ba/aaa.aaa"); break;
                    case Hero.SilverArcher: case Hero.EclipseArcher:
                        Draw(x-5,y+1,"aa..aa/.aaaaa/..a.aa");
                        if (h==Hero.EclipseArcher) Draw(x-7,y+5,"aa..a/.aaa/..aa/.aa/aa");
                        break;
                    case Hero.DawnHealer: case Hero.DivinePriest: case Hero.Chant:
                        Draw(x-5,y+6,".+./+a+/.+./.+");
                        if (h == Hero.Chant) Draw(x-7,y+5,"..bb/.bab/bab/bbb/ab/.bab/.bb/bb");
                        if (h==Hero.DivinePriest) Draw(x-5,y+3,"...+.....+/..++..+..++/.bb+++a+++b/......+");
                        break;
                    case Hero.FallenAcolyte:
                        Draw(x-7,y+1,"aa.........aa/.aa.......aa/..aa.....aa/..aabbbbbba/..a");
                        Draw(x-2,y+8,"aaaaaaaaa/aa#aab#aa/aaaaaaaaa"); break;
                    case Hero.ArcaneApprentice: case Hero.CalamityChanter: case Hero.VoidWeaver:
                        Draw(x-5,y+6,".b./b+b/.b/.+");
                        if (h == Hero.VoidWeaver) Draw(x-10,y+2,"..bbb/.b...b/b...b/b..b/.bb");
                        if (h == Hero.CalamityChanter) Draw(x-7,y+2,"b..b/.bb/..bb/.b..b");
                        break;
                    case Hero.StarfireMage: case Hero.Chronomancer:
                        Draw(x-1,y+8,".bb..bb/b#bb.b#b/.bb..bb");break;
                    case Hero.WhiteFeatherArcher: case Hero.TianGong:
                        Draw(x-8,y+3,"+..+/.+++/.b+++/..b+/..b");
                        if (h==Hero.TianGong) Draw(x-2,y+8,"bbbbbbbb/b++++++b/.bbbbbb");break;
                    case Hero.DiSha:
                        Draw(x-7,y+1,"..aa/.aaa/aaa/aa.a/aa/aa");
                        Draw(x-3,y+8,"aaaaaaaaa/bbbbaabbb/.aa+++++a");break;
                    case Hero.DeepSeaWhisper: Draw(x-8,y+7,"+...b/.+bb+/.b++b/..b+");break;
                    case Hero.GraveGardener: Draw(x+2,y+3,"..+b/.b++b/b+b+/.b..b");break;
                    case Hero.AbyssKeeper: case Hero.StarWeaver:
                        Draw(x-6,y+4,".b.b/b+b+b/.b.b/.+");
                        if (h==Hero.StarWeaver) Draw(x-6,y+1,".aaa/abbba/aabaa/.aaa");
                        break;
                    case Hero.RotBloomWitch:
                        Draw(x-7,y+2,".a..a..a..a.a/..aa.aa.aa.a/...aabaaaaa/..b+b/...b/..a/..a");
                        Draw(x-10,y+4,".....aa/....aaa/...aa.a/..aa.a/.aa.aa/aa.aa/a.aa/.aa/aa");break;
                }
            }

            private void Gear(Hero h, int x, int y)
            {
                // Near sleeve swings out of phase with the foot. The far hand
                // remains on its prop when the sprite lunges.
                Draw(-5 - (x-8)/2, y, "aa/ab/++");
                Line(3, y+1, x-1, y, Base);
                Draw(x-2,y,"++/a+");
                switch (h)
                {
                    case Hero.CampGuard: case Hero.KindleGuard:
                        Draw(x-3,y-3, ".aabbaa/abababa/baabaaba/aaabbaaa/aab+bbaa/aab+bbaa/aaabbaa/.aaaba/..aaa/...a");
                        if (h==Hero.KindleGuard)
                            Draw(-8,y-3,"..ab./.a+aa/aaaba/aaaba/.aaa");
                        break;
                    case Hero.EmberBrawler:
                        Draw(x-3,y-8,"....b/..b.b..b/.bb.bb.b/.bb+bbbb/bb++b+bb/b+++bbb/.b++abb/.bbaabb/..aaab/..abb");
                        Draw(-6,y-1,"abb/baa/baa/.bb"); break;
                    case Hero.ValiantSoldier: case Hero.Vanguard:
                        if (h == Hero.Vanguard) x--;
                        Line(x, y-7, x, 21, Base);
                        Draw(x-1,y-10,".+/+b+/+b+/.b");
                        if (h == Hero.Vanguard)
                        {
                            Draw(x,y-9,"baaa/ba+aa/b++aaa/ba+aa/baaa");
                            Draw(-6,y-2,".b++b/b++++b/+abba+/+abba+/b++++b/.b++b");
                        }
                        else Draw(-6,y-2,".bbb/bbaab/ba+ab/bbaab/.bbb");
                        break;
                    case Hero.TwilightKnight:
                        Draw(x-1,y-10,"...+/..+b/..+b/..+b/.+b/.+b/.+b/.+b/bb+bb/.bb/.a");
                        Draw(-6,y-3,".b++b/b+++bb/++ab+b/ab++b/.aba");break;
                    case Hero.HeavyWarrior: case Hero.HeavyBulwark: case Hero.ShieldCommander:
                        Draw(x-4,y-5,h switch {
                            Hero.HeavyWarrior=>".bbbbbbb/b+++++++b/b+baabb+b/b+babab+b/b+babab+b/b+babab+b/b+babab+b/b+babab+b/b+babab+b/b+baabb+b/b+++++++b/.bbbbbbb",
                            Hero.HeavyBulwark=>"bbbbbbbbb/b+++bbbab/baaaaaaab/baabaabab/baa+b+aab/bab+++bab/baa+b+aab/baabaabab/.baaaaab/.baaabb/..baab/...bb",
                            _=>".bbbbbb/b++++++b/bbaaaabb/baabbaab/baabbaab/bab++bab/baabbaab/baabbaab/bbaaaabb/.b++++b/..bbbb"
                        });
                        if (h==Hero.ShieldCommander) Draw(-8,y-7,"..b/.b+b/..b/.bbb/bb+bb/..b/..b/..b/..b/..b/..b/..b/..b");
                        break;
                    case Hero.GreenRanger: case Hero.ForestStalker: case Hero.StarChaser:
                    case Hero.SilverArcher: case Hero.EclipseArcher: case Hero.GloomWatcher:
                    case Hero.TianGong: case Hero.WhiteFeatherArcher:
                        HeroBow(h, x-1, y);break;
                    case Hero.DawnHealer: case Hero.DivinePriest: case Hero.StarMage:
                    case Hero.StarfireMage: case Hero.DiSha: case Hero.RotBloomWitch:
                        Line(x+1,y-7,x,21,Trim);
                        Draw(x-2,y-10,h switch {
                            Hero.StarMage=>"..bbbb/.bb..+b/bb.+.b/..++b./.bba/ba",
                            Hero.StarfireMage=>"...b/.b.b.b/..b+b/bb+++bb/..b+b/.b.b.b/...b",
                            Hero.DiSha=>"...a/.a.ba/abb+bba/..ab..a/.aaab/..ab",
                            Hero.RotBloomWitch=>".a..a/a.b.ba./.b++b.b/ab++ba/.abab/..aa",
                            Hero.DivinePriest=>".b.b.b/.b+++b/bb+b+bb/.b+++b/..bbb/...b",
                            _=>"...+/.b.b.b/..b+b/+b+++b+/..b+b/.b.b.b/...+"
                        });
                        break;
                    case Hero.Chronomancer:
                        Draw(x-2, y-6-sway, "..bbb/.b+++b/b+b+++b/b+bb++b/b+++++b/.b+++b/..bbb");break;
                    case Hero.RadiantMixer: case Hero.MistAlchemist:
                        Draw(x-1,y-6-sway,h==Hero.RadiantMixer ? "..a/..+/..b/.bbb/+bbab/+++++" : ".aaa/..+/..+/.bba/b++aa/bbaaa/.bbb");
                        if (h==Hero.MistAlchemist) Draw(x,y-9-sway,"b/.b/..b");break;
                    case Hero.Chant: case Hero.IntelligenceOfficer:
                        Draw(x-5,y-2,h==Hero.Chant ? "+aaa+a/abbbba/ab+aba/aabbba/++aa++" : "...++/a++b+/a+bb/abbb/a++/a");break;
                    case Hero.GoldHunter:
                        Draw(x-1,y-5-sway,".bbb/b+abb/b++ab/bbbab/.bbb");break;
                    case Hero.RelicHunter: Draw(x-2,y,".aaa/a.a.a/bbbbb/aa+aa/ababa/aaaaa");break;
                    case Hero.GildedMerchant:
                        Draw(x-2,y-4,"...+/.abbb/ab++ba/.abba/aabbba/abbbba/.aaaa");
                        Draw(-7,y-1,".bbb/b+bab/babab/.bbb");break;
                    case Hero.GraveGardener:
                        Draw(x-3,y-5,"..b.b/.bbbbb/..b+b/..bbb/.a.b.a/..aaa");
                        Draw(x-3,y,"aaaaaa/abbbba/.abba/.aaaa");
                        Draw(-9,y-1,"..++/..+/.a/a/ba/bb"); break;
                    case Hero.DeepSeaWhisper:
                        Draw(x-1,y-3-sway,"....+/.+..b/..bb/++b");break;
                    case Hero.FallenAcolyte:
                        Line(x,y-8,x,21,Base);
                        Draw(x-2,y-9,"..a...a/.aabab/.abbba/..aab");break;
                    case Hero.StarWeaver:
                        Draw(x-3,y-6-sway,".bb.bb/b..+..b/b.+++..b/.b.+...b/..bb.bb/....b");break;
                    case Hero.AbyssKeeper:
                        Draw(x-1,y-4-sway,"..b/.b+b/..b/..+/.+");
                        Draw(-8,y+1,"..bb/.b++/b++/b+"); break;
                    case Hero.Apocalypse:
                        Draw(x-3,y-7-sway,"..bbb/.b++bb/b++bbbb/bbbbbab/baabaab/.baabb/..bbb"); break;
                    case Hero.ArcaneApprentice: case Hero.CalamityChanter:
                    case Hero.VoidWeaver: case Hero.FateWeaver:
                        Draw(x-1,y-6-sway,h switch {
                            Hero.VoidWeaver => ".bbb/bb..b/b.a+b/bba.b/.bbb",
                            Hero.ArcaneApprentice => ".b./b+b/.b/b..b",
                            Hero.CalamityChanter => ".b...b/..bbb/bb+b+b/..bbb/.b..b",
                            _=>".aaa/a+++a/a+b+a/a+++a/.aaa"
                        });
                        break;
                }
            }

            private void HeroBow(Hero h, int x, int y)
            {
                int n = h is Hero.GreenRanger or Hero.SilverArcher or Hero.WhiteFeatherArcher ? 5 : 7;
                int pull = attacking ? 3 : 0;
                int wood = h is Hero.SilverArcher or Hero.EclipseArcher ? Base : Trim;
                for (int s=-1;s<=1;s+=2)
                {
                    Line(x-1, y+n*s, x-pull, y, Light);
                    Line(x, y+n*s, x+3, y+(n-3)*s, wood);
                    Line(x+3, y+(n-3)*s, x+3, y+s, wood);
                    if (h==Hero.TianGong || h==Hero.WhiteFeatherArcher)
                        Draw(x+2,y+(n-2)*s-1, s<0 ? "..+/.++/++" : "++/.++/..+");
                    if (h==Hero.ForestStalker || h==Hero.GloomWatcher)
                        Draw(x+2,y+3*s,"..b/.bb/bb");
                    if (h==Hero.EclipseArcher || h==Hero.StarChaser)
                        Spark(x+2, y+(n-2)*s);
                }
                Line(x-pull,y,x+4,y,Light);
                Draw(x+4,y-1,"b/b+/b");
            }

            // A diagonal highlight travels over the fabric, never the black ink.
            private int ShinePosition() => 11 + 2 * ((tick + (int)look.Identity * 5) % 28);

            public void Radiance(NesCanvas canvas, int x, int feet, int height)
            {
                int t = tick + (int)look.Identity * 5;
                const int gold = 0x27, light = 0x30;
                bool compact = height < 22;
                int radius = height * 11 / 24;

                // The halo stays below damage numbers. Tiny portraits only have
                // room for the two glints between the cursor and the seat number.
                if (!compact)
                {
                    int halo = feet - height - 2 - (t / 7 & 1);
                    int half = height / 5;
                    canvas.Rect(x-half, halo-1, 2, 1, gold);
                    canvas.Rect(x+half-1, halo-1, 2, 1, gold);
                    canvas.Rect(x-half+1, halo, half*2-1, 1, gold);
                    canvas.Rect(x-half+2, halo+1, half*2-3, 1, gold);
                    canvas.Rect(x-1, halo-1, 3, 1, gold);
                    canvas.Pixel(x, halo-2, light);
                    canvas.Pixel(x, halo, light);
                    canvas.Rect(x-half+2 + t%7*(2*half-5)/6, halo+1, 2, 1, light);
                }

                for (int s = -1; s <= 1; s += 2)
                {
                    int phase = (t + (s < 0 ? 0 : 7)) % 14;
                    int rise = phase * (height - 5) / 13;
                    int u = x + s * (radius + (phase < 4 || phase >= 11 ? -1 : 1));
                    int v = feet - 3 - rise;
                    int size = phase < 2 || phase > 11 ? 0 : phase < 5 || phase > 8 || compact ? 1 : 2;
                    if (!compact)
                    {
                        int width = radius - 1 - (t / 3 & 1);
                        canvas.Rect(x + s * width - 2, feet-1, 5, 1, gold);
                        canvas.Pixel(x + s * (width+3), feet-2, light);
                        canvas.Pixel(x + s * (width+4), feet-3, gold);
                        canvas.Pixel(x + s * (radius+2), feet-height/2 - phase%7 + 4, gold);
                        canvas.Pixel(x + s * (radius-3), feet-height + 4 - phase%7, light);
                    }
                    if (size > 0)
                    {
                        canvas.Rect(u-size, v, 2*size+1, 1, gold);
                        canvas.Rect(u, v-size, 1, 2*size+1, gold);
                        if (size == 2)
                        {
                            canvas.Rect(u-1,v,3,1,light);
                            canvas.Rect(u,v-1,1,3,light);
                            canvas.Pixel(u,v-3,light);
                            canvas.Pixel(u,v+3,light);
                        }
                    }
                    canvas.Pixel(u,v,light);
                }
            }
        }
    }
}
