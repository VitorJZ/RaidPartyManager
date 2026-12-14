using System;
using System.Collections.Generic;
using System.Linq;
using RaidPartyManager.Battle;
using RaidPartyManager.Content;
using RaidPartyManager.Domain;
using RaidPartyManager.Run;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;
using static RaidPartyManager.Presentation.PrototypeText;

namespace RaidPartyManager.Presentation
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class BattlePrototype : MonoBehaviour
    {
        private enum Phase { Preparation, Entering, Playback, Settlement }

        [SerializeField] private EncounterAsset encounter;
        [UnityEngine.Serialization.FormerlySerializedAs("battleLogParchment")]
        [SerializeField] private Texture2D speechParchment;
        [SerializeField] private Texture2D piercingArrowParticle;
        [SerializeField] private Texture2D[] battleBackgrounds = Array.Empty<Texture2D>();
        [SerializeField] private bool randomizeLineups = true;
        [SerializeField, Min(0.05f)] private float attackAnimationTimeScale = 1f;

        private static PartyRun playModeRun;
        private static readonly Dictionary<EncounterAsset, PartyRun> enemySessions = new();
        private static readonly HashSet<EncounterAsset> editedEnemyEncounters = new();
        private readonly HashSet<string> thunderReleased = new();
        private static bool partyEdited;
        private static int playbackSpeed = 1;
        // The button stores the selected gear (1× / 2×). Only the presentation clock gets the base boost.
        private static float PlaybackRate => 1.5f * playbackSpeed;
        private readonly System.Random draftRandom = new System.Random();
        private bool initialized;

        private readonly Dictionary<string, int> health = new Dictionary<string, int>();
        private readonly Dictionary<string, int> shields = new Dictionary<string, int>();
        private readonly Dictionary<string, IReadOnlyList<StatusStack>> statuses = new Dictionary<string, IReadOnlyList<StatusStack>>();
        private readonly Dictionary<string, Dictionary<BattleCountdownKind, int>> countdowns = new();
        private readonly Dictionary<string, Stats> partyStats = new Dictionary<string, Stats>();
        private readonly Dictionary<string, CharacterDefinition> copiedTraits = new();
        private readonly Dictionary<string, (CharacterDefinition Character, int MaximumHealth)> appearances =
            new Dictionary<string, (CharacterDefinition, int)>();
        private readonly Dictionary<string, BattleUnitCard> unitCards = new Dictionary<string, BattleUnitCard>();
        private readonly Dictionary<string, BattleEnergy> partyEnergy = new Dictionary<string, BattleEnergy>();
        private readonly Dictionary<string, FootlightRow> energyBars = new Dictionary<string, FootlightRow>();
        private readonly (VisualElement Slots, FootlightRow Lamps)[] apronAnchors =
            new (VisualElement, FootlightRow)[Rules.Positions];
        // Lamps last shown per member, so a rebuilt apron can relight what the settlement refilled.
        private readonly Dictionary<string, int> litFootlights = new Dictionary<string, int>();
        private readonly Dictionary<string, BattleSpriteView> battleSprites = new Dictionary<string, BattleSpriteView>();
        private readonly BattleEntrance entrance = new BattleEntrance();
        private BattleCommentary commentary;
        private BattleTellerView tellerView;
        private readonly Dictionary<string, Side> sides = new();
        private readonly List<BattleEffectPlayback> impactEffects = new List<BattleEffectPlayback>();
        private readonly List<DockEnemyEffectPlayback> dockEffects = new List<DockEnemyEffectPlayback>();
        private readonly List<RoundEffectPlayback> roundEffects = new List<RoundEffectPlayback>();
        private readonly List<FloatingCombatNumbers> floatingNumbers = new List<FloatingCombatNumbers>();

        private VisualElement root;
        private Font localFont;
        private FontAsset localFontAsset;
        private EncounterData content;
        [SerializeField] private BattleStageArt stageArt;
        private BattleStage stage;
        private BossRoomArt bossRoom;
        private DockEventStage eventStage;
        private Action finishEventBattle;

        internal void UseEventStage(DockEventStage venue, EncounterAsset data, BattleStageArt art,
            Texture2D logPaper, Texture2D arrow, Action finish)
        {
            eventStage = venue;
            encounter = data;
            stageArt = art;
            speechParchment = logPaper;
            piercingArrowParticle = arrow;
            finishEventBattle = finish;
        }
        private VisualElement stageAnchor;
        private Texture2D battleBackground;
        private PartyRun run;
        private PartyRun enemyRun;
        private AdventureRun adventure;
        private IReadOnlyList<Combatant> preparedEnemies;
        private readonly Dictionary<int, Combatant> presentedEnemies = new();
        private Phase phase;
        internal bool DeskBattleStatus => phase != Phase.Preparation;
        internal BattleEnergy? DeskEnergy(string id) => phase != Phase.Preparation && partyEnergy.TryGetValue(id, out var e) ? e : null;
        internal int? DeskMaxHealth(string id) => phase != Phase.Preparation && appearances.TryGetValue(id, out var unit) ? unit.MaximumHealth : null;
        internal int? DeskHealth(string id) => phase != Phase.Preparation && health.TryGetValue(id, out var h) ? h : null;
        // Read the presentation clock and already-revealed events only. AdvanceRound has
        // resolved the entire round and is deliberately ahead of what players can see.
        internal double DisplayTime => playbackAtOrigin + ((codexOpenedAt ?? Time.unscaledTimeAsDouble) - clockOrigin) * PlaybackRate;
        internal int DisplayRound => battle?.Round ?? 0;
        internal int DisplayTickLimit => content?.TickLimit ?? 0;
        internal string DisplayNameOf(string id) =>
            id != null && appearances.TryGetValue(id, out var unit) ? unit.Character.Name : null;
        internal CharacterDefinition DisplayCopiedTrait(string id) => copiedTraits.GetValueOrDefault(id);
        internal bool EliteScore { get; private set; }
        internal string DisplayBoss { get; private set; }
        internal bool DisplayingVerdict => curtainCallUntil > 0;
        internal IReadOnlyList<(string Text, TellerMood Mood)> DisplayCommentary => commentary?.Spoken;
        internal RetroBattleReadout DisplayReadout { get; private set; }
        internal RetroProcs DisplayProcs { get; private set; }
        internal BattleActionPlayback DisplayAction => actionPlayback;
        internal BattleEvent DisplayEvent => actionPlayback != null ? visualAction :
            roundEvents != null && eventIndex > 0 && eventIndex <= roundEvents.Count ? roundEvents[eventIndex - 1] : default;
        internal IReadOnlyList<FloatingCombatNumbers> DisplayNumbers => floatingNumbers;
        internal float ArrivalOf(string id) => entrance.ProgressOf(id);
        internal BossEntranceCue ArrivalCueOf(string id) => entrance.CueFor(id);
        internal int ShieldOf(string id) => phase == Phase.Playback ? shields.GetValueOrDefault(id) : 0;
        internal IReadOnlyList<StatusStack> ConditionsOf(string id) => statuses.GetValueOrDefault(id);
        internal IReadOnlyDictionary<BattleCountdownKind, int> TimersOf(string id) => phase == Phase.Playback ? countdowns.GetValueOrDefault(id) : null;
        internal IReadOnlyList<string> DeskEquipment(string id) => battleLoadout != null && battleLoadout.Slots.TryGetValue(id, out var slots) ? slots : null;
        private BattleSession battle;
        private BattleLoadout battleLoadout;
        private IReadOnlyList<BattleEvent> roundEvents;
        private BattleResult result;
        private BattleRewards victoryRewards;
        private BattleEquipmentChoices standaloneRegularLoot;
        private EquipmentDefinition[] standaloneChoices = Array.Empty<EquipmentDefinition>();
        private RunTopBar topBar;
        private bool leavingVictory;
        private bool endingTeamWipe;
        private double curtainCallUntil;
        private int eventIndex;
        private BattleActionPlayback actionPlayback;
        private BattleEvent visualAction;
        private bool waitingForImpact;
        private VisualElement actionLayer;
        private GardenBloomPlayback gardenBloom;
        private VisualElement numberLayer;
        private VisualElement meteorLayer;
        private VisualElement entranceLayer, battleFooter, formationDivider;
        private bool enemyEntranceScheduled;
        private bool settingsOpen;
        private double? codexOpenedAt;
        private VisualElement document;

        private double clockOrigin, playbackAtOrigin;
        private double PlaybackNow => playbackAtOrigin + (Time.unscaledTimeAsDouble - clockOrigin) * PlaybackRate;
        private BattleCharacterDetails characterDetails;
        private BattleStatusTooltip statusTooltip;
        private EquipmentTooltip equipmentTooltip;
        private VisualElement equipmentTooltipAnchor;
        private VisualElement inspectedPortrait;
        private string inspectedMember;
        private Vector2 inspectionPointer;

        // A new Play session must start fresh even when Unity skips domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPlaySession()
        {
            playModeRun = null;
            enemySessions.Clear();
            editedEnemyEncounters.Clear();
            partyEdited = false;
            playbackSpeed = 1;
        }

        internal static PartyRun GetPlaySession(EncounterData content)
        {
            if (playModeRun == null)
            {
                var formation = content.Draft(Side.Party, new System.Random());
                playModeRun = new PartyRun(formation.Select(unit => new PartyMemberStart(
                    unit.Id, unit.Character, unit.Position, unit.Health, unit.StartingStatuses)),
                    content.StartingEquipment.Concat(content.SkillBooks).Where(item => !item.BossExclusive && item.Effect != EquipmentEffect.StrangeSeed),
                    AdventureFlow.ContractsEnabled);
            }
            return playModeRun;
        }

        internal static void MarkPartyEdited() => partyEdited = true;

        private void OnEnable()
        {
            if (initialized)
                Initialize();
        }

        private void Start()
        {
            initialized = true;
            Initialize();
        }

        private void Initialize()
        {
            document = GetComponent<UIDocument>().rootVisualElement;
            root = new VisualElement { name = "battle-screen" };
            PrototypeStyle.Fill(root);
            document.Add(root);
            if (encounter == null)
            {
                root.Add(new Label("Assign the prototype encounter asset to BattlePrototype."));
                return;
            }

            PrototypeStyle.ApplySystemFont(document, out localFont, out localFontAsset);
            statusTooltip = new BattleStatusTooltip(root);

            content = encounter.ForPlay();
            adventure = AdventureFlow.ForScene(SceneManager.GetActiveScene().name);
            run = adventure?.Party ?? (playModeRun ??= new PartyRun(RosterStart(Side.Party),
                content.StartingEquipment.Concat(content.SkillBooks).Where(item => !item.BossExclusive && item.Effect != EquipmentEffect.StrangeSeed),
                AdventureFlow.ContractsEnabled));
            if (!enemySessions.TryGetValue(encounter, out enemyRun))
                enemySessions.Add(encounter, enemyRun = new PartyRun(RosterStart(Side.Enemy), Array.Empty<EquipmentDefinition>()));
            ResetDemo();
        }

        private IEnumerable<PartyMemberStart> RosterStart(Side side)
        {
            var formation = randomizeLineups ? content.Draft(side, draftRandom) : side == Side.Party ? content.Party : content.Enemies;
            return formation.Select(unit => new PartyMemberStart(
                unit.Id, unit.Character, unit.Position, unit.Health, unit.StartingStatuses));
        }

        private void OnDisable()
        {
            GameAudio.EndBattleMusic(this);
            if (adventure == AdventureFlow.Active)
                adventure?.AbortBattle();
            gardenBloom = null;
            entrance.Clear(unitCards);
            ClearAction();
            ClearImpactEffects();
            statusTooltip?.Hide();
            HideEquipmentTooltip();
            PrototypeStyle.ClearDocument(document, localFont, localFontAsset);
            stage?.Dispose();
            stage = null;
        }

        private void ResetDemo(bool reroll = false)
        {
            GameAudio.EndBattleMusic(this);
            DisplayBoss = null;
            DisplayReadout = null;
            DisplayProcs = null;
            settingsOpen = false;
            codexOpenedAt = null;
            playbackAtOrigin = clockOrigin = Time.unscaledTimeAsDouble;
            entrance.Clear(unitCards);
            ClearAction();
            ClearImpactEffects();
            if (adventure != null)
                run.CancelBattle();
            else if (reroll && randomizeLineups && !partyEdited)
                run.ResetRoster(RosterStart(Side.Party));
            else
                run.ResetEncounter();
            if (reroll && randomizeLineups && !editedEnemyEncounters.Contains(encounter))
                enemyRun.ResetRoster(RosterStart(Side.Enemy));
            standaloneRegularLoot = null;
            standaloneChoices = Array.Empty<EquipmentDefinition>();
            victoryRewards = adventure?.Current?.Battle?.Reward;
            preparedEnemies = victoryRewards != null ? Array.Empty<Combatant>() :
                adventure != null ? adventure.PrepareEnemies(content.EnemyRoster, content.EnemyFormations) : enemyRun.CaptureFormation(Side.Enemy);
            phase = Phase.Preparation;
            battle = null;
            battleLoadout = null;
            roundEvents = null;
            result = null;
            leavingVictory = false;
            payrollPromptShown = false;
            endingTeamWipe = false;
            curtainCallUntil = 0;
            health.Clear();
            shields.Clear();
            statuses.Clear();
            countdowns.Clear();
            partyStats.Clear();
            partyEnergy.Clear();
            appearances.Clear();
            copiedTraits.Clear();
            battleSprites.Clear();
            commentary = new BattleCommentary();
            sides.Clear();
            var backgrounds = battleBackgrounds.Where(texture => texture != null).ToArray();
            battleBackground = backgrounds.Length > 0 ? backgrounds[draftRandom.Next(backgrounds.Length)] : null;
            if (gameObject.scene.name == "ClockworkCapital" && backgrounds.Length == 3)
            {
                var boss = preparedEnemies.FirstOrDefault(e => e.Character.Rank == EnemyRank.Boss);
                int district = boss?.Character.Id switch
                {
                    "EnemyRoyalEngine" => 0, "EnemyCrucibleRegent" => 1, "EnemyAstralGovernor" => 2,
                    _ => adventure == null ? draftRandom.Next(3) : Mathf.Clamp((adventure.Stage - 1) / 3, 0, 2)
                };
                battleBackground = backgrounds[district];
            }
            else if (adventure != null)
                battleBackground = backgrounds.FirstOrDefault(texture =>
                    texture.name.StartsWith(adventure.InCapital ? "07-" : adventure.InGraveyard ? "04-" : "01-")) ?? battleBackground;
            DressBattleStage(true);
            if (victoryRewards != null)
            {
                phase = Phase.Settlement;
                Render();
                return;
            }
            if (eventStage == null) entrance.Add(run.CaptureFormation(Side.Party), content, stage);
            enemyEntranceScheduled = false;
            RenderPreparation();
        }

        private void DressBattleStage(bool reset = false)
        {
            var enemies = victoryRewards != null ? adventure?.Current?.Battle?.Enemies : preparedEnemies;
            var boss = enemies?.FirstOrDefault(unit => unit.Character.Rank == EnemyRank.Boss);
            var room = boss != null && eventStage == null
                ? Resources.Load<BossRoomArt>("BossRooms/" + boss.Character.Id) : null;
            if (!reset && room == bossRoom) return;
            bossRoom = room;
            tellerView = null;
            stage?.Dispose();
            stage = null;
            battleSprites.Clear();
            var scenery = bossRoom != null ? bossRoom.Dress() : stageArt?.For(battleBackground, gameObject.scene.name == "BloodMoonHunt");
            if (eventStage != null)
                stage = eventStage.BattleCast(root, stageArt, PlaybackNow);
            else if (scenery != null && stageArt != null && Camera.main is { } sceneCamera)
                stage = new BattleStage(transform, sceneCamera, root, stageArt, scenery, PlaybackNow);
        }

        private bool payrollPromptShown;
        private bool FailedBeforeFinalBoss => battle == null && adventure is { Failed: true } && adventure.PayrollDepartures.Count > 0;
        private bool AutoStarts => eventStage != null || adventure is { IsInspection: false, NeedsFinalPayroll: false };

        private void ShowFinalPayroll()
        {
            if (root.Q("payroll-panel") != null) return;
            payrollPromptShown = true;
            VisualElement sheet = null;
            sheet = ContractPanel.RepayWages(run, () => sheet.RemoveFromHierarchy(), () => topBar.Refresh(), () =>
            {
                sheet.RemoveFromHierarchy();
                if (adventure.ConfirmFinalPayroll())
                {
                    if (adventure.PayrollDepartures.Count > 0)
                        ClearEntranceForEditing();
                    StartBattle();
                }
                else
                {
                    if (FailedBeforeFinalBoss)
                    {
                        ClearEntranceForEditing();
                        AdventureFlow.EndWipedRoute();
                    }
                    Render();
                }
            });
            root.Add(sheet);
            sheet.Q<Button>("payroll-pay")?.Focus();
        }

        private void RenderPreparation()
        {
            if (phase == Phase.Preparation && AutoStarts && run.CanStartBattle)
            {
                StartBattle();
                return;
            }
            if (phase == Phase.Preparation && !enemyEntranceScheduled && CanPreviewEnemies())
            {
                entrance.Add(preparedEnemies, content, stage);
                enemyEntranceScheduled = true;
            }
            Render();
            if (!payrollPromptShown && adventure?.NeedsFinalPayroll == true)
                ShowFinalPayroll();
        }

        private void StartBattle()
        {
            if (phase != Phase.Preparation || !run.CanStartBattle)
                return;
            if (adventure?.NeedsFinalPayroll == true)
            {
                ShowFinalPayroll();
                return;
            }
            var boss = preparedEnemies.FirstOrDefault(enemy => enemy.Character.Rank == EnemyRank.Boss);
            var request = run.BeginBattle(preparedEnemies, content.TickLimit, adventure != null || boss != null ? null : content.VictoryReward,
                content.RecruitmentPool, content.CharacterCatalog, adventure?.Current?.Kind is NodeKind.EliteBattle or NodeKind.Boss,
                adventure?.InCapital == true || gameObject.scene.name == "ClockworkCapital");
            adventure?.BindBattle(request.Id);
            GameAudio.Play(SoundCue.UiBattleStart);
            battle = new BattleSimulator().Start(request);
            DisplayReadout = RetroMode.Enabled ? new RetroBattleReadout() : null;
            DisplayProcs = RetroMode.Enabled ? new RetroProcs(content) : null;
            DisplayBoss = boss?.Character.Id;
            EliteScore = boss == null && (adventure?.Current?.Kind == NodeKind.EliteBattle ||
                preparedEnemies.Any(e => e.Character.Rank == EnemyRank.Elite));
            TheatreAudience.Battle(true);
            GameAudio.BeginBattleMusic(this, boss?.Character.Id);
            if (RetroMode.Enabled && adventure is { Floor: 1, Stage: 1, IsInspection: false } && boss == null)
                commentary.OpenFirstFight(request.Combatants, Time.unscaledTimeAsDouble);
            else
                commentary.Opening(boss?.Character.Name, Time.unscaledTimeAsDouble);
            ReadPartyStats();
            ReadPartyEnergy();
            presentedEnemies.Clear();
            foreach (var unit in battle.Formation)
            {
                if (unit.Side == Side.Enemy)
                    presentedEnemies.Add(unit.Position, unit);
                sides[unit.Id] = unit.Side;
                health[unit.Id] = unit.Health;
                appearances[unit.Id] = (unit.Character, unit.Stats.Health);
                if (unit.StartingStatuses.Count > 0)
                    statuses[unit.Id] = unit.StartingStatuses.OrderBy(status => status.Key)
                        .Select(status => new StatusStack(status.Key, status.Value)).ToArray();
            }

            if (!enemyEntranceScheduled)
            {
                entrance.Add(battle.Formation.Where(unit => unit.Side == Side.Enemy), content, stage);
                enemyEntranceScheduled = true;
            }

            if (entrance.Active)
            {
                phase = Phase.Entering;
                Render();
            }
            else
                BeginNextRound();
        }

        private void BeginNextRound()
        {
            if (battle.Round > 0) GameAudio.Play(SoundCue.UiTurnAdvance, .39f);
            roundEvents = battle.AdvanceRound();
            thunderReleased.Clear();
            if (battle.Round == 1 && battle.OpeningLoadout != null)
                ApplyLoadout(battle.OpeningLoadout);
            foreach (var unit in battle.Formation)
            {
                sides[unit.Id] = unit.Side;
                health.TryAdd(unit.Id, unit.Health);
                if (unit.Side == Side.Party)
                    partyEnergy.TryAdd(unit.Id, BattleEnergy.Full(unit.Equipment, unit.BonusEnergy, unit.Character));
                appearances.TryAdd(unit.Id, (unit.Character, unit.Stats.Health));
            }
            eventIndex = 0;
            phase = Phase.Playback;
            Render();
        }

        private void ReadPartyEnergy()
        {
            foreach (var entry in battle.ReadPartyEnergy())
                partyEnergy[entry.Key] = entry.Value;
        }

        private void ReadPartyStats()
        {
            foreach (var entry in battle.ReadPartyStats())
                partyStats[entry.Key] = entry.Value;
        }

        private void Update()
        {
            // Entrance steps advance only when presented. Start the action clock after the curtain opens.
            if (DockPlayhouse.Moving || codexOpenedAt.HasValue)
                return;

            double now = PlaybackNow;
            if (gardenBloom != null && !gardenBloom.Draw(root, now))
            {
                gardenBloom = null;
                Render();
            }
            if (entrance.Active)
                entrance.Show(now, entranceLayer, unitCards, PlaybackRate);
            if (battleFooter != null && !Mathf.Approximately(battleFooter.style.opacity.value, entrance.HudOpacity))
            {
                battleFooter.style.opacity = entrance.HudOpacity;
                formationDivider.style.opacity = entrance.HudOpacity;
            }
            if (phase == Phase.Entering && !entrance.Active)
                BeginNextRound();
            else if (phase == Phase.Playback)
                AdvancePlayback(now);
            foreach (var sprite in battleSprites.Values)
                if (sprite.panel != null)
                    sprite.UpdateFrame(now);
            if (actionPlayback != null)
                actionPlayback.Draw(now, actionLayer, meteorLayer, unitCards.GetValueOrDefault(visualAction.ActorId),
                    unitCards);
            for (int i = impactEffects.Count - 1; i >= 0; i--)
            {
                var effect = impactEffects[i];
                if (effect.ActiveAt(now))
                    effect.Draw(actionLayer, unitCards.GetValueOrDefault(effect.TargetId), now);
                else
                {
                    effect.Clear();
                    impactEffects.RemoveAt(i);
                }
            }
            for (int i = dockEffects.Count - 1; i >= 0; i--)
            {
                var effect = dockEffects[i];
                if (effect.ActiveAt(now))
                    effect.Draw(actionLayer, unitCards.GetValueOrDefault(effect.ActorId),
                        unitCards.GetValueOrDefault(effect.TargetId), now);
                else
                {
                    effect.Clear();
                    dockEffects.RemoveAt(i);
                }
            }
            for (int i = roundEffects.Count - 1; i >= 0; i--)
            {
                var effect = roundEffects[i];
                if (effect.ActiveAt(now))
                    effect.Draw(actionLayer, effect.ActorId != null ? unitCards.GetValueOrDefault(effect.ActorId) : null,
                        unitCards.GetValueOrDefault(effect.TargetId), now);
                else
                {
                    effect.Clear();
                    roundEffects.RemoveAt(i);
                }
            }
            for (int i = floatingNumbers.Count - 1; i >= 0; i--)
            {
                var numbers = floatingNumbers[i];
                if (numbers.ActiveAt(now))
                    numbers.Draw(numberLayer, unitCards.GetValueOrDefault(numbers.TargetId), now);
                else
                {
                    numbers.RemoveFromHierarchy();
                    floatingNumbers.RemoveAt(i);
                }
            }
            if (endingTeamWipe && floatingNumbers.Count == 0 && Time.unscaledTimeAsDouble >= curtainCallUntil)
            {
                endingTeamWipe = false;
                RenderDefeat();
            }
        }

        private void LateUpdate()
        {
            if (root == null || root.layout.height <= 0) return;
            // Keep the boards level with the feet on every formation and viewport.
            var foot = stageAnchor?.worldBound ?? default;
            float baseline = foot.height > 0 ? 1 - (foot.yMax - 3 - root.worldBound.yMin) / root.layout.height : .3f;
            float focus = actionPlayback != null && visualAction.ActorId != null && unitCards.TryGetValue(visualAction.ActorId, out var actor)
                ? (actor.BodyBounds.center.x - root.worldBound.center.x) / (root.layout.width * .5f) : 0;
            float totalHeight = 0;
            int count = 0;
            foreach (var card in unitCards.Values)
            {
                float h = card.PartyBodyHeight;
                if (!(h > 0)) continue;
                totalHeight += h;
                count++;
            }
            stage?.Update(PlaybackNow, baseline, focus, Time.unscaledDeltaTime * PlaybackRate);
            DrawStageApron();
            if (tellerView?.panel == null || DockPlayhouse.Moving) return;
            double now = Time.unscaledTimeAsDouble;
            commentary.Advance(now);
            if (count > 0) tellerView.Draw(commentary, now, foot, totalHeight / count, unitCards.Values);
        }

        private void DrawStageApron()
        {
            if (stage == null) return;
            float visibility = 0;
            if (battleFooter?.panel != null && battleFooter.visible && root.visible && !DockPlayhouse.HoldingSet)
            {
                var scale = battleFooter.resolvedStyle.scale.value;
                float apronScale = Mathf.Clamp01(Mathf.Min(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
                visibility = Mathf.Min(entrance.HudOpacity, battleFooter.resolvedStyle.opacity) *
                    apronScale * root.resolvedStyle.opacity;
            }
            for (int i = 0; i < apronAnchors.Length; i++)
            {
                var (slots, lamps) = apronAnchors[i];
                lamps?.Tick();
                stage.DrawApron(i + 1, slots, lamps, visibility, equipmentTooltipAnchor);
            }
        }

        private void AdvancePlayback(double now)
        {
            actionPlayback?.SoundAt(now);
            if (actionPlayback != null && !waitingForImpact && now >= actionPlayback.FinishAt)
                ClearAction();

            while (eventIndex < roundEvents.Count)
            {
                if (battleSprites.Values.Any(sprite => sprite.panel != null && sprite.IsRebirthingAt(now)))
                    return;
                var entry = roundEvents[eventIndex];
                if (entry.Kind == BattleEventKind.Summoned)
                {
                    if (HasActiveAnimation(now)) return;
                    var reinforcement = battle.Formation.Single(unit => unit.Id == entry.TargetId);
                    presentedEnemies[reinforcement.Position] = reinforcement;
                    health[reinforcement.Id] = entry.TargetHealth;
                    CharacterCodexProgress.Record(reinforcement.Character);
                    Narrate(entry);
                    Render();
                    battleSprites.GetValueOrDefault(reinforcement.Id)?.PlayArrival(now, AnimationScale);
                    eventIndex++;
                    continue;
                }
                if (entry.Kind == BattleEventKind.RoundStarted)
                {
                    if (HasActiveAnimation(now))
                        return;
                    eventIndex++;
                    continue;
                }
                if (entry.Countdown is { } timer)
                {
                    // Protective badges come off only after the blow they absorbed has finished playing,
                    // otherwise the bell or stone guard vanishes just as the enemy swing lands.
                    if (timer.Remaining == 0 && timer.Kind is BattleCountdownKind.GoldenBell or BattleCountdownKind.StoneGuard &&
                        HasActiveAnimation(now))
                        return;
                    Narrate(entry);
                    UpdateCountdown(entry.TargetId, timer, now);
                    eventIndex++;
                    continue;
                }

                bool isRoundEndEffect = RoundEffectPlayback.IsRoundEnd(entry.VisualCue);
                bool isRoundStartEffect = RoundEffectPlayback.IsRoundStart(entry.VisualCue);
                bool showRoundEndEffect = isRoundEndEffect && entry.Detail != "状态未生效" && entry.Detail != "未命中";
                // Status-only changes can settle while an earlier round-end effect is still fading out.
                bool statusChanged = ChangesStatusWithoutAnimation(entry);
                bool waitingForRoundEndEffect = showRoundEndEffect
                    ? actionPlayback != null || roundEffects.Any(effect => !effect.AtRoundStart &&
                        effect.TargetId == entry.TargetId && effect.HoldsTargetAt(now))
                    : !isRoundEndEffect && !statusChanged && entry.Kind != BattleEventKind.Defeated &&
                        roundEffects.Any(effect => !effect.AtRoundStart && effect.ActiveAt(now));
                if (waitingForRoundEndEffect)
                    return;

                if (entry.Kind == BattleEventKind.EquipmentVisual)
                {
                    GameAudio.Play(BattleSounds.Equipment(entry.Equipment), .48f);
                    QueueEquipmentEffect(entry, now);
                    eventIndex++;
                    continue;
                }

                // A fog flash belongs to its target and has no impact or character pose of its own.
                if (entry.Kind == BattleEventKind.EnemyVisual)
                {
                    dockEffects.Add(new DockEnemyEffectPlayback(entry, now, AnimationScale));
                    eventIndex++;
                    continue;
                }

                bool piercingInFlight = waitingForImpact && actionPlayback?.IsPiercing == true;
                if (piercingInFlight && entry.VisualCue == BattleVisualCue.PiercingArrow && entry.ActorId == visualAction.ActorId)
                {
                    if (now < actionPlayback.NextPiercingImpactAt)
                        return;
                    waitingForImpact = actionPlayback.AdvancePiercingHit();
                }
                else if (entry.Kind == BattleEventKind.Action || entry.Kind == BattleEventKind.Effect &&
                    entry.VisualCue == BattleVisualCue.RaySurge && !piercingInFlight ||
                    entry.SkillBookId == null && entry.AttackReach != AttackReach.Unspecified)
                {
                    if (waitingForImpact)
                    {
                        if (now < actionPlayback.ImpactAt)
                            return;
                        actionPlayback.HandleImpact();
                        waitingForImpact = false;
                        if (now >= actionPlayback.FinishAt)
                            ClearAction();
                    }
                    else
                    {
                        if (HasActiveAnimation(now, allowSignatureOverlap: true))
                            return;
                        if (BeginAction(entry, now))
                            return;
                    }
                }
                if (entry.Kind == BattleEventKind.Finished)
                {
                    SpeakResult();
                    if (Time.unscaledTimeAsDouble < curtainCallUntil || HasActiveAnimation(now) ||
                        !TeamWiped && floatingNumbers.Any(numbers => numbers.ActiveAt(now))) return;
                }
                eventIndex++;

                if (entry.Kind == BattleEventKind.SkillVisual)
                {
                    QueueSkillEffect(entry, now);
                    continue;
                }

                if (entry.Kind == BattleEventKind.Finished)
                {
                    SyncCompletedRoundHealth();
                    if (TeamWiped)
                    {
                        FinishTeamWipe();
                        return;
                    }

                    SettleBattle();
                    foreach (var member in run.Members)
                    {
                        if (member.Health <= 0 || !result.HealthById.TryGetValue(member.Id, out int finalHealth) || finalHealth != 0)
                            continue;
                        health[member.Id] = member.Health;
                        shields.Remove(member.Id);
                        statuses.Remove(member.Id);
                    }
                    ReadPartyEnergy();
                    phase = Phase.Settlement;
                    if (result.Outcome != BattleOutcome.Victory)
                        Render();
                    else if (adventure?.Current?.Battle?.BloomWearer is { } wearer &&
                        unitCards.GetValueOrDefault(wearer) is { } card)
                    {
                        gardenBloom = new GardenBloomPlayback(stage, content.IconFor("strange-seed"),
                            content.BattleWalkFor(AdventureRun.GraveGardenerId), root.WorldToLocal(card.BodyBounds), now);
                    }
                    else
                        Render();
                    return;
                }

                if (entry.TargetId != null && appearances.TryGetValue(entry.TargetId, out var subject))
                {
                    if (entry.Kind == BattleEventKind.Effect && EquipmentDefinition.ArtworkId(entry.SkillBookId) == "skill-book-30" &&
                        thunderReleased.Add(entry.ActorId)) GameAudio.Play(SoundCue.SkillThunderVerdictRelease);
                    if (entry.Kind == BattleEventKind.Defeated && !battleSprites.ContainsKey(entry.TargetId))
                        GameAudio.Play(BattleSounds.Fall(subject.Character));
                    bool arrow = entry.AttackReach == AttackReach.Ranged && appearances.TryGetValue(entry.ActorId ?? "", out var attacker)
                        && (attacker.Character.Profession == Profession.Archer || attacker.Character.Id == "EnemyForkFisher" ||
                            attacker.Character.Trait == CharacterTrait.EnemyDeckSailor);
                    BattleSounds.Impact(entry, subject.Character, arrow, statuses.GetValueOrDefault(entry.TargetId),
                        health.GetValueOrDefault(entry.TargetId, entry.TargetHealth));
                }
                if (entry.CopiedTraitSource != null) copiedTraits[entry.TargetId] = entry.CopiedTraitSource;
                Narrate(entry);
                if (DisplayBoss != null) GameAudio.BattleRefrain(this, entry.ActionName);
                if (entry.TargetId != null && sides.TryGetValue(entry.TargetId, out var targetSide))
                {
                    DisplayProcs?.Changed(entry, statuses.GetValueOrDefault(entry.TargetId), now);
                    DisplayReadout?.Record(entry, targetSide, statuses.GetValueOrDefault(entry.TargetId),
                        entry.ActorId != null && sides.TryGetValue(entry.ActorId, out var actorSide) && actorSide == Side.Party,
                        Time.unscaledTime);
                }
                if (entry.ActorEnergy is { } energy)
                {
                    partyEnergy[entry.ActorId] = energy;
                    PaintEnergy(entry.ActorId, energy);
                }
                if (entry.TargetEnergy is { } targetEnergy)
                {
                    partyEnergy[entry.TargetId] = targetEnergy;
                    PaintEnergy(entry.TargetId, targetEnergy);
                }
                if (entry.PartyStatChanges != null)
                    foreach (var change in entry.PartyStatChanges)
                        partyStats[change.Key] = change.Value;
                if (entry.Loadout != null)
                    ApplyLoadout(entry.Loadout);
                if (entry.Kind != BattleEventKind.Defeated)
                {
                    var reaction = BattleFeedback.Select(entry, shields.GetValueOrDefault(entry.TargetId),
                        statuses.GetValueOrDefault(entry.TargetId));
                    int absorbed = Math.Max(0, shields.GetValueOrDefault(entry.TargetId) - entry.TargetShield);
                    if (entry.Kind == BattleEventKind.Retreated && battleSprites.TryGetValue(entry.TargetId, out var departing))
                        departing.PlayRetreat(now, content.BattleWalkFor(appearances[entry.TargetId].Character.Id));
                    if (entry.ActionKind == ActionKind.Attack &&
                        (entry.Amount > 0 || absorbed > 0) &&
                        battleSprites.TryGetValue(entry.TargetId, out var targetSprite) && targetSprite.panel != null)
                        targetSprite.PlayHit(now);

                    int healed = entry.ActionKind == ActionKind.Heal ? entry.HealingForDisplay :
                        entry.TargetHealth - health.GetValueOrDefault(entry.TargetId, entry.TargetHealth);
                    if (healed > 0 || entry.DamageForDisplay.Count > 0)
                    {
                        float stackOffset = floatingNumbers
                            .Where(numbers => numbers.TargetId == entry.TargetId && numbers.RecentlyStarted(now))
                            .Sum(numbers => numbers.StackHeight);
                        floatingNumbers.Add(new FloatingCombatNumbers(entry, healed,
                            unitCards.GetValueOrDefault(entry.TargetId), now, stackOffset));
                    }
                    health[entry.TargetId] = entry.TargetHealth;
                    shields[entry.TargetId] = entry.TargetShield;
                    statuses[entry.TargetId] = entry.StatusStacks;
                    if (entry.MaximumHealth > 0)
                        appearances[entry.TargetId] = (entry.Form ?? appearances[entry.TargetId].Character, entry.MaximumHealth);
                    if (entry.Form != null)
                    {
                        CharacterCodexProgress.Record(entry.Form);
                        Render();
                    }
                    else if (entry.Loadout != null)
                        Render();
                    else
                        unitCards[entry.TargetId].Refresh(entry.TargetHealth, entry.TargetShield, now, entry.StatusStacks,
                            countdowns.GetValueOrDefault(entry.TargetId), entry.MaximumHealth);
                    bool equipmentEffectShown = QueueEquipmentEffect(entry, now);
                    if (entry.Detail != "未命中")
                    {
                        if (entry.VisualCue == BattleVisualCue.Rebirth)
                        {
                            var id = appearances[entry.TargetId].Character.Id;
                            var poses = Resources.Load<Texture2D>($"Rebirth/{id}-Rise");
                            battleSprites.GetValueOrDefault(entry.TargetId)?.PlayRebirth(poses, now, AnimationScale);
                            var aura = Resources.Load<Texture2D>($"Rebirth/{id}-Aura");
                            if (aura != null)
                                impactEffects.Add(new BattleEffectPlayback(entry.TargetId, aura, now, AnimationScale, rebirth: true));
                        }
                        else if (showRoundEndEffect || isRoundStartEffect && entry.Detail != "状态未生效")
                        {
                            int lane = isRoundStartEffect
                                ? roundEffects.Count(effect => effect.AtRoundStart && effect.TargetId == entry.TargetId && effect.ActiveAt(now))
                                : 0;
                            roundEffects.Add(new RoundEffectPlayback(entry, absorbed, now, AnimationScale,
                                entry.VisualCue == BattleVisualCue.RoundEndTransfer ? content.IconFor("megaphone") : null, lane,
                                drawParticles: !equipmentEffectShown));
                        }
                        else if (DockEnemyEffectPlayback.Supports(entry.VisualCue))
                            dockEffects.Add(new DockEnemyEffectPlayback(entry, now, AnimationScale));
                        else if (!isRoundEndEffect && !isRoundStartEffect)
                        {
                            var effect = EffectArt(entry);
                            // An unassigned Unity texture can still satisfy a C# type pattern.
                            if (effect != null)
                                impactEffects.Add(new BattleEffectPlayback(entry.TargetId, effect, now, AnimationScale));
                            else if (!equipmentEffectShown || entry.Kind == BattleEventKind.Action)
                            {
                                var signature = SignatureFor(entry);
                                if (signature != null)
                                {
                                    float sourceX = unitCards.GetValueOrDefault(entry.ActorId)?.BodyBounds.center.x ?? 0;
                                    float targetX = unitCards.GetValueOrDefault(entry.TargetId)?.BodyBounds.center.x ?? 0;
                                    impactEffects.Add(new BattleEffectPlayback(entry.TargetId, signature, sourceX > targetX, now, AnimationScale));
                                }
                            }
                        }
                    }
                    if (reaction != null && !impactEffects.Any(fx => fx.IsFeedback && fx.TargetId == entry.TargetId &&
                        fx.Reaction == reaction && fx.ActiveAt(now)))
                    {
                        var flash = Resources.Load<Texture2D>("ReactionEffects/" + reaction);
                        if (flash != null)
                            impactEffects.Add(new BattleEffectPlayback(entry.TargetId, flash, false, now, AnimationScale, reaction));
                    }
                    if (entry.CharmTriggered)
                    {
                        var charm = Resources.Load<Texture2D>("EquipmentEffects/ElvenCharm");
                        if (charm != null)
                            impactEffects.Add(new BattleEffectPlayback(entry.TargetId, charm, now, AnimationScale, charm: true));
                    }
                    QueueSkillEffect(entry, now);
                }

                if (entry.TargetId == inspectedMember || entry.PartyStatChanges != null)
                    RefreshCharacterDetails();

                if (entry.TargetHealth == 0 && TeamWiped && battle.Formation
                    .Where(unit => unit.Side == Side.Party).All(unit => health[unit.Id] == 0))
                {
                    FinishTeamWipe();
                    return;
                }
            }

            if (HasActiveAnimation(now))
                return;

            SyncCompletedRoundHealth();
            ReadPartyStats();
            BeginNextRound();
        }

        // AdvanceRound simulates ahead of the actors on stage. Only reconcile after its final visible hit.
        private void SyncCompletedRoundHealth()
        {
            foreach (var (id, current, maximum) in battle.ReadHealth())
            {
                if (health[id] == current && appearances[id].MaximumHealth == maximum) continue;
                health[id] = current;
                appearances[id] = (appearances[id].Character, maximum);
                unitCards.GetValueOrDefault(id)?.Refresh(current, shields.GetValueOrDefault(id), PlaybackNow, statuses.GetValueOrDefault(id),
                    countdowns.GetValueOrDefault(id), maximum);
            }
        }

        private void UpdateCountdown(string id, BattleCountdown timer, double now)
        {
            if (!countdowns.TryGetValue(id, out var timers))
                countdowns.Add(id, timers = new Dictionary<BattleCountdownKind, int>());
            if (timer.Remaining == 0)
                timers.Remove(timer.Kind);
            else
                timers[timer.Kind] = timer.Remaining;

            if (unitCards.TryGetValue(id, out var card))
                card.Refresh(health.GetValueOrDefault(id), shields.GetValueOrDefault(id), now, statuses.GetValueOrDefault(id), timers);
            if (inspectedMember == id)
                RefreshCharacterDetails();
        }

        private bool ChangesStatusWithoutAnimation(BattleEvent entry)
        {
            if (entry.Kind != BattleEventKind.Effect || entry.ActionKind != ActionKind.Shield ||
                entry.VisualCue != BattleVisualCue.None || entry.Form != null || entry.Loadout != null)
                return false;

            var previous = statuses.GetValueOrDefault(entry.TargetId) ?? Array.Empty<StatusStack>();
            var current = entry.StatusStacks ?? Array.Empty<StatusStack>();
            return entry.TargetShield != shields.GetValueOrDefault(entry.TargetId) || !previous.SequenceEqual(current);
        }

        private bool TeamWiped => battle.Result?.Outcome is BattleOutcome.PartyDefeated or BattleOutcome.MutualDefeat;

        private void SpeakResult()
        {
            if (curtainCallUntil > 0) return;
            GameAudio.EndBattleMusic(this);
            double now = Time.unscaledTimeAsDouble;
            commentary.Result(battle.Result.Outcome, now);
            curtainCallUntil = now + 1.85;
        }

        private void FinishTeamWipe()
        {
            SpeakResult();
            SettleBattle();
            phase = Phase.Settlement;
            if (adventure is { IsInspection: false })
                AdventureFlow.EndWipedRoute();
            topBar.SetEnabled(false);
            endingTeamWipe = true;
        }

        private void SettleBattle()
        {
            TheatreAudience.Battle(false);
            if (battle.Result.Outcome == BattleOutcome.Victory && commentary.HuntVictoryCue is { } victoryCue)
                TheatreAudience.Discuss(AudienceTopic.HuntResult, victoryCue);
            if (TeamWiped)
                GameAudio.Play(SoundCue.ResultPartyWipe);
            else if (battle.Result.Outcome == BattleOutcome.Victory)
                GameAudio.Play(preparedEnemies.Any(e => e.Character.Rank == EnemyRank.Boss)
                    ? SoundCue.ResultBossVictory : SoundCue.ResultVictory);
            result = battle.Result;
            if (result.Outcome != BattleOutcome.Victory)
            {
                if (!run.TrySettle(result, out _) || adventure != null && !adventure.SettleBattle(result))
                    throw new InvalidOperationException("The battle loss could not be settled.");
                return;
            }

            if (!run.TryFinishBattle(result, out var loot))
                throw new InvalidOperationException("The active replay could not be settled.");
            var standaloneBoss = adventure == null
                ? preparedEnemies.FirstOrDefault(e => e.Character.Rank == EnemyRank.Boss) : null;
            int gold;
            if (adventure == null)
            {
                var kind = standaloneBoss != null ? NodeKind.Boss :
                    preparedEnemies.Any(e => e.Character.Rank == EnemyRank.Elite) ? NodeKind.EliteBattle : NodeKind.NormalBattle;
                int floor = gameObject.scene.name switch
                {
                    "WhisperingGraveyard" => 2,
                    "ClockworkCapital" => 3,
                    "BloodMoonHunt" => 4,
                    _ => 1
                };
                gold = AdventureRun.RollBattleGold(result.Outcome, kind, draftRandom, floor);
            }
            else if (!adventure.SettleBattle(result, out gold))
                throw new InvalidOperationException("The route encounter could not be settled.");

            int totalGold = (int)Math.Min(int.MaxValue - run.Gold, (long)result.GoldEarned + gold);
            if (standaloneBoss != null && standaloneBoss.Character.Id != BloodMoonHunt.King)
            {
                var spoils = BossSpoils.Roll(standaloneBoss.Character.Id, content.StartingEquipment.Concat(content.SkillBooks), draftRandom);
                standaloneChoices = spoils.Choices;
                if (BloodMoonHunt.IsBoss(standaloneBoss.Character.Id))
                {
                    standaloneRegularLoot = new BattleEquipmentChoices(spoils.Equipment);
                    victoryRewards = new BattleRewards(totalGold, loot);
                }
                else victoryRewards = new BattleRewards(totalGold, loot.Concat(spoils.Equipment));
            }
            else victoryRewards = adventure != null ? adventure.RecordBattleRewards(totalGold, loot) : new BattleRewards(totalGold, loot);
        }

        private bool HasActiveAnimation(double now, bool allowSignatureOverlap = false) => actionPlayback != null ||
            impactEffects.Any(effect => !effect.IsFeedback && (!allowSignatureOverlap || effect.BlocksNextAction) && effect.ActiveAt(now)) ||
            dockEffects.Any(effect => effect.ActiveAt(now)) ||
            roundEffects.Any(effect => !effect.AtRoundStart && effect.ActiveAt(now)) ||
            battleSprites.Values.Any(sprite => sprite.panel != null && sprite.IsReactingAt(now));

        private float AnimationScale => Mathf.Max(0.05f, attackAnimationTimeScale);

        private Texture2D EffectArt(BattleEvent entry) =>
            entry.VisualCue != BattleVisualCue.None && entry.ActorId != null && appearances.TryGetValue(entry.ActorId, out var actor)
                ? content.BattleEffectFor(actor.Character.Id, entry.VisualCue) : null;

        private Texture2D AttackPose(CharacterDefinition actor, BattleEvent entry)
        {
            if (BloodMoonHunt.IsBoss(actor.Id) && actor.EnemyBehavior?.Actions is { Count: >= 3 } moves)
            {
                if (entry.ActionName == moves[2].Name)
                    return Resources.Load<Texture2D>("Hunt/" + actor.Id.Substring(5) + "-Finisher-8f");
                if (entry.ActionName == moves[1].Name || entry.ActionName.EndsWith("·蓄力"))
                    return content.BattleSpecialFor(actor.Id, BattleVisualCue.GraveyardSpecial);
                return content.BattleAttackFor(actor.Id);
            }
            return content.BattleSpecialFor(actor.Id, entry.VisualCue);
        }

        private Texture2D SignatureFor(BattleEvent entry) =>
            entry.SkillBookId == null && entry.AttackReach != AttackReach.Unspecified &&
            entry.ActionKind == ActionKind.Attack && entry.ActorId != null && entry.ActorId != entry.TargetId &&
            appearances.TryGetValue(entry.ActorId, out var actor)
                ? Resources.Load<Texture2D>("AttackEffects/" + actor.Character.Id) : null;

        private bool QueueEquipmentEffect(BattleEvent entry, double now)
        {
            if (entry.Equipment == EquipmentEffect.None) return false;
            DisplayProcs?.Equipment(entry, now);
            var atlas = EquipmentEffectArt.For(entry.Equipment);
            if (atlas == null) return false;

            string target = entry.Equipment == EquipmentEffect.WindGlove ? entry.ActorId : entry.TargetId;
            if (target == null) return false;
            // Several doses or stacked copies can resolve together. Keep one readable cue per item and unit.
            if (impactEffects.Any(effect => effect.Equipment == entry.Equipment &&
                effect.TargetId == target && effect.ActiveAt(now))) return true;
            int lane = impactEffects.Count(effect => effect.Equipment != EquipmentEffect.None &&
                effect.TargetId == target && effect.ActiveAt(now));
            var icon = content.StartingEquipment.FirstOrDefault(item => item.Effect == entry.Equipment);
            impactEffects.Add(new BattleEffectPlayback(target, atlas, now, AnimationScale,
                equipment: entry.Equipment, icon: icon == null || entry.VisualCue == BattleVisualCue.RoundEndTransfer
                    ? null : content.IconFor(icon.Id), equipmentLane: lane));
            return true;
        }

        private void QueueSkillEffect(BattleEvent entry, double now)
        {
            if (entry.SkillBookId == null || entry.TargetId == null || entry.ActorEnergy.HasValue || entry.Detail == "未命中")
                return;
            DisplayProcs?.Spell(entry, now);
            var atlas = content.SkillEffectFor(entry.SkillBookId, entry.VisualCue);
            if (atlas == null)
                return;
            if (impactEffects.Any(effect => effect.SkillBookId == entry.SkillBookId &&
                effect.TargetId == entry.TargetId && effect.ActiveAt(now)))
                return;
            // The cloud gathers over the caster. The bolt hits the enemies on the following round.
            if (EquipmentDefinition.ArtworkId(entry.SkillBookId) == "skill-book-30" && entry.Kind == BattleEventKind.SkillVisual)
                atlas = Resources.Load<Texture2D>("ThunderGathering");
            impactEffects.Add(new BattleEffectPlayback(entry.TargetId, atlas, now, AnimationScale, entry.SkillBookId));
        }

        private bool BeginAction(BattleEvent entry, double now)
        {
            if (entry.ActorId == null || !appearances.TryGetValue(entry.ActorId, out var appearance))
                return false;

            var character = appearance.Character;
            var sprite = battleSprites.GetValueOrDefault(entry.ActorId);
            if (sprite?.panel == null)
                sprite = null;
            Texture2D walking = null;
            Texture2D projectile = null;
            Texture2D fragments = null;
            IReadOnlyList<BattleEvent> projectileHits = null;
            Texture2D signatureProjectile = null;
            bool isArrow = character.Profession == Profession.Archer || character.Id is BloodMoonHunt.Twins or "EnemyForkFisher" or "DeepSeaWhisper" ||
                character.Trait == CharacterTrait.EnemyDeckSailor;
            bool isSweep = entry.Kind == BattleEventKind.Action && entry.SkillBookId != null && entry.ActionKind == ActionKind.Attack;
            if (entry.ActionKind == ActionKind.Attack && entry.ActorId != entry.TargetId)
            {
                if (isSweep)
                    (projectile, fragments) = content.SkillProjectileFor(entry.SkillBookId);
                if (projectile != null)
                {
                    isArrow = fragments == null;
                    projectileHits = roundEvents.Skip(eventIndex)
                        .TakeWhile((hit, offset) => offset == 0 || hit.Kind != BattleEventKind.Action)
                        .Where(hit => hit.ActorId == entry.ActorId && hit.SkillBookId == entry.SkillBookId &&
                            hit.ActionKind == ActionKind.Attack)
                        .ToArray();
                }
                else if (entry.AttackReach == AttackReach.Melee)
                    walking = content.BattleWalkFor(character.Id) ?? (sprite?.UsesPortrait == true ? sprite.Sheet : null);
                else if (!isSweep)
                {
                    string projectileId = entry.VisualCue == BattleVisualCue.PiercingArrow &&
                        copiedTraits.TryGetValue(entry.ActorId, out var source) ? source.Id : character.Id;
                    projectile = content.AuthoredProjectileFor(projectileId);
                    if (projectile == null && !DockEnemyEffectPlayback.Supports(entry.VisualCue) && EffectArt(entry) == null)
                        signatureProjectile = SignatureFor(entry);
                    if (signatureProjectile == null)
                        projectile ??= content.ProjectileFor(character);

                    if (projectile != null && entry.VisualCue is BattleVisualCue.AdmiralBroadside or BattleVisualCue.PiercingArrow)
                        projectileHits = roundEvents.Skip(eventIndex)
                            .TakeWhile((hit, offset) => offset == 0 || hit.Kind != BattleEventKind.Action)
                            .Where(hit => hit.ActorId == entry.ActorId && hit.VisualCue == entry.VisualCue)
                            .ToArray();
                }
            }
            bool hasProjectile = projectile != null || signatureProjectile != null;
            if (sprite == null && !hasProjectile)
                return false;

            var book = entry.ActorEnergy.HasValue ? content.SkillBooks.FirstOrDefault(skill => skill.Id == EquipmentDefinition.ArtworkId(entry.SkillBookId)) : null;
            var pose = book?.SkillEffect switch
            {
                SkillEffect.WarCry or SkillEffect.SweepNextAttack or SkillEffect.StoneGuard or SkillEffect.GoldenBell => ActionKind.Shield,
                not null => ActionKind.Heal,
                _ => entry.ActionKind
            };
            int runOffset = 0;
            if (walking != null && unitCards.TryGetValue(entry.ActorId, out var attacker) &&
                unitCards.TryGetValue(entry.TargetId, out var defender))
                runOffset = RetroBattle.MeleeOffset(attacker, defender);
            actionPlayback = new BattleActionPlayback(sprite, pose, walking, runOffset, projectile, fragments, isArrow, entry, projectileHits,
                now, AnimationScale, AttackPose(character, entry),
                DockEnemyEffectPlayback.Supports(entry.VisualCue) || EffectArt(entry) != null ||
                entry.SkillBookId != null && book?.SkillEffect != SkillEffect.SweepNextAttack,
                entry.VisualCue == BattleVisualCue.CrossbowCritical, cannon: character.Trait == CharacterTrait.EnemyBlockadeAdmiral,
                piercingParticle: piercingArrowParticle,
                releaseSound: BattleSounds.Release(entry, character, hasProjectile, isArrow),
                signatureProjectile: signatureProjectile);
            if (walking != null) GameAudio.Play(BattleSounds.Step(character), .34f);
            visualAction = entry;
            waitingForImpact = true;
            return true;
        }

        private void ClearAction()
        {
            actionPlayback?.Clear();
            actionPlayback = null;
            waitingForImpact = false;
        }

        private void ClearImpactEffects()
        {
            foreach (var effect in impactEffects)
                effect.Clear();
            impactEffects.Clear();
            foreach (var effect in dockEffects)
                effect.Clear();
            dockEffects.Clear();
            foreach (var effect in roundEffects)
                effect.Clear();
            roundEffects.Clear();
            foreach (var numbers in floatingNumbers)
                numbers.RemoveFromHierarchy();
            floatingNumbers.Clear();
        }

        private void Narrate(BattleEvent entry)
        {
            if (entry.TargetId == null || !appearances.TryGetValue(entry.TargetId, out var target)) return;
            string actor = entry.ActorId != null && appearances.TryGetValue(entry.ActorId, out var source) ? source.Character.Name : null;
            bool partyActor = actor != null && sides.TryGetValue(entry.ActorId, out var side) && side == Side.Party;
            bool partyTarget = sides[entry.TargetId] == Side.Party;
            TheatreAudience.Observe(entry, actor, target.Character.Name, partyActor, partyTarget,
                target.MaximumHealth, statuses.GetValueOrDefault(entry.TargetId));
            commentary.Observe(entry, actor, target.Character.Name, partyActor, partyTarget,
                health.GetValueOrDefault(entry.TargetId), shields.GetValueOrDefault(entry.TargetId),
                statuses.GetValueOrDefault(entry.TargetId), Time.unscaledTimeAsDouble,
                entry.Kind == BattleEventKind.Action && entry.SkillBookId != null
                    ? content.SkillBooks.FirstOrDefault(book => book.Id == EquipmentDefinition.ArtworkId(entry.SkillBookId))?.SkillEffect ?? SkillEffect.None
                    : SkillEffect.None);
        }

        private void ApplyLoadout(BattleLoadout loadout)
        {
            if (!run.TryApplyBattleLoadout(battle.Id, loadout))
                throw new InvalidOperationException("Battle equipment no longer matches the party inventory.");
            battleLoadout = loadout;
        }

        private void Render()
        {
            Vector2? previousInspection = inspectedPortrait != null ? inspectionPointer : null;
            HideCharacterDetails();
            statusTooltip.Hide();
            HideEquipmentTooltip();
            root.Clear();
            unitCards.Clear();
            energyBars.Clear();
            Array.Clear(apronAnchors, 0, apronAnchors.Length);
            root.style.backgroundColor = stage == null ? PrototypeStyle.Background : Color.clear;
            root.style.color = PrototypeStyle.Ink;

            if (stage == null)
            {
                var backdrop = new VisualElement { name = "battle-background", pickingMode = PickingMode.Ignore };
                PrototypeStyle.Fill(backdrop);
                if (battleBackground != null)
                {
                    backdrop.style.backgroundImage = new StyleBackground(battleBackground);
                    backdrop.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                    backdrop.style.unityBackgroundImageTintColor = new Color(0.78f, 0.78f, 0.78f, 1f);
                }
                root.Add(backdrop);
            }

            tellerView ??= new BattleTellerView(stage, speechParchment);
            root.Add(tellerView);

            bool defeat = phase == Phase.Settlement && victoryRewards == null;
            bool setup = !FailedBeforeFinalBoss && (phase == Phase.Preparation || defeat);
            topBar = new RunTopBar(root, run, content, setup ? OpenPartyEditor : null, actions: BattleControls(defeat),
                settingsChanged: SetSettingsOpen, modalRoot: document,
                openEnemyEditor: setup && content.EnemyRoster.Count > 0 && adventure == null ? OpenEnemyEditor : null,
                codexChanged: SetCodexOpen);
            root.Add(topBar);
            var page = new ScrollView { name = "prototype", verticalScrollerVisibility = ScrollerVisibility.Hidden };
            page.style.flexGrow = 1;
            page.style.minHeight = 0;
            page.verticalScroller.valueChanged += _ => HideEquipmentTooltip();
            page.contentContainer.style.flexGrow = 1;
            page.contentContainer.style.paddingTop = 8;
            page.contentContainer.style.paddingLeft = page.contentContainer.style.paddingRight =
                stage == null ? new Length(22) : Length.Percent(stage.HasDockHouse ? 7.5f : 3.5f);
            root.Add(page);
            if (adventure?.PayrollDepartures.Count > 0)
                page.Add(PrototypeStyle.Text("因欠薪离队 · " + string.Join("、", adventure.PayrollDepartures), 16, PrototypeStyle.Accent));
            if (FailedBeforeFinalBoss)
                page.Add(PrototypeStyle.Text(adventure.Current.Message, 18, PrototypeStyle.Accent));

            var arena = new VisualElement { name = "battlefield" };
            arena.style.marginTop = StyleKeyword.Auto;
            arena.style.flexShrink = 0;
            bool showEnemies = battle != null || phase == Phase.Preparation && CanPreviewEnemies();
            int largestEnemy = showEnemies ? (battle?.Formation ?? preparedEnemies)
                .Where(unit => unit.Side == Side.Enemy).Select(unit => unit.Character.PositionSlots).DefaultIfEmpty(1).Max() : 1;
            float portraitHeight = PortraitHeight(largestEnemy);
            var opposingLines = PrototypeStyle.Row();
            opposingLines.style.alignItems = Align.Stretch;
            var partyLine = BuildLine(Side.Party, portraitHeight);
            opposingLines.Add(partyLine);
            var divider = PrototypeStyle.Text("◆", 11, PrototypeStyle.Accent);
            divider.style.width = 24;
            divider.visible = showEnemies;
            PrototypeStyle.Middle(divider);
            formationDivider = divider;
            opposingLines.Add(divider);
            opposingLines.Add(BuildLine(Side.Enemy, portraitHeight, showEnemies));
            arena.Add(opposingLines);
            var apron = BuildApron(previousInspection, partyLine);
            battleFooter = apron;
            apron.style.opacity = divider.style.opacity = entrance.HudOpacity;
            arena.Add(apron);
            stageAnchor = opposingLines.Q("combatant-portrait");
            actionLayer = new VisualElement { name = "battle-action-layer", pickingMode = PickingMode.Ignore };
            PrototypeStyle.Fill(actionLayer);
            arena.Add(actionLayer);
            entranceLayer = new VisualElement { name = "battle-entrance-layer", pickingMode = PickingMode.Ignore };
            PrototypeStyle.Fill(entranceLayer);
            entranceLayer.style.overflow = Overflow.Hidden;
            arena.Add(entranceLayer);
            page.Add(arena);
            if (entrance.Active)
                entrance.Show(PlaybackNow, entranceLayer, unitCards, PlaybackRate);

            // A falling meteor can extend above the arena without changing the scrollable area.
            meteorLayer = new VisualElement { name = "battle-meteor-layer", pickingMode = PickingMode.Ignore };
            PrototypeStyle.Fill(meteorLayer);
            meteorLayer.style.top = RunTopBar.Height;
            meteorLayer.style.overflow = Overflow.Hidden;
            root.Add(meteorLayer);

            if (stage != null)
            {
                var clearance = new VisualElement { name = "audience-clearance", pickingMode = PickingMode.Ignore };
                clearance.style.height = Length.Percent(AudienceForeground.ClearancePercent);
                clearance.style.flexShrink = 0;
                if (stage.HasDockHouse)
                {
                    // The seated figures scale with the viewport, while the apron gap is in panel points.
                    // Raise the whole line on taller screens so the props clear the front row.
                    clearance.RegisterCallback<GeometryChangedEvent>(_ =>
                        clearance.style.minHeight = Mathf.Max(0, root.layout.height * .21f - AudienceGap));
                }
                root.Add(clearance);
            }
            numberLayer = new VisualElement { name = "battle-number-layer", pickingMode = PickingMode.Ignore };
            PrototypeStyle.Fill(numberLayer);
            numberLayer.style.top = RunTopBar.Height;
            root.Add(numberLayer);
            if (defeat)
            {
                page.SetEnabled(false);
                if (TeamWiped) topBar.SetEnabled(false);
                if (!endingTeamWipe) RenderDefeat();
            }
            else if (phase == Phase.Settlement)
            {
                page.SetEnabled(false);
                if (gardenBloom == null) RenderVictory();
            }
        }

        private VisualElement BattleControls(bool defeat)
        {
            var controls = PrototypeStyle.Row("battle-controls");
            controls.style.alignItems = Align.Center;
            controls.style.flexShrink = 0;
            controls.style.marginLeft = 7;
            if (phase == Phase.Preparation)
            {
                if (FailedBeforeFinalBoss)
                    controls.Add(PrototypeStyle.Button("返回主菜单", "payroll-return",
                        () => PrototypeSceneMenu.OpenScene("MainMenu"), true));
                else if (adventure?.NeedsFinalPayroll == true)
                    controls.Add(PrototypeStyle.Button("战前结薪", "start", ShowFinalPayroll, true));
                else if (AutoStarts)
                    controls.Add(PrototypeStyle.Text("请先为在场队员安排站位", 13, PrototypeStyle.Accent));
                else
                {
                    var start = PrototypeStyle.Button("开始战斗", "start", StartBattle, true);
                    start.SetEnabled(run.CanStartBattle);
                    controls.Add(start);
                }
                return controls;
            }

            var label = PrototypeStyle.Text(phase switch
            {
                Phase.Entering => "入场",
                Phase.Playback => $"第 {battle.Round} 回合",
                _ => "战斗结算"
            }, 13, PrototypeStyle.Accent);
            label.name = "battle-phase";
            label.AddToClassList("toy-inset");
            label.style.marginRight = 6;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            controls.Add(label);
            if (phase is Phase.Entering or Phase.Playback)
            {
                var speed = PrototypeStyle.Button($"倍速 {playbackSpeed}×", "battle-speed", null);
                speed.AddToClassList(playbackSpeed == 2 ? "toy-coral" : "toy-button");
                speed.clicked += () =>
                {
                    playbackAtOrigin = PlaybackNow;
                    clockOrigin = Time.unscaledTimeAsDouble;
                    playbackSpeed = playbackSpeed == 1 ? 2 : 1;
                    speed.text = $"倍速 {playbackSpeed}×";
                    speed.EnableInClassList("toy-button", playbackSpeed != 2);
                    speed.EnableInClassList("toy-coral", playbackSpeed == 2);
                };
                speed.tooltip = "切换 1 倍或 2 倍战斗播放速度";
                controls.Add(speed);
            }
            if (defeat)
            {
                if (adventure == null)
                    controls.Add(PrototypeStyle.Button("重置演练", "reset", () => ResetDemo(reroll: true), true));
                else
                    controls.Add(PrototypeStyle.Button("返回事件选择", "return-event-select", AdventureFlow.ReturnFromNode));
            }
            return controls;
        }

        private void SetSettingsOpen(bool open)
        {
            settingsOpen = open;
            if (open)
            {
                HideCharacterDetails();
                statusTooltip.Hide();
                HideEquipmentTooltip();
            }
            else if (phase == Phase.Settlement && victoryRewards != null && gardenBloom == null &&
                !HasUnclaimedVictoryRewards && root.Q("continue-after-ratings") == null)
                ContinueVictory();
        }

        // The handbook may open on top of the codex. Only the overlay that
        // actually stopped this clock may resume it.
        internal bool BeginReadingHelp()
        {
            if (codexOpenedAt.HasValue) return false;
            SetCodexOpen(true);
            return true;
        }

        internal void EndReadingHelp() => SetCodexOpen(false);

        private void SetCodexOpen(bool open)
        {
            if (open)
                codexOpenedAt = Time.unscaledTimeAsDouble;
            else if (codexOpenedAt is double opened)
            {
                clockOrigin += Time.unscaledTimeAsDouble - opened;
                codexOpenedAt = null;
            }
        }

        private void OpenPartyEditor()
        {
            if (phase != Phase.Preparation && phase != Phase.Settlement)
                return;

            ClearEntranceForEditing();
            statusTooltip.Hide();
            HideEquipmentTooltip();
            root.Q<RunTopBar>().EditParty(RenderPreparation, () => partyEdited = true);
        }

        private void OpenEnemyEditor()
        {
            if (phase != Phase.Preparation && phase != Phase.Settlement)
                return;

            ClearEntranceForEditing();
            statusTooltip.Hide();
            HideEquipmentTooltip();
            root.Q<RunTopBar>().EditParty(() =>
            {
                preparedEnemies = enemyRun.CaptureFormation(Side.Enemy);
                DressBattleStage();
                RenderPreparation();
            }, () =>
            {
                editedEnemyEncounters.Add(encounter);
                enemyEntranceScheduled = false;
            }, enemyRun);
        }

        private void ClearEntranceForEditing()
        {
            if (entrance.EnemyEntrancePending)
                enemyEntranceScheduled = false;
            entrance.Clear(unitCards);
        }

        private bool CanPreviewEnemies() =>
            run.GraveScout || run.Members.Any(member => member.Health > 0 && member.Character.Trait == CharacterTrait.RevealEnemies);

        private static float PortraitHeight(int slots) => 174 + (slots - 1) * 28;

        private VisualElement BuildLine(Side side, float portraitHeight, bool showUnits = true)
        {
            bool isParty = side == Side.Party;
            var line = new VisualElement();
            line.style.flexGrow = 1;
            line.style.flexBasis = 0;
            line.style.minWidth = 0;
            if (!showUnits)
                return line;

            var positions = PrototypeStyle.Row(isParty ? "party-positions" : "enemy-positions");
            for (int index = 0; index < Rules.Positions; index++)
            {
                int slot = isParty ? Rules.Positions - index : index + 1;
                var card = PositionCard(side, slot, portraitHeight);
                int width = isParty ? 1 : card?.PositionSlots ?? 1;
                var slotView = (VisualElement)card ?? new VisualElement { pickingMode = PickingMode.Ignore };
                slotView.name = $"{(isParty ? "party" : "enemy")}-position-{slot}";
                slotView.style.flexGrow = width;
                slotView.style.flexBasis = 0;
                slotView.style.minWidth = 0;
                slotView.style.marginLeft = slotView.style.marginRight = 4;
                positions.Add(slotView);
                index += width - 1;
            }
            line.Add(positions);
            return line;
        }

        private BattleUnitCard PositionCard(Side side, int position, float portraitHeight)
        {
            bool preparing = battle == null;
            string id;
            CharacterDefinition character;
            int currentHealth;
            int maximumHealth;
            if (preparing && side == Side.Party)
            {
                var member = run.Members.FirstOrDefault(candidate => candidate.Position == position);
                id = member?.Id;
                character = member?.Character;
                currentHealth = member?.Health ?? 0;
                maximumHealth = member?.EffectiveStats.Health ?? 0;
            }
            else
            {
                var unit = !preparing && side == Side.Enemy
                    ? presentedEnemies.GetValueOrDefault(position)
                    : (preparing ? preparedEnemies : battle.Formation)
                        .FirstOrDefault(candidate => candidate.Side == side && candidate.Position == position);
                id = unit?.Id;
                var appearance = id != null && !preparing ? appearances[id] : (unit?.Character, unit?.Stats.Health ?? 0);
                character = appearance.Item1;
                currentHealth = unit == null ? 0 : preparing ? unit.Health : health[id];
                maximumHealth = appearance.Item2;
            }

            if (id == null)
                return null;

            int shield = !preparing && phase != Phase.Settlement ? shields.GetValueOrDefault(id) : 0;
            BattleSpriteView sprite = null;
            var sheet = content.BattleSpriteFor(character?.Id);
            var illustration = sheet ?? content.BattlePortraitFor(character?.Id);
            if (illustration != null)
            {
                if (!battleSprites.TryGetValue(id, out sprite) || sprite.Sheet != illustration)
                    battleSprites[id] = sprite = new BattleSpriteView(illustration, content.BattleAttackFor(character.Id),
                        character.Profession, position, side == Side.Enemy, stage, usesPortrait: sheet == null, fallSound: BattleSounds.Fall(character),
                        auraId: character.IsSuper ? character.Id : null, rigId: character.Id);
                sprite.Figure.Performer = new DockSet.Player(side == Side.Enemy, content.BattleWalkFor(character.Id), sheet,
                    rig: sprite.Figure.Rig?.Art);
                sprite.style.top = 5 + portraitHeight - PortraitHeight(character.PositionSlots);
                sprite.RemoveFromHierarchy();
            }
            var card = new BattleUnitCard(side, position, id, character, content.PortraitFor(character?.Id),
                maximumHealth, currentHealth, shield, PlaybackNow, portraitHeight,
                statusIcon: content.StatusIcon, battleSprite: sprite, statusTooltip: statusTooltip,
                badgesAboveName: stage != null && side == Side.Party);
            card.Refresh(currentHealth, shield, PlaybackNow, statuses.GetValueOrDefault(id),
                phase == Phase.Settlement ? null : countdowns.GetValueOrDefault(id));
            unitCards[id] = card;
            return card;
        }

        private const float EquipmentSlotsHeight = 44;
        private const float AudienceGap = 99;

        // The party's loadout lives on the stage lip under each actor, with the footlights above the props.
        private VisualElement BuildApron(Vector2? previousInspection, VisualElement partyLine)
        {
            var apron = PrototypeStyle.Row("battle-apron");
            apron.style.alignItems = Align.Stretch;
            apron.style.flexShrink = 0;
            // Keep the actor foot line fixed. Leave 99 points above the seat backs for the seated cast.
            const float apronHeight = FootlightRow.Height + FootlightRow.BottomGap + EquipmentSlotsHeight;
            apron.style.height = apronHeight;
            apron.style.marginTop = stage == null ? 2 : 108 - apronHeight - AudienceGap;
            apron.style.marginBottom = stage == null ? 14 : AudienceGap;

            var members = run.Members;
            var inventory = run.Inventory;
            var cards = PrototypeStyle.Row("equipment-positions");
            cards.style.flexGrow = 1;
            cards.style.flexBasis = 0;
            cards.style.minWidth = 0;
            cards.style.alignItems = Align.Stretch;
            for (int position = Rules.Positions; position >= 1; position--)
            {
                string id = battle == null
                    ? members.FirstOrDefault(member => member.Position == position)?.Id
                    : battle.Formation.FirstOrDefault(unit => unit.Side == Side.Party && unit.Position == position)?.Id;
                var member = members.FirstOrDefault(entry => entry.Id == id);
                var character = phase != Phase.Preparation && id != null && appearances.TryGetValue(id, out var appearance)
                    ? appearance.Character : member?.Character;
                var equipment = id != null && battleLoadout != null && battleLoadout.Slots.TryGetValue(id, out var slots)
                    ? slots : member?.EquipmentIds;
                var skills = member == null ? Array.Empty<SkillBookDefinition>() :
                    member.LearnedSkills.Take(member.SkillSlotCount).ToArray();
                cards.Add(EquipmentCard(position, id, character, equipment, inventory, skills, previousInspection, member?.BonusEnergy ?? 0));
            }
            apron.Add(cards);
            // Match the party line exactly so every lamp run stays under its actor whatever the divider measures.
            partyLine.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                if (!(partyLine.layout.width > 0)) return;
                cards.style.flexGrow = 0;
                cards.style.flexShrink = 0;
                cards.style.flexBasis = partyLine.layout.width;
            });
            var aisle = new VisualElement { pickingMode = PickingMode.Ignore };
            aisle.style.width = 24;
            apron.Add(aisle);
            var enemyLip = new VisualElement { pickingMode = PickingMode.Ignore };
            enemyLip.style.flexGrow = 1;
            enemyLip.style.flexBasis = 0;
            apron.Add(enemyLip);

            if (phase == Phase.Preparation)
            {
                var notes = new VisualElement { name = "apron-notes", pickingMode = PickingMode.Ignore };
                notes.AddToClassList("toy-inset");
                notes.style.position = Position.Absolute;
                notes.style.left = 4;
                notes.style.bottom = 2;
                foreach (var member in members.Where(member => !member.Position.HasValue))
                    notes.Add(ApronNote($"未布阵 · {member.Character.Name}"));
                if (run.HasRecruitmentVacancy && members.Count == Rules.Positions)
                    notes.Add(ApronNote("寻人启事成功召来援军后消耗。存活的援军会占用一个队伍名额。"));
                if (notes.childCount > 0)
                    apron.Add(notes);
            }
            return apron;

            static Label ApronNote(string text)
            {
                var note = PrototypeStyle.Text(text, 12, PrototypeStyle.Muted);
                note.style.textShadow = new TextShadow { offset = new Vector2(0, 1), blurRadius = 3, color = Color.black };
                return note;
            }
        }

        private VisualElement EquipmentCard(int position, string id, CharacterDefinition character,
            IReadOnlyList<string> equipment, IReadOnlyList<EquipmentInstance> inventory,
            IReadOnlyList<SkillBookDefinition> skills, Vector2? previousInspection, int bonusEnergy)
        {
            var card = new VisualElement { name = $"equipment-position-{position}" };
            card.style.flexGrow = 1;
            card.style.flexBasis = 0;
            card.style.minWidth = 0;
            card.style.marginLeft = card.style.marginRight = 4;
            card.style.alignItems = Align.Center;
            card.pickingMode = PickingMode.Ignore;
            if (id == null) return card;

            var equippedItems = new EquipmentDefinition[equipment?.Count ?? Rules.EquipmentSlots];
            var disabledSlots = new bool[equippedItems.Length];
            var slots = new VisualElement { name = "equipment-slots", pickingMode = PickingMode.Ignore };
            slots.style.width = Length.Percent(100);
            slots.style.maxWidth = 100;
            slots.style.height = EquipmentSlotsHeight;
            slots.style.flexShrink = 0;
            for (int slot = 0; slot < equippedItems.Length; slot++)
            {
                var held = inventory.FirstOrDefault(item => item.Id == equipment?[slot])?.Definition;
                equippedItems[slot] = held;
                bool disabled = phase == Phase.Playback && held != null && battleLoadout?.Disabled.Contains(equipment[slot]) == true;
                disabledSlots[slot] = disabled;
                slots.Add(EquipmentTile(slot, position, held, disabled));
            }
            slots.RegisterCallback<GeometryChangedEvent>(_ => PlaceEquipmentSlots(slots));

            var energy = phase != Phase.Preparation && partyEnergy.TryGetValue(id, out var current)
                ? current : BattleEnergy.Full(equippedItems.Where(item => item != null), bonusEnergy, character);
            var lamps = new FootlightRow(energy, litFootlights.TryGetValue(id, out int lit) ? lit : -1, paintFallback: stage == null);
            litFootlights[id] = energy.Remaining;
            energyBars[id] = lamps;
            card.Add(lamps);
            card.Add(slots);
            apronAnchors[position - 1] = (slots, lamps);

            // The actor on stage stands in for the old roster portrait.
            if (unitCards.TryGetValue(id, out var actor))
            {
                var portrait = actor.AddInspectionTarget($"equipment-portrait-{position}");
                if (phase == Phase.Playback)
                    RegisterCharacterInspection(portrait, position, id, character, equippedItems, disabledSlots, skills, previousInspection);
            }
            return card;
        }

        private void PaintEnergy(string id, BattleEnergy energy)
        {
            if (id == null) return;
            if (energyBars.TryGetValue(id, out var lamps))
                lamps.Paint(energy);
            litFootlights[id] = energy.Remaining;
        }

        private static void PlaceEquipmentSlots(VisualElement slots)
        {
            int columns = Mathf.Min(3, slots.childCount);
            const float gap = 4;
            float width = slots.layout.width;
            if (columns == 0 || !(width > (columns - 1) * gap)) return;
            float size = Mathf.Min(28, (width - (columns - 1) * gap) / columns);
            float pixelsPerPoint = slots.panel.scaledPixelsPerPoint;
            // Whole device pixels keep the icon fill and its absolute slot the same size.
            float Snap(float length) => Mathf.Round(length * pixelsPerPoint) / pixelsPerPoint;
            float empty = Snap(Mathf.Min(12, size));
            for (int first = 0; first < slots.childCount; first += 3)
            {
                int row = first / 3;
                int count = Mathf.Min(3, slots.childCount - first);
                float tile = Snap(row == 0 ? size : size * .9f);
                float packed = 0;
                for (int column = 0; column < count; column++)
                    packed += SlotWidth(first + column, tile);
                float rowGap = Mathf.Min(gap, Mathf.Max(0, width - packed) / Mathf.Max(1, count - 1));
                float span = packed + (count - 1) * rowGap;

                // Balance a sparse row around its props while leaving the open slots in their original order.
                float center = span * .5f;
                if (slots.childCount <= 3)
                {
                    float left = span, right = 0, next = 0;
                    for (int column = 0; column < count; column++)
                    {
                        int index = first + column;
                        float slotWidth = SlotWidth(index, tile);
                        if (!slots[index].ClassListContains("equipment-slot-empty"))
                        {
                            left = Mathf.Min(left, next);
                            right = next + slotWidth;
                        }
                        next += slotWidth + rowGap;
                    }
                    if (right > left) center = (left + right) * .5f;
                }

                float stride = size + gap;
                float offset = row == 0 ? 0 : count == 1 ? -.5f * stride : count == 3 ? .1f * size : 0;
                float x = Mathf.Clamp(width * .5f - center + offset, 0, Mathf.Max(0, width - span));
                for (int column = 0; column < count; column++)
                {
                    int index = first + column;
                    float slotWidth = SlotWidth(index, tile);
                    var style = slots[index].style;
                    style.width = slotWidth;
                    style.height = tile;
                    style.left = x;
                    // A single row sits in the mist, leaving the foreground free for the audience.
                    style.bottom = slots.childCount <= 3
                        ? Snap((EquipmentSlotsHeight - tile) * .5f + 4)
                        : 2 + Snap(16) * row;
                    x += slotWidth + rowGap;
                }
            }

            float SlotWidth(int index, float tile) =>
                slots[index].ClassListContains("equipment-slot-empty") ? empty : tile;
        }

        private VisualElement EquipmentTile(int index, int position, EquipmentDefinition item, bool disabled)
        {
            var view = new VisualElement { name = $"equipment-slot-{index + 1}" };
            view.style.position = Position.Absolute;
            if (item == null)
            {
                view.AddToClassList("equipment-slot-empty");
                view.pickingMode = PickingMode.Ignore;
                view.style.alignItems = Align.Center;
                view.style.justifyContent = Justify.Center;
                var mark = new VisualElement { name = "equipment-empty-mark", pickingMode = PickingMode.Ignore };
                mark.style.width = 4;
                mark.style.height = 4;
                mark.style.backgroundColor = (Color)new Color32(255, 244, 220, 89);
                mark.style.borderTopLeftRadius = mark.style.borderTopRightRadius =
                    mark.style.borderBottomLeftRadius = mark.style.borderBottomRightRadius = 2;
                view.Add(mark);
                stage?.MountProp(view, mark, null, false);
                return view;
            }

            var artwork = content.IconFor(item.Id);
            var icon = new EquipmentIcon(item, artwork, disabled: disabled);
            view.Add(icon);
            VisualElement seal = null;
            bool mounted = stage?.MountProp(view, icon, icon.Q<Image>(), disabled) == true;
            if (disabled && !mounted)
            {
                seal = new VisualElement { name = "equipment-sealed", pickingMode = PickingMode.Ignore };
                PrototypeStyle.Fill(seal);
                seal.generateVisualContent += context => PaintEquipmentSeal(context.painter2D, seal.contentRect);
                view.Add(seal);
            }
            RegisterEquipmentTooltip(view, item, artwork, disabled);
            if (mounted) return view;

            float offset = 0;
            view.schedule.Execute(() =>
            {
                float target = equipmentTooltipAnchor == view ? 0 :
                    2 * Mathf.Sin(Time.unscaledTime * 2.35f + index * 1.83f + position * 2.37f);
                offset = Mathf.MoveTowards(offset, target, Time.unscaledDeltaTime * 13);
                var lift = new Translate(0, offset);
                icon.style.translate = lift;
                if (seal != null) seal.style.translate = lift;
            }).Every(16);
            return view;
        }

        private static void PaintEquipmentSeal(Painter2D pen, Rect rect)
        {
            if (rect.width < 10 || rect.height < 10) return;
            var center = rect.center;
            float scale = Mathf.Min(rect.width, rect.height) / 28;
            for (int direction = -1; direction <= 1; direction += 2)
            {
                // Alternating square links cross the artwork while leaving the face of the prop visible.
                for (int link = -2; link <= 2; link++)
                {
                    Vector2 point = center + new Vector2(link * 4, direction * link * 4) * scale;
                    pen.strokeColor = (Color)new Color32(44, 43, 44, 240);
                    pen.lineWidth = 2.6f * scale;
                    pen.BeginPath();
                    pen.MoveTo(point - new Vector2(2, direction * 2) * scale);
                    pen.LineTo(point + new Vector2(2, direction * 2) * scale);
                    pen.Stroke();
                    pen.strokeColor = (Color)new Color32(158, 151, 144, 238);
                    pen.lineWidth = scale;
                    pen.BeginPath();
                    pen.MoveTo(point - new Vector2(1.5f, direction * 1.5f) * scale);
                    pen.LineTo(point + new Vector2(.6f, direction * .6f) * scale);
                    pen.Stroke();
                }
            }
            Vector2 At(float x, float y) => center + new Vector2(x, y) * scale;
            pen.strokeColor = (Color)new Color32(216, 161, 98, 255);
            pen.lineWidth = 1.2f * scale;
            pen.BeginPath();
            pen.MoveTo(At(-2, 0));
            pen.LineTo(At(-2, -3.5f));
            pen.LineTo(At(2, -3.5f));
            pen.LineTo(At(2, 0));
            pen.Stroke();

            pen.fillColor = (Color)new Color32(172, 111, 63, 255);
            pen.BeginPath();
            pen.MoveTo(At(-3.4f, -1));
            pen.LineTo(At(3.4f, -1));
            pen.LineTo(At(3.4f, 4));
            pen.LineTo(At(-3.4f, 4));
            pen.ClosePath();
            pen.Fill();
            pen.strokeColor = (Color)new Color32(72, 44, 29, 255);
            pen.lineWidth = scale;
            pen.BeginPath();
            pen.MoveTo(At(0, .5f));
            pen.LineTo(At(0, 2.5f));
            pen.Stroke();
        }

        private void RegisterEquipmentTooltip(VisualElement view, EquipmentDefinition item, Texture2D artwork, bool disabled = false)
        {
            view.RegisterCallback<PointerEnterEvent>(evt =>
            {
                if (evt.pointerType != UnityEngine.UIElements.PointerType.mouse)
                    return;
                HideEquipmentTooltip();
                equipmentTooltipAnchor = view;
                equipmentTooltip = new EquipmentTooltip(item, artwork, disabled: disabled);
                equipmentTooltip.ShowAbove(root, view);
            });
            view.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (equipmentTooltipAnchor == view)
                    HideEquipmentTooltip();
            });
        }

        private void HideEquipmentTooltip()
        {
            equipmentTooltip?.RemoveFromHierarchy();
            equipmentTooltip = null;
            equipmentTooltipAnchor = null;
        }

        private void RegisterCharacterInspection(VisualElement portrait, int position, string id, CharacterDefinition character,
            IReadOnlyList<EquipmentDefinition> equipment, IReadOnlyList<bool> disabledSlots, IReadOnlyList<SkillBookDefinition> skills, Vector2? previousInspection)
        {
            portrait.RegisterCallback<PointerEnterEvent>(evt =>
            {
                if (evt.pointerType == UnityEngine.UIElements.PointerType.mouse)
                    Show((Vector2)evt.position);
            });
            portrait.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (inspectedPortrait == portrait)
                    inspectionPointer = (Vector2)evt.position;
            });
            portrait.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (inspectedPortrait == portrait)
                    HideCharacterDetails();
            });
            if (previousInspection.HasValue)
                portrait.RegisterCallback<GeometryChangedEvent>(RestoreInspection);

            void RestoreInspection(GeometryChangedEvent evt)
            {
                portrait.UnregisterCallback<GeometryChangedEvent>(RestoreInspection);
                if (inspectedPortrait != null || !portrait.worldBound.Contains(previousInspection.Value))
                    return;
                var target = root.panel?.Pick(previousInspection.Value);
                if (target != null && (target == portrait || portrait.Contains(target)))
                    Show(previousInspection.Value);
            }

            void Show(Vector2 pointer)
            {
                HideCharacterDetails();
                inspectedPortrait = portrait;
                inspectedMember = id;
                inspectionPointer = pointer;
                var member = run.Members.FirstOrDefault(m => m.Id == id);
                var details = new BattleCharacterDetails(position, character, equipment, skills, content.IconFor,
                    member?.Trait ?? PlayerTrait.None, member?.Personality ?? character.Personality, disabledSlots, member?.SecondTrait ?? PlayerTrait.None);
                characterDetails = details;
                details.RegisterCallback<GeometryChangedEvent>(_ => details.PositionAt(root, portrait));
                root.Add(details);
                RefreshCharacterDetails();
                details.PositionAt(root, portrait);
            }
        }

        private void RefreshCharacterDetails()
        {
            if (characterDetails != null && inspectedMember != null && copiedTraits.TryGetValue(inspectedMember, out var source))
                characterDetails.ShowCopiedTrait(source);
            if (characterDetails == null || !partyStats.TryGetValue(inspectedMember, out var stats))
                return;
            characterDetails.Refresh(stats, health[inspectedMember], shields.GetValueOrDefault(inspectedMember),
                statuses.GetValueOrDefault(inspectedMember), phase == Phase.Settlement ? null : countdowns.GetValueOrDefault(inspectedMember));
        }

        private void HideCharacterDetails()
        {
            characterDetails?.RemoveFromHierarchy();
            characterDetails = null;
            inspectedPortrait = null;
            inspectedMember = null;
        }

        private IReadOnlyList<EquipmentDefinition> LootChoices =>
            adventure?.Current is { Resolved: false } visit ? visit.Rewards : standaloneChoices;

        private BattleEquipmentChoices RegularLoot => adventure?.Current?.Battle?.RegularEquipment ?? standaloneRegularLoot;

        private bool HasUnclaimedVictoryRewards => victoryRewards.HasUnclaimed || LootChoices.Count > 0 ||
            RegularLoot is { PicksRemaining: > 0 };

        private void ContinueVictory()
        {
            if (gardenBloom != null) return;
            var overlay = root.Q("victory-rewards");
            if (HasUnclaimedVictoryRewards)
            {
                if (overlay == null)
                    Render();
                else
                    RenderVictory();
                return;
            }

            AdventureFlow.AutoSaveResolvedVisit(adventure);
            HideEquipmentTooltip();
            overlay?.RemoveFromHierarchy();
            if (topBar.HasRewardFlights)
            {
                topBar.WhenRewardsArrive(ContinueVictory);
                return;
            }
            if (leavingVictory || settingsOpen)
                return;

            leavingVictory = true;
            if (finishEventBattle != null) finishEventBattle();
            else if (adventure == null) PrototypeSceneMenu.OpenStandalone("MainMenu");
            else AdventureFlow.ReturnFromNode();
        }

        private bool settlementEntering;

        private VisualElement SettlementPanel(string overlayId, string panelId, string title, bool victory)
        {
            HideEquipmentTooltip();
            var previous = root.Q(overlayId);
            settlementEntering = previous == null;
            previous?.RemoveFromHierarchy();
            var overlay = new VisualElement { name = overlayId };
            overlay.AddToClassList("retro-page");
            PrototypeStyle.Fill(overlay);
            overlay.style.top = RunTopBar.Height;
            int split = title.IndexOf(" · ", StringComparison.Ordinal);
            string heading = split < 0 ? title : title.Substring(0, split);
            string subtitle = split < 0 ? null : title.Substring(split + 3);
            var panel = SettlementArt.Stage(overlay, panelId, heading, subtitle, victory, settlementEntering);
            root.Add(overlay);
            return panel;
        }

        private void FinishSettlementPanel(VisualElement panel)
        {
            if (settlementEntering)
                SettlementArt.Reveal(panel);
        }

        private void AddBattleRatings(VisualElement parent)
        {
            if (adventure?.Current is { Kind: NodeKind.Boss, Battle: { Settled: true } })
                parent.Add(new FloorRatingChart(adventure));
            parent.Add(new BattleScoreboard(result?.Ratings ?? adventure?.Current?.Battle?.Ratings, content));
        }

        private void RenderVictory()
        {
            var panel = SettlementPanel("victory-rewards", "victory-panel", OutcomeText(BattleOutcome.Victory), victory: true);
            var (cast, rewards) = SettlementArt.Columns(panel, "战利品");
            AddBattleRatings(cast);

            var row = RewardRow();
            for (int i = 0; i < victoryRewards.Items.Count; i++)
            {
                int index = i;
                if (victoryRewards.Items[index] == null)
                    continue;
                ItemButton(row, victoryRewards.Items[index], "claim-loot-" + index,
                    () => victoryRewards.ClaimItem(run, index));
            }
            if (victoryRewards.Gold > 0)
                row.Add(RewardButton($"{victoryRewards.Gold} 金币", null, "claim-gold", new GoldRewardIcon(),
                    button => Claim(button, () => victoryRewards.ClaimGold(run))));
            var choices = LootChoices;
            var regular = RegularLoot;
            CharacterCodexProgress.RecordItems(victoryRewards.Items.Concat(choices)
                .Concat(regular?.Options ?? Array.Empty<EquipmentDefinition>()));
            var choiceRow = choices.Count > 1 ? RewardRow() : row;
            for (int i = 0; i < choices.Count; i++)
            {
                int index = i;
                ItemButton(choiceRow, choices[index], "claim-route-loot-" + index,
                    () => {
                        if (adventure != null)
                        {
                            bool claimed = adventure.ClaimReward(index);
                            if (claimed && regular != null)
                                TheatreAudience.Discuss(AudienceTopic.HuntResult, "专属收下");
                            return claimed;
                        }
                        if (index >= standaloneChoices.Length) return false;
                        run.AddEquipment(standaloneChoices[index]);
                        standaloneChoices = Array.Empty<EquipmentDefinition>();
                        return true;
                    });
            }
            if (!HasUnclaimedVictoryRewards)
                rewards.Add(SettlementArt.Note("战利品已全部收下", SettlementArt.InkSoft, 13));
            if (row.childCount > 0)
                rewards.Add(row);
            if (choices.Count > 1)
            {
                var label = SettlementArt.Note(choices.All(item => item.BossExclusive) ? "首领专属战利品 · 2 选 1" : $"任选其一 · {choices.Count} 选 1",
                    SettlementArt.Ochre, 13);
                label.name = "loot-choice-count";
                label.style.color = StyleKeyword.Null;
                label.AddToClassList("toy-gold");
                label.AddToClassList("adventure-loot-decision");
                label.style.unityFontStyleAndWeight = FontStyle.Bold;
                label.style.letterSpacing = 2;
                rewards.Add(label);
                rewards.Add(choiceRow);
            }
            if (regular is { PicksRemaining: > 0 })
            {
                var label = SettlementArt.Note($"常规装备 · {regular.Options.Count} 选 1", SettlementArt.Ochre, 13);
                label.name = "regular-loot-choice-count";
                label.style.color = StyleKeyword.Null;
                label.AddToClassList("toy-gold");
                label.AddToClassList("adventure-loot-decision");
                label.style.unityFontStyleAndWeight = FontStyle.Bold;
                rewards.Add(label);
                var regularRow = RewardRow();
                regularRow.name = "regular-loot-choices";
                for (int i = 0; i < regular.Options.Count; i++)
                {
                    int index = i;
                    if (regular.Options[index] is { } item)
                        ItemButton(regularRow, item, "claim-regular-loot-" + index, () => regular.Claim(run, index));
                }
                rewards.Add(regularRow);
                int healed = adventure?.HuntDressingGain ?? 0;
                if (healed > 0)
                {
                    var dressing = new Button(() =>
                    {
                        if (!adventure.TradeEquipmentForDressing()) return;
                        GameAudio.Play(SoundCue.UiConfirm);
                        ContinueVictory();
                    }) { name = "hunt-dressing", text = $"放弃常规装备，包扎+{healed}" };
                    RetroCommands.DescribeInRetro(dressing,
                        $"用这次常规装备换包扎。\n出战队员各恢复最多{AdventureRun.DressingPerMember}点，共{healed}点。\n专属奖励和金币照常领。");
                    rewards.Add(dressing);
                }
            }
            if (HasUnclaimedVictoryRewards)
            {
                var hint = SettlementArt.Note("点选战利品，收入背包", SettlementArt.InkSoft, 12);
                hint.name = "claim-hint";
                hint.style.marginTop = 2;
                rewards.Add(hint);
            }
            if (adventure?.Current?.Battle?.Kind == NodeKind.Boss && !adventure.InBloodMoon)
            {
                var recovery = SettlementArt.Note("首领已击败，全队恢复 50% 最大生命值。", SettlementArt.AllyInk, 13);
                recovery.name = "settlement-recovery";
                rewards.Add(recovery);
            }
            if (adventure?.Current?.Battle?.BloomWaitingForRoom == true)
                rewards.Add(SettlementArt.Note("种子已经成熟。腾出一个队伍空位，再装备它赢一场即可招募花匠。", SettlementArt.Ink, 13));

            if (!HasUnclaimedVictoryRewards)
                panel.Add(SettlementArt.Ribbon("继续", "continue-after-ratings", ContinueVictory));
            FinishSettlementPanel(panel);
            topBar.BringRewardFlightsToFront();

            void Claim(Button source, Func<bool> grant)
            {
                if (topBar.CollectReward(source, grant))
                    ContinueVictory();
            }

            void ItemButton(VisualElement parent, EquipmentDefinition item, string id, Func<bool> grant)
            {
                var texture = content.IconFor(item.Id);
                string kicker = item is SkillBookDefinition ? "技能书" : item.BossExclusive ? "首领专属" : null;
                var button = RewardButton(item.Name, kicker, id, new EquipmentIcon(item, texture), source => Claim(source, grant));
                RetroCommands.DescribeLoot(button, item);
                RegisterEquipmentTooltip(button, item, texture);
                parent.Add(button);
            }
        }

        private static VisualElement RewardRow()
        {
            var row = PrototypeStyle.Row();
            row.style.justifyContent = Justify.Center;
            row.style.flexWrap = Wrap.Wrap;
            row.style.flexShrink = 0;
            row.style.marginTop = 8;
            return row;
        }

        private static Button RewardButton(string caption, string kicker, string id, VisualElement icon, Action<Button> claim) =>
            SettlementArt.Spoil(caption, kicker, id, icon, claim);

        private void RenderDefeat()
        {
            var panel = SettlementPanel("defeat-ratings", "defeat-summary", OutcomeText(result.Outcome), result.Outcome == BattleOutcome.Victory);
            var (cast, summary) = SettlementArt.Columns(panel, "战况");
            AddBattleRatings(cast);
            var survivors = SettlementArt.Lettering("剩余生命", 12, SettlementArt.InkSoft, bold: true);
            survivors.style.marginTop = 6;
            survivors.style.letterSpacing = 2;
            survivors.AddToClassList(SettlementArt.RevealClass);
            summary.Add(survivors);
            foreach (var member in run.Members)
                summary.Add(SettlementArt.Entry(member.Character.Name, HealthText(member.Health, member.EffectiveStats.Health),
                    member.Health > 0 ? SettlementArt.Ink : SettlementArt.EnemyInk));
            if (result.GoldEarned > 0)
                summary.Add(SettlementArt.Note($"获得 {result.GoldEarned} 金币 · 当前 {run.Gold} 金币", SettlementArt.Ochre, 13));
            if (result.AccessoriesEarned > 0)
                summary.Add(SettlementArt.Note($"获得 {result.AccessoriesEarned} 件装备，已放入共享背包", SettlementArt.Ochre, 13));
            if (adventure?.Current is { } visit)
            {
                var recap = SettlementArt.Note(visit.Message, SettlementArt.EnemyInk, 14);
                recap.name = "settlement-defeat-recap";
                summary.Add(recap);
            }
            if (TeamWiped)
                panel.Add(SettlementArt.Ribbon("返回主菜单", "leave-battle-ratings", () => PrototypeSceneMenu.OpenStandalone("MainMenu")));
            else if (adventure == null)
                panel.Add(SettlementArt.Ribbon("重置演练", "leave-battle-ratings", () => ResetDemo(reroll: true)));
            else
                panel.Add(SettlementArt.Ribbon("返回事件选择", "leave-battle-ratings", AdventureFlow.ReturnFromNode));
            FinishSettlementPanel(panel);
        }

        private static string OutcomeText(BattleOutcome outcome) => outcome switch
        {
            BattleOutcome.Victory => "胜利 · 敌方全灭", BattleOutcome.PartyDefeated => "失败 · 讨伐队全灭",
            BattleOutcome.MutualDefeat => "失败 · 双方全灭", BattleOutcome.Timeout => "失败 · 达到战斗时限",
            _ => outcome.ToString()
        };
    }
}
