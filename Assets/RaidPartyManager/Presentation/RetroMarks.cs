using System;
using RaidPartyManager.Domain;
using UnityEngine;
using static RaidPartyManager.Presentation.RetroInk;
using E = RaidPartyManager.Domain.EquipmentEffect;
using S = RaidPartyManager.Domain.SkillEffect;
using K = RaidPartyManager.Domain.StatusKind;

namespace RaidPartyManager.Presentation
{
    internal static partial class RetroBattle
    {
        private enum Mark
        {
            Wave, Dose, Thorns, Ward, Cheers, Mask, Wings, Flame, Snow, Shatter, Ice, Roots,
            Prism, Bolt, Coin, Cut, Clock, Poison, Mend, Spray, Steam, Wind, Charm, Bell, Eye,
            Doom, Web, Dizzy, Curse, Blood, Shock, Eclipse, Lens, Strike, Star, Expose, Chains, Steps,
            Notes, Comet, BreakWard, Downbeat, Rush, Bloom
        }

        private static Mark Emblem(RetroProcs.Cue cue)
        {
            if (cue.Specialty != RetroPassive.None) return cue.Specialty switch
            {
                RetroPassive.LightPack or RetroPassive.Dividends => Mark.Coin,
                RetroPassive.Relics => Mark.Flame, RetroPassive.Recon => Mark.Lens,
                RetroPassive.SharePotion => Mark.Dose, RetroPassive.Starlight => Mark.Star,
                RetroPassive.FallingStar => Mark.Comet, RetroPassive.Rewind => Mark.Clock,
                RetroPassive.MoonVenom => Mark.Eclipse, RetroPassive.ShieldWall => Mark.Ward,
                RetroPassive.Pursuit => Mark.Rush, RetroPassive.Rekindle => Mark.BreakWard,
                RetroPassive.Nectar => Mark.Bloom,
                _ => Mark.Notes
            };
            if (cue.Status is { } status) return status switch
            {
                K.Frozen => Mark.Ice, K.Wet => Mark.Spray, K.Evaporation => Mark.Steam,
                K.Ember => Mark.Flame, K.ForestMark => Mark.Roots, K.Stunned => Mark.Dizzy,
                K.Poison => Mark.Poison, K.Doom => Mark.Doom, K.Chill => Mark.Snow,
                K.Vigor => Mark.Cheers, K.Swift => Mark.Steps, K.Thorns => Mark.Thorns,
                K.Exposed => Mark.Expose, K.Greed => Mark.Coin, K.Purity => Mark.Charm,
                K.Undying => Mark.Wings, K.Invincible => Mark.Bell, K.Injured => Mark.Blood,
                K.Weakened or K.Cursed => Mark.Curse, _ => Mark.Ward
            };
            if (cue.Skill != S.None) return cue.Skill switch
            {
                S.DawnPrelude => Mark.Notes, S.StarChorus => Mark.Notes, S.ShieldRush => Mark.Rush,
                S.CometArrow => Mark.Comet, S.DoubleTime => Mark.Downbeat,
                S.WarCry => Mark.Wave, S.BlazingFire or S.AnnealingOrder => Mark.Flame,
                S.AbsoluteZero or S.ColdTide => Mark.Ice, S.Sunshine => Mark.Star,
                S.StoneGuard or S.TwinCover or S.Intercept => Mark.Ward,
                S.HealingHands or S.FieldMedic => Mark.Mend,
                S.SweepNextAttack or S.CrimsonReap => Mark.Cut,
                S.LightningWhip or S.ThunderVerdict => Mark.Bolt, S.ToxicMist or S.VenomSurge => Mark.Poison,
                S.FleshFeast or S.BloodHunt => Mark.Blood, S.Sidestep => Mark.Steps,
                S.GoldenBell => Mark.Bell, S.FieryEyes => Mark.Eye,
                S.HeroicAnthem or S.LongNightPrayer => Mark.Charm, S.Intimidate => Mark.Curse,
                S.Earthquake or S.ExpressClearance => Mark.Shock, S.HookArrow => Mark.Chains,
                S.CloudPiercer or S.SiegeBolt or S.FuryRiposte => Mark.Strike,
                S.BronzeMirror => Mark.Lens, S.NightWatch => Mark.Eclipse,
                S.BackPay => Mark.Coin, S.BlockadeSalvo => Mark.Shatter, S.DeepwaterSurge => Mark.Spray,
                S.BurialEdict or S.DoomProphecy => Mark.Doom, S.MeridianTransit => Mark.Prism,
                S.ScarletWeb => Mark.Web, S.ReturnFromDeath => Mark.Wings, S.TwinHunt => Mark.Steps,
                _ => Mark.Star
            };
            return cue.Gear switch
            {
                E.RivetedShield => Mark.Ward, E.ShatterChime => Mark.BreakWard,
                E.DuetScore => Mark.Notes, E.StormFork => Mark.Bolt,
                E.RelayRing => Mark.Downbeat, E.StarShuttle => Mark.Comet,
                E.RitualMask => Mark.Mask, E.ElvenCharm => Mark.Wings,
                E.WindGlove or E.WindChime or E.Shortbow => Mark.Wind,
                E.VigorPotion or E.SwiftPotion or E.ResolvePotion or E.GreedPotion or E.ThornsPotion
                    or E.PurityPotion or E.PanaceaBottle or E.MurkyWater or E.TrialCask or E.ZuixianGourd => Mark.Dose,
                E.RainStone => Mark.Spray, E.BeePin or E.PoisonRecipe or E.WitchDoctorDoll => Mark.Poison,
                E.SunkenFrostChain => Mark.Chains, E.ThornPaw or E.ThornBuckle => Mark.Thorns,
                E.FireRing or E.FirstFire or E.EternalFire or E.KindlingLamp or E.CrucibleHeart => Mark.Flame,
                E.IceRing or E.ColdSoulReliquary => Mark.Snow, E.FrostHammer => Mark.Shatter,
                E.MoneyTreeBranch or E.GreedyHand or E.CoinDevourer or E.LionGoldStatue => Mark.Coin,
                E.LightningRing or E.ThunderEye or E.HarborWhistle => Mark.Bolt,
                E.StaticPrism or E.ElementalQuartz or E.ArcaneCrystal => Mark.Prism,
                E.Megaphone or E.CounterHorn or E.ChorusDrum => Mark.Wave,
                E.WarmBell or E.HeadlessCrown => Mark.Bell, E.GuardianBanner or E.StoneArmor or E.InsulatingOrb => Mark.Ward,
                E.ScarletRose or E.RedCord or E.RubyPendant => Mark.Blood,
                E.WolfEye or E.InsightTotem or E.EagleEye => Mark.Eye,
                E.CrimsonHourglass or E.CelestialGyro or E.Bagua => Mark.Clock,
                E.TreeRoot or E.StrangeSeed => Mark.Roots,
                E.ExecutionMask or E.Bludgeon or E.RebelEarring => Mark.Cut,
                E.StealthCloak => Mark.Eclipse, E.FacelessCrown => Mark.Curse,
                E.HealingRing or E.LifePendant => Mark.Mend,
                _ => Mark.Cheers
            };
        }

        private static void DrawProcs(NesCanvas c, RetroProcs procs, double now)
        {
            if (procs == null) return;
            procs.Advance(now);
            var cues = procs.Visible;
            int marked = 0, illustrated = 0;
            // Read newest-first at each priority. Leave the rear layer free for
            // a status and reserve the foreground for one unmistakable item.
            for (int priority = 3; priority >= 1; priority--)
            for (int i = cues.Count - 1; i >= 0; i--)
            {
                var cue = cues[i];
                if (cue.Priority != priority || cue.Start > now) continue;
                int idx = Find(cue.Recipient);
                if (idx < 0 || Cast[idx].Gone || Cast[idx].Entrance < .84f) continue;
                int f = (int)((now - cue.Start) * 8 / RetroProcs.Duration);
                int bit = 1 << idx;
                var a = Cast[idx];
                if ((marked & bit) == 0)
                {
                    DrawMark(c, Emblem(cue), a.X, a.Middle, a.Direction, f, cue.Gear);
                    marked |= bit;
                }
                if (cue.Item == null || (illustrated & bit) != 0 || f > 6) continue;
                illustrated |= bit;
                int px = Mathf.Clamp(a.Home - 8, 1, 239);
                int py = Math.Max(42, Ground - a.Height - 30 - f / 2);
                c.Rect(px - 1,py - 1,18,18,Ink);
                c.Rect(px,py,16,16,0x01);
                c.Rect(px,py+15,16,1,Gold);
                RetroItems.Draw(c, cue.Item, px, py);
                if (f < 4) Glint(c, px + 2 + f*4,py+1,2,Gold);
            }
        }

        private static void DrawMark(NesCanvas c, Mark mark, int x, int y, int d, int f, EquipmentEffect gear = E.None)
        {
            int radius = 4 + f * 2, phase = f * 3, pulse = 1 + Math.Min(f, 7 - f);
            switch (mark)
            {
                case Mark.Notes:
                    for (int j = 0; j < 3; j++)
                    {
                        int nx = x + 10 * (j - 1) + Sin(phase + 7*j, 3);
                        int ny = y + 7 - f*3 - (j == 1 ? 6 : 0);
                        Stamp(c, nx-2, ny-3, "...aa/...ab/...a./...a./.bba./a+b../.b...", j == 1 ? 0x24 : Sky, Gold);
                        if (f >= 3) Glint(c,nx+5,ny-4,f % 3 + 1,White);
                    }
                    break;
                case Mark.Comet:
                    for (int j = 0; j < 3; j++)
                    {
                        int tx = x + d*(f*5 - 16 - j*3), ty = y + 3*f - 10 + j*3;
                        c.Line(tx - 13*d, ty - 8, tx, ty, j == 1 ? White : Sky);
                        Glint(c, tx, ty, j == 1 ? pulse + 1 : 1, Gold);
                    }
                    break;
                case Mark.BreakWard:
                    for (int j = 0; j < 6; j++)
                    {
                        int a = 5*j+2;
                        int sx = x + Cos(a, radius), sy = y + Sin(a, radius);
                        c.Line(sx,sy,sx+Cos(a+7,4),sy+Sin(a+7,4),Sky);
                        c.Line(sx,sy,sx+Cos(a,3),sy+Sin(a,3),White);
                        c.Pixel(sx,sy,Gold);
                    }
                    if (f < 5) Glint(c,x,y,6-f,White);
                    break;
                case Mark.Downbeat:
                    for (int j = 0; j < 2; j++)
                    {
                        int dx = x + d * ((f % 4)*4 - 12 + j*8);
                        int ink = (j == f/4) ? White : Green;
                        c.Line(dx-5*d,y-8,dx+3*d,y,ink);
                        c.Line(dx-5*d,y+8,dx+3*d,y,ink);
                        c.Line(dx-5*d,y-6,dx+d,y,Green);
                        c.Line(dx-5*d,y+6,dx+d,y,Green);
                    }
                    break;
                case Mark.Rush:
                    for (int j=-1;j<=1;j++)
                        c.Line(x-16*d, y+5*j, x+(f-5)*d*2, y+5*j, j == 0 ? White : Sky);
                    Stamp(c,x-5+(f-3)*d*2,y-6,"bbbbbbbbbb/baaabbaabb/baabbbbaab/baaabbaabb/baaabbaabb/.baabbaab./..baaaab../...baab..../....bb....",0x12,Gold);
                    if (f >= 3) Glint(c,x+8*d,y,pulse,White);
                    break;
                case Mark.Flame:
                    for (int i = -2; i <= 2; i++)
                    {
                        int h = (f*4 + i*i*5 + i + 23) % 22;
                        int px = x + i*5 + Sin(phase+i*5,2), py = y+7-h;
                        Stamp(c,px-2,py-5,f%2==0 ? "..a../.aa../.aba./abbba/ab+ba/.b+b." :
                            "...a./..aa./aaba./abbaa/ab+ba/.b+b.",0x16,0x27,0x38);
                    }
                    break;
                case Mark.Dose:
                    int tint = gear switch
                    {
                        E.ResolvePotion => Sky, E.GreedPotion => Gold, E.ThornsPotion => Green,
                        E.PurityPotion => 0x31, E.SwiftPotion => 0x2d, E.MurkyWater => 0x24,
                        E.ZuixianGourd => 0x27, _ => Red
                    };
                    for (int i = 0; i < 6; i++)
                    {
                        int h = (f*4 + i*9) % 29;
                        int px = x + (i%2==0?1:-1)*(6+i%3*2) + Sin(h+i,2), py = y+10-h;
                        if (h >= 22) Glint(c,px,py,Math.Max(1, (29-h)/2),tint);
                        else { Drop(c,px,py,2,Ink); Drop(c,px,py,1,tint); c.Pixel(px-1,py-1,White); }
                    }
                    Arc(c,x,y+9,7+pulse*2,2,tint);
                    break;
                case Mark.Poison:
                    for (int i = 0; i < 5; i++)
                    {
                        int h = (i*7+phase)%23;
                        int px = x+Sin(4+h+i*8,10), py=y+9-h;
                        Drop(c,px,py,2,0x09); c.Rect(px-1,py-1,2,2,0x2a);
                        c.Pixel(px-1,py-2,0x39);
                    }
                    if (gear == E.BeePin)
                        Stamp(c,x-13+d*f*2,y-f,".++..++./..+..+../.#b#a#a#/##b#a#a#/..#.#.#.",0x27,0x38);
                    else if (f is >= 1 and <= 6)
                        Stamp(c,x-4,y-7-f,"..#####../.#bbbbb#./#b+++++b#/#b##b##b#/#b##b##b#/.#bb#bb#./..#b#b#../..#####..",0x0a,Green,0x39);
                    break;
                case Mark.Bloom:
                {
                    // Let the blossom rise beside the face, clear of the heal digits.
                    int stem = x + d * 9, bud = y + 5 - f * 2;
                    if (f < 6)
                    {
                        c.Line(stem, y + 11, stem, bud, 0x1a);
                        Stamp(c, stem-5, bud+4, "aaa.....aaa/.bba...abb./...aa.aa...", 0x1a, Green);
                    }
                    for (int i = 0; i < 5; i++)
                    {
                        int r = f < 5 ? Math.Min(5, 1 + f * 2) : f * 3 - 9;
                        int px = stem + Cos(f + i * 32 / 5, r);
                        int py = bud + Sin(f + i * 32 / 5, r);
                        if (f >= 6) Glint(c, px, py, 8-f, 0x34);
                        else Stamp(c, px-2, py-2, ".aa./ab+a/abba/.aa.", 0x14, 0x34);
                    }
                    if (f < 4) Drop(c, stem, bud, 2, Gold);
                    else Stamp(c,stem-2,bud-2,"..a../..b../ab+ba/..b../..a..",Green,White);
                    break;
                }
                case Mark.Mend:
                case Mark.Charm:
                    for (int i = 0; i < 4; i++)
                    {
                        int px = x+Cos(i*8+phase,11), py=y+7-(f*3+i*7)%21;
                        if (mark == Mark.Mend)
                            Stamp(c,px-2,py-2,"..a../..b../ab+ba/..b../..a..",0x1a,Green);
                        else Glint(c,px,py,2+i%2,0x31);
                    }
                    if (mark == Mark.Charm) Arc(c,x,y+11-f*3,13,3,White);
                    break;
                case Mark.Ward:
                case Mark.Bell:
                    int edge = mark==Mark.Ward ? Sky : Gold;
                    int hgt = f<3? f*4+3 : 15;
                    Arc(c,x,y+10,12,3,edge,1,15);
                    for(int s = -1; s<=1; s+=2)
                    {
                        int px = x+s*(10+pulse);
                        c.Line(px,y+9,px-s*3,y-hgt/2,edge);
                        c.Line(px-s*3,y-hgt/2,x,y-hgt,White);
                        if (mark==Mark.Bell && f>2) Arc(c,x,y+9,radius,4,Gold);
                    }
                    Glint(c,x+d*11,y+4-f*2,pulse,edge);
                    break;
                case Mark.Wave:
                    for(int s=-1;s<=1;s+=2)
                    for(int i=0;i<3;i++)
                    {
                        int n=(phase+17-5*i)%17;
                        Arc(c,x+s*5,y,3+n,4+n/2,i==1?White:Gold,s==1?-6:10,12);
                    }
                    if (f<6) Stamp(c,x-3,y-12-f,"....aaa/..aabbb/.abbb../aabb.../.a..a../..aa.a.",0x16,0x27);
                    break;
                case Mark.Wings:
                    for(int s=-1;s<=1;s+=2)
                    for (int i=0;i<5;i++)
                    {
                        int v=x+s*(16-i*2+pulse), w=y-7+i*3-pulse*2;
                        c.Line(x+s*5,y+4,v,w,0x32);
                        c.Line(x+s*6,y+3,v,w-2,White);
                        c.Line(v,w-2,v+s*3,w-4,White);
                    }
                    Arc(c,x,y-10-f,7,2,Gold);
                    break;
                case Mark.Snow:
                case Mark.Shatter:
                case Mark.Ice:
                    if (mark == Mark.Ice)
                    {
                        for (int i = -2; i <= 2; i++)
                        {
                            int px=x+i*5, top=y+10-Math.Min(26,6+f*6)+Math.Abs(i)*5;
                            int baseY=y+10;
                            c.Line(px-3,baseY,px,top,0x21);
                            c.Line(px,top,px+3,baseY,White);
                            c.Line(px,baseY,px+1,top+5,Sky);
                        }
                        Glint(c,x+4,y-12,pulse,Sky);
                    }
                    else if (mark == Mark.Shatter)
                    {
                        Shards(c,x,y,f,28,Sky,10);
                        if (gear == E.FrostHammer && f < 4) Bolt(c,x+d*10,y-23,x,y,phase,0x23);
                    }
                    else
                        for(int i=0;i<5;i++)
                        {
                            int angle=i*6+phase;
                            int px=x+Cos(angle,10+pulse), py=y+Sin(angle,11);
                            c.Line(px-2,py-2,px+2,py+2,White);
                            c.Line(px+2,py-2,px-2,py+2,White);
                            c.Rect(px,py-3,1,7,Sky);
                        }
                    break;
                case Mark.Prism:
                    for(int i=0;i<3;i++)
                    {
                        int angle=i*11+phase;
                        int px=x+Cos(angle,13), py=y+Sin(angle,12);
                        c.Line(px,py,x+Cos(angle+11,13),y+Sin(angle+11,12),i==0?Sky:0x23);
                        if (f is >= 2 and <= 5) Bolt(c,px,py,x,y,f+i,0x24);
                        Glint(c,px,py,3,Gold);
                    }
                    break;
                case Mark.Bolt:
                    Bolt(c,x+Cos(f*6,9),y-29,x,y+6,f,0x23);
                    Shards(c,x,y+7,f,16,Sky,5);
                    break;
                case Mark.Coin:
                    for (int i=-1; i<=1;i++)
                    {
                        int t=Math.Max(0, f-Math.Abs(i));
                        int px=x+i*(4+t*2), py=y-3-(6-t)*t*2;
                        int w=1+Math.Abs(Cos(phase,2));
                        c.Rect(px-w,py-4,w*2+1,9,Ink);
                        c.Rect(px-w,py-3,w*2+1,7,0x17);
                        c.Rect(px-w+1,py-3,w*2-1,6,0x38);
                        c.Rect(px,py-2,1,3,White);
                    }
                    break;
                case Mark.Mask:
                    for(int s=-1;s<=1;s+=2)
                    {
                        int px=x+s*(6+radius/2), py=y+Sin(phase,4);
                        Stamp(c,px-4,py-6,"a.......a/abb...bba/abbbbbbba/ab++b++ba/aa##b##aa/.abbbbba./.aa+++aa./..abbba../...aaa...",0x11,Sky);
                    }
                    Arc(c,x,y+8,2*radius,4,0x21);
                    break;
                case Mark.Wind:
                case Mark.Steps:
                    for(int i = 0; i < 4; i++)
                    {
                        int n=(f*5+4*i)%30, px=x+d*(n-16), py=y-8+i*5;
                        c.Line(px,py,px-10*d,py+1,Sky);
                        c.Line(px,py-1,px-d*(3+i),py-1,White);
                    }
                    if (mark == Mark.Wind)
                        Arc(c,x,y,11+pulse,7,0x32,phase,22);
                    break;
                case Mark.Cut:
                case Mark.Strike:
                    if (mark == Mark.Cut)
                        for(int s=-1;s<=1;s+=2)
                        {
                            int n=2+radius;
                            c.Line(x-n,y-s*n,x+n,y+s*n,Red);
                            c.Line(x-n,y-s*n+1,x+n,y+s*n+1,White);
                        }
                    else
                    {
                        for (int i=0;i<3;i++)
                            c.Line(x-d*radius*2,y-3+i*3,x+d*radius,y, i==1?Gold:White);
                        Glint(c,x+d*radius,y,pulse,Gold);
                    }
                    break;
                case Mark.Shock:
                    for (int i=-2;i<=2;i++)
                    {
                        int px=x+i*radius/2, py=y+10-pulse*(4-Math.Abs(i));
                        c.Rect(px-2,py,5,5,0x07);
                        c.Rect(px-2,py,4,3,0x17);
                        c.Rect(px-2,py,3,1,Gold);
                    }
                    Arc(c,x,y+10,radius*2,5,0x27);
                    break;
                case Mark.Chains:
                case Mark.Roots:
                case Mark.Thorns:
                    for (int s=-1;s<=1;s+=2)
                    for (int i=0;i<Math.Min(6,2+f);i++)
                    {
                        int px=x+s*(9+Sin(i*5+f,4)), py=y+10-i*4;
                        if (mark==Mark.Chains) Arc(c,px,py,i%2+1,3,i%2==0?Sky:White);
                        else
                        {
                            c.Line(px,py,x+s*(9+Sin((i+1)*5+f,4)),py-4,Green);
                            c.Line(px,py,px+6*s,py-4,mark==Mark.Thorns?Red:0x39);
                            if(mark==Mark.Roots) c.Rect(px+s*3-1,py-3,3,2,Green);
                        }
                    }
                    break;
                case Mark.Spray:
                case Mark.Steam:
                case Mark.Blood:
                    for (int i=0;i<7;i++)
                    {
                        int dy=(f*5+i*8)%32;
                        int px=x+i*4-12;
                        if(mark==Mark.Steam)
                            Arc(c,px+Sin(phase+i*2,3),y+10-dy,2+dy/8,3,0x31,phase,17);
                        else
                        {
                            int py=y-24+dy;
                            c.Line(px,py,px+2,py-6,mark==Mark.Spray?Sky:Red);
                            c.Pixel(px,py,White);
                        }
                    }
                    if (mark==Mark.Spray) Arc(c,x,y+10,radius,2,Sky);
                    break;
                case Mark.Expose:
                case Mark.Eye:
                    int span = mark == Mark.Eye ? 12 : 20 - 2*f;
                    for(int i=0;i<4;i++)
                    {
                        int k=i*8;
                        Arc(c,x,y,span,mark==Mark.Eye?pulse:span,mark==Mark.Eye?Red:Gold,k+1,6);
                        if(mark==Mark.Expose)
                            c.Line(x+Cos(k,span-3),y+Sin(k,span-3),x+Cos(k,span+2),y+Sin(k,span+2),White);
                    }
                    Drop(c,x,y,pulse,Ink); Drop(c,x,y,Math.Max(1,pulse-1),Red); c.Pixel(x,y,White);
                    break;
                case Mark.Web:
                    for(int i=0;i<8;i++)
                    {
                        int a=i*4;
                        c.Line(x,y,x+Cos(a,radius),y+Sin(a,radius),0x15);
                        for(int r=radius/3;r<=radius && r>0;r+=Math.Max(1,radius/3))
                            c.Line(x+Cos(a,r),y+Sin(a,r),x+Cos(a+4,r),y+Sin(a+4,r),0x35);
                    }
                    break;
                case Mark.Doom:
                case Mark.Clock:
                    int shade = mark==Mark.Doom?0x24:Gold;
                    Arc(c,x,y,13,13,shade);
                    if (mark==Mark.Doom) Stamp(c,x-4,y-6,"aaaaaaaaa/.#bbbbb#./..#bbb#../...#b#.../....+..../...#b#.../..#bbb#../.#bbbbb#./aaaaaaaaa",0x24,0x16);
                    else c.Line(x,y,x+Cos(phase,10),y+Sin(phase,10),White);
                    for (int i=0;i<8;i++) c.Rect(x+Cos(4*i+f,15)-1,y+Sin(4*i+f,15)-1,3,3,shade);
                    break;
                case Mark.Dizzy:
                    for(int i=0;i<3;i++)
                    {
                        int px=x+Cos(i*11+f*5,10), py=y-9+Sin(i*11+f*5,4);
                        Stamp(c,px-2,py-2,"..b../bbbbb/.b+b./.bab./b...b",0x27,0x38);
                    }
                    break;
                case Mark.Curse:
                case Mark.Eclipse:
                    for (int i=0;i<3;i++)
                    {
                        int px=x+Cos(i*11+phase,9), py=y+Sin(i*11+phase,9);
                        Drop(c,px,py,4,mark==Mark.Curse?0x24:0x23);
                        Drop(c,px+2,py-1,3,Ink);
                    }
                    break;
                case Mark.Lens:
                case Mark.Star:
                    for (int i=0;i<4;i++)
                        Arc(c,x,y,13,4+i*2,i%2==0?Gold:White,phase+i*8,10);
                    Glint(c,x,y,2*pulse,mark==Mark.Lens?Sky:Gold);
                    break;
                default:
                    for(int s=-1;s<=1;s+=2)
                    {
                        int px=x+9*s;
                        Stamp(c,px-3,y+4-f*2,"...a.../..aba../.abbba./aabbbaa/..b+b../..b+b..",0x16,Gold);
                    }
                    break;
            }
        }
    }
}
