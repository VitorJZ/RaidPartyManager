using System;
using System.Linq;
using RaidPartyManager.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    internal sealed class MarketDialogue : VisualElement
    {
        private readonly AdventureRun run;
        private readonly Action changed, close;
        private readonly SceneImage portrait;
        private readonly Texture2D atlas;
        private readonly Label line, account;
        private readonly ScrollView choices;

        internal MarketDialogue(AdventureRun run, Action changed, Action close)
        {
            this.run = run;
            this.changed = changed;
            this.close = close;
            name = "market-dialogue";
            PrototypeStyle.Fill(this);
            styleSheets.Add(Resources.Load<StyleSheet>("MarketDialogue"));
            atlas = Resources.Load<Texture2D>("StoryEvents/Cast/BrokerPortraits");
            portrait = new SceneImage(SceneRole.Counter) { name = "broker-portrait", image = atlas, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            Add(portrait);
            portrait.schedule.Execute(Pose).Every(40);
            var options = new VisualElement { name = "broker-options" };
            options.AddToClassList("toy-panel");
            account = PrototypeStyle.Text("", 14, PrototypeStyle.Accent);
            account.AddToClassList("toy-inset");
            account.AddToClassList("company-chip");
            options.Add(account);
            choices = new ScrollView();
            options.Add(choices);
            Add(options);
            var speech = new VisualElement { name = "broker-speech" };
            speech.AddToClassList("toy-panel");
            var speaker = PrototypeStyle.Text("说书人", 21, PrototypeStyle.Accent);
            speaker.AddToClassList("company-heading");
            speech.Add(speaker);
            line = PrototypeStyle.Text("", 18, new Color32(255, 241, 220, 255));
            line.name = "broker-line";
            speech.Add(line);
            Add(speech);
            Pick("咳咳，从现在起请叫我董事长……胡子粘正了吗？来，让我看看你想给谁找个新东家。");
            if (run.Current.BrokerMember is string id && run.Party.CanSellMember(id)) Quote(id, true);
        }

        private void Pose()
        {
            int mood = Mathf.Clamp(run.Current.BrokerRefusals, 0, 3);
            int frame = AnimationCels.Loop(Time.unscaledTimeAsDouble, 1.2);
            portrait.SetCel(atlas, mood * AnimationCels.Count + frame, 8, 8);
        }

        private void Speak(string words)
        {
            Pose();
            line.text = words;
            account.text = $"队伍资金　{run.Party.Gold} 金币";
            choices.Clear();
        }

        private void Option(string words, string id, Action action, bool primary = false)
        {
            var button = PrototypeStyle.Button(words, id, action, primary);
            button.AddToClassList("broker-choice");
            choices.Add(button);
        }

        private void Pick(string words)
        {
            Speak(words);
            var crew = run.Party.Members.Where(m => run.Party.CanSellMember(m.Id)).ToArray();
            if (crew.Length == 0) line.text = "给队里留个能带队的人吧。等外出的伙伴回来，咱们再翻这本账。";
            foreach (var m in crew)
                Option($"谈谈{m.Character.Name}的转会", "broker-member-" + m.Id, () => Quote(m.Id));
            Option("今天先聊到这儿。", "broker-leave", close);
        }

        private void Quote(string id, bool resumed = false)
        {
            if (!run.DiscussSale(id)) { Pick("这位今天来不了，我们换个人谈？"); return; }
            var member = run.Party.Members.Single(m => m.Id == id);
            int counter = run.Current.BrokerCounter;
            var words = resumed ? "刚才那页账我可还夹着书签呢。" : "我推一推眼镜，显得专业一点。";
            Bargain(id, $"{words}{member.Character.Name}，我愿意出 {counter} 金币。你怎么说？", counter);
        }

        private void Bargain(string id, string words, int suggested)
        {
            Speak(words);
            var member = run.Party.Members.Single(m => m.Id == id);
            long exitCost = run.Party.TransferExitCostFor(id);
            var field = new IntegerField { name = "broker-asking", value = suggested, isDelayed = false };
            field.AddToClassList("toy-paper");
            choices.Add(PrototypeStyle.Text("我的报价（金币）", 14, PrototypeStyle.Ink));
            choices.Add(field);
            int counter = run.Current.BrokerCounter;
            var presets = PrototypeStyle.Row();
            void Suggest(string label, int percent, int minimum)
            {
                int ask = (int)Math.Min(int.MaxValue, counter + Math.Max(minimum, (long)counter * percent / 100));
                var button = PrototypeStyle.Button($"{label} {ask}", "broker-raise-" + percent, () => field.value = ask);
                button.style.flexGrow = 1;
                presets.Add(button);
            }
            Suggest("试探", 15, 4);
            Suggest("大胆开价", 45, 12);
            choices.Add(presets);
            var net = PrototypeStyle.Text("", 14, PrototypeStyle.Muted);
            choices.Add(net);
            void Preview(int price) => net.text = run.Party.ContractsEnabled
                ? $"违约金 {member.Contract.CurrentReleaseFee}　·　待付工资 {member.Contract.Outstanding}　·　成交净收入 {price - exitCost} 金币"
                : $"成交收入 {price} 金币";
            field.RegisterValueChangedCallback(e => Preview(e.newValue));
            Preview(field.value);
            Option("按我的报价成交", "broker-offer", () => Submit(id, field.value), true);
            Option($"接受她的 {counter} 金币", "broker-accept", () => Submit(id, counter));
            Option("换一位队员谈。", "broker-back", () => Pick("名单给我，我重新翻一页。"));
            Option("暂时离席", "broker-leave", close);
        }

        private void Submit(string id, int asking)
        {
            var member = run.Party.Members.FirstOrDefault(m => m.Id == id);
            if (member == null) { Pick("这位的手续已经办好了。"); return; }
            long net = asking - run.Party.TransferExitCostFor(id);
            int previous = run.Current.BrokerCounter;
            bool conceded = run.Current.BrokerLastAsk > asking;
            switch (run.OfferSale(id, asking))
            {
                case MarketReply.Sold:
                    GameAudio.Play(SoundCue.RewardGold);
                    changed();
                    string terms = run.Party.ContractsEnabled ? $"，结清合同后是 {net} 金币" : "";
                    Speak($"成交！{member.Character.Name}的转会费是 {asking} 金币{terms}。你看，我盖章盖得还挺像那么回事吧？");
                    Option("再谈一名队员。", "broker-more", () => Pick("还有谁想找新东家？"));
                    Option(run.Party.ContractsEnabled ? "收好合同，离席。" : "收好金币，离席。", "broker-leave", close);
                    break;
                case MarketReply.Counteroffer:
                    int counter = run.Current.BrokerCounter;
                    string reply = conceded ? "你肯让一步，我也松松钱袋。" :
                        asking - (long)previous > 3L * (counter - previous) ? "好大的胃口！我的帽子可印不出金币。" :
                        "这队员我确实想招。你听，钱袋又响了一声。";
                    string lastCall = run.Current.BrokerRefusals == AdventureRun.BrokerPatience - 1 ? "这回谈不拢，我可要收账本了。" : "你怎么说？";
                    Bargain(id, $"{reply}我添 {counter - previous} 金币，出到 {counter}。{lastCall}", counter);
                    break;
                case MarketReply.Closed:
                    Speak("……哼，今天的董事会到此结束！再讲下去，我的胡子就要掉下来啦。下座城镇见。");
                    Option("目送她合上账本", "broker-leave", close);
                    break;
                default:
                    string error = run.Party.ContractsEnabled
                        ? "这张单子没法入账。报价至少要一枚金币，违约金也得付得起。"
                        : "这张单子没法入账。报价至少要一枚金币。";
                    Bargain(id, error, Math.Max(1, run.Current.BrokerCounter));
                    break;
            }
        }
    }
}
