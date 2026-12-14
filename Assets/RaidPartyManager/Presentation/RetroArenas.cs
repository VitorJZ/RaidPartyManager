using System;
using RaidPartyManager.Domain;
using static RaidPartyManager.Presentation.RetroInk;

namespace RaidPartyManager.Presentation
{
    // Each arena has a landmark in the strip between the turn banner and
    // combatants. Low-contrast ground keeps the cast and floating hits legible.
    internal static partial class RetroScenery
    {
        internal static bool DrawArena(NesCanvas c, BattlePrototype fight)
        {
            string boss = fight.DisplayBoss;
            int tick = (int)(fight.DisplayTime * 8);
            switch (boss)
            {
                case "EnemyBlockadeAdmiral": Blockade(c,tick); return true;
                case "EnemyDrownedLanternRay": Trench(c,tick); return true;
                case "EnemyNamelessKing": RoyalCrypt(c,tick); return true;
                case "EnemySepulchralMatron": Sanctuary(c,tick); return true;
                case "EnemyRoyalEngine": NightExpress(c,tick); return true;
                case "EnemyAstralGovernor": Orrery(c,tick); return true;
                case "EnemyCrucibleRegent": Smelter(c,tick); return true;
                default:
                    if (!BloodMoonHunt.IsBoss(boss)) return false;
                    HuntArena(c,boss,tick,fight.DisplayReadout,fight.DisplayRound);
                    return true;
            }
        }

        private static void NightSky(NesCanvas c, int t, int sky, int star)
        {
            c.Clear(sky);
            for (int i=0; i<50; i++)
            {
                int x=(91*i+7)&255, y=23+(33*i+i*i*7+5)%71;
                if (((t+7*i)&31)<2) Glint(c,x,y,2,star);
                else c.Pixel(x,y,star);
            }
        }

        private static void Strata(NesCanvas c,int t,int high,int middle,int low)
        {
            c.Clear(high);
            c.Rect(0,56,256,105,middle);
            c.Rect(0,81,256,78,low);
            for(int i=0;i<12;i++)
            {
                int x=(i*59+t/(i%3+2))%300-41, y=43+i*13%47;
                int ink=y<60?middle:low;
                c.Rect(x,y,18+i,1,ink);
                c.Rect(x+5,y-2,10+i,3,ink);
                c.Rect(x+9,y-4,5+i,3,ink);
                c.Rect(x+28,y+2,12,1,ink);
            }
        }

        private static void Blockade(NesCanvas c, int t)
        {
            Strata(c,t,0x15,0x26,0x27);
            Disk(c,157,67,21,0x38);
            for(int i=0;i<4;i++) c.Rect(136,71+i*5,42,1+i/2,0x26);
            Hills(c,70,0x06,0x16,27);
            for(int i=0;i<4;i++)
            {
                int x=130+i*38;
                c.Rect(x,70-i%2*7,2,25,Black);
                Pennant(c,x,64-i%2*7,t+i);
                c.Rect(x-14,88,29,3,Black);
                c.Rect(x-10,91,21,6,0x07);
                for (int j=-1;j<=1;j++) c.Pixel(x+6*j,92,0x38);
            }
            Water(c,96,t,true);
            for (int i=0;i<9;i++) c.Rect(142+Sin(i*3+t,9),97+i*3,19-i*2,1,0x27);
            Beacon(c,24,100,t);
            Ship(c,84+Sin(t/6,3),104+Sin(t,2),t,48);
            Deck(c,0);
        }

        private static void Trench(NesCanvas c, int t)
        {
            c.Clear(0x01);
            for(int i=0;i<6;i++)
            {
                int x=i*52+Sin(t/4+i*7,10);
                for(int y=20;y<120;y++)
                {
                    int px=x-y/3;
                    c.Rect(px,y,Math.Max(1,16-y/8),1,y<62?0x11:0x0c);
                }
            }
            for(int i=0;i<4;i++)
            for(int x=-12;x<275;x+=12)
                c.Rect(x,23+i*4+Sin(x/2+t*(i%2+1),2),12,2,i==0?0x2c:0x1c);
            for(int i=0;i<5;i++)
            {
                int x=i*57+7, h=90+(i*7)%25;
                c.Rect(x,h,11,64,0x0c);
                c.Rect(x-3,h-2,18,4,0x1c);
                c.Rect(x+1,h+3,2,28,0x1c);
            }
            for(int i=0;i<3;i++)
            {
                int x=34+75*i, y=56+(i%2)*14+Sin(t+i*8,3);
                c.Line(x,15,x,y,0x0c);
                Arc(c,x,y,5,8,0x31);
                Disk(c,x,y,4,0x1c);
                Glint(c,x,y,2+(t+i)%3,0x2c);
                c.Rect(x-4,y-8,9,2,Black);
                c.Rect(x-4,y+7,9,2,Black);
            }
            for(int i=0;i<28;i++)
            {
                int x=(i*83+Sin(t+i,4))&255, y=141-((i*41+t)%101);
                if (i%3==0) Arc(c,x,y,2,2,0x1c,2,24);
                else c.Pixel(x,y,0x21);
            }
            for(int i=0;i<7;i++)
                Tile(c,(t*2+12*i+49)%308-22,71+Sin(i*6+t,4),0x0c,0x00008ceeffce8000UL);
            Stone(c,true);
        }

        private static void Pillar(NesCanvas c,int x,int h,int face,int edge)
        {
            int top=Ground-h;
            c.Rect(x-8,top,17,h,Black);
            c.Rect(x-6,top,12,h,face);
            c.Rect(x-5,top,2,h,edge);
            c.Rect(x+2,top,1,h,Black);
            for(int k=0;k<3;k++)
            {
                int y=top+k*51;
                c.Rect(x-11,y,23,8,Black); c.Rect(x-10,y+1,21,2,edge); c.Rect(x-8,y+4,17,2,face);
            }
        }

        private static void RoyalCrypt(NesCanvas c,int t)
        {
            NightSky(c,t,0x03,0x23);
            Disk(c,114,66,23,0x23); Disk(c,120,61,19,0x03);
            Hills(c,70,0x04,0x13,20);
            for(int i=0;i<6;i++)
            {
                int x=11+47*i;
                if(i==2) continue;
                Spire(c,x,128,48+i%3*11,Black,0x25);
                for(int j=0;j<4;j++) c.Rect(x+4+j*3,73+j*6,4,52,0x04);
            }
            for(int i=0;i<8;i++)
            {
                int x=1+i*38;
                int top=90+(i*37)%14;
                int end=top+((t+i*3)&3);
                c.Rect(x,top,5,44,0x13);
                c.Rect(x-4,top+6,13,4,0x13);
                Glint(c,x+2,end-8,3+(i+t/4)%2,0x24);
            }
            for(int i=0;i<9;i++)
                c.Rect(97-i*8,94+5*i,36+i*16,4,0x13);
            Pillar(c,15,119,0x04,0x13); Pillar(c,240,119,0x04,0x13);
            for(int i=0;i<17;i++) c.Rect(i*17,125-(t+i*19)%43,2,2,0x24);
            Stone(c,true);
        }

        private static void Sanctuary(NesCanvas c,int t)
        {
            c.Clear(0x02);
            for(int i=0;i<3;i++)
            {
                int x=38+i*90,y=65+(i%2==0?9:0);
                Disk(c,x,y,31,Black); Disk(c,x,y,28,0x11);
                for(int j=0;j<8;j++)
                {
                    int px=x+Cos(j*4,17), py=y+Sin(j*4,17);
                    Disk(c,px,py,8,0x01);
                    Disk(c,px,py,6,(j%2==0?0x23:0x2c));
                    c.Line(x,y,x+Cos(j*4,29),y+Sin(j*4,29),0x03);
                    if ((t/3+i+j)%8==0) Glint(c,px,py,3,0x31);
                }
                Disk(c,x,y,10,Black); Disk(c,x,y,7,0x38);
                c.Rect(x-1,y-6,3,12,0x06); c.Rect(x-5,y-3,11,2,0x06);
                for(int j=-2;j<=2;j++)
                {
                    int px=x+j*9;
                    c.Rect(px-2,y+32,6,39,0x01);
                    c.Rect(px-1,y+33,2,10,0x13);
                }
            }
            for(int i=0;i<2;i++) Pillar(c,83+i*90,116,0x01,0x13);
            for(int i=0;i<12;i++)
            {
                int x=i*22+6, y=113+Math.Abs(i-6)*2;
                c.Rect(x,y,3,24,0x03);
                c.Rect(x,y-4,2,3,0x27);
                c.Pixel(x+1+(i+t)%2,y-5,0x38);
            }
            Stone(c,true);
        }

        private static void NightExpress(NesCanvas c, int t)
        {
            Strata(c,t*6,0x03,0x13,0x25);
            Hills(c,62,0x0c,0x13,t/3);
            c.Rect(0,91,256,54,Black);
            int vanishing=94;
            for(int side=-1;side<=1;side+=2)
            {
                for(int j=0;j<3;j++) c.Line(vanishing,91,vanishing+side*(96+j),145,j==2?0x27:0x07);
                for(int i=0;i<6;i++)
                {
                    int k=(i*11+t*3)%66;
                    int y=k*k/80;
                    c.Rect(vanishing-2*y,91+y,4*y+1,1+(y>>4),0x17);
                }
            }
            for(int i=0;i<6;i++)
            {
                int x=(i*54+5*t)%324-32;
                c.Rect(x,53,3,57,0x0c);
                c.Rect(x-6,55,15,3,0x0c);
                c.Rect(x-4,58,3,4,0x27);
                c.Rect(x-3,59,1,3,White);
                c.Line(x,54,x+27,60,Black);
                c.Line(x+27,60,x+54,54,Black);
            }
            for (int i=0;i<2;i++)
            {
                int x=i*228+14;
                c.Rect(x-3,46,7,82,0x07); c.Rect(x-1,46,2,82,0x17);
                c.Rect(x-6,38,13,26,Black);
                for(int n=0;n<3;n++)Disk(c,x,43+7*n,2,(t/8+i)%3==n ? n==0?0x16:n==1?0x38:0x2a : 0x00);
            }
            for (int x=-22+(t*4)%24;x<256;x+=24) c.Rect(x,135,17,10,0x07);
            c.Rect(0,139,256,3,0x10);
            Stone(c,false);
        }

        private static void Orrery(NesCanvas c, int t)
        {
            NightSky(c,t,0x02,0x32);
            for(int i=0;i<3;i++)
            {
                int x=95,y=69,r=29+i*21;
                Arc(c,x,y,r,9+6*i,0x12);
                int phase=(i==1?-1:1)*t/(i+2)+i*13;
                int px=x+Cos(phase,r), py=y+Sin(phase,9+i*6);
                Disk(c,px,py,i+5,0x17); Disk(c,px-1,py-1,i+4,i==0?0x2c:i==1?0x25:0x38);
                if(i==2)Arc(c,px,py,12,3,0x27,0,20);
                Glint(c,px-3,py-4,2,White);
            }
            Disk(c,95,69,14,0x27); Disk(c,95,69,10,0x38);
            for(int i=0;i<8;i++)
            {
                int u=4*i+t/3;
                c.Line(95+Cos(u,15),69+Sin(u,15),95+Cos(u,19),69+Sin(u,19),0x37);
            }
            for(int i=0;i<256;i+=16)
            {
                int h=20+i*7%29;
                c.Rect(i,Ground-h,15,h,Black);
                c.Rect(i+3,Ground-h-2,9,2,0x0c);
                for(int j=0;j<3;j++)c.Rect(i+3+j*4,Ground-h+4,2,6,0x13);
            }
            Pillar(c,244,105,0x0c,0x17);
            Stone(c,true);
        }

        private static void Smelter(NesCanvas c,int t)
        {
            c.Clear(0x06);
            for(int i=0;i<5;i++)
            {
                int x=14+i*56, y=48+Sin(i*7,7);
                c.Rect(x-10,y,20,112,0x16);
                c.Rect(x-5,y,10,86,0x27);
                for(int j=0;j<5;j++) c.Rect(x-3+j*2,y+((t*4+j*23)%49),1,9,0x38);
                c.Rect(x-16,17,32,y-17,Black);
                c.Rect(x-18,y-5,36,6,0x07);
                c.Rect(x-18,y-5,36,1,0x17);
                for(int j=0;j<4;j++)c.Rect(x-12+j*8,y-4,2,2,0x27);
                if(i%2==0)Smoke(c,x,90,t,0x07);
            }
            c.Rect(0,91,256,54,0x07);
            for(int i=0;i<4;i++)
            {
                int x=42+i*56;
                c.Line(x,18,x,84,Black);
                for(int j=0;j<8;j++)Arc(c,x,26+7*j,j%2+1,4,0x17);
                Disk(c,x,92,14,Black);
                for(int j=0;j<8;j++)
                {
                    int angle=t*(i%2==0?-1:1)+j*4;
                    c.Rect(x+Cos(angle,13)-3,89+Sin(angle,13),6,6,Black);
                }
                Disk(c,x,92,9,0x17);
                Disk(c,x,92,4,Black);
            }
            c.Rect(0,120,256,25,Black);
            for(int i=0;i<42;i++)
            {
                int age=(t*2+i*11)%60;
                c.Rect((i*73+Cos(i+t,6))&255,143-age,1,age%3+1,age<24?0x27:0x16);
            }
            Stone(c,false);
            c.Rect(0,Ground,256,1,0x27);
        }

        private static void RedMoon(NesCanvas c,int x,int y,int r,int t)
        {
            Disk(c,x,y,r+1,0x16);
            Disk(c,x,y,r,0x26);
            Disk(c,x+r/3,y+3,r/6,0x16);
            Disk(c,x+r/6,y+9,r/10,0x16);
            for(int i=0;i<6;i++)c.Rect(x-r+((i*16+t/2)%(2*r)),y-r/2+4*i,8+i*3,1,0x16);
        }

        private static void HuntArena(NesCanvas c,string who,int t,RetroBattleReadout cues,int round)
        {
            bool clear = cues?.Daybreak == true;
            bool broken = cues?.Shattered == true;
            int sky = who switch
            {
                BloodMoonHunt.Bear => 0x0b,
                BloodMoonHunt.Spider => 0x04,
                BloodMoonHunt.Bat or BloodMoonHunt.Prophet => 0x02,
                BloodMoonHunt.Twins => 0x03,
                BloodMoonHunt.King when broken => 0x16,
                _ => 0x05
            };
            NightSky(c,t,sky,0x16);
            switch(who)
            {
                case BloodMoonHunt.Wolf:
                    RedMoon(c,83,63,25,t);
                    Hills(c,65,0x06,0x16,8);
                    Forest(c,121,Black,0x06,13);
                    for(int i=0;i<4;i++)
                    {
                        int x=9+63*i, y=100+i*5%7;
                        Pine(c,x,135,i%2==0?76:40,Black,0x06);
                        if((t+7*i)%29<25)
                        {
                            c.Rect(x+13,y,3,1,0x26); c.Rect(x+19,y,3,1,0x26);
                            c.Pixel(x+12,y-1,0x16); c.Pixel(x+22,y-1,0x16);
                        }
                    }
                    break;
                case BloodMoonHunt.Bear:
                    RedMoon(c,128,62,19,t);
                    Forest(c,120,Black,0x09,14);
                    for(int side=-1;side<=1;side+=2)
                    {
                        for(int j=0;j<4;j++)
                        {
                            int x=128+side*(51+j*21), width=5+j*2;
                            c.Rect(x-width,17,width*2,126,Black);
                            c.Rect(x-width,17,2,96,0x09);
                            for(int i=0;i<4;i++)
                            {
                                int y=44+i*20-j*3;
                                c.Line(x,y,x-side*22,y-18,Black);
                                c.Line(x,y+1,x-side*23,y-16,Black);
                                c.Line(x-side*15,y-10,x-side*14,y-22,0x09);
                            }
                        }
                        for(int i=0;i<9;i++)
                        {
                            int x=128+side*(6+14*i),y=111+Sin(i*5,8);
                            c.Line(x,y,x+side*8,y-14,0x16);
                            c.Line(x,y,x-side*10,y-10,0x09);
                            if ((i+t)%10==0) Glint(c,x+side*8,y-14,1,0x26);
                        }
                    }
                    break;
                case BloodMoonHunt.Spider:
                    c.Rect(0,112,256,33,0x04);
                    RetroEntrance.Web(c,11,31,93,0x14,8);
                    RetroEntrance.Web(c,221,29,107,0x15,8);
                    for(int i=0;i<6;i++)
                    {
                        int x=17+44*i, y=53+((i*13+7)%28);
                        int dx=Sin(t+i,2);
                        c.Line(x,16,x+dx,y,0x35);
                        x+=dx;
                        for(int j=-8;j<=8;j++)
                        {
                            int w=5-j*j/14;
                            c.Rect(x-w,y+j,2*w+1,1,j%4==0?0x23:0x13);
                            if(j%3==0)c.Pixel(x-w+1,y+j,0x34);
                        }
                        c.Rect(x-2,y-3,5,2,Black);
                        c.Pixel(x-1,y-3,0x26); c.Pixel(x+1,y-3,0x26);
                    }
                    break;
                case BloodMoonHunt.Bat:
                    if (clear)
                    {
                        Strata(c,t,0x21,0x31,0x37);
                        Disk(c,116,65,20,0x38);
                        for(int i=0;i<8;i++)
                            c.Line(116+Cos(4*i,24),65+Sin(4*i,24),116+Cos(4*i,32),65+Sin(4*i,32),0x38);
                    }
                    else
                    {
                        RedMoon(c,116,65,21,t);
                        Disk(c,123,61,18,sky);
                    }
                    Hills(c,75,0x03,0x13,11);
                    Spire(c,36,131,66,Black,clear?0x17:0x23);
                    Spire(c,64,131,53,Black,0x23);
                    Spire(c,220,131,60,Black,0x23);
                    for(int i=0;i<7;i++)
                    {
                        int x=(i*11+2*t)%323-49, y=53+Sin(i*7+t,6)+3*i;
                        Tile(c,x,y,Black,((t/2+i)&1)==0?0x0081c35a7e240000UL:0x000000245ac38100UL);
                    }
                    break;

                case BloodMoonHunt.Knight:
                    Strata(c,t*6,0x0c,0x1c,0x2c);
                    Disk(c,72,62,18,0x31);
                    Hills(c,69,0x0c,0x1c,30);
                    for(int i=0;i<9;i++)
                    {
                        int x=6+i*29, top=54+(i*13)%40;
                        c.Rect(x,top,2,82,Black);
                        for(int k=0;k<8;k++)
                        {
                            int dy=top+3+Sin(k+t*2,3);
                            c.Rect(x+2+2*k,dy,2,16-k,i%2==0?0x06:0x02);
                            c.Rect(x+2+2*k,dy,2,1,i%2==0?0x16:0x12);
                        }
                        c.Rect(x-2,top-2,6,4,0x07);
                    }
                    for(int i=0;i<7;i++) c.Rect((i*37+t*3)%284-28,85+i*6,25,1,0x1c);
                    break;
                case BloodMoonHunt.Twins:
                    bool severed=cues?.Severed==true;
                    int gap=severed?54:40;
                    for(int side=-1;side<=1;side+=2)
                    {
                        int x=128+side*gap;
                        int face=side<0?0x21:0x26;
                        int moonRim=side<0?0x12:0x16;
                        Disk(c,x,62,19,moonRim); Disk(c,x,62,17,face);
                        Disk(c,x+side*7,59,14,sky);
                        for(int i=0;i<4;i++) Spire(c,128+side*(47+i*23),138,37+5*i,Black,moonRim);
                        for(int i=1;i<=6;i++)
                        {
                            int px=x-side*(14+4*i),py=62+(severed?i*i:Sin(i*3+t,3));
                            Arc(c,px,py,i%2+2,2,severed?0x13:face);
                        }
                    }
                    if(!severed) Glint(c,128,62,3+Sin(t,2),0x35);
                    else Shards(c,128,62,t%16,15,0x23);
                    break;
                case BloodMoonHunt.Prophet:
                    bool silent=cues?.FailedRitual==true;
                    int eyeColor=silent?0x13:round>=3?0x26:0x24;
                    for(int i=0;i<3;i++)
                    {
                        int r=22+7*i;
                        Arc(c,111,65,r,r*2/3,i==1?eyeColor:0x13,t*2+11*i,25);
                    }
                    if (!silent) RetroEntrance.Eye(c,111,65,17,t/2+1,eyeColor);
                    else c.Line(94,65,128,65,0x13);
                    for(int i=0;i<3;i++)
                    {
                        int x=91+i*20;
                        int light=round>i && !silent?eyeColor:0x12;
                        Stamp(c,x-3,92,"aaaaaaa/.abbba./..aba../...a.../..aba../.abbba./aaaaaaa",light,0x01);
                    }
                    for(int i=0;i<8;i++)
                    {
                        int x=(i<4?4:70)+i*25;
                        int y=45+Sin(i*6,8)+Sin(t+i,3);
                        c.Rect(x-7,y,15,47,0x03);
                        c.Rect(x-7,y,1,47,0x13);
                        for(int j=0;j<4;j++)
                            Tile(c,x-4,y+3+j*10,0x13,0x183c422418245a00UL);
                    }
                    break;
                case BloodMoonHunt.King:
                    if (broken) Strata(c,t*3,0x06,0x16,0x27);
                    int gold=broken?0x38:0x27;
                    Disk(c,115,67,32,0x16);
                    Disk(c,115,67,30,gold);
                    Disk(c,115,67,28,broken?0x06:Black);
                    if(!broken) RetroEntrance.Crown(c,115,67,gold);
                    else for (int i=0;i<7;i++)
                    {
                        int angle=i*5;
                        int px=115+Cos(angle,13),py=67+Sin(angle,13);
                        c.Line(115,67,px,py,0x16);
                        c.Line(px,py,px+Cos(angle+2,24),py+Sin(angle+2,24),0x27);
                        Glint(c,px,py,1+(t+i)%3,0x38);
                    }
                    for(int i=0;i<8;i++) c.Rect(85-i*7,95+i*4,60+14*i,3,0x07);
                    for(int s=-1;s<=1;s+=2)
                    {
                        for(int i=0;i<3;i++)
                        {
                            int x=115+s*(52+i*24);
                            Pillar(c,x,132-i*4,0x07,0x17);
                            c.Rect(x-5,31,11,40,0x16);
                            c.Rect(x-4,31,9,35,0x06);
                            Tile(c,x-4,52,gold,0x8142247e7e007e00UL);
                        }
                        Fire(c,115+s*39,105,t);
                    }
                    break;
            }
            int rim=who==BloodMoonHunt.Knight?0x1c:who==BloodMoonHunt.Bear?0x09:
                who==BloodMoonHunt.Prophet?0x13:who==BloodMoonHunt.King?0x27:0x16;
            for(int i=0;i<26;i++)
            {
                int x=(i*73+t/2)&255;
                int y=142-(i*39+t)%48;
                c.Pixel(x,y,i%4==0?0x27:rim);
            }
            c.Rect(0,Ground,256,96,Black);
            for(int x=0;x<256;x+=8)
            {
                Tile(c,x,139,rim,0x004480a5997effff);
                Tile(c,x,147,0x06,0x0036c30108240108);
            }
            c.Rect(0,Ground,256,2,rim);
        }
    }
}
