using System;
using System.Collections.Generic;

namespace RaidPartyManager.Presentation
{
    // A 24-line metasprite. The same opaque pixel always belongs to one of the four
    // entries in this actor's palette, including the black contour. No texture imports.
    internal static partial class RetroCast
    {
        private enum Body
        {
            Guard, Dress, Cloak, Plate, Angel, Mermaid, Skeleton, Sailor, Ghost, Twin, Admiral, Monarch,
            Bishop, Oracle, Rider, Wolf, Dog, Bear, Boar, Fish, Eel, Ray, Bat, Moth, Raven, Stone,
            Crab, Spider, Mantis, Centipede, Fern, Kiln, Box, Coffin, Ball, Engine, Beacon, Robot
        }
        private enum Hat
        {
            Hair, Band, Helm, Crest, Visor, Horns, Crown, Antlers, Bonnet, Leaf, Hood, Wings, Tiara,
            Moon, Star, Point, Witch, Hooded, Halo, Nun, Feather, Tall, Cap, Straw, Veil,
            Goggles, Captain, Bandana, Skipper, Skull, Mitre, Flame, Iris, Gears, HoodMask
        }
        private enum Prop
        {
            None, Light, Blade, Pike, Shield, Fist, Bow, Longbow, Bolt, Book, Staff, StaffMoon, Clock,
            Flask, Coin, Case, Harp, Note, StaffStar, Flower, Shovel, Axe, Trident, Bell, Cross, Hook,
            Hammer, Cannon, Scroll, Orb, Scythe, Drum, Key, Anchor, Fire, Wings, Ice, Thorn
        }

        private readonly struct Look
        {
            public readonly Hero Identity;
            public Look(int colors, Hero hero) : this(colors, default, default, default) => Identity = hero;
            public readonly int Colors;
            public readonly Body Form;
            public readonly Hat Head;
            public readonly Prop Hand;
            public Look(int colors, Body form, Hat head, Prop hand)
            {
                Identity = Hero.None;
                Colors = colors;
                Form = form;
                Head = head;
                Hand = hand;
            }
        }

        // Packed 2C02 swatches: base, trim, highlight. The name also works when a
        // caller has a combat instance key rather than the original catalogue ID.
        private static readonly Dictionary<string, Look> Cast = new(StringComparer.Ordinal);
        private static readonly List<string> Names = new();
        private static readonly HashSet<string> Enemies = new(StringComparer.Ordinal);

        static RetroCast()
        {
            void Register(string id, string name, int palette, Body form, Hat head, Prop hand, bool variant = false)
            {
                var look = new Look(palette, form, head, hand);
                Cast.Add(id, look);
                if (!variant)
                {
                    Cast.Add(name, look);
                    Names.Add(name);
                }
                if (!variant && !id.StartsWith("Enemy", StringComparison.Ordinal)) return;
                Enemies.Add(id);
                Enemies.Add(name);
            }

            void RegisterHero(Hero hero, string name, int palette)
            {
                var look = new Look(palette, hero);
                Cast.Add(hero.ToString(), look);
                Cast.Add("超级" + name, look);
                Cast.Add(name, look);
                Names.Add(name);
            }

            RegisterHero(Hero.CampGuard, "篝火守夜人", 0x071637);
            RegisterHero(Hero.KindleGuard, "薪火铁卫", 0x2D1630);
            RegisterHero(Hero.EmberBrawler, "余烬斗士", 0x061637);
            RegisterHero(Hero.ValiantSoldier, "英勇士兵", 0x012737);
            RegisterHero(Hero.Vanguard, "破阵先锋", 0x012737);
            RegisterHero(Hero.TwilightKnight, "残晖骑士", 0x012730);
            RegisterHero(Hero.HeavyWarrior, "重甲战士", 0x071037);
            RegisterHero(Hero.HeavyBulwark, "重盾铁卫", 0x0C2737);
            RegisterHero(Hero.ShieldCommander, "盾阵统领", 0x182730);
            RegisterHero(Hero.GreenRanger, "青语游侠", 0x092B37);
            RegisterHero(Hero.ForestStalker, "森语巡猎", 0x0B1937);
            RegisterHero(Hero.StarChaser, "逐星神射", 0x0C2C37);
            RegisterHero(Hero.SilverArcher, "银叶射手", 0x043237);
            RegisterHero(Hero.EclipseArcher, "月蚀箭姬", 0x043337);
            RegisterHero(Hero.GloomWatcher, "幽林守望者", 0x0C3D30);
            RegisterHero(Hero.StarMage, "星辉术师", 0x012737);
            RegisterHero(Hero.StarfireMage, "焚星魔导师", 0x052737);
            RegisterHero(Hero.Chronomancer, "时序秘法师", 0x012C37);
            RegisterHero(Hero.ArcaneApprentice, "秘术学徒", 0x032337);
            RegisterHero(Hero.CalamityChanter, "灾厄吟唱者", 0x041637);
            RegisterHero(Hero.VoidWeaver, "虚空织法者", 0x032337);
            RegisterHero(Hero.DawnHealer, "晨曦圣女", 0x172737);
            RegisterHero(Hero.DivinePriest, "神恩主祭", 0x012737);
            RegisterHero(Hero.FallenAcolyte, "堕落神侍", 0x052737);
            RegisterHero(Hero.GoldHunter, "寻金猎人", 0x071637);
            RegisterHero(Hero.RelicHunter, "秘宝猎手", 0x0C1037);
            RegisterHero(Hero.GildedMerchant, "鎏金商王", 0x062737);
            RegisterHero(Hero.RadiantMixer, "灵辉调和师", 0x183D37);
            RegisterHero(Hero.MistAlchemist, "幽雾炼药师", 0x0B1037);
            RegisterHero(Hero.FateWeaver, "命运编织者", 0x132730);
            RegisterHero(Hero.Apocalypse, "天启", 0x142737);
            RegisterHero(Hero.Chant, "颂歌", 0x071730);
            RegisterHero(Hero.IntelligenceOfficer, "情报官", 0x2D1737);
            RegisterHero(Hero.TianGong, "天弓", 0x033230);
            RegisterHero(Hero.DiSha, "地煞", 0x051537);
            RegisterHero(Hero.DeepSeaWhisper, "深海轻语", 0x112C30);
            RegisterHero(Hero.WhiteFeatherArcher, "白羽弓手", 0x033337);
            RegisterHero(Hero.GraveGardener, "墓园花匠", 0x0C2630);
            RegisterHero(Hero.RotBloomWitch, "腐花魔女", 0x053237);
            RegisterHero(Hero.AbyssKeeper, "冥渊", 0x022C37);
            RegisterHero(Hero.StarWeaver, "星罗", 0x132330);

            // Port, lanterns and salt.
            Register("EnemyRoadBrute", "拦路蛮兵", 0x071637, Body.Guard, Hat.Bandana, Prop.Axe);
            Register("EnemyRearHunter", "绕后猎手", 0x061937, Body.Cloak, Hat.Hood, Prop.Blade);
            // The two roadside opponents have separate codex entries but share their
            // display names with two dock enemies. Name-only lookups use the dock art.
            Register("RoadBrute", "拦路蛮兵", 0x071737, Body.Plate, Hat.Band, Prop.Hammer, variant: true);
            Register("RearHunter", "绕后猎手", 0x091C37, Body.Guard, Hat.HoodMask, Prop.Bolt, variant: true);
            Register("EnemyAnchorHermit", "沉锚寄居蟹", 0x0C2730, Body.Crab, Hat.Helm, Prop.Anchor);
            Register("EnemyArsonExaminer", "蓝焰勘验使", 0x012130, Body.Cloak, Hat.Tall, Prop.Fire);
            Register("EnemyAshLanternAdept", "灰灯术徒", 0x002830, Body.Cloak, Hat.Hood, Prop.Light);
            Register("EnemyBellMagistrate", "敲钟判官", 0x062730, Body.Plate, Hat.Tall, Prop.Bell);
            Register("EnemyBlockadeAdmiral", "封港提督", 0x012730, Body.Admiral, Hat.Captain, Prop.Cannon);
            Register("EnemyBrassQuack", "铜铃庸医", 0x182837, Body.Sailor, Hat.Goggles, Prop.Bell);
            Register("EnemyCorpseCrossbowman", "收尸弩手", 0x091C30, Body.Skeleton, Hat.Skull, Prop.Bolt);
            Register("EnemyCrackedPotter", "裂陶术士", 0x071737, Body.Cloak, Hat.Iris, Prop.Flask);
            Register("EnemyDeckSailor", "甲板水手", 0x112637, Body.Sailor, Hat.Skipper, Prop.Hook);
            Register("EnemyDrownedLanternRay", "沉灯巨魟", 0x012C30, Body.Ray, Hat.Iris, Prop.Light);
            Register("EnemyFogAngler", "雾胃灯笼鱼", 0x0C2730, Body.Fish, Hat.Iris, Prop.Light);
            Register("EnemyFogSignalGunner", "雾哨火枪手", 0x0C1737, Body.Sailor, Hat.Goggles, Prop.Cannon);
            Register("EnemyForkFisher", "持叉渔夫", 0x071C37, Body.Sailor, Hat.Straw, Prop.Trident);
            Register("EnemyLanternMoth", "吞灯海蛾", 0x122730, Body.Moth, Hat.Hair, Prop.Light);
            Register("EnemyMooringWarden", "缆桩看守长", 0x001630, Body.Plate, Hat.Helm, Prop.Anchor);
            Register("EnemyMudEel", "水线泥鳗", 0x0C2B37, Body.Eel, Hat.Hair, Prop.Thorn);
            Register("EnemyOathlineGuard", "誓线护卫", 0x0C2730, Body.Plate, Hat.Band, Prop.Pike);
            Register("EnemySaltCrab", "盐壳蟹", 0x162730, Body.Crab, Hat.Hair, Prop.None);
            Register("EnemyShipCaulker", "补船匠", 0x071937, Body.Sailor, Hat.Cap, Prop.Hammer);
            Register("EnemyTideFollower", "逐潮人", 0x112C37, Body.Cloak, Hat.Bandana, Prop.Trident);
            Register("EnemyWreckScavenger", "沉船拾荒者", 0x0B1737, Body.Sailor, Hat.Band, Prop.Case);

            // Cemetery, wax and bone.
            Register("EnemyBoneHyena", "掘骨鬣犬", 0x071830, Body.Dog, Hat.Skull, Prop.Thorn);
            Register("EnemyBoneLantern", "灯骨引路人", 0x0B1C30, Body.Skeleton, Hat.Hooded, Prop.Light);
            Register("EnemyBoneNun", "祷骨修女", 0x032330, Body.Dress, Hat.Nun, Prop.Cross);
            Register("EnemyBonePeddler", "赎骨商贩", 0x071830, Body.Skeleton, Hat.Cap, Prop.Case);
            Register("EnemyCarrionRaven", "腐巢渡鸦", 0x021637, Body.Raven, Hat.Hair, Prop.None);
            Register("EnemyCoffinHound", "守柩獒", 0x002530, Body.Dog, Hat.Helm, Prop.Case);
            Register("EnemyDirgeAcolyte", "挽歌学徒", 0x032337, Body.Cloak, Hat.Veil, Prop.Book);
            Register("EnemyEpitaphGargoyle", "食碑石像", 0x002A30, Body.Stone, Hat.Horns, Prop.None);
            Register("EnemyFrostRevenant", "冻土亡灵", 0x112130, Body.Ghost, Hat.Skull, Prop.Ice);
            Register("EnemyFuneralDrummer", "送葬鼓手", 0x041630, Body.Skeleton, Hat.Band, Prop.Drum);
            Register("EnemyGraveBell", "墓钟敲击者", 0x042730, Body.Skeleton, Hat.Bonnet, Prop.Bell);
            Register("EnemyGraveDigger", "盗墓苦役", 0x081837, Body.Guard, Hat.Cap, Prop.Shovel);
            Register("EnemyGraveExecutioner", "巡墓刽子手", 0x001630, Body.Plate, Hat.HoodMask, Prop.Axe);
            Register("EnemyGraveFern", "墓蕨寄生体", 0x0A2925, Body.Fern, Hat.Leaf, Prop.None);
            Register("EnemyGraveShoveler", "腐锹尸", 0x0A1930, Body.Skeleton, Hat.Skull, Prop.Shovel);
            Register("EnemyMistWraith", "雾喉怨灵", 0x032C30, Body.Ghost, Hat.Veil, Prop.None);
            Register("EnemyNamelessKing", "无名葬王", 0x032730, Body.Monarch, Hat.Crown, Prop.Scythe);
            Register("EnemyPallbearer", "抬棺四侍", 0x071630, Body.Coffin, Hat.Hooded, Prop.None);
            Register("EnemyPhosphorWisp", "磷火游魂", 0x0B2A30, Body.Ghost, Hat.Flame, Prop.None);
            Register("EnemyRustChain", "锈链狱卒", 0x071730, Body.Plate, Hat.Skull, Prop.Hook);
            Register("EnemyRustSpear", "锈棘枪骸", 0x071930, Body.Skeleton, Hat.Helm, Prop.Pike);
            Register("EnemySepulchralMatron", "守墓圣母", 0x142730, Body.Angel, Hat.Nun, Prop.StaffMoon);
            Register("EnemyShroudWeaver", "裹尸织女", 0x132530, Body.Dress, Hat.Veil, Prop.Scroll);
            Register("EnemySoulStitcher", "缝魂医师", 0x052C30, Body.Dress, Hat.HoodMask, Prop.Cross);
            Register("EnemySplitCoffin", "裂棺行尸", 0x071C30, Body.Coffin, Hat.Skull, Prop.None);
            Register("EnemyStitchServant", "缝尸仆役", 0x0B1630, Body.Skeleton, Hat.Bandana, Prop.Fist);
            Register("EnemyTombShield", "墓碑盾骸", 0x002330, Body.Skeleton, Hat.Skull, Prop.Shield);
            Register("EnemyVigilCrossbow", "守夜弩骸", 0x012730, Body.Skeleton, Hat.Visor, Prop.Bolt);
            Register("EnemyWaxAttendant", "白蜡侍者", 0x072737, Body.Dress, Hat.Flame, Prop.Light);
            Register("EnemyWeepingGargoyle", "哭墙石像", 0x002130, Body.Stone, Hat.Horns, Prop.Ice);

            // Capital, rivets and steam.
            Register("EnemyAstralGovernor", "天球摄政", 0x012730, Body.Oracle, Hat.Star, Prop.Orb);
            Register("EnemyBogieHound", "转向架猎犬", 0x001C27, Body.Dog, Hat.Gears, Prop.Key);
            Register("EnemyCabinetMaw", "卷宗柜兽", 0x071737, Body.Box, Hat.Hair, Prop.Case);
            Register("EnemyCivicNurse", "白瓷值班护士", 0x112630, Body.Dress, Hat.Bonnet, Prop.Cross);
            Register("EnemyCokeBoar", "焦炭铁豕", 0x001627, Body.Boar, Hat.Gears, Prop.Fire);
            Register("EnemyCrucibleRegent", "熔心执政官", 0x061627, Body.Monarch, Hat.Flame, Prop.Hammer);
            Register("EnemyDieBoxer", "冲床拳师", 0x001637, Body.Robot, Hat.Helm, Prop.Fist);
            Register("EnemyFareInspector", "铜面稽查", 0x012730, Body.Robot, Hat.Cap, Prop.Scroll);
            Register("EnemyFilingJustice", "终审归档官", 0x052730, Body.Cloak, Hat.Tall, Prop.Book);
            Register("EnemyFlueSweep", "烟囱清扫机", 0x002730, Body.Robot, Hat.Gears, Prop.Staff);
            Register("EnemyGatePunch", "闸口打孔员", 0x112730, Body.Robot, Hat.Visor, Prop.Hammer);
            Register("EnemyGlassGardener", "盲眼温室园丁", 0x1B2837, Body.Guard, Hat.Goggles, Prop.Flower);
            Register("EnemyInkScribe", "复写吏", 0x021C37, Body.Sailor, Hat.Feather, Prop.Book);
            Register("EnemyKilnTender", "炉床司火", 0x071630, Body.Plate, Hat.Goggles, Prop.Fire);
            Register("EnemyLensSurveyor", "玻璃测距师", 0x072C37, Body.Guard, Hat.Goggles, Prop.Cannon);
            Register("EnemyLuggageCrane", "行李吊鹤", 0x002830, Body.Raven, Hat.Gears, Prop.Case);
            Register("EnemyMailSphere", "气邮球使", 0x112730, Body.Ball, Hat.Hair, Prop.Wings);
            Register("EnemyPhonoHerald", "留声宣令官", 0x072730, Body.Robot, Hat.Gears, Prop.Note);
            Register("EnemyPorcelainConductor", "瓷面列车长", 0x022730, Body.Cloak, Hat.Cap, Prop.Key);
            Register("EnemyPostmaster", "铜鸽邮政长", 0x072730, Body.Angel, Hat.Skipper, Prop.Case);
            Register("EnemyPressureBishop", "压力大主教", 0x0C2730, Body.Bishop, Hat.Mitre, Prop.Clock);
            Register("EnemyRivetMantis", "铆钉螳螂", 0x0B2930, Body.Mantis, Hat.Gears, Prop.None);
            Register("EnemyRoyalEngine", "末班皇车", 0x012730, Body.Engine, Hat.Crown, Prop.None);
            Register("EnemySeismoSpider", "描震蛛", 0x002730, Body.Spider, Hat.Gears, Prop.None);
            Register("EnemyShearCentipede", "裁票蜈蚣", 0x002627, Body.Centipede, Hat.Gears, Prop.None);
            Register("EnemySignalBeacon", "四足信号机", 0x001630, Body.Beacon, Hat.Gears, Prop.None);
            Register("EnemySwitchMarshal", "双首道岔督察", 0x0C2730, Body.Twin, Hat.Cap, Prop.Key);
            Register("EnemyThreadRifleman", "拨线枪手", 0x072337, Body.Guard, Hat.Cap, Prop.Cannon);
            Register("EnemyTurbineKnight", "涡轮禁卫", 0x012130, Body.Plate, Hat.Gears, Prop.Pike);
            Register("EnemyValveMedic", "风箱阀医", 0x0C2630, Body.Robot, Hat.Goggles, Prop.Flask);
            Register("EnemyWalkingKiln", "行走砖窑", 0x071627, Body.Kiln, Hat.Flame, Prop.None);
            Register("EnemyWeldFirefly", "焊弧萤", 0x012C30, Body.Moth, Hat.Gears, Prop.None);
            Register("EnemyWireDispatch", "电键调度员", 0x072730, Body.Sailor, Hat.Goggles, Prop.Key);

            // The hunt.
            Register("EnemyBloodMoonEnvoy", "血月使者", 0x051637, Body.Cloak, Hat.Hooded, Prop.StaffMoon);
            Register("EnemyRedEyeWolf", "赤瞳狼王", 0x012630, Body.Wolf, Hat.Horns, Prop.None);
            Register("EnemyThornBear", "荆棘巨熊", 0x072937, Body.Bear, Hat.Hair, Prop.Thorn);
            Register("EnemyBloodSilkGuard", "血丝卫蛛", 0x051637, Body.Spider, Hat.Iris, Prop.None);
            Register("EnemySilkMother", "血丝蛛母", 0x051630, Body.Spider, Hat.Crown, Prop.None);
            Register("EnemyMoonBat", "噬月蝠皇", 0x031530, Body.Bat, Hat.Crown, Prop.None);
            Register("EnemyHeadlessRider", "无首猎骑", 0x001630, Body.Rider, Hat.Flame, Prop.Scythe);
            Register("EnemyTwinHunter", "双生猎魔人", 0x041630, Body.Twin, Hat.Horns, Prop.Staff);
            Register("EnemyBloodProphet", "血月先知", 0x052537, Body.Oracle, Hat.Iris, Prop.StaffMoon);
            Register("EnemyRedMoonKing", "赤月猎王", 0x051637, Body.Monarch, Hat.Antlers, Prop.Blade);
        }

        internal static bool IsEnemy(string name) => name != null && Enemies.Contains(name);

        internal static string Match(string label)
        {
            if (string.IsNullOrEmpty(label)) return null;
            int best = label.Length;
            string match = null;
            foreach (string name in Names)
            {
                int at = label.IndexOf(name, StringComparison.Ordinal);
                if (at >= 0 && at < best)
                {
                    match = name;
                    best = at;
                    if (at == 0) break;
                }
            }
            // The roster, event and detail panels pass display labels, not instances.
            if (match != null && best >= 2 && label[best-2] == '超' && label[best-1] == '级')
                return label.Substring(best - 2, match.Length + 2);
            return match;
        }

        private static Look Design(string key) => key != null && Cast.TryGetValue(key, out var look) ? look : default;

        internal static void Draw(NesCanvas c, string id, string name, int x, int feet, int height,
            bool enemy, float time, bool attack = false, bool hit = false, bool walking = false, bool super = false)
            => DrawTo(c, id, name, x, feet, height, enemy, time, attack, hit, walking, super, NesCanvas.H);

        internal static void DrawTo(NesCanvas c, string id, string name, int x, int feet, int height,
            bool enemy, float time, bool attack, bool hit, bool walking, bool super, int bottom, int? meleePush = null)
        {
            if (height < 1) return;
            var look = Design(id);
            if (look.Colors == 0 && name != null)
            {
                if (!Cast.ContainsKey(name)) name = Match(name);
                look = Design(name);
            }
            if (look.Colors == 0)
                look = enemy ? new Look(0x051630, Body.Skeleton, Hat.Skull, Prop.Blade)
                    : new Look(0x112737, Body.Guard, Hat.Helm, Prop.Blade);
            var sprite = new Doll(stackalloc byte[Doll.Stride * 24], look, time, walking, attack, hit, meleePush);
            super = (super || name?.StartsWith("超级", StringComparison.Ordinal) == true) && height >= 15;
            sprite.Compose();
            if (super) sprite.Radiance(c, x, feet, height);
            sprite.Blit(c, x, feet, height, enemy, super, bottom);
        }

        private ref partial struct Doll
        {
            public const int Stride = 48;
            private const int Black = 1, Base = 2, Trim = 3, Light = 4;
            private readonly Span<byte> cells;
            private readonly Look look;
            private readonly int tick, step, sway, bob, push;
            private readonly bool walking, attacking, hurt, blink;

            public Doll(Span<byte> buffer, Look design, float time, bool walking, bool attack, bool hit, int? meleePush)
            {
                cells = buffer;
                cells.Clear();
                look = design;
                tick = (int)(time * 12f);
                hurt = hit;
                attacking = !hit && attack;
                this.walking = walking && !attack && !hit;
                step = ((int)(time * 8f)) & 3;
                sway = (tick / 3 & 1);
                bob = hit ? 1 : meleePush.HasValue ? 0 : this.walking ? -(step & 1) : -(tick / 7 & 1);
                push = hit ? -1 : !attack ? 0 : meleePush ?? ((tick & 3) == 0 ? 1 : 2);
                blink = hit || (!attack && tick % 41 == 36);
            }

            // Layer the hand-drawn tiles in local coordinates, looking right. Dots
            // leave the lower layer intact; # is the internal linework.
            private void Draw(int x, int y, string tile, int dir = 1)
            {
                int start = x;
                foreach (char k in tile)
                {
                    if (k == '/') { x = start; y++; continue; }
                    if (k != '.') Put(x, y, k switch { 'a' => Base, 'b' => Trim, '+' => Light, _ => Black });
                    x += dir;
                }
            }

            private void Put(int x, int y, int ink)
            {
                int column = x + Stride / 2;
                if (column > 0 && column < Stride - 1 && y > 0 && y < 23)
                    cells[y * Stride + column] = (byte)ink;
            }

            private void Line(int x0, int y0, int x1, int y1, int ink)
            {
                int dx = Math.Abs(x1 - x0), dy = -Math.Abs(y1 - y0);
                int e = dx + dy;
                while (true)
                {
                    Put(x0, y0, ink);
                    if (x0 == x1 && y0 == y1) return;
                    int twice = e * 2;
                    if (twice >= dy) { e += dy; x0 += x0 < x1 ? 1 : -1; }
                    if (twice <= dx) { e += dx; y0 += y0 < y1 ? 1 : -1; }
                }
            }

            // Nearest-neighbour sampling and a single black outer pixel at the native
            // scale. Batch equal pixels; no sprites or buffers accumulate over time.
            public void Blit(NesCanvas canvas, int x, int feet, int height, bool mirror, bool super, int bottom)
            {
                int palette = look.Colors;
                int low = palette >> 16, mid = (palette >> 8) & 63, high = palette & 63;
                if (hurt)
                {
                    low = 0x16;
                    mid = (tick & 1) == 0 ? 0x27 : 0x25;
                    high = 0x30;
                }
                int shine = super && !hurt ? ShinePosition() : -1;
                int shift = hurt ? -1 - (tick & 1) : attacking ? push : 0;
                int origin = x + (mirror ? -shift : shift);
                for (int row = 0; row < 24; row++)
                {
                    int top = (row * height + 12) / 24;
                    int h = ((row + 1) * height + 12) / 24 - top;
                    int y = feet + 1 - height + top;
                    if (y >= bottom) return;
                    h = Math.Min(h, bottom - y);
                    if (h == 0) continue;
                    int run = 0, start = 0, offset = row * Stride;
                    for (int col = 0; col <= Stride; col++)
                    {
                        int i = offset + col;
                        int ink = col < Stride ? cells[i] : 0;
                        if (shine >= 0 && ink is Base or Trim)
                        {
                            int d = col + row / 2 - shine;
                            if (d == 0 || d == 1) ink = Light;
                            else if (d == 2 || d == -1) ink = Trim;
                        }
                        if (ink == 0 && col < Stride &&
                            ((col > 0 && cells[i - 1] != 0) || (col < Stride - 1 && cells[i + 1] != 0) ||
                             (row > 0 && cells[i - Stride] != 0) || (row < 23 && cells[i + Stride] != 0)))
                            ink = Black;
                        if (ink == run) continue;
                        if (run != 0)
                        {
                            int left = (start * height + 12) / 24 - height;
                            int right = (col * height + 12) / 24 - height;
                            int color = run switch { Base => low, Trim => mid, Light => high, _ => 0x0F };
                            if (right > left) canvas.Rect(origin + (mirror ? -right : left),
                                y, right - left, h, color);
                        }
                        run = ink;
                        start = col;
                    }
                }
            }

            public void Compose()
            {
                if (look.Identity != Hero.None) DrawHero(look.Identity);
                else switch (look.Form)
                {
                    case Body.Dog: case Body.Boar: case Body.Wolf: case Body.Bear: Beast(); break;
                    case Body.Bat: case Body.Ray: case Body.Moth: case Body.Raven: case Body.Stone: Winged(); break;
                    case Body.Fish: case Body.Eel: Fish(); break;
                    case Body.Spider: case Body.Crab: case Body.Mantis: case Body.Centipede: case Body.Beacon: Bug(); break;
                    case Body.Fern: case Body.Box: case Body.Coffin: case Body.Ball: case Body.Kiln: case Body.Engine: Machine(); break;
                    case Body.Rider: Rider(); break;
                    default: Person(); break;
                }
                if (attacking && (tick & 1) != 0) Spark(10 + push, 8 + sway);
            }

            private void Spark(int x, int y) => Draw(x - 1, y - 1, ".b/b+b/.b");

            private void Person()
            {
                Body body = look.Form;
                int lean = push / 2, y = bob;
                int stride = walking ? step == 1 ? -2 : step == 3 ? 2 : 0 : attacking ? 1 : 0;
                bool skirt = body is Body.Dress or Body.Cloak or Body.Angel or Body.Monarch or Body.Bishop or Body.Oracle;
                bool plate = body is Body.Plate or Body.Admiral or Body.Monarch or Body.Robot;
                // Behind the actor: cloak, long locks, wings and moving feet.
                if (body == Body.Angel)
                {
                    for (int side = -1; side <= 1; side += 2)
                        Draw(3 * side, 7 + y - sway, "......+/....+++/..++++b/.+++bb+/++bb++/+b++++b/b++bb/+++", side);
                }
                if (body == Body.Oracle)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Line(-9, 8 + 3 * side, 9, 10 + 3 * side, Trim);
                        Line(9 * side, 9 + 3 * side, 10 * side, 10 - 2 * side, Trim);
                        Spark(side * (7 + sway), 7 + side * 4);
                    }
                }
                if (skirt || body == Body.Mermaid || body == Body.Ghost)
                    Draw(-7 - sway, 8 + y, "...aaaabbb/..abaabbab/..abaabaab/.aabaaba.a/.abaaba../.abaabaa/aabaaa/aba.a/a");
                if (body == Body.Monarch || body == Body.Admiral)
                    Draw(-9, 11 + y, "...bbbbbb/..baaabbb/..baaaaaa/.baaaaaa/.baabaa/.baabab/baababa/baabaaba/bbbaaaab");
                if (body == Body.Mermaid)
                {
                    Draw(-9, 16, "+.........bb/++.....abbba/b++...ab++ba/.bbbaabbbaa/.+aabbbbaa/bba.baaa/.a");
                    if (walking) Draw(-10, 19 + sway, "..............+/..+.....++...++/++b+++++bb+++b/abbbbbbaabbba");
                }
                else if (body == Body.Ghost)
                {
                    Draw(-5, 13 + y, "..aaaaaaa/.abaaabaa/.abaaaaba/babaaaaba/..baabaaa/.baabaaa/.aabaaa/...aba/..aa");
                    Put(-5, 20 - sway, Light);
                }
                else
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        int foot = side * (2 + stride);
                        int lift = walking && (step == 0 && side == -1 || step == 2 && side == 1) ? 1 : 0;
                        Line(side * 2, 18 + y, foot, 21 - lift, Black);
                        Line(side * 2 + 1, 18 + y, foot + 1, 21 - lift, Trim);
                        Draw(foot - 1, 20 - lift, "aa#/ab+/aaa#");
                    }
                }
                if (skirt)
                    Draw(-5, 14 + y, "..abbbbaa/..ab+aba/.aab+abaa/.aaabaaaa/aabaabaabaa/ababaabbbba/bbababaaabb");
                Draw(-4, 12 + y, ".a#####a/abbaaabba/aaab+baaa/##ababaa#/..aabbaa/..bb+bb/..aabaa");
                if (body == Body.Sailor) Draw(-3, 13 + y, "+++++++/a+++a+a/++b++++/aabaaab");
                if (plate)
                {
                    Draw(-6, 12 + y, ".abbb..bbbbb/ab++baab++bba/abbaaabaabaab/#aaa#bb+#aaa#/.....abbba");
                    Draw(-2, 15 + y, "ab++ba/abbbba/#aa#a#/bbb+bb");
                    if (look.Head == Hat.Flame) Draw(-2, 14 + y, ".b.b./bb+ab/b+++b/ab+b/.ab");
                }
                if (body == Body.Skeleton) Draw(-2, 14 + y, "++#++/..+../++#++/.#+#");
                if (body == Body.Twin)
                    Draw(-8, 6 + y, "..bbb/bbaaab/aaaba#/a#+#b#/abbbab/aaaaab/..bbba");
                int hand = walking ? stride / 2 : 0;
                Draw(-5 + hand, 15 + y, "aab/ab#/#++/.b");
                Draw(3 + lean, 14 + y, "aaaa/abbb/.aaa");
                Face(lean, y);
                int grip = look.Hand is Prop.Bow or Prop.Longbow or Prop.Cannon or Prop.Bolt ? 6 : 8;
                Line(5 + lean, 15 + y, grip + push - hand, 15 + y - (attacking ? 1 : 0), Trim);
                Tool(grip + push - hand, 15 + y - (attacking ? 1 : 0));
            }

            private void Face(int x, int y)
            {
                // Two tall pupils survive the smallest menu portraits.
                Draw(x - 5, y + 4, "...aaaaaa/..abbaaaaa/.abbbaaaba/abbaa++++a/aaaa++++++/aba++#+++#++/aaa++#+++#++/.aa++++++++/..aa++++++/...a#####");
                if (look.Form is Body.Dress or Body.Mermaid)
                {
                    Draw(x - 5, y + 7, "aaabbbba/aabbba.a/abaa..../baa..../aa.../ba../ba/ba/a");
                    if (look.Head is Hat.Witch or Hat.Straw)
                        Draw(x - 7, y + 9, ".bb/b+b/.bb/.a/aa");
                }
                if (blink) Draw(x - 1, y + 9, "++++++/.##+##");
                switch (look.Head)
                {
                    case Hat.Band: Draw(x - 7, y + 6, "..bbb++++bbb/bbbbbbbbbbb/ba..aa"); break;
                    case Hat.Helm: Draw(x - 5, y + 3, "....bbb/.aab++baa/.ab+bbbaaa/abbbbaaaaa/aaaaaaaaaaa/aa#bbbbbbb+/aa"); break;
                    case Hat.Crest:
                        Draw(x - 7, y + 1, "..bbbbbb/.bb+bbbbb/bba....bb/a......bb");
                        Draw(x - 5, y + 4, "...abbbaa/.aab+baaaa/aaabbbaaaa/aaaaabbbbbb/aa#aaaab#aa"); break;
                    case Hat.Visor:
                        Draw(x - 5, y + 4, "..abbbbaa/.ab++bbaaa/abbbaaaaaa/aaaaabbbbbb/abbbb++++bb/aa#########/aabbbababba/.aaabababa/..aabbbbb"); break;
                    case Hat.Horns:
                        Draw(x - 6, y + 1, "+.........+/bb.......bb/abb.....bba/.abb...bba/..bbbaabb"); break;
                    case Hat.Crown:
                        Draw(x - 5, y + 1, "+....+....+/bb..bbb..bb/bbbbbbbbbbb/.bbaabaabb/.bbbb+bbbb");
                        Draw(x - 3, y + 7, "aaaaaaaaa/aa+++a+++/aa#+#a#+#/aaa+aaa+a/.aaababa"); break;
                    case Hat.Antlers:
                        for (int d = -1; d <= 1; d += 2) Draw(x + d * 3, y + 1, "...b./.b.b.b/.bbbbb/bbb/b", d);
                        Draw(x - 2, y + 4, "bb+bbb/aabbba/.aba");
                        if (look.Form == Body.Monarch)
                            Draw(x - 4, y + 5, "aaaaabaaaa/abbb+b+bbb/aabaabaaba/aaaaaabaaa/abb++ba++b/aaaaabaaab/.abbbaabb");
                        break;
                    case Hat.Leaf:
                    case Hat.Feather:
                    case Hat.Wings:
                        Draw(x - 7, y + 1, "++/.+++/..b++/..bb++/...bb/....b");
                        if (look.Head == Hat.Wings) Draw(x + 2, y + 2, "....+/..++/+++/bb"); break;
                    case Hat.Hood:
                    case Hat.HoodMask:
                    case Hat.Hooded:
                        Draw(x - 6, y + 2, "......a/....aaaa/..aabbbaa/.aabaabbba/abbbbaaaaba/abbaaaabbbb/abaa#aa#../abaa/baa/aa");
                        if (look.Head == Hat.HoodMask) Draw(x - 2, y + 10, ".aaaabaa/aaaaaaa/..aaba");
                        if (look.Head == Hat.Hooded) Draw(x - 2, y + 8, "aaaaaaa/aa+aaa+a/aa+aaa+a/aaaaaaa/abbbbb");
                        break;
                    case Hat.Tiara: Draw(x - 5, y + 3, ".....+....+/bb..b+b..bb/.bbbb+bbbb/..aabbbba/.....b"); break;
                    case Hat.Moon: Draw(x - 4, y + 1, "..bbb/.bb/.bb/..bb..+/...bbb"); break;
                    case Hat.Star: Spark(x, y + 3); Draw(x - 4, y + 5, "bbbb+bbbbb/.ababaaba"); break;
                    case Hat.Point:
                    case Hat.Witch:
                        Draw(x - 7, y + 1, "...aaaa/..aabaaa/.aa.babaa/...abbaaaa/..abbbbbbbb/aaaaaaaaaaaaaa/.bbbbbbbaaaaa");
                        if (look.Head == Hat.Witch) Draw(x - 5, y + 3, ".b./b+b/.b."); break;
                    case Hat.Halo:
                    case Hat.Veil:
                    case Hat.Nun:
                        Draw(x - 5, y + 3, "...+++++/..+bbb+bb/.+baaaabbb/++bbbbb++++/+aa+.b/+ba+/+ba/+ba/+ba/.ba");
                        if (look.Head == Hat.Halo) Draw(x - 4, y + 1, ".bbbbbbb/b.......b/.bbbbbbb");
                        if (look.Head == Hat.Nun) Draw(x - 2, y + 2, "..b./.bbb/..b"); break;
                    case Hat.Tall: Draw(x - 5, y + 1, ".aaaaaaaa/.abaaabaa/.abaaabaa/.aaaaaaab/.bbbbbbbb/aaaaaaaaaaa"); break;
                    case Hat.Bonnet: Draw(x - 5, y + 2, "..+++++++/.++b++b+++/+++bbbb++++/.++b++b++/..bbbbbbb"); break;
                    case Hat.Cap:
                    case Hat.Skipper:
                        Draw(x - 5, y + 3, "..aaaaaaa/.abbbbbbaaa/aaaaa+aaaa/abbbbbbbbbbb/aaa");
                        if (look.Head == Hat.Skipper) Draw(x - 3, y + 3, ".++++++/+++bb+++"); break;
                    case Hat.Straw:
                        Draw(x - 7, y + 2, "....bbbbbb/...b++bbbbbb/...bbbbbbbbb/...aaabaaaaa/bbbbbbb++++bbb/.bbbaaaabbba");
                        if (look.Hand == Prop.Flower) Draw(x - 4, y + 4, ".+/+++/.+"); break;
                    case Hat.Goggles: Draw(x - 5, y + 4, "..bbbbbbbb/.b++bb++bb/ab+b#ab+bb/abbb#abbba"); break;
                    case Hat.Captain:
                        Draw(x - 7, y + 1, "......bbb/....bb+a+bb/bbbbaab+baabbb/abaaaaaaaaaaba/.bbbbbbbbbbbb/..aaaaaaaaaa");
                        Draw(x - 1, y + 10, "++a++a+/+baaaa+/++bbb+/..++"); break;
                    case Hat.Bandana: Draw(x - 7, y + 3, "....bbbbbb/...b+bbbbbb/..bbbbbbbbb/bbbbbbbbbbbb/ba."); break;
                    case Hat.Skull: Draw(x - 4, y + 5, "..++++++/.++bbb+++/+++++++++/++###++##+/++###++##+/.++++#+++/..+#+#++"); break;
                    case Hat.Mitre: Draw(x - 4, y + 1, "....b/...b+b/..bb+bb/.b+++++b/bbbb+bbbb/bbbbbbbbb"); break;
                    case Hat.Flame: Draw(x - 4, y + 1, "...b..b/.b.bb.bb/bbabb+bb/bb++++ba/.bbbbbb"); break;
                    case Hat.Iris: Draw(x - 5, y + 2, "....bb/.bbbbbbbb/b+++#++++b/.+++#++ba/..bbbbb"); break;
                    case Hat.Gears: Draw(x - 5, y + 3, ".b.b.b.b.b/bbbbbbbbbb/aaabbbaaaab/abbaaabbabb"); break;
                }
                if (look.Form == Body.Robot) Draw(x - 4, y + 8, "aaaaaaaaaa/ab++aab++b/aaaaaaaaaa/.abbbbbba/..aa#aaa");
            }

            private void Tool(int x, int y)
            {
                switch (look.Hand)
                {
                    case Prop.Bow:
                    case Prop.Longbow:
                        int draw = attacking ? 3 : 0;
                        int n = look.Hand == Prop.Longbow ? 7 : 5;
                        Line(x - draw, y, x - 1, y - n, Light);
                        Line(x - draw, y, x - 1, y + n, Light);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            Line(x, y + n * side, x + 2, y + (n - 2) * side, Trim);
                            Line(x + 2, y + (n - 2) * side, x + 3, y, Trim);
                        }
                        Line(x - draw, y, x + 5, y, Light);
                        Draw(x + 4, y - 1, "b/b+/b");
                        break;
                    case Prop.Cannon:
                    case Prop.Bolt:
                        Draw(x - 2, y - 3, ".aaaaaab/+bbbbbab/aaabbaab/bb..aaaa");
                        if (look.Hand == Prop.Bolt) Draw(x + 2, y - 5, "bb/.b/.bb/.bb/.bb/.b/bb");
                        break;
                    case Prop.Blade:
                    case Prop.Pike:
                    case Prop.Trident:
                    case Prop.Scythe:
                        if (attacking)
                        {
                            Line(x, y - 1, x + 9, y - 1, Light);
                            Line(x, y, x + 8, y, Trim);
                            Draw(x + 1, y - 3, "b/b/+/b/b");
                            break;
                        }
                        if (look.Hand == Prop.Blade) Draw(x - 1, y - 10, "...+/..+b/..+b/..+b/.+b/.+b/.+b/b+bb/.b/.a/.a");
                        else
                        {
                            Line(x, y - 8, x, 21, Trim);
                            if (look.Hand == Prop.Scythe) Draw(x - 4, y - 10, ".++++++/++bbb..+/+..a");
                            else if (look.Hand == Prop.Trident) Draw(x - 2, y - 11, "..+/+.+.+/b.b.b/bbbbb/..b");
                            else Draw(x - 1, y - 11, ".+/+b+/+b+/bb/..b");
                        }
                        break;
                    case Prop.Shield:
                        Draw(x - 3, y - 3, ".bbbbb/b+++++b/b+a+a+b/b+a+a+b/baa+abb/baaaabb/.baaab/..bbb"); break;
                    case Prop.Fist: Draw(x - 2, y - 3, ".bbbb/b+b+b/bbbbb/aaaaa/abbb"); return;
                    case Prop.Case: Draw(x - 2, y, ".bbb/baaaab/bb+bbb/ab+bba/aaaaaa"); break;
                    case Prop.Coin: Draw(x - 1, y - 5, ".bbb/b+b+b/bb+bb/bbbbb/.bbb"); break;
                    case Prop.Book: Draw(x - 3, y - 4, "++..++/+b++b+/+bbbb+/ab+bba/.abba"); break;
                    case Prop.Scroll: Draw(x - 2, y - 4, "bb++b/b+++/a+++/bbaa/bbb+"); break;
                    case Prop.Harp: Draw(x - 2, y - 7, "b....b/bbbbb+/b.+.+b/b.+.+b/b.+.+b/.b+.b/..bb"); break;
                    case Prop.Note: Draw(x - 1, y - 8, "...bbb/..bb.b/..b..b/..b.bb/.bb/bbb"); break;
                    case Prop.Flask: Draw(x - 1, y - 6, ".bbb/..+/.+a+/++bbb/+bbbb/.bbb"); break;
                    case Prop.Drum: Draw(x - 3, y, "bbbbbb/++++++/abbbba/babab+/aaaaaa"); break;
                    case Prop.Hook: Draw(x, y - 3, "..bb/b..+/bbb"); break;
                    case Prop.Light: Draw(x - 1, y, "..b/.bab/b+++b/a+b+a/ab+ba/bbbbb"); break;
                    case Prop.Orb:
                        Draw(x - 2, y - 7 - sway, ".bbb/b+bab/bbaab/baabb/.bbb");
                        Spark(x - 1, y - 9 + sway); break;
                    default:
                        Line(x, y - 6, x, 21, Trim);
                        Draw(x - 2, y - 10, look.Hand switch
                        {
                            Prop.Axe => "b...b/bbabb/+babb/+bbbb/b.a.b",
                            Prop.Shovel => "+++++/+bbb+/+bbb+/.bbb/..b",
                            Prop.Hammer => "bbbbbb/+aabaa/+aabaa/bbbbbb",
                            Prop.Flower => ".+.+/++b++/.+++/+.+.+/...b",
                            Prop.Bell => "..b/.b+b/.bbb/bbbbb/..+",
                            Prop.StaffStar => "..+/b+b+b/.b+b/b...b/..b",
                            Prop.StaffMoon => ".bb/bb/bb./.bb.+/..bb",
                            Prop.Clock => ".bbb/b+++b/b+#bb/b+++b/.bbb",
                            Prop.Cross => "..+/..+/+++++/..+/..+",
                            Prop.Key => ".bbb/b...b/.bbb/..b/..bb",
                            Prop.Anchor => ".bbb/.b.b/..b/+.+.+/bbbbb",
                            Prop.Fire => "..b/.bbb/bb+b/b+++b/.bbb",
                            Prop.Ice => "..+/.+b+/+bbb+/.+b+/..+",
                            _ => ".bbb/b+++b/b+b+b/.bbb/..b"
                        });
                        break;
                }
                Draw(x - 1, y, "#++/ab");
                if (attacking) Line(x - 3, y, x - 1, y, Trim);
            }

            private void Legs(int spread, int y = 18)
            {
                for (int d = -1; d <= 1; d += 2)
                {
                    int stride = walking ? (step == 1 ? 2 : step == 3 ? -2 : 0) : 0;
                    int foot = d * (spread + stride);
                    int lift = walking && ((step == 2 && d < 0) || (step == 0 && d > 0)) ? 1 : 0;
                    Line(d * spread, y, foot, 21 - lift, Base);
                    Draw(foot - 1, 20 - lift, "aab/aba/aa++");
                }
            }

            private void Beast()
            {
                int y = bob, x = push;
                bool bear = look.Form == Body.Bear, boar = look.Form == Body.Boar;
                bool wolf = look.Form == Body.Wolf;
                Legs(bear ? 7 : 5);
                if (bear)
                {
                    for (int d = -1; d <= 1; d += 2)
                    {
                        Draw(d * 4, 3 + y, ".aaa/.aba/.aaaa.b/aaaaabaabb/aaabaaabb/aabaaaab/aaaaabab/baaaaaaab/babaaaaaab/baaaaaaabb/abaabaabb/aaaabaaba/baaaaaaaa/bbaaabbb/aaaaaaa/baaaab", d);
                        Draw(d * 8 - 2 + x, (attacking ? 9 : 16) + y, "bbbb/ababa/aaaaa/+++++");
                    }
                    Draw(-7, 9 + y, ".aaaaaaaaaaaa/aaabbaaaabbaaa/aaabbbaabbbaaa/aaabbbaabbbaaa/aaaaaaaaaaaaaa/.aaaaaaaaaaaa/.abaaaaaaaaaa/..abbbbaaaba/..aaaaaaaaaa/..aabaaaaaba");
                    Draw(x - 5, 4 + y, "aa.......aa/abaaaaaaaba/.aaaaaaaaa/.aa+aaa+aa/.a#+#a#+#a/.aabbbbbba/.abbb##bba/..bbbbbba/..a+###+a/...aabba");
                    if (attacking) Draw(x - 3, 12 + y, "+#####+/a#####a/.+++++");
                    return;
                }
                Draw(-10, 8 + y + sway, "b/ba/abaabb/.aabaaa/..aaba/..aaaa");
                Draw(-7, 11 + y, "..aaaaaaaa/abbabaaabaa/abaaaaaabbaa/aaaaaaaaaaab/aaabaaaabbaa/aabaaaabbbaa/.aaaabbbaaa");
                if (wolf)
                    Draw(-8, 5 + y, ".....a/...aaa/.abaaa/aaabaaa/.aaabaa/aaaaaaa/..aaaaba/..baaaba");
                if (look.Head == Hat.Gears) Draw(-7, 8 + y, ".b.b.b/bbbbbbb/aba+aba/bbaaabb/abbbbaa");
                if (look.Head == Hat.Skull) Draw(-6, 10 + y, "++..++/.++++/++..++");
                if (look.Hand == Prop.Case) Draw(-7, 6 + y, "bbbbbbb/aba#aba/bbb+bbb/aba#aba/bbbaabb");
                if (boar)
                {
                    Draw(x - 6, 7 + y, "..aaaabbb/.baaaaaaaa/baaaaabaaaa/aaaabaaa+aa/baaaaab#aba/aaabaaaaabbb/aaab+aab+##b/baa++++++bb/aaaabbbaaa/..aaaaaaa");
                    Draw(-5, 4 + y, "b..b..b/.bbbbb/..babb"); return;
                }
                int head = (wolf ? 4 : 7) + y + (attacking ? 1 : 0);
                Draw(x - 2, head, "a......a/aa....aa/aba..aba/aaaaaaaa/aa+aa+aa/aaabbbba/aa##bbaa/aaabbbbaaa#/aba+++++++/baaa+###+/.aaa+++../..baaa");
                if (wolf) Draw(x - 1, head + 4, "+...++/bb..bb/##..##");
                if (attacking) Draw(x + 2, head + 8, "+++++#/+###/..++");
                if (blink) Draw(x, head + 5, "aaaaaa/###aaa");
            }

            private void Winged()
            {
                int y = bob + (walking ? sway : 0);
                int rise = attacking ? 2 : walking ? step switch { 1 => -3, 3 => 3, _ => 1 } : -2 * sway;
                bool ray = look.Form == Body.Ray, bat = look.Form == Body.Bat;
                bool moth = look.Form == Body.Moth, raven = look.Form == Body.Raven;
                bool stone = look.Form == Body.Stone;
                if (ray)
                {
                    Line(-1, 14, -8, 20 + y, Trim);
                    Line(-8, 20 + y, -12, 18 + sway, Trim);
                    Line(3, 10, 6, 4, Trim);
                    Draw(5, 2, ".bb/b++b/bbbb");
                }
                int reach = ray || bat ? 13 : 8;
                for (int d = -1; d <= 1; d += 2)
                {
                    for (int i = 0; i < reach; i++)
                    {
                        int x = d * (3 + i);
                        int top = 8 + y - i * (4 - rise) / reach;
                        int bottom = (ray ? 16 - i * i / 16 : 15 - i / 3 - i % 4) + y + rise * i / reach;
                        Line(x, top, x, bottom, Base);
                        Put(x, top, Trim);
                        if (i % 4 == 0) Line(x, top + 1, x, bottom - 1, Trim);
                        else if (moth || ray) Put(x, top + 2, Light);
                    }
                    if (moth) Draw(d * 5, 11 + y, "abbba/a+bba/abbba/.aaa", d);
                }
                if (ray)
                {
                    Draw(-6 + push, 8 + y, "....bbbb/..bbaaaabb/.bbabbaabba/bbaaaaaaaabb/aa+#aaaa#+aa/abbbbbbbbbba/.b++++++++b/..b+#++#+b/....bbbb");
                    return;
                }
                if (stone) Legs(3);
                Draw(-4 + push, 6 + y, "a......a/aa....aa/abaaaaba/aaaaaaaa/aa+aa+aa/ab#ba#ba/aabbbbaa/aa+##+aa/.aabbaaa/..abbaa/..abba/..aaa");
                if (bat) Draw(-3 + push, 2 + y, "+..+..+/bb.b.bb/bbbbbbb/.b+++b");
                if (raven)
                {
                    Draw(push, 7 + y, ".aaa/.aaaa/aa+#ab/aaaaabb/aaaabb/aaa");
                    Draw(-3, 15 + y, "aaaaaa/.aaaa/.baa/.b..b");
                    if (look.Hand == Prop.Case) Draw(-4, 16 + y, "bbbbbb/bbaaab/bbbbb+/aabbba");
                }
                if (moth) Draw(-2 + push, 12 + y, "abbba/b+++b/ab+ba/.bbb/..b");
                if (stone) Draw(-4, 13 + y, "aaabbbba/abaaaaba/bbbbabba/abaaaaba/aaabbbaa/aa.aaa.a");
            }

            private void Fish()
            {
                int x = push, y = bob;
                Draw(-10, 10 + y + (walking ? step : sway), "a/ba/aba/.bba/..abb/.bba/baa/ba/a");
                if (walking)
                {
                    Put(-10 - step, 9 - step, Light);
                    Put(-13 - step, 14 - step, Trim);
                }
                if (look.Form == Body.Eel)
                {
                    Draw(-7, y + 9, "..........bb/.........baaa/........baaaaa/.......baa+abb#/.......baab#aa/......baaaabb/.....baaabbb/....baaabb/abbbaaaab/aaaaaabb/..bbbb");
                    return;
                }
                Line(0, 9, 2, 4, Trim);
                Line(2, 4, 6, 5, Trim);
                Draw(5, 5, ".bb/b++b/b++b/.bb");
                Draw(x - 6, y + 8, ".....bbb/...bbbaaba/.baaabaabab/baaaaaa++abb/abaaaaa+#aba/baabaaabbaab/bbaaaa++++++/abaaa#+###+/aaaaa####/..abaa+++++/...aaaaabb/....bbbb");
            }

            private void Bug()
            {
                bool crab = look.Form == Body.Crab, mantis = look.Form == Body.Mantis;
                bool queen = look.Head == Hat.Crown;
                int y = bob, x = push, spread = queen ? 4 : 2;
                if (look.Form == Body.Centipede)
                {
                    for (int i = 0; i < 5; i++)
                    {
                        int cx = -8 + i * 3, cy = 16 - (i * i) / 3 + y + (i + sway) % 2;
                        int gait = walking ? (step + i) % 3 - 2 : -1;
                        Line(cx, cy + 3, cx + gait, 22 - (i + sway) % 2, Trim);
                        Draw(cx - 2, cy, ".bbb/bbaaa/abbaa/.aaa");
                    }
                    Draw(2 + x, 6 + y, "a...a/.aaa/abbbba/aa+a+a/aaabba/.b..b/b....b"); return;
                }
                for (int d = -1; d <= 1; d += 2)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        int px = (4 + spread + k * 2) * d;
                        int foot = 22 - ((step + k + (d < 0 ? 1 : 0)) & 1) * (walking ? 2 : 1);
                        int hip = 16 - k * 3 + y;
                        Line(2 * d, 15 + y, px, hip, Trim);
                        Line(px, hip, px + d, foot - k, Base);
                        Put(px, hip, Light);
                    }
                    if (crab || mantis)
                        Draw(d * (5 + x), 6 + y + sway, ".a..a/ab..ba/abbba/ab+ba/.aaa/..b/..b", d);
                }
                if (crab)
                {
                    Draw(x - 5, 9 + y, "..aa....aa/..++....++/..#b....#b/.abbbbbbbb/ab++bbbbaa/abbbbbaaaa/aaa#a#a#aa/.aaaabbba");
                    if (look.Hand == Prop.Anchor) Draw(-4, 4 + y, "...bb/...b+/.b.b..b/.bbbbb/..aba");
                }
                else if (mantis)
                    Draw(x - 4, 5 + y, ".b....b/.ab..ba/+bbbbb+b/+#abba#+/.aaaaaa/..babb/...bb/...bb/...aa/..bbaa/..abba/.aabba");
                else if (look.Form == Body.Beacon)
                    Draw(x - 3, 4 + y, ".bbbbb/aaaaaaa/ab+++ba/ab+++ba/abbbbba/aaabaaa/aaaaaaa/abbbbb+/aaaaaaa/.bbbbb/.aaaaa");
                else
                {
                    if (queen) Draw(-6, y + 3, "b.....b.....b/bb...bbb...bb/bbbbbbbbbbbbb/.abbb+++bbba/.aaabbbbbba/..baaaabaa/..aaaaaaa");
                    if (look.Head == Hat.Gears) Draw(-4, y + 7, "b.b.b.b.b/bbbbbbbbb/aa++ba+++");
                    Draw(x - 5, 10 + y, "..aaaaaaa/.aabbaabaa/aaaabbbbaaa/ab+abbaab+a/a##bbbbb##a/aa+#aaa#+aa/.baaa#aaab/..++a#a++/..+..a..+");
                }
            }

            private void Machine()
            {
                int x = push, y = bob;
                if (look.Form == Body.Engine)
                {
                    Draw(-11, 5 + y, ".............bbb/..bbbbbb....baaaab/..a++++a....abbbba/..a+aa+a....aaaaa/..a+aa+a....aaba/..aaaaaa...bbbbbb/..baaabbbaaaaaaaba/..bbaabbbbbaaaaaabb/..aaaabaaaaaaaaaaba/..bbbbbabbbaaaaabaa/..aaaaaaabbbbbbbbba/aaaaaaaaaaaaaaaaaaa/bbbbbbbbbbbbbbbbbbbb/aaaabaaaaaaaaaaaaaabb");
                    Draw(1 + x, 10 + y, ".bbb/b+++b/b+++b/bb+bb/.bbb");
                    Draw(-10, 2 + y, "b...b...b/bb.bbb.bb/bbbbbbbbb");
                    for (int i = -7; i <= 7; i += 6)
                    {
                        Draw(i - 2, 17, ".bbb/babab/ba+ab/baaab/.bbb");
                        Put(i + (step == 1 ? 1 : step == 3 ? -1 : 0), 19 + (step == 0 ? 1 : step == 2 ? -1 : 0), Light);
                    }
                    Draw(9 + x, 15 + y, "b/bb/abb/abbb/abbbb");
                    if (walking) Draw(2 - step, y + 4 - step / 2, ".++/++b/.b");
                    return;
                }
                if (look.Form == Body.Ball)
                {
                    for (int d = -1; d <= 1; d += 2)
                        Draw(x + d * 5, y + (walking ? 6 + step : 7 + sway), "...+/..++/.++b/++b/bb", d);
                    Draw(x - 6, y + 7, "+..........+/++..bbbb..++/++bbaaaabb++/.+aba++aba+/..aa+##+aa/..bba++abb/...baaaab/....bbbb/.....aa");
                    return;
                }
                Legs(4);
                if (look.Form == Body.Fern)
                {
                    for (int d = -1; d <= 1; d += 2)
                    {
                        Draw(d, 6 + y + sway, "..bb..b/.bba.bb/bbaabba/baabb/babba/baaa", d);
                        Line(d, 15, d * 6, 10, Trim);
                    }
                    Draw(x - 5, 11 + y, "..++...++/.+++++++++/+++baabb+++/+baaaaaab+/+ba++#aabb+/..aa##aa/..bbaaab/....bb"); return;
                }
                if (look.Form == Body.Coffin)
                {
                    Draw(x - 5, y + 4, "..bbbbbbb/.baaaaaaab/baba++aabab/bab+++++bab/baba++aabab/baba++aabab/babaaaaabab/.baaaaabab/.ba++++aab/.ba+#+#aab/.ba++++aab/..ba++aab/..baaaaab/..baabaab/..bbbbbbb");
                    if (look.Head == Hat.Hooded) for (int d = -1; d <= 1; d += 2) Draw(d * 6, y + 10, ".aa/aaaa/a+a+/aaaa/abba/aaaa", d);
                    return;
                }
                Draw(x - 6, y + 7, ".bbbbbbbbbbb/b+a+a+a+a+a+b/aaaaaaaaaaaaa/abbbbbbbbbbba/aa+aaaaaaa+aa/aaaaaaaaaaaaa/abbbbbbbbbbba/baa#######aab/baa+++++++aab/baaa##a##aaab/baa+++++++aab/abbbbbbbbbbba");
                if (look.Form == Body.Kiln)
                {
                    Draw(x - 4, y + 3, "bba..bba/aba..aba/aaa..aaa/abbbbbbb");
                    Draw(x - 3, y + 12, "...b/.b.b.b/bbbb+bb/bb+++bb/b+++++b");
                }
            }

            private void Rider()
            {
                int x = push, y = bob;
                Legs(6);
                Draw(-11, y + 10, ".................a.a/..............aaaaaa/.aa..........aababbba/baabbbbaaaaababaaaa+aa/abaaaaaabbbaaaaaabaaaa/baaaaaaaabbbbaa...aaa/.aaabaaaaaaaaaa/...aaaabbbaaaa/....aaaaaaaaaa/...aa......aaa");
                Draw(x - 5, y + 4, ".b..bb..b/..bbbbbb/..aaaaaa/aabb++bbaa/abbbaabbbba/abbbaabbbab/.bbaaaaaab/..aabbbba/..abbabba/..aaaabaa/....aab");
                Tool(6 + x, 12 + y);
            }
        }
    }
}
