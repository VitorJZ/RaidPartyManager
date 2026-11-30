using System.Collections.Generic;

namespace RaidPartyManager.Presentation
{
    internal sealed partial class AudienceVoice
    {
        // Format slots are the attacker, target, actual health lost, number of damage parts and previous attacker.
        private static readonly Dictionary<string, (string Burst, string Flurry)> BigPlays = new()
        {
            ["Keyboard"] = ("{0}一下打了{2}？行，这下我挑不出毛病。", "我正想说刮痧，{1}头上已经跳了{3}个数。"),
            ["Teacher"] = ("看{1}的血条。刚才{0}这一段就打了{2}。", "别急着报第一个数。{3}段加起来，扣了{2}。"),
            ["Nurse"] = ("{1}一下掉了{2}点血！我下意识站起来了。", "我盯着{1}的血条数了，连着掉了{3}次。"),
            ["Courier"] = ("{0}这一下直达，{2}点全送到了！", "都送到{1}那儿了？我数了{3}份！"),
            ["Coach"] = ("好球，{0}！这一击打掉{2}点！", "好，跟上！再跟上！{0}这串有{3}段了！"),
            ["Accountant"] = ("我记的是实际掉血。{0}这一笔，{2}。", "分{3}笔扣，合计{2}。{1}这笔可疼。"),
            ["Fan"] = ("{0}打了{2}点！我刚把灯放下，又得举起来！", "给{0}打拍子打慢了，伤害已经跳了{3}下！"),
            ["Mechanic"] = ("听着只响一声，{1}那边一下少了{2}点。够劲。", "一环带一环，{1}身上连着出了{3}段伤害。"),
            ["Student"] = ("等下，我把{2}抄到总伤害那栏了。原来只是{0}这一下！", "第一段我刚记好，怎么都到第{3}段了！"),
            ["Opera"] = ("{0}这一记落得真脆，足足{2}点。好！", "听这串紧锣，{3}下，全落在{1}身上！"),
            ["Coder"] = ("我还以为是两次叠在一起。看清了，单段{2}。", "{3}个数依次往上跳。这回我用不着猜一共打了几段。"),
            ["Chef"] = ("{0}这一下可真舍得下料，{2}点！", "起手还挺轻，后头一段接一段，{1}足足吃了{3}段。"),
            ["Director"] = ("刚才该给{1}一个特写，掉了{2}点那一瞬！", "镜头别切，{1}头上还有数！这一串{3}段！"),
            ["Chess"] = ("{0}这手分量重，{1}一下折了{2}点。", "都落在同一处。{1}连吃{3}段，合计{2}。"),
            ["Kid"] = ("{2}！我手指头还没掰开，{0}就打完了！", "我跟着念数字呢！念到第{3}个都快岔气了！"),
            ["Lawyer"] = ("我看得很清楚，{1}刚才一段就掉了{2}点。", "是{3}段，都打在{1}身上。这回两边座位都能作证。"),
            ["Drummer"] = ("{0}这一下是重拍！听声就疼，抬头一看，{2}点！", "我敲一下它跳一下，敲到第{3}下了！"),
            ["Hiker"] = ("我眨了下眼，{1}的血条就短了一截。{2}点！", "别光看第一下，{0}这口气接出了{3}段！"),
            ["Librarian"] = ("这一击我得夹个书签，{0}单段打了{2}。", "这串得单记一行，{3}段，{1}一共掉了{2}点。"),
            ["Grandpa"] = ("我眼镜戴着呢！{0}一下打了{2}，我看真了！", "刚才谁说只打了一下？我瓜子都停嘴了，数到{3}呢！")
        };

        // Observers who watch numbers, tactics, the performance, or the action itself notice different details.
        private int BattleAngle => Art switch
        {
            "Teacher" or "Accountant" or "Coder" or "Lawyer" or "Librarian" => 0,
            "Coach" or "Chess" or "Mechanic" or "Nurse" or "Hiker" => 1,
            "Fan" or "Drummer" or "Director" or "Opera" or "Grandpa" => 2,
            _ => 3
        };

        private static readonly Dictionary<AudienceTopic, string[]> Setups = new()
        {
            [AudienceTopic.Assist] = new[] { "收尾这笔记给{0}，前面打{1}的{4}也得记上。", "{4}先压血，{0}接上。两个人盯准了同一个{1}。", "我还在给{4}鼓掌，{0}已经把{1}拿下了！", "{4}打完我还替{1}松了口气。早了，{0}补上来了！" },
            [AudienceTopic.WetFreeze] = new[] { "我看清了，潮湿和寒冷一碰，{1}头上就换成了冰冻。", "水和冷气都到位了。看，{1}冻住了！", "刚才水光还在晃，转眼{1}就冻在那儿了！", "原来水也能铺垫！再一冷，{1}直接冻住了。" },
            [AudienceTopic.ChillFreeze] = new[] { "{1}的寒冷叠到第三层，图标换成冰冻了。", "前两层都铺好了，{0}这一手把{1}冻住了。", "第三层到了！快看{1}，真冻住了！", "我数着呢，一、二、三！{1}这回动不了了。" },
            [AudienceTopic.Shatter] = new[] { "{1}身上的冰碎了。这次破冰，实打实掉了{2}点。", "等的就是这一下冰。{0}打碎它，带走{2}点血。", "看{1}！冰碎的时候血条也跳了，{2}点！", "我还盯着冰呢，{0}一下把它敲碎了！" },
            [AudienceTopic.WetShock] = new[] { "{1}带着潮湿挨了雷，这下能吃到雷伤加成。", "{0}这道雷赶得巧，{1}身上的水还在。", "看见没？{1}身上水光都还在，雷已经落下来了！", "湿着挨雷！我刚还在想{1}身上那滴水有什么用。" },
            [AudienceTopic.Steam] = new[] { "{1}的潮湿换成蒸发了。它下次攻击，伤害要减半。", "这把火点得巧。{1}挂上蒸发，等它还手就知道了。", "{1}身上冒汽了！刚才明明还是水滴呢。", "我还以为身上有水不怕烧。挨了火，{1}连下次出手都要吃亏。" },
            [AudienceTopic.PoisonStack] = new[] { "我数的是层数，{1}身上的毒已经有{2}层了。", "先别移开目光，{1}身上攒了{2}层毒。", "瞧那枚毒标，{2}层！我等着看{1}回合末那一下。", "谁还在往上加？{1}的毒都叠到{2}层了！" },
            [AudienceTopic.ExposedHit] = new[] { "刚少了一层破绽。{0}这一下，{1}实掉{2}点。", "{1}刚露了破绽，{0}就打在那个空当里了。", "我正想喊“有破绽”，{0}已经打中了！", "刚挂上的破绽去哪了？哦，给{0}这一下用上了！" },
            [AudienceTopic.PoisonTick] = new[] { "这{2}点是{1}身上的中毒结算，单记一笔。", "攒的毒发作了，{1}这一回就掉了{2}点血。", "台上没人挥手，{1}的血就掉了{2}点。毒发了！", "原来还没打完！{1}最后又被毒扣了{2}点。" }
        };

        private static readonly Dictionary<AudienceTopic, string[]> Replies = new()
        {
            [AudienceTopic.Burst] = new[] { "对，我也只看到一个大数。", "我本来盯着下一位出手的人，这一下又把我看回来了。", "就为这一击，我这声好没白喊！", "我看的是血条，数字还没飘走，它已经短下去了！" },
            [AudienceTopic.Flurry] = new[] { "对，把小数也算上，这串才算齐。", "只盯第一段，真会低估这一手。", "我拍完第一下手，后面好几下都跟丢了！", "难怪我跟你报的数不一样，我只看到头一个！" },
            [AudienceTopic.Assist] = new[] { "我把两个名字都写上。", "这就叫给队友留个收尾的机会。", "那这声好得分他们两个人！", "我刚才光顾着看最后一下了，前面那位也该夸。" },
            [AudienceTopic.WetFreeze] = new[] { "对，这回没等寒冷慢慢叠满。", "我倒想看看谁来打这块冰。", "这下全看见了，刚才那滴水真有用。", "怪不得你刚才一直指着那个水滴！" },
            [AudienceTopic.ChillFreeze] = new[] { "对，刚才那几层寒冷也要算进去。", "现在有人接一击，就能打破这块冰。", "这下我等着听冰裂的那一声了。", "前两层我光看它打寒战，原来是在攒这一手！" },
            [AudienceTopic.Shatter] = new[] { "对，刚才那层冰已经没了。", "这一下把之前铺的冰用上了。", "我刚才连冰裂的那一下都跟着缩了缩脖子。", "这回我认得了，下次先看谁身上有冰！" },
            [AudienceTopic.WetShock] = new[] { "两个效果落在同一个目标上了。", "刚才铺水的那位也有功劳。", "原来前面的水光，是给这一下雷留的！", "我刚才光看雷，没留意它早就湿了！" },
            [AudienceTopic.Steam] = new[] { "记住了，蒸发影响的是它下一次攻击。", "削它下一手，这团蒸汽比看着管用。", "火光一过，我才看见那个蒸发标记。", "哦！我光当那一下是烧血了。" },
            [AudienceTopic.PoisonStack] = new[] { "层数和已经掉了多少血，得分开看。", "先把层数垒起来，回合末才见效。", "我现在就盯着那个毒标了。", "行，我忍住不眨眼，等它发作！" },
            [AudienceTopic.ExposedHit] = new[] { "我刚才记的也是命中时少了一层。", "留个破绽给下一击，值。", "我光看到了收招，你倒看清它是怎么起的。", "懂了，得真打中才能占着这个便宜！" },
            [AudienceTopic.PoisonTick] = new[] { "嗯，这是已经扣掉的血。", "所以前头每叠一次毒，我都在数。", "没见人抬手，倒听见咱这排一齐叫好。", "难怪你一直叫我等到回合末！" }
        };

        internal string HighlightLine(AudienceHighlight play, bool reply)
        {
            if (reply) return Replies[play.Topic][BattleAngle];
            var line = play.Topic switch
            {
                AudienceTopic.Burst => BigPlays[Art].Burst,
                AudienceTopic.Flurry => BigPlays[Art].Flurry,
                _ => Setups[play.Topic][BattleAngle]
            };
            return string.Format(line, play.Actor, play.Target, play.Amount, play.Hits, play.Partner);
        }
    }
}
