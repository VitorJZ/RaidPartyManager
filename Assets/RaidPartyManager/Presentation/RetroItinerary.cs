using RaidPartyManager.Run;
using static RaidPartyManager.Run.AdventureEventKind;

namespace RaidPartyManager.Presentation
{
    internal sealed partial class RetroScreen
    {
        private static void DrawItinerary(NesCanvas c, AdventureRun run, RouteStop stop, AdventureEventKind? story)
        {
            if (stop.Number < 1 || stop.Number > run.Route.Nodes.Count) return;
            c.Window(5, 138, 75, 76, Cyan);
            Line(144, $"第{run.Floor}层 {stop.Number}/{run.Route.Nodes.Count}", Cyan);
            c.Rect(13, 166, 59, 1, 0x0c);
            for (int i = 0; i < run.Route.Nodes.Count; i++)
            {
                var node = run.Route.Nodes[i];
                int x = 13 + i * 54 / System.Math.Max(1, run.Route.Nodes.Count - 1);
                int ink = node.Kind switch
                {
                    NodeKind.Boss or NodeKind.EliteBattle => 0x26,
                    NodeKind.Town or NodeKind.TreasureChest => Gold,
                    NodeKind.Camp => 0x2a,
                    _ => Grey
                };
                bool next = i + 1 == stop.Number;
                c.Rect(x, 164, 5, 5, next ? Paper : i + 1 < stop.Number ? 0x00 : ink);
                if (next)
                {
                    c.Rect(x, 159, 5, 2, Gold);
                    c.Rect(x+1, 161, 3, 1, Gold);
                    c.Pixel(x+2, 162, Gold);
                    c.Rect(x+1, 165, 3, 3, story.HasValue ? 0x24 : ink);
                }
            }
            var (lead, clue) = story switch
            {
                FoundCoins => ("失物", "泥里的钱袋"),
                HatTrick => ("街头把戏", "三顶礼帽"),
                LostTraveler => ("陌生旅人", "结伴同行"),
                Ambush => ("林中伏兵", "可绕行"),
                Investor => ("渔船筹款", "10金起"),
                Forge => ("以旧换新", "两件装备"),
                LockedChest => ("带锁宝箱", "一人暂离"),
                AscensionTrial => ("升阶试炼", "可选挑战"),
                Alchemist => ("药剂摊", "三选一"),
                TidePact => ("海潮来客", "装备与书"),
                RecruitmentWheel => ("招募转盘", "付费"),
                GraveSeed => ("墓园奇遇", "仅此一次"),
                Obituary => ("随行记者", "下场跟访"),
                HoundWalk => ("看墓犬", "旧项圈"),
                DeadLetters => ("没有收信人", "三封遗书"),
                Ravens => ("墓园信使", "衔灯渡鸦"),
                BellRope => ("祈雨的钟", "敌我均沾"),
                SoulWard => ("平分生命", "可预览"),
                Epitaph => ("队员心愿", "可更改"),
                Auction => ("拍卖会", "免费查验"),
                ClaimDesk => ("理赔窗口", "公账与私账"),
                Pallbearer => ("抬棺差事", "耗费体力"),
                SoupQueue => ("一碗热汤", "还冒着气"),
                WhisperWall => ("隔墙私语", "两人之间"),
                SpareHands => ("仿造装备", "15金币"),
                SeedArchive => ("药水工坊", "培养药剂"),
                GoldStandard or WrongSwitch => ("意外之财", "风险可选"),
                BoilerUnion => ("工坊装备", "炉壁滚烫"),
                ClinicQueue or WaterCharter or ElectionPress => ("城中救济", "可选治疗"),
                _ => stop.Kind switch
                {
                    NodeKind.Town when run.Floor == 1 => ("码头小镇", "远处有歌声"),
                    NodeKind.Town => ("城镇", "市集与营地"),
                    NodeKind.TreasureChest => ("开箱选宝", "另有金币"),
                    NodeKind.Camp => ("休息或强化", "仅一次"),
                    NodeKind.EliteBattle => ("强敌把守", "掉落择一"),
                    NodeKind.Boss => ("首领战", "本层终点"),
                    NodeKind.Event => ("旅途见闻", "未知"),
                    _ => ("普通战", "装备或书")
                }
            };
            if (!story.HasValue && stop.Kind is NodeKind.NormalBattle or NodeKind.EliteBattle &&
                !string.IsNullOrEmpty(run.CourierStatus))
                (lead, clue) = ("海上来信", "胜利后结算");
            Line(175, lead, Paper);
            Line(193, clue, Gold);

            void Line(int y, string text, int color) => c.Text((Wing - c.Width(text))/2, y, text, color);
        }
    }
}
