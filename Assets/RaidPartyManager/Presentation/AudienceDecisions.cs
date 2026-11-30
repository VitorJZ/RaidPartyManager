using System.Collections.Generic;
using RaidPartyManager.Run;

namespace RaidPartyManager.Presentation
{
    internal enum AudienceDecision { Gain, Risk, Care, Inspect, Trade, Pass, Prepare }

    internal enum AudienceMoment { Other, Seed, SeedGold, ClinicVote, LibraryVote, InspectCase, BuyCase }

    internal sealed partial class AudienceVoice
    {
        // Each spectator can lead or answer. The caller supplies the choice actually made.
        private static readonly Dictionary<string, string[]> decisions = new()
        {
            ["Keyboard"] = new[] { "我本来想杠的，钱袋响那一下真好听。", "我先截个图，待会儿看谁先捂眼。", "行，这把我替被照顾的那位说句公道话。", "我刚想说闭眼选，幸好队长听不见我。", "这价我得去隔壁摊问一圈。", "刚才催人点下去的呢？怎么都装没看见？", "先别吹强度，下场打完我来改评分。" },
            ["Teacher"] = new[] { "先数清楚，再决定这笔钱怎么用。", "这题你们敢选，我倒想听听理由。", "好，有人在看队员到底撑不撑得住。", "别急着翻答案，线索还在台上呢。", "花了什么也记上，散场咱们对对账。", "会跳过一道题，也算会做题。", "好，把这次的准备记下来，下场看它派不派得上用场。" },
            ["Nurse"] = new[] { "这笔留一点给药钱吧，我看得安心。", "我下意识摸了一下急救包。", "终于有人看见他们也会累了。", "多看这一眼，能少受不少罪。", "我只想问，换完还留了应急的钱吗？", "松口气，我手刚才都攥紧了。", "进战场前能多备一样，我都替他们安心。" },
            ["Courier"] = new[] { "落袋了！这一趟起码没白跑。", "这条路我接单都得犹豫三秒。", "要是我跑完单，也想碰上这样的队长。", "跟核门牌一样，多瞄一眼真管用。", "让我算算，这得跑几单。", "走啦，后面还有站呢。", "我出门也先查装备，路上才不抓瞎。" },
            ["Coach"] = new[] { "拿到手的优势，得留到关键场。", "行，敢选就看他们怎么接下一拍。", "有人顾着队员，后半场才跑得动。", "看仔细，这也是赛前准备。", "拿资源换机会，我盯着后面的发挥。", "收得住手，这个节奏我喜欢。", "这回练的是赛前功夫，我等着看上场。" },
            ["Accountant"] = new[] { "这个数我爱记，进账不用画括号。", "先别把还没到手的好处写进账里。", "这笔记在队员头上，我愿意签。", "免费能知道的事，我一条都想知道。", "先记支出，下回再看划不划算。", "这页账本合上，今晚少算一笔。", "这笔先记在准备上，收益下场再算。" },
            ["Fan"] = new[] { "我听见钱袋响了，谁跟我一起摇灯！", "啊我好想看，又有点不敢看！", "他们被人惦记着诶，我灯牌举高一点！", "我坐得近，我也想凑过去看！", "他们愿意花，我先替他们期待一下！", "好吧，这个要是有番外我还想看。", "等他们用上的时候我要第一个喊！" },
            ["Mechanic"] = new[] { "东西落手里，心里才踏实。", "这要搁我车间，我得先摸一下急停。", "人总得保养，这安排我服。", "对，动手前先瞅仔细了。", "值不值，要看拿回来能派什么用。", "不必什么都拆，有些盖子就该盖着。", "趁开工前备齐家伙，我赞成。" },
            ["Student"] = new[] { "这下我会算，口袋里多出来的都是实分。", "完了，看到另一项我就开始后悔。", "要是小组长也这么分配就好了。", "等等我也看看，别告诉我答案。", "我的零花钱经不起这么选。", "好，我把这个选项先打个问号。", "好，考前再划一个重点。" },
            ["Opera"] = new[] { "听这响动，连台口都添了点喜气。", "好，胆子亮出来了，这出有看头。", "这一下有人情味，我听进去了。", "静一静，让我瞧瞧这关子。", "肯下本，下一折可得唱回来。", "该收就收，给下一折留点劲。", "行头都备上了，就等人登场。" },
            ["Coder"] = new[] { "到账了，这个结果我不用猜。", "等等，我的手已经去找撤销键了。", "先照顾人。人宕机了可没备用机。", "先看一眼再操作，我的职业病很满意。", "这笔投入能不能回本，我先留个记录。", "成功避开一个我绝对会手痒去点的选项。", "准备好了，我就想看第一次实战。" },
            ["Chef"] = new[] { "有进账好啊，今晚锅里能多点料。", "嚯，这手比我徒弟倒辣椒还干脆。", "别让干活的人饿着累着，我赞成。", "开锅前都得先闻闻，急不得。", "舍得下本钱，我想尝尝后味。", "不合口味就走，下一摊说不定更香。", "备料也是功夫，真上火才知道。" },
            ["Director"] = new[] { "收东西那只手，值得给个特写。", "镜头别切！我想看他们选完的表情。", "刚才要是给队员一个近景就好了。", "我跟队长想到一块儿了，先给细节。", "成交那一刻，两边的脸都得拍。", "这里切走挺利索，悬念留给台下了。", "这个细节我记住了，后面可别剪掉。" },
            ["Chess"] = new[] { "先收眼前这点便宜，也是一着。", "这步走出去，就看后手够不够了。", "多顾一子，往后就多一路棋。", "别催，先把盘面看全。", "有舍有取，这步我得多盘一会儿。", "不接招也是一招，我记下了。", "这手棋的用处，要等几步才看得出来。" },
            ["Kid"] = new[] { "拿到了！能分给我的恐龙一点吗？", "我赌会有怪东西！我把恐龙眼睛捂上。", "换我在台上，我也想跟这个队长。", "能让我踮脚看一下吗？就一下！", "两只恐龙换一只大的，我也得想好久。", "啊，我们真的不看看会发生什么吗？", "下一场我就盯着它看！" },
            ["Lawyer"] = new[] { "交到手里了，这才好认账。", "这个选择的后果，我可替不了他们签字。", "把当事人放在心上，这点我认同。", "先核实，这步走得漂亮。", "双方各给什么，我都听清了。", "有权说不，这点很重要。", "我记下来了，看看之后能用上几次。" },
            ["Drummer"] = new[] { "听这一下，正好落在重拍上。", "这一下选得我漏打了半拍。", "给队友留口气，整支乐队才合拍。", "嘘，先听清楚再进拍。", "我先打个点，回头看看这一下值不值。", "这里留个休止，接着往前走。", "开演前调好鼓皮，上台才能打得响。" },
            ["Hiker"] = new[] { "进了背包就有底气了。", "我喜欢走岔路，但我也会捏紧肩带。", "走得远靠互相照应，这一下很值。", "山里看路标也是这样，多看一眼少走冤枉路。", "出发前我也常纠结，背包里究竟该留什么。", "该绕就绕，后面的路还长。", "我最喜欢出发前收拾妥当那一下。" },
            ["Librarian"] = new[] { "这一笔我夹个书签，回头看他们怎么用。", "我差点想偷翻下一页。", "我最想读的就是这些照顾人的小段落。", "慢慢看，小字里常藏着要紧的事。", "愿意拿已有的换点别的，这页有意思。", "这页翻过去了，我倒还惦记另一种结局。", "给这一页折个角，等下次用上再翻回来。" },
            ["Grandpa"] = new[] { "揣好了，别一路走一路掉。", "嘿，胆子比我年轻那时候还大。", "看见人家的难处了，好孩子。", "容我把眼镜擦擦，这回我也要看清。", "我年轻时做过这种买卖，回家一路都在算。", "走吧，什么热闹都赶，人可吃不消。", "临出门多想一步，总比半道翻包强。" },
        };

        internal string OnDecision(AudienceDecision tone) => decisions[Art][(int)tone];

        internal string ReplyToDecision(AudienceDecision tone, AudienceMoment moment)
        {
            if (moment == AudienceMoment.Other) return OnDecision(tone);
            bool practical = Art is "Accountant" or "Teacher" or "Mechanic" or "Nurse" or "Lawyer" or
                "Chess" or "Coach" or "Courier" or "Hiker" or "Grandpa";
            return moment switch
            {
                AudienceMoment.Seed => practical ? "五十枚金币换一颗种子。它发芽那天记得叫我，我想看看这花有多贵。"
                    : "换我也拿种子。五十枚金币长什么样，我上个镇就看过了。",
                AudienceMoment.SeedGold => practical ? "五十枚，够他们进城好好逛一圈了。我也拿钱。"
                    : "钱袋是鼓了。可那颗种子会长出什么，这下我得惦记一路。",
                AudienceMoment.ClinicVote => practical ? "图书馆的书还能再买，带着伤赶路可不好受。这票投得值。"
                    : "头一回见投票还有这样的好处。队员从诊所出来，肯定记得这座城。",
                AudienceMoment.LibraryVote => practical ? "诊所这次去不成了，希望学到的本事能让他们下场少挨几下。"
                    : "我喜欢这城的选票，投进一个箱子，能从图书馆拿出一本书。",
                AudienceMoment.InspectCase => practical ? "这一眼免费，下一回伸手就得掏钱了。先看仔细。"
                    : "只许验一只？偏偏那两只没打开的，现在看着最有意思。",
                AudienceMoment.BuyCase => practical ? "这下才算成交。刚才验货的时候，我可没往账上记。"
                    : "钱都付了，快让我瞧瞧，刚才隔着盖子猜得准不准！",
                _ => OnDecision(tone)
            };
        }

        internal static AudienceDecision CapitalDecision(CapitalChoice option) =>
            option.Chance < 100 ? AudienceDecision.Risk : option.Reward switch
            {
                CapitalReward.Rest or CapitalReward.Treat or CapitalReward.Morale => AudienceDecision.Care,
                _ when option.Cost > 0 => AudienceDecision.Trade,
                CapitalReward.Gold => AudienceDecision.Gain,
                _ => AudienceDecision.Prepare
            };

        internal static AudienceDecision GraveDecision(AdventureEventKind kind, string key) => key switch
        {
            "pass" => AudienceDecision.Pass,
            "three" or "stitch" or "skull" => AudienceDecision.Risk,
            "team" => AudienceDecision.Gain,
            "retract" => AudienceDecision.Trade,
            "employee" or "quiet" or "hurt" or "together" or "apart" => AudienceDecision.Care,
            _ when kind == AdventureEventKind.SoulWard => AudienceDecision.Care,
            _ when kind == AdventureEventKind.Pallbearer => AudienceDecision.Trade,
            _ => AudienceDecision.Inspect
        };
    }
}
