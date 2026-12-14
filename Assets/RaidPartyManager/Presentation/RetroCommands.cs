using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using RaidPartyManager.Domain;
using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    [Serializable]
    internal sealed class DeskMember
    {
        public int position, hp, maxHp, energy, capacity;
        public string name;
        public string[] equipment, skills;
    }

    [Serializable]
    internal sealed class DeskControl
    {
        [NonSerialized] internal string element;
        [NonSerialized] internal bool preview;
        [NonSerialized] internal int seat;
        [NonSerialized] internal CharacterDefinition starter;
        [NonSerialized] internal CharacterDefinition applicant;
        [NonSerialized] internal PlayerTrait applicantTrait;
        [NonSerialized] internal EquipmentDefinition loot;
        [NonSerialized] internal int draftOrder;
        [NonSerialized] internal RetroOpening opening;
        [NonSerialized] internal string huntId;
        [NonSerialized] internal Run.RouteStop? stop;
        [NonSerialized] internal Run.AdventureEventKind? story;
        public int id;
        public string kind, label, value, detail, section, tone, badge;
        public DeskRating[] ratings;
        public string[] choices;
        public bool disabled, toolbar, selected;
    }

    [Serializable]
    internal sealed class DeskRating
    {
        public string label, bonus;
        public int value;
    }

    [Serializable]
    internal sealed class DeskState
    {
        public string page, title, location;
        [NonSerialized] internal string deadline;
        [NonSerialized] internal CharacterDefinition[] starters;
        [NonSerialized] internal BattleRating? mvp;
        public bool battleStatus;
        public string[] top;
        public List<DeskControl> controls = new();
        public List<DeskMember> members = new();
    }

    // The retro screen uses the live scene controls and the topmost open dialog.
    // Stable IDs belong to the actual view instances. Commands from a dismissed page cannot hit their replacements.
    internal sealed class RetroCommands
    {
        // One local recruiter list per visit. IDs belong to the live market view,
        // so returning to the town and opening a new market starts at its entrance.
        private int recruitmentList, closeRecruitmentId;
        sealed class TouchAction
        {
            public int Id;
            public Func<string> Label;
            public Action<string> Press;
            public Func<bool> Available;
            public string Kind;
            public Func<bool> Selected, Enabled;
        }
        sealed class Binding
        {
            public readonly List<TouchAction> Extra = new();
            public int Id;
            public Func<bool> Visible;
            public string Detail, RetroDetail, Tone, Caption, Badge;
            public EquipmentDefinition Loot;
            public CharacterDefinition Applicant;
            public PlayerTrait ApplicantTrait;
            public int Seat;
        }
        static int nextId;
        static readonly ConditionalWeakTable<VisualElement, Binding> bindings = new();
        static Binding For(VisualElement e) => bindings.GetValue(e, _ => new Binding { Id = ++nextId });
        internal static void Action(VisualElement e, Func<string> label, Action press, Func<bool> available = null,
                                    string kind = "button", Func<bool> selected = null, Func<bool> enabled = null)
        {
            For(e).Extra.Add(new TouchAction
            {
                Id = ++nextId, Label = label, Press = _ => press(), Available = available,
                Kind = kind, Selected = selected, Enabled = enabled
            });
        }
        internal static void Drag(VisualElement e, Func<string> label, Action<string> drop)
        {
            For(e).Extra.Add(new TouchAction { Id = ++nextId, Label = label, Press = drop, Kind = "move" });
        }
        internal static void ShowWhen(VisualElement view, Func<bool> visible) => For(view).Visible = visible;
        internal static void DescribeInRetro(VisualElement view, string text) => For(view).RetroDetail = text;
        internal static void InspectItem(VisualElement view, EquipmentDefinition item) => For(view).Loot = item;
        internal static void InspectApplicant(VisualElement view, CharacterDefinition hero, PlayerTrait trait)
        {
            var binding = For(view);
            binding.Applicant = hero;
            binding.ApplicantTrait = trait;
        }

        internal static void DescribeLoot(VisualElement view, EquipmentDefinition offer)
        {
            var binding = For(view);
            binding.Loot = offer;
            binding.RetroDetail = EquipmentTooltip.RetroDescription(offer);
        }

        internal static void Describe(VisualElement view, string detail = null, string tone = null, string caption = null, string badge = null, int seat = 0)
        {
            var binding = For(view);
            binding.Detail = detail;
            binding.Tone = tone;
            binding.Caption = caption;
            binding.Badge = badge;
            binding.Seat = seat;
        }

        readonly Dictionary<int, (string label, Action<string> run)> actions = new();
        static readonly Dictionary<string, string> Pages = new()
        {
            ["run-settings"] = "设置",
            ["character-codex"] = "图鉴",
            ["party-editor"] = "队伍编辑",
            ["loadout-popup"] = "装备与技能",
            ["expense-ledger"] = "金币账单",
            ["tavern-room"] = "酒馆",
            ["tavern-transition"] = "酒馆",
            ["tavern-blackjack-table"] = "21 点",
            ["tavern-holdem-table"] = "德州扑克",
            ["town-quest-board"] = "旧委托",
            ["camp-choice"] = "营地",
            ["shop-sale-window"] = "出售物品",
            ["shop-fusion-panel"] = "合成器",
            ["new-route-confirmation"] = "开始新讨伐",
            ["crew-contract"] = "队员合同",
            ["payroll-panel"] = "薪资",
            ["party-replacement"] = "选择队员",
            ["shop-recruit-replacement"] = "选择队员",
            ["market-dialogue"] = "与说书人交易",
            ["super-training-panel"] = "终极训练装置",
            ["market-recruit-confirmation"] = "招募队员",
            ["victory-rewards"] = "战斗胜利",
            ["defeat-ratings"] = "战斗结算",
            ["starter-draft"] = "选择初始队员",
            ["opening-kits"] = "首战行装"
        };
        static readonly HashSet<string> StageOnly =
            new() { "battlefield", "battle-teller", "battle-number-layer", "battle-meteor-layer", "audience-speech",
                    "menu-march", "run-backpack-items", "run-settings-closing", "selected-sign-flight", "tavern-heading", "tavern-table-heading" };
        static readonly Regex Rich = new("</?(?:color|b|i|size|br)(?:=[^>]*)?>", RegexOptions.IgnoreCase);
        static string Clean(string s) => string.IsNullOrWhiteSpace(s) ? "" : Rich.Replace(s.Trim(), "");
        static bool Shown(VisualElement e) => e.style.display != DisplayStyle.None && e.resolvedStyle.display != DisplayStyle.None
                                              && e.style.visibility.value != Visibility.Hidden;
        static bool IsPage(VisualElement e) => e is CharacterEquipmentPopup
                                               || e.ClassListContains("retro-page") || Pages.ContainsKey(e.name ?? "");
        static VisualElement FrontPage(VisualElement e)
        {
            if (!Shown(e) || !e.enabledInHierarchy || StageOnly.Contains(e.name ?? ""))
                return null;
            for (int i = e.hierarchy.childCount - 1; i >= 0; i--)
                if (FrontPage(e.hierarchy[i]) is {} page)
                    return page;
            return IsPage(e) ? e : null;
        }

        internal DeskState Read(VisualElement root, BattlePrototype battle, string currentScene)
        {
            actions.Clear();
            var state = new DeskState
            {
                page = "stage",
                title = SceneTitle(currentScene)
            };
            if (root == null)
                return state;
            var bar = root.Q<RunTopBar>();
            state.battleStatus = battle != null && battle.isActiveAndEnabled && battle.DeskBattleStatus;
            var party = bar?.Company;
            var run = party != null && AdventureFlow.Active?.Party == party ? AdventureFlow.Active : null;
            state.location = run == null ? "" : $"{run.RegionName} · 第 {run.Floor} 层";
            if (party != null)
            {
                string TopLabel(string name)
                {
                    var label = bar.Q<Label>(name);
                    return label != null && Shown(label) ? label.text : null;
                }
                var deadline = TopLabel("run-payroll-deadline");
                state.deadline = deadline?.Replace(" ", "");
                state.top = new[] { TopLabel("run-day") ?? $"第 {party.Day} 天", bar.DisplayedGold,
                                    TopLabel("run-commission-progress"), TopLabel("battle-phase") }
                                .Where(s => !string.IsNullOrWhiteSpace(s))
                                .ToArray();
                var inventory = party.Inventory.ToDictionary(i => i.Id, i => i.Definition);
                var members = party.Members;
                for (int position = 1; position <= Rules.Positions; position++)
                {
                    var m = members.FirstOrDefault(entry => entry.Position == position);
                    var row = new DeskMember { position = position };
                    state.members.Add(row);
                    if (m == null)
                        continue;
                    var ids = battle?.DeskEquipment(m.Id) ?? m.EquipmentIds;
                    var equipment = ids.Select(id => id != null ? inventory.GetValueOrDefault(id) : null).ToArray();
                    var energy = battle?.DeskEnergy(m.Id) ??
                                 BattleEnergy.Full(equipment.Where(i => i != null), m.BonusEnergy, m.Character);
                    row.name = m.Character.Name;
                    row.hp = battle?.DeskHealth(m.Id) ?? m.Health;
                    row.maxHp = battle?.DeskMaxHealth(m.Id) ?? m.EffectiveStats.Health;
                    row.energy = energy.Remaining;
                    row.capacity = energy.Capacity;
                    row.equipment = equipment.Select(i => i?.Name ?? "空槽").ToArray();
                    row.skills = m.LearnedSkills.Take(m.SkillSlotCount).Where(s => s != null).Select(s => s.Name).ToArray();
                }
            }
            bool stageBusy = DockPlayhouse.Moving;
            var scope = FrontPage(root) ?? root;
            if (scope != root)
            {
                state.page = scope.name ?? "page";
                if (state.page == "opening-kits") state.starters = scope.userData as CharacterDefinition[];
                state.title = state.page == "shop-fusion-panel" && scope.Q<Label>("shop-fusion-title") is {} fusion ? fusion.text :
                    state.page == "market-dialogue" ? "队员转会" :
                    Pages.GetValueOrDefault(state.page) ?? scope.Q<Label>()?.text ?? "队伍详情";
            }
            var townExit = root.Q("town-return-sign");
            // The facility exit belongs to the stage. It must not become an extra
            // row in nested formation, equipment or other local modal screens.
            if (state.page is ("stage" or "tavern-room") &&
                townExit != null && bindings.TryGetValue(townExit, out var exit)
                && exit.Extra.FirstOrDefault() is {} leave)
            {
                var action = Add(leave.Id, leave.Kind, leave.Label(), leave.Press, stageBusy);
                Decorate(action, townExit, "");
            }
            Walk(scope, "");
            if (bar != null && state.page is ("tavern-room" or "tavern-blackjack-table" or "tavern-holdem-table"))
                Walk(bar, "");
            ArrangeTrades(state, root, currentScene);
            return state;

            void Walk(VisualElement e, string section)
            {
                // Each controller recipe already carries its effect and materials. Keep the receipt after crafting.
                if (e.name == "shop-fusion-preview" && e.ClassListContains("fusion-selection-preview")) return;
                // Reuse the settled score, including the game's tie-break and restored rewards.
                if (e is BattleScoreboard scoreboard)
                {
                    state.mvp = scoreboard.PartyMvp;
                    return;
                }
                if (e is FloorRatingChart ||
                    e.name is "settlement-recovery" or "settlement-defeat-recap" ||
                    e.name?.StartsWith("settlement-heading-", StringComparison.Ordinal) == true)
                    return;
                // The retro header already announces victory. Show the pick limit with its own item group.
                if (state.page == "victory-rewards" &&
                    e.name is "settlement-banner" or "settlement-subtitle" or "claim-hint" or
                        "loot-choice-count" or "regular-loot-choice-count")
                    return;
                // Once the trial is won, keep the evolution prompt and any gardener news.
                if (state.page == "stage" &&
                    run?.Current is { NeedsEvolution: true, Battle: { Settled: true } trial } &&
                    (e.name == "event-description" || e.name == "event-battle-recap" &&
                        !trial.BloomWaitingForRoom && trial.BloomWearer == null))
                    return;
                bool pagedChoice = e.ClassListContains("retro-event-choice");
                if ((!Shown(e) && !pagedChoice) || StageOnly.Contains(e.name ?? "") || e.name == "retro-screen" ||
                    e.name == "shop-recruit-price" ||
                    e.name is "earlier-event-options" or "later-event-options" or "town-return-sign" or
                        "shop-item-price" or "shop-counter-hint" or "market-candidate-profile" ||
                    e.name?.StartsWith("town-price-") == true || e is Scroller || e is RepeatButton)
                    return;
                bool formation = state.page == "party-editor";
                bool loadout = state.page == "loadout-popup";
                if (formation && e.name is "character-health" or "character-name" or "position-tag" or
                    "party-roster-hint" or "party-active-heading" or "party-reserve-heading" or "party-editor-header-title")
                    return;
                if (formation && (e.name?.StartsWith("edit-position-") == true || e.name?.StartsWith("reserve-position-") == true))
                    section = e.name;
                if (loadout)
                    section = e.name switch
                    {
                        "loadout-member-bookmarks" => "member-tabs",
                        "character-details-tabs" => "detail-tabs",
                        "character-profile" => "profile",
                        "character-equipment" => "equipped",
                        "details-skill-slots" => "learned",
                        "character-backpack" => "pack",
                        "backpack-grid" => "pack-items",
                        "backpack-bookmarks" => "pack-tabs",
                        "employee-dossier" => "dossier",
                        "employee-performance" => "dossier-performance",
                        "employee-thoughts" => "dossier-thoughts",
                        "employee-goals" => "dossier-goals",
                        _ => section
                    };
                if (loadout && e.name == "details-portrait") return;
                if (loadout && e is EmployeeAttributeChart chart)
                {
                    state.controls.Add(new DeskControl
                    {
                        kind = "ratings", section = section, label = "员工属性",
                        ratings = chart.Ratings.Select(axis =>
                            new DeskRating { label = axis.Title, bonus = axis.Bonus, value = axis.Value }).ToArray()
                    });
                    return;
                }
                if (loadout && e.name is "employee-metric" or "employee-goal")
                {
                    var values = e.Query<Label>().ToList();
                    state.controls.Add(new DeskControl
                    {
                        kind = e.name == "employee-metric" ? "metric" : "goal",
                        section = section, label = Clean(values[0].text), value = Clean(values[1].text),
                        detail = Clean(e.tooltip)
                    });
                    return;
                }

                bool disabled = !e.enabledInHierarchy || (stageBusy &&
                    (e.GetFirstAncestorOfType<DockRouteSigns>() != null ||
                     e.name?.StartsWith("town-service-") == true || e.name?.StartsWith("tavern-seat-") == true ||
                     e.name is "return-event-select" or "finish-event"
                     or "close-event" or "dismiss-paper" or "battle-continue"));
                if (!(formation && e.name == "editor-bench") && bindings.TryGetValue(e, out var binding))
                    foreach (var extra in binding.Extra)
                        if (extra.Available?.Invoke() != false)
                        {
                            var control = Add(extra.Id, extra.Kind, extra.Label(), extra.Press,
                                disabled || extra.Enabled?.Invoke() == false);
                            Decorate(control, e, section);
                            control.selected = extra.Selected?.Invoke() == true;
                        }
                if (e is Button b)
                {
                    if (bindings.TryGetValue(b, out var imageBinding) && imageBinding.Visible?.Invoke() == false)
                        return;
                    string nested = string.Join(" · ", b.Query<Label>()
                                                           .ToList()
                                                           .Where(l => Shown(l) && !l.ClassListContains("draft-stamp"))
                                                           .Select(l => Clean(l.text))
                                                           .Where(s => s.Length > 0)
                                                           .Distinct());
                    string label = Clean(b.text);
                    if (b.name == "market-broker") label = "队员转会";
                    if (b.name == "broker-accept") label = label.Replace("接受她的", "接受报价");
                    if (b.name == "open-settings")
                        label = "设置";
                    if (b.name?.Contains("editor") == true && b.GetFirstAncestorOfType<RunTopBar>() != null &&
                        b.name != "open-enemy-editor")
                        label = "队伍编辑";
                    if (string.IsNullOrEmpty(label))
                        label = nested.Length > 0 ? nested : Clean(b.tooltip);
                    if (imageBinding?.Caption != null)
                        label = imageBinding.Caption;
                    if (string.IsNullOrEmpty(label))
                        label = e.name;
                    if (string.IsNullOrEmpty(label) || b.name?.StartsWith("unity-") == true)
                        return;
                    string detail = nested != label && nested.Length > 0 ? nested : Clean(b.tooltip);
                    string kind = b.name is "close-settings" or "close-codex" ? "page-close" : "button";
                    if (formation && section.Length > 0 && b.name?.StartsWith("edit-member-") == true)
                        kind = "portrait";
                    if (b.name?.StartsWith("town-recruit-") == true)
                        kind = "candidate";
                    if (b.name == "dismiss-paper" && state.page == "town-quest-board")
                    {
                        kind = "town-return";
                        label = "返回酒馆";
                        detail = null;
                    }
                    var control = Add(For(e).Id, kind, label,
                        _ => Submit(b), disabled, detail: detail == label ? null : detail);
                    Decorate(control, b, section);
                    if (b.GetFirstAncestorOfType<DockRouteSigns>() != null)
                    {
                        control.detail = null;
                        var route = AdventureFlow.Active;
                        if (b.userData is Run.RouteStop stop && stop.Kind.HasValue)
                        {
                            control.label = stop.Kind == Run.NodeKind.Boss ? "首领战" : AdventureFlow.NodeName(stop.Kind.Value);
                            control.stop = stop;
                            control.story = route?.StoryAt(stop);
                            if (control.story.HasValue) control.label = AdventureFlow.EventName(control.story.Value);
                            if (route?.InBloodMoon == true && stop.Kind == Run.NodeKind.Boss &&
                                stop.Number is >= 1 and <= Run.DockRoute.Stages)
                                control.huntId = BloodMoonHunt.BossAt(stop.Number);
                        }
                        else if (b.name == "route-next-floor")
                        {
                            control.label = "前往下一层";
                            if (route?.InCapital == true) control.huntId = BloodMoonHunt.Wolf;
                        }
                        if (control.huntId != null)
                        {
                            var guide = HuntTactics.For(control.huntId);
                            control.label = b.name == "route-next-floor" ? "血月猎场" : guide.Name;
                            control.detail = guide.Name + " · " + guide.Title + "\n" + guide.Omen;
                        }
                        // Keep the stale-command check tied to the sign the
                        // player can actually see, including named encounters.
                        if (control.label != label && actions.TryGetValue(control.id, out var action))
                            actions[control.id] = (control.label, action.run);
                    }
                    if (scope is StarterDraftView draft && b.userData is CharacterDefinition starter)
                    {
                        control.starter = starter;
                        control.draftOrder = draft.Order(starter);
                    }
                    if (b.userData is RetroOpening kit) control.opening = kit;
                    control.toolbar = b.GetFirstAncestorOfType<RunTopBar>() != null;
                    control.selected = b.ClassListContains("loadout-member-selected") || b.ClassListContains("retro-selected-tab") || b.ClassListContains("starter-candidate-selected");
                    if (b.ClassListContains("fusion-selected")) control.selected = true;

                    return;
                }
                switch (e)
                {
                case DropdownField d:
                    var picker = Add(For(e).Id, "select", FieldName(d.label, e),
                        v =>
                        {
                            if (d.choices.Contains(v))
                                d.value = v;
                        },
                        disabled, d.value, choices: d.choices.ToArray());
                    picker.detail = d.formatSelectedValueCallback?.Invoke(d.value);
                    return;
                case Toggle t:
                    Add(For(e).Id, "toggle", FieldName(string.IsNullOrEmpty(t.label) ? t.text : t.label, e),
                        v => t.value = v == "1", disabled, t.value ? "1" : "0");
                    return;
                case SliderInt s when !string.IsNullOrEmpty(s.name):
                    Add(For(e).Id, "range", FieldName(s.label, e),
                        v =>
                        {
                            if (int.TryParse(v, out int n))
                                s.value = Mathf.Clamp(n, s.lowValue, s.highValue);
                        },
                        disabled, s.value.ToString());
                    return;
                case IntegerField f:
                    Add(For(e).Id, "number", FieldName(f.label, e),
                        v =>
                        {
                            if (int.TryParse(v, out int n))
                                f.value = n;
                        },
                        disabled, f.value.ToString());
                    return;
                case LongField amount:
                    Add(For(e).Id, "number", FieldName(amount.label, e), value =>
                    {
                        if (long.TryParse(value, out long n)) amount.value = n;
                    }, disabled, amount.value.ToString());
                    return;
                case TextField f:
                    Add(For(e).Id, "text", FieldName(f.label, e), v => f.value = v, disabled, f.value);
                    return;
                case TavernTable.CardRow:
                    // The retro table draws hands directly, outside the notes panel.
                    return;
                case Label l:
                    if (e.GetFirstAncestorOfType<RunTopBar>() == null && !string.IsNullOrWhiteSpace(l.text))
                    {
                        if (state.page == "market-dialogue" && l.text == "说书人") return;
                        string note = Clean(l.text);
                        if (state.page == "tavern-blackjack-table")
                            note = note.Replace("与说书人一对一。", "");
                        state.controls.Add(new DeskControl { kind = "note", label = note, section = section });
                    }
                    return;
                }
                for (int i = 0; i < e.hierarchy.childCount; i++)
                    Walk(e.hierarchy[i], section);
            }
            DeskControl Add(int id, string kind, string label, Action<string> perform, bool disabled, string value = null,
                            string detail = null, string[] choices = null)
            {
                label = Clean(label);
                var control = new DeskControl { id = id, kind = kind, label = label, value = value, detail = detail,
                                                choices = choices, disabled = disabled };
                state.controls.Add(control);
                if (!disabled && kind != "inspect")
                    actions[id] = (label, perform);
                return control;
            }
        }

        private void ArrangeTrades(DeskState state, VisualElement root, string scene)
        {
            var rows = state.controls;
            void Hide(Predicate<DeskControl> match)
            {
                rows.RemoveAll(row =>
                {
                    if (!match(row)) return false;
                    actions.Remove(row.id);
                    return true;
                });
            }

            // The market normally shows its entire stock beside the other facilities.
            // Give the local list a real exit, independent of the town navigation sign.
            if (scene == "TalentMarket" && state.page == "stage" && root.Q("town-talent-market") is {} hall)
            {
                int id = For(hall).Id;
                if (recruitmentList == id)
                {
                    state.title = "招募队员";
                    Hide(r => r.id != 0 && r.kind != "candidate");
                    rows.Add(new DeskControl { id = closeRecruitmentId, element = "market-list-close",
                        kind = "trade-exit", label = "退出交易" });
                    actions[closeRecruitmentId] = ("退出交易", _ => recruitmentList = 0);
                }
                else if (rows.Exists(r => r.kind == "candidate"))
                {
                    Hide(r => r.kind == "candidate");
                    rows.Insert(0, new DeskControl { id = id, element = "market-list-open",
                        kind = "button", label = "招募队员" });
                    actions[id] = ("招募队员", _ =>
                    {
                        recruitmentList = id;
                        closeRecruitmentId = ++nextId;
                    });
                }
                return;
            }

            string exit = state.page switch
            {
                "stage" when scene == "DockShop" => "shop-counter-background",
                "shop-sale-window" => "shop-close-sale",
                "shop-fusion-panel" => "shop-close-fusion",
                "market-dialogue" => "broker-leave",
                "market-recruit-confirmation" or "super-training-panel" => "dismiss-paper",
                "crew-contract" when scene == "TalentMarket" => "close-contract",
                _ => null
            };
            if (exit == null) return;
            var leave = rows.Find(r => r.element == exit);
            if (leave == null) return;

            // Keep purchases, sales and bargaining intact, even when all offers
            // have sold out. Do not let a toolbar or a different counter bypass exit.
            Hide(r => r != leave && (r.toolbar || r.kind == "town-return" ||
                r.element is "return-event-select" or "leave-shop" or "return-main-menu" or
                    "shop-counter" or "shop-books-counter" or "shop-fusion-counter" or "dismiss-paper" ||
                r.element?.StartsWith("route-choice-", StringComparison.Ordinal) == true));
            rows.Remove(leave);
            leave.kind = "trade-exit";
            leave.label = "退出交易";
            leave.detail = null;
            if (actions.TryGetValue(leave.id, out var command))
                actions[leave.id] = (leave.label, value =>
                {
                    recruitmentList = 0;
                    command.run(value);
                });
            rows.Add(leave);
        }

        void Decorate(DeskControl control, VisualElement element, string section)
        {
            control.element = element.name;
            control.section = section;
            if (bindings.TryGetValue(element, out var binding))
            {
                control.preview = binding.RetroDetail != null;
                control.loot = binding.Loot;
                control.applicant = binding.Applicant;
                control.applicantTrait = binding.ApplicantTrait;
                control.seat = binding.Seat;
                string detail = control.preview ? binding.RetroDetail : binding.Detail;
                if (detail != null) control.detail = Clean(detail);
                control.tone = binding.Tone;
                control.badge = binding.Badge;
            }
        }

        static string SceneTitle(string scene) => scene switch
        {
            "Town" => "城镇",
            "Tavern" => "酒馆",
            "DockShop" => AdventureFlow.Active?.AtRecruitmentWheel == true ? "招募转盘" : "商店",
            "TalentMarket" => "人才市场",
            "Camp" => "营地",
            "MainMenu" => "主菜单",
            "BattlePrototype" or "WhisperingGraveyard" or "ClockworkCapital" or "BloodMoonHunt" => "战斗",
            "EventSelect" when AdventureFlow.Active?.Current?.Event is {} story => AdventureFlow.EventName(story),
            "EventSelect" when AdventureFlow.Active?.Current?.Kind == Run.NodeKind.TreasureChest => "宝箱",
            _ => "经理人席"
        };

        static string FieldName(string label, VisualElement e)
        {
            if (!string.IsNullOrWhiteSpace(label)) return label;
            return e.name switch
            {
                "master-volume" => "主音量",
                "effects-volume" => "音效",
                "ambience-volume" => "背景声",
                "broker-asking" => "我的报价",
                "codex-search" => "搜索图鉴",
                _ => string.IsNullOrEmpty(e.tooltip) ? e.name : e.tooltip
            };
        }

        internal static void Submit(VisualElement view)
        {
            using var evt = NavigationSubmitEvent.GetPooled();
            evt.target = view;
            view.SendEvent(evt);
        }

        internal bool Execute(int id, string expected, string value)
        {
            if (!actions.TryGetValue(id, out var a) || a.label != expected)
                return false;
            a.run(value ?? "");
            return true;
        }
    }
}
