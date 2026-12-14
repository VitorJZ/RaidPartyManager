using System;
using RaidPartyManager.Domain;
using static RaidPartyManager.Presentation.RetroInk;

namespace RaidPartyManager.Presentation
{
    internal static partial class RetroBattle
    {
        private static void Missile(NesCanvas c, Actor a, BattleEvent action, int x, int y, bool arrow, float t, int tick)
        {
            string who = a.Card.Character.Id;
            int d = a.Direction, f = tick & 7, step = (int)(t*32);
            int crest = Sin(step/2, 7);
            var ink = action.DamageForDisplay.Count > 0 ? action.DamageForDisplay[0].Type : DamageType.Default;
            int color = ink switch
            {
                DamageType.Fire => 0x27, DamageType.Lightning => 0x23,
                DamageType.True => Gold, _ => action.ActionKind == ActionKind.Heal ? Green : a.Color
            };
            if (action.SkillBookId != null || action.ActionKind != ActionKind.Attack)
            {
                if (action.ActionKind == ActionKind.Heal)
                {
                    Stamp(c,x-4,y-crest-4,".aa...aa./abba.abba/a+bbabbba/abbbbbbba/.abbbbba./..abbba../...aba.../....a....",0x09,Green);
                    Glint(c,x-d*7,y-crest-2,f%3,White);
                }
                else if (action.ActionKind == ActionKind.Shield)
                {
                    Stamp(c,x-4,y-crest-5,"bbbb+bbbb/baaa+aaab/baaa+aaab/b+++++++b/baaa+aaab/.baa+aab./..ba+ab../...b+b.../....b....",0x12,Sky);
                }
                else if (arrow) Arrow(c,x,y,d,ink==DamageType.Default ? Gold:color,true);
                else if (ink==DamageType.Lightning) Bolt(c,x-d*18,y,x,y,f,0x23);
                else Orb(c,x,y-crest,d,ink==DamageType.Default ? 0x24:color,tick);
                return;
            }

            switch (who)
            {
                case "DeepSeaWhisper":
                case "EnemyDrownedLanternRay":
                case "EnemyTideFollower":
                case "EnemyMudEel":
                    int size=who=="DeepSeaWhisper"?9:a.Boss?12:6;
                    for(int h=-size;h<=size;h++)
                    {
                        int px=x-d*(h*h/size);
                        c.Rect(px-2,y+h,4,1,Sky);
                        c.Pixel(px+2*d,y+h,White);
                        c.Pixel(px-2*d,y+h,0x11);
                    }
                    for (int i=0;i<4;i++)
                        c.Rect(x-d*(5+i*3),y+Sin(i*11+f*2,5),2,1,White);
                    return;
                case "EnemySilkMother":
                case "EnemyBloodSilkGuard":
                case "EnemyShroudWeaver":
                    for(int s=-1;s<=1;s+=2)
                    {
                        int py=a.Middle+s*2;
                        for(int i=1;i<=8;i++)
                        {
                            int px=a.X+(x-a.X)*i/8, next=a.Middle+(y-a.Middle)*i/8+s*Sin(i*6+f,3);
                            c.Line(a.X+(x-a.X)*(i-1)/8,py,px,next,s==1?0x16:0x35);
                            py=next;
                        }
                    }
                    Drop(c,x,y,3,Red); Glint(c,x,y,2,White); return;
                case "EnemyBloodProphet":
                case "EnemyBloodMoonEnvoy":
                case "EnemyNamelessKing":
                case "EnemyFogAngler":
                case "Apocalypse":
                    Arc(c,x,y-crest,7,3+f%3,0x24);
                    Drop(c,x,y-crest,3,Ink);
                    c.Rect(x,y-crest-2,1,5,Red);
                    for(int i=0;i<3;i++)c.Rect(x-d*(9+f+i*3),y-crest+i*2-2,3,1,0x14);
                    return;
                case "EnemyTwinHunter":
                    if (a.Home<192) Arrow(c,x,y,d,Red,true);
                    else { Arc(c,x,y,6,6,0x23); Glint(c,x,y,5,0x34); }
                    return;
                case "StarChaser": case "StarWeaver": case "StarMage": case "StarfireMage":
                case "EnemyAstralGovernor": case "EnemyLensSurveyor": case "FateWeaver":
                    int cy = y - crest;
                    for (int i=0;i<3;i++)
                    {
                        int u = x-d*i*6, v = cy + Sin(i*4+step,3);
                        if(i>0) c.Line(u,v,x,cy,0x23);
                        Glint(c,u,v,5-2*i,i==0?0x38:0x34);
                    }
                    if (who=="StarWeaver" || a.Boss) Arc(c,x,cy,9,4,0x32,step,24);
                    return;
                case "GreenRanger": case "ForestStalker":
                    Arrow(c,x,y,d,Green,false);
                    for(int i=0;i<3;i++)
                    {
                        int px=x-d*(10+i*5), py=y+Sin(i*9+step,5);
                        Stamp(c,px-2,py-2,"...b/.abb/abb./a...",0x0a,0x39);
                    }
                    return;
                case "WhiteFeatherArcher":
                    Arrow(c,x,y,d,White,false);
                    for (int i=0;i<3;i++)
                    {
                        int px=x-d*(14+i*3), py=y+Sin(i*10+step,5);
                        c.Line(px,py,px-4*d,py-(i==0?3:-3),White);
                    }
                    return;
                case "SilverArcher": case "EclipseArcher": case "GloomWatcher": case "EnemyMistWraith":
                    Arrow(c,x,y,d,who=="SilverArcher"?0x31:0x34,false);
                    for(int i=0;i<2;i++)
                    {
                        int px=x-d*(9+i*8), py=y+Sin(f*5+i*16,4);
                        Arc(c,px,py,4-i,4-i,i==0?White:0x23,d>0?-7:9,14);
                    }
                    return;
                case "EnemyArsonExaminer": case "EnemyAshLanternAdept": case "EnemyLanternMoth":
                case "EnemyCrucibleRegent": case "EnemyKilnTender": case "EnemyWalkingKiln": case "EnemyWeldFirefly":
                    Orb(c,x,y-crest,d,0x16,f);
                    for(int i=0;i<3;i++)Glint(c,x-d*(3+i*4),y-crest-(f+i*4)%7,2,0x27);
                    return;
                case "RotBloomWitch": case "MistAlchemist": case "RadiantMixer": case "EnemyGraveFern":
                case "EnemyGlassGardener": case "EnemyBrassQuack":
                    for(int i=0;i<5;i++)
                    {
                        int px=x+Cos(i*7+f*3,4), py=y-crest+Sin(i*7+f*3,4);
                        Drop(c,px,py,2,i%2==0?0x24:0x39);
                    }
                    Drop(c,x,y-crest,2,0x09); c.Pixel(x,y-crest,White);
                    return;
                case "EnemyBellMagistrate": case "EnemyGraveBell": case "EnemyFuneralDrummer":
                case "EnemyPhonoHerald": case "Chant":
                    for (int i=0;i<3;i++) Arc(c,x-d*i*5,y,3,3+i*3,i==0?White:Gold,d>0?-6:10,12);
                    c.Rect(x,y-5,1,8,Gold);c.Rect(x-2,y+2,3,2,Gold); return;
                case "Chronomancer": case "EnemyFareInspector": case "EnemyPressureBishop": case "EnemyMailSphere":
                    Arc(c,x,y-crest,6,6,0x27);
                    for(int i=0;i<8;i++) c.Rect(x+Cos(f+4*i,7)-1,y-crest+Sin(f+4*i,7)-1,3,2,Gold);
                    c.Line(x,y-crest,x+Cos(f*3,4),y-crest+Sin(f*3,4),White);return;
                case "EnemyBlockadeAdmiral": case "EnemyFogSignalGunner": case "EnemyCrackedPotter":
                case "EnemyPostmaster": case "EnemyCabinetMaw":
                    Drop(c,x,y-crest,4,Ink); c.Rect(x-2,y-crest-3,3,2,0x31);
                    for(int i=0;i<3;i++)Drop(c,x-d*(5+6*i),y-crest+Sin(f*3+i*6,2),3-i,i==0?0x27:0x10);
                    return;
                case "CalamityChanter": case "EnemyWireDispatch": case "EnemySignalBeacon":
                    Bolt(c,x-d*19,y-2,x,y,f,0x23); Glint(c,x,y,4,Gold); return;
                case "GoldHunter": case "RelicHunter": case "GildedMerchant":
                    Drop(c,x,y-crest,5,0x07); Drop(c,x,y-crest,4,Gold);
                    c.Rect(x-1,y-crest-3,2,7,0x17);
                    Glint(c,x+3,y-crest-2,2,White);return;
                case "EnemySepulchralMatron": case "EnemyDirgeAcolyte": case "EnemyBoneNun": case "EnemySoulStitcher":
                case "EnemyPhosphorWisp": case "VoidWeaver": case "AbyssKeeper":
                    Drop(c,x,y-crest,6,0x23); Drop(c,x-d*2,y-crest-1,5,Ink);
                    for(int i=0;i<4;i++) c.Rect(x+Cos(f*3+i*8,8),y-crest+Sin(f*3+i*8,7),2,1,0x33);
                    return;
                default:
                    if (arrow) Arrow(c,x,y,d,color,false);
                    else Orb(c,x,y-crest,d,color,tick);
                    return;
            }
        }

        private static void Contact(NesCanvas c, Actor a, Actor victim, int f)
        {
            int d=a.Direction, x=victim.X, y=victim.Middle;
            string who=a.Card.Character.Id;
            switch(who)
            {
                case "EnemyRedEyeWolf": case "EnemyThornBear": case "EnemyBoneHyena":
                case "EnemyCoffinHound": case "EnemyBogieHound": case "EnemyCarrionRaven":
                case "EnemyMoonBat": case "EnemyRedMoonKing": case "EnemyRivetMantis":
                case "EnemyShearCentipede": case "EnemySaltCrab":
                    for(int i=-1;i<=1;i++)
                    {
                        int x1=x+d*(f*2-11+i*5), y1=y+f*2-12;
                        int x2=x1+d*(11-f), y2=y1+14-f;
                        c.Line(x1,y1,x2,y2,White);
                        c.Line(x1-d,y1,x2-d,y2,who=="EnemyMoonBat"?0x24:0x16);
                        c.Line(x1-d*2,y1+1,x2-d,y2-1,Red);
                    }
                    if(who=="EnemyRedMoonKing") Arc(c,x,y,16+f,8+f,Gold,f*3,22);
                    return;
                case "HeavyWarrior": case "HeavyBulwark": case "CampGuard": case "ShieldCommander":
                case "DiSha": case "EnemyRoyalEngine": case "EnemyRoadBrute": case "EnemyMooringWarden":
                case "EnemyAnchorHermit": case "EnemyDieBoxer": case "EnemyGatePunch": case "EnemyTombShield":
                case "EnemyPallbearer": case "EnemyLuggageCrane": case "EnemyCokeBoar":
                    DrawMark(c,Mark.Shock,x,y,d,f);
                    for (int i=0;i<3;i++) c.Line(x-13*d,y-8+i*7,x+d*(3+f*2),y-5+i*5, i==1?White:Gold);
                    return;
                case "EnemyHeadlessRider": case "EnemyRustSpear": case "Vanguard": case "ValiantSoldier":
                case "EnemyOathlineGuard": case "EnemyTurbineKnight": case "EnemyForkFisher":
                case "EnemyRustChain":
                    DrawMark(c, Mark.Strike,x,y,d,f);
                    if(a.Boss)
                        for(int i=1;i<3;i++)
                            c.Line(x+16, y-7*i, x-f*4, y+6*i, i==1?0x24:0x16);
                    return;
                case "GraveGardener": case "RotBloomWitch":
                    for(int i=0;i<5;i++)
                    {
                        int angle=f*2+i*6,r=5+f*2;
                        Stamp(c,x+Cos(angle,r)-2,y+Sin(angle,r)-3,".ab../abb./.bb./..b.",0x15,0x35);
                    }
                    DrawMark(c, Mark.Roots,x,y,d,f);return;
                case "KindleGuard": case "EmberBrawler": case "EnemyCrucibleRegent": case "EnemyWalkingKiln":
                    DrawMark(c,Mark.Flame,x,y,d,f); Shards(c,x,y,f,22,Gold,5); return;
                case "FallenAcolyte": case "TwilightKnight": case "AbyssKeeper":
                case "EnemyGraveExecutioner": case "EnemyNamelessKing": case "EnemySplitCoffin":
                    for(int i=0;i<3;i++)
                        Arc(c,x,y,10+f+i,15+i,d>0 ? (i==1?White:0x24) : (i==1?Red:0x16),f*2+(d>0?-12:4),13);
                    Glint(c,x,y,Math.Max(1,6-f),0x35);return;
                default:
                    int cx=x+d*(9-3*f), cy=y-10+f*3;
                    c.Line(cx-7*d,cy+5,cx+6*d,cy-6,White);
                    c.Line(cx-4*d,cy+6,cx+5*d,cy-2,Gold);
                    Shards(c,x,y,f,17,White,5);
                    return;
            }
        }
    }
}
