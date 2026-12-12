using System.Collections.Generic;
using System.Linq;
using RaidPartyManager.Domain;
using RaidPartyManager.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    public sealed partial class TalentMarket
    {
        private Button trainerButton;

        private void AddTrainerEntry(VisualElement stagePanel, VisualElement overlay)
        {
            trainerButton = PrototypeStyle.Button("", "market-super-trainer", () => OpenTrainer(overlay));
            trainerButton.tooltip = "终极训练装置";
            trainerButton.style.backgroundColor = Color.clear;
            PrototypeStyle.Outline(trainerButton, Color.clear, 0);
            trainerButton.style.justifyContent = Justify.FlexEnd;
            var label = PrototypeStyle.Text("终极训练装置", 14, PrototypeStyle.Accent);
            label.pickingMode = PickingMode.Ignore;
            label.AddToClassList("rpm-caption");
            label.AddToClassList("toy-inset");
            label.AddToClassList("company-chip");
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            trainerButton.Add(label);
            stagePanel.Insert(0, trainerButton);
            stage.PlaceTrainer(trainerButton);
        }

        private void OpenTrainer(VisualElement overlay)
        {
            HideProfile();
            VisualElement sheet = null;
            sheet = ContractPanel.Sheet("终极训练装置", out var paper, () => sheet.RemoveFromHierarchy());
            sheet.name = "super-training-panel";
            overlay.Add(sheet);
            var body = new VisualElement();
            paper.Add(body);
            ChoosePair();

            void TrainingNote(string text, int size)
            {
                var note = ContractPanel.Text(text, size);
                note.AddToClassList("toy-paper");
                note.AddToClassList("company-slip");
                body.Add(note);
            }

            void ChoosePair()
            {
                body.Clear();
                TrainingNote("将两名相同的终阶队员合为一名超级队员。每次训练花费50金币。", 16);
                var members = run.Party.Members.ToArray();
                int pairs = 0;
                for (int i = 0; i < members.Length; i++)
                    for (int j = i + 1; j < members.Length; j++)
                    {
                        var first = members[i];
                        var second = members[j];
                        if (!PartyRun.TrainingPair(first, second)) continue;
                        string caption = $"{first.Character.Name}　队员 {i + 1} ＋ 队员 {j + 1}";
                        body.Add(PrototypeStyle.Button(caption, "training-pair-" + pairs++,
                            () => Preview(first, second)));
                    }
                foreach (var member in members.Where(run.Party.CanTrainWithSeal))
                    body.Add(PrototypeStyle.Button(member.Character.Name + "　消耗双生契印", "training-seal-" + pairs++,
                        () => Preview(member, member)));
                if (pairs == 0) body.Add(ContractPanel.Text("目前没有可一起训练的队员。可招募相同的终阶角色，也可先在营地升阶。", 14));
            }

            void Preview(MemberView first, MemberView second)
            {
                body.Clear();
                var product = SuperTraining.Form(first.Character, first.Character.BaseStats);
                var token = SuperAura.Preview(first.Character.Id);
                if (token != null) body.Add(token);
                TrainingNote($"{product.Name}　Ⅲ阶　装备栏 4　技能栏 2　基础能量 {product.BaseEnergyCapacity}", 18);
                body.Add(ContractPanel.Text($"{first.TraitDescription}　＋　{second.TraitDescription}", 14));
                body.Add(ContractPanel.Text(product.TraitText, 14));
                body.Add(ContractPanel.Text(first.Id == second.Id ? "消耗双生契印，按自身面板的两份素材升阶。" : "两人的永久面板相加，员工属性逐项取较高值。第二名队员的装备将回到背包。", 14));
                var books = PartyRun.TrainingSkills(first.LearnedSkills, second.LearnedSkills);
                var keep = new HashSet<string>();
                Button confirm = null;
                if (books.Length > 2) body.Add(ContractPanel.Text("选择要继承的两个技能", 16));
                foreach (var book in books)
                {
                    if (books.Length <= 2)
                    {
                        keep.Add(book.Id);
                        body.Add(ContractPanel.Text("继承　" + book.Name, 14));
                        continue;
                    }
                    var toggle = new Toggle(book.Name) { name = "keep-" + book.Id, tooltip = book.Description };
                    toggle.AddToClassList("toy-paper");
                    toggle.AddToClassList("company-chip");
                    toggle.RegisterValueChangedCallback(evt =>
                    {
                        if (evt.newValue && keep.Count == 2) { toggle.SetValueWithoutNotify(false); return; }
                        if (evt.newValue) keep.Add(book.Id); else keep.Remove(book.Id);
                        Refresh();
                    });
                    body.Add(toggle);
                }
                confirm = PrototypeStyle.Button("确认训练 · 50金币", "confirm-super-training", () =>
                {
                    if (!run.Party.TrySuperTrain(first.Id, second.Id, books.Where(b => keep.Contains(b.Id)).Select(b => b.Id).ToArray()))
                    { ChoosePair(); return; }
                    GameAudio.Play(SoundCue.CompanionJoin);
                    topBar.Refresh();
                    ChoosePair();
                    body.Insert(0, ContractPanel.Text($"{product.Name}已加入讨伐队。", 18));
                }, true);
                body.Add(confirm);
                body.Add(PrototypeStyle.Button("重新选择队员", "reselect-training-pair", ChoosePair));
                Refresh();
                void Refresh() => confirm?.SetEnabled(run.Party.Gold >= SuperTraining.Fee && keep.Count == System.Math.Min(2, books.Length));
            }
        }
    }
}
