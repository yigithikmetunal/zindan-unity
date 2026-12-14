using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Zindan.Audio;
using Zindan.Core;
using Zindan.Data;
using Zindan.Platform;
using Zindan.Stage;

namespace Zindan.UI
{
    /// <summary>
    /// End-to-end Unity Gameplay Coordinator bridging:
    /// Pure C# Core (D20Engine, ForesightPool, ClockManager, ScarManager, StoryEngine)
    ///  <-> 2.5D Living Stage (ParallaxStageController, NpcStagePresenter, AwakeningAtmosphereController)
    ///  <-> DynamicAudioManager <-> Non-Intrusive Command Desk UI + JSON Auto-Save.
    /// </summary>
    public sealed class GameSessionController : MonoBehaviour
    {
        [Header("2.5D Living Stage")]
        [SerializeField] private ParallaxStageController parallaxStage;
        [SerializeField] private NpcStagePresenter npcPresenter;
        [SerializeField] private AwakeningAtmosphereController atmosphereController;

        [Header("Audio, Theme & Responsive Layout")]
        [SerializeField] private DynamicAudioManager audioManager;
        [SerializeField] private ThemeManager themeManager;
        [SerializeField] private ResponsiveLayoutController responsiveLayout;

        [Header("Command Desk UI Panels")]
        [SerializeField] private StatusRailUI statusRailUI;
        [SerializeField] private StoryInteractionUI storyUI;
        [SerializeField] private ForesightDockUI foresightDockUI;
        [SerializeField] private DiceRollModalUI diceRollModalUI;
        [SerializeField] private CombatAndTradeUI combatAndTradeUI;
        [SerializeField] private CampaignSummaryUI campaignSummaryUI;

        private IRandomProvider _rng;
        private D20Engine _d20;
        private ForesightPool _foresight;
        private ClockManager _clocks;
        private ScarManager _scars;
        private StoryEngine _story;
        private ClassesAndItemsDatabase _itemsAndEnemies;
        private GameState _state;
        private SaveManager _saveManager;
        private IPlatformService _platformService;

        private bool _awaitingPartialCostChoice;
        private string _activeVictoryNodeId = "tavern_hub";
        private string _activeParleyNodeId = string.Empty;

        private void Awake()
        {
            _rng = new SystemRandomProvider();
            _d20 = new D20Engine(_rng);
            _saveManager = SaveManager.CreateDefault();
            _platformService = PlatformServiceFactory.CreateBestAvailable();

            LoadStaticDatabases();
            campaignSummaryUI?.BindSaveManager(_saveManager);
            RegisterThemeListeners();
            WireUiEvents();
            WirePlatformShortcuts();
        }

        private void Update()
        {
            _platformService?.Tick();
        }

        private void Start()
        {
            if (!TryLoadSavedGame())
            {
                StartNewCampaign();
            }
            else
            {
                BindCoreSystems();
                SyncFullPresentation(immediateRegion: true);
            }
        }

        private void LoadStaticDatabases()
        {
            string dataDir = ResolveDataDirectory();
            var storyDb = GameDataLoader.LoadFromFile<StoryDatabase>(Path.Combine(dataDir, "story.json"));
            var clocksDb = GameDataLoader.LoadFromFile<ClocksDatabase>(Path.Combine(dataDir, "clocks.json"));
            var scarsDb = GameDataLoader.LoadFromFile<ScarsDatabase>(Path.Combine(dataDir, "scars.json"));
            _itemsAndEnemies = GameDataLoader.LoadFromFile<ClassesAndItemsDatabase>(Path.Combine(dataDir, "classes_and_items.json"));

            _story = new StoryEngine(storyDb);
            _clocks = new ClockManager(clocksDb);
            _scars = new ScarManager(scarsDb);
        }

        private static string ResolveDataDirectory()
        {
            string streaming = Path.Combine(Application.streamingAssetsPath, "Data");
            if (Directory.Exists(streaming)) return streaming;
            return Path.Combine(Application.dataPath, "_Project", "Data");
        }

        public void StartNewCampaign()
        {
            _state = new GameState
            {
                CurrentNodeId = _story.Database.StartNodeId,
                CurrentLocationId = "tavern"
            };
            _foresight = new ForesightPool(_rng);
            _awaitingPartialCostChoice = false;

            // Reset clocks & scars cleanly
            string dataDir = ResolveDataDirectory();
            _clocks = new ClockManager(GameDataLoader.LoadFromFile<ClocksDatabase>(Path.Combine(dataDir, "clocks.json")));
            _scars = new ScarManager(GameDataLoader.LoadFromFile<ScarsDatabase>(Path.Combine(dataDir, "scars.json")));

            BindCoreSystems();
            campaignSummaryUI?.Hide();
            SaveGame();
            SyncFullPresentation(immediateRegion: true);
        }

        private void BindCoreSystems()
        {
            atmosphereController?.Bind(_clocks);
            audioManager?.BindCoreSystems(_clocks, _scars);
        }

        private void RegisterThemeListeners()
        {
            if (themeManager == null) return;
            themeManager.RegisterListener(statusRailUI);
            themeManager.RegisterListener(storyUI);
            themeManager.RegisterListener(foresightDockUI);
            themeManager.RegisterListener(diceRollModalUI);
            themeManager.RegisterListener(combatAndTradeUI);
            themeManager.RegisterListener(campaignSummaryUI);
        }

        private void WireUiEvents()
        {
            if (storyUI != null) storyUI.OnChoiceClicked += HandleStoryChoice;

            if (foresightDockUI != null)
            {
                foresightDockUI.OnDieSelected += id => { _foresight.SelectDie(id); RefreshAllUi(); };
                foresightDockUI.OnModeSelected += mode => { _foresight.SetMode(mode, _state.Combat.Stance); RefreshAllUi(); };
                foresightDockUI.OnBreakLockRequested += id =>
                {
                    if (_foresight.UnlockDieWithHp(_state.Hero, id))
                    {
                        audioManager?.PlayLockBreak();
                        RefreshAllUi();
                    }
                };
                foresightDockUI.OnMageFreeRerollRequested += () =>
                {
                    if (FactionSystem.TryMageFreeReroll(_state, _foresight, _rng))
                    {
                        audioManager?.PlayDiceRoll();
                        RefreshAllUi();
                    }
                };
                foresightDockUI.OnWarriorBoostRequested += (id, boost) => { DiceManipulation.WarriorBoost(_state.Hero, _foresight, id, boost); RefreshAllUi(); };
                foresightDockUI.OnRogueFlipRequested += id => { DiceManipulation.RogueFlip(_foresight, id); RefreshAllUi(); };
                foresightDockUI.OnRogueSplitRequested += id => { DiceManipulation.RogueSplit(_foresight, id); RefreshAllUi(); };
                foresightDockUI.OnMageCombineRequested += (a, b) => { DiceManipulation.MageCombine(_state.Hero, _foresight, _clocks, a, b, _state.Combat.IsActive); CheckHeroVitals(); RefreshAllUi(); };
                foresightDockUI.OnBardRewindRequested += id => { DiceManipulation.BardRewindThreatClock(_foresight, _clocks, id, ClockManager.DragonAwakeningId); RefreshAllUi(); };
                foresightDockUI.OnBardAmplifyRequested += id => { DiceManipulation.BardAmplifySocialDie(_foresight, id); RefreshAllUi(); };
            }

            if (combatAndTradeUI != null)
            {
                combatAndTradeUI.OnStanceSelected += stance =>
                {
                    _state.Combat.Stance = stance;
                    if (!D20Engine.GetStanceRules(stance).AllowExtraPowerDamage && _foresight.SelectedMode == ForesightUseMode.CombatDamage)
                        _foresight.SetMode(ForesightUseMode.D20Boost, stance);
                    RefreshAllUi();
                };
                combatAndTradeUI.OnAttackClicked += HandleCombatAttack;
                combatAndTradeUI.OnDefendClicked += HandleCombatDefend;
                combatAndTradeUI.OnParleyClicked += HandleCombatParley;
                combatAndTradeUI.OnPartialCostResolved += HandlePartialCostChoice;
                combatAndTradeUI.OnRepairRequested += slot =>
                {
                    if (EquipmentDurability.Repair(_state, slot, _itemsAndEnemies?.Items).Repaired)
                    {
                        audioManager?.PlayCoinClink();
                        SaveGame();
                        RefreshAllUi();
                    }
                };
                combatAndTradeUI.OnTradeHaggleRequested += () =>
                {
                    audioManager?.PlayDiceRoll();
                    _d20.ResolveTradeHaggle(_state, _foresight, _clocks, 30);
                    StepGlobalTurn();
                    SaveGame();
                    RefreshAllUi();
                };
            }

            if (campaignSummaryUI != null)
            {
                campaignSummaryUI.OnNewHeroRequested += () =>
                {
                    _saveManager?.DeleteSave();
                    StartNewCampaign();
                };
            }
        }

        private void WirePlatformShortcuts()
        {
            if (responsiveLayout == null) return;

            responsiveLayout.OnDialogueShortcutPressed += index =>
            {
                if (_state == null || _state.Combat.IsActive) return;
                var visible = _story.GetVisibleChoices(_state, _clocks, _state.CurrentNodeId);
                if (index >= 0 && index < visible.Count && _story.IsChoiceActionable(_state, _foresight, visible[index]))
                {
                    HandleStoryChoice(visible[index]);
                }
            };

            responsiveLayout.OnRollOrAdvanceShortcutPressed += () =>
            {
                if (_state != null && _state.Combat.IsActive && !_awaitingPartialCostChoice)
                {
                    HandleCombatAttack();
                }
            };

            responsiveLayout.OnMenuShortcutPressed += () =>
            {
                if (responsiveLayout.IsDrawerOpen && responsiveLayout.IsMobileMode)
                {
                    responsiveLayout.SetDrawerOpen(false);
                }
            };
        }

        private void HandleStoryChoice(StoryChoiceData choice)
        {
            if (choice == null || _state.Combat.IsActive) return;
            audioManager?.PlayPageTurn();

            var tr = choice.Transitions;
            if (choice.Check == null && !string.IsNullOrEmpty(tr.StartCombatEnemyId))
            {
                StartCombat(tr.StartCombatEnemyId, tr.CombatVictoryNodeId, tr.CombatParleyNodeId);
                return;
            }

            if (choice.Check != null)
            {
                int foresightBonus = ConsumeSelectedForesightBonus(isSocial: true);
                int statMod = StatBlock.CalculateModifier(_state.Hero.Stats.Get(ParseStat(choice.Check.Stat)));
                var roll = _d20.RollRegionalDialogueOrExplore(choice.Check.SkillLabel, statMod, _state.CurrentLocationId, _state.Reputation, foresightBonus);
                RecordRollStats(roll);
                PlayRollSfx(roll);

                string note = roll.Tier == D20OutcomeTier.Partial
                    ? "Bedel: Ejderha’nın Uyanışı +1 ilerledi."
                    : roll.Tier == D20OutcomeTier.Fail
                        ? "Başarısızlık: Ejderha’nın Uyanışı +2 ilerledi!"
                        : string.Empty;

                PresentRollAndApply(roll, note, () =>
                {
                    if (roll.IsActionExecuted)
                    {
                        _story.ApplyEffect(_state, _clocks, _foresight, choice.Effect);
                        if (roll.Tier == D20OutcomeTier.Partial) _clocks.AdvanceClock(ClockManager.DragonAwakeningId, 1);
                        if (!string.IsNullOrEmpty(tr.NextNodeId)) TransitionToNode(tr.NextNodeId);
                    }
                    else
                    {
                        _story.ApplyEffect(_state, _clocks, _foresight, choice.FailEffect);
                        _clocks.AdvanceClock(ClockManager.DragonAwakeningId, 2);
                        if (!string.IsNullOrEmpty(tr.FailStartCombatEnemyId))
                            StartCombat(tr.FailStartCombatEnemyId, tr.FailCombatVictoryNodeId, string.Empty);
                        else if (!string.IsNullOrEmpty(tr.FailNodeId))
                            TransitionToNode(tr.FailNodeId);
                    }
                    StepGlobalTurn();
                    CheckHeroVitals();
                    SaveGame();
                    SyncFullPresentation(immediateRegion: false);
                });
                return;
            }

            _story.ApplyEffect(_state, _clocks, _foresight, choice.Effect);
            if (!string.IsNullOrEmpty(tr.NextNodeId)) TransitionToNode(tr.NextNodeId);
            StepGlobalTurn();
            CheckHeroVitals();
            SaveGame();
            SyncFullPresentation(immediateRegion: false);
        }

        private void StartCombat(string enemyId, string victoryNodeId, string parleyNodeId)
        {
            var enemy = _itemsAndEnemies?.Enemies.FirstOrDefault(e => e.Id == enemyId);
            int maxHp = enemy != null ? enemy.MaxHp : 34;

            _activeVictoryNodeId = string.IsNullOrEmpty(victoryNodeId) ? "tavern_hub" : victoryNodeId;
            _activeParleyNodeId = parleyNodeId ?? string.Empty;
            _awaitingPartialCostChoice = false;

            _state.Combat = new CombatState
            {
                IsActive = true,
                EnemyId = enemyId,
                EnemyHp = maxHp,
                EnemyMaxHp = maxHp,
                Stance = CombatStance.Balanced
            };

            string portraitId = enemyId == "dragon_ignisrax" ? "npc_vaelgor" : enemyId;
            npcPresenter?.ShowCharacter(portraitId, isCombat: true);
            RefreshAllUi();
        }

        private void HandleCombatAttack()
        {
            if (!_state.Combat.IsActive || _awaitingPartialCostChoice) return;
            var stanceRules = D20Engine.GetStanceRules(_state.Combat.Stance);

            var armed = _foresight.GetSelectedDie();
            bool extraDmgMode = armed != null && _foresight.SelectedMode == ForesightUseMode.CombatDamage && stanceRules.AllowExtraPowerDamage;
            int bonus = ConsumeSelectedForesightBonus(isSocial: false);
            int d20Bonus = extraDmgMode ? 0 : bonus;
            int extraDmg = extraDmgMode ? bonus : 0;

            int strMod = StatBlock.CalculateModifier(_state.Hero.Stats.Str);
            var roll = _d20.RollCombatAction("Saldırı", strMod, _state.Combat.Stance, d20Bonus);
            RecordRollStats(roll);
            PlayRollSfx(roll);

            PresentRollAndApply(roll, string.Empty, () =>
            {
                _state.Combat.LastPlayerOutcome = roll.Tier;
                if (roll.IsActionExecuted)
                {
                    int dmg = Math.Max(2, _rng.RollDie(8) + strMod + stanceRules.DamageDelta +
                        EquipmentDurability.GetWeaponDamagePenalty(_state.Hero.WeaponCondition) +
                        _scars.GetDamageBonus(_state.Hero.Scars) + extraDmg);
                    if (roll.IsNatural20) dmg *= 2;
                    _state.Combat.EnemyHp = Math.Max(0, _state.Combat.EnemyHp - dmg);
                    npcPresenter?.PlayDamageReaction();
                    audioManager?.PlayCombatHit();

                    if (_state.Combat.EnemyHp <= 0)
                    {
                        FinishCombatVictory();
                        return;
                    }

                    if (roll.Tier == D20OutcomeTier.Partial)
                    {
                        if (stanceRules.PreventsClockOnPartial)
                        {
                            _state.Hero.Hp = Math.Max(0, _state.Hero.Hp - stanceRules.DefensivePartialHpCost);
                            ResolveEnemyTurn();
                        }
                        else
                        {
                            _awaitingPartialCostChoice = true;
                            RefreshAllUi();
                        }
                        return;
                    }
                }
                else
                {
                    _clocks.AdvanceClock(ClockManager.EnemyReinforcementId, 2);
                }

                ResolveEnemyTurn();
            });
        }

        private void HandlePartialCostChoice(bool payThreatClock)
        {
            _awaitingPartialCostChoice = false;
            if (payThreatClock) _clocks.AdvanceClock(ClockManager.EnemyReinforcementId, 1);
            else EquipmentDurability.ApplyWear(_state, EquipmentSlot.Weapon);
            ResolveEnemyTurn();
        }

        private void HandleCombatDefend()
        {
            if (!_state.Combat.IsActive || _awaitingPartialCostChoice) return;
            _state.Hero.Mana = Math.Min(_state.Hero.MaxMana, _state.Hero.Mana + 4);
            ResolveEnemyTurn();
        }

        private void HandleCombatParley()
        {
            if (!_state.Combat.IsActive || string.IsNullOrEmpty(_activeParleyNodeId)) return;
            int bonus = ConsumeSelectedForesightBonus(isSocial: true);
            int chaMod = StatBlock.CalculateModifier(_state.Hero.Stats.Cha);
            var roll = _d20.RollCombatAction("Ateşkes & İkna", chaMod, _state.Combat.Stance, bonus);
            RecordRollStats(roll);
            PlayRollSfx(roll);

            PresentRollAndApply(roll, string.Empty, () =>
            {
                if (roll.IsActionExecuted)
                {
                    if (roll.Tier == D20OutcomeTier.Partial) _clocks.AdvanceClock(ClockManager.DragonAwakeningId, 1);
                    _state.Combat.IsActive = false;
                    TransitionToNode(_activeParleyNodeId);
                    StepGlobalTurn();
                    SaveGame();
                    SyncFullPresentation(immediateRegion: false);
                }
                else
                {
                    _clocks.AdvanceClock(ClockManager.EnemyReinforcementId, 2);
                    ResolveEnemyTurn();
                }
            });
        }

        private void ResolveEnemyTurn()
        {
            int rawDmg = _rng.RollDie(6) + 2;
            int finalDmg = D20Engine.CalculateIncomingDamageWithStance(rawDmg, _state.Combat.Stance, _state.Combat.LastPlayerOutcome)
                + EquipmentDurability.GetArmorIncomingDamageBonus(_state.Hero.ArmorCondition);
            _state.Hero.Hp = Math.Max(0, _state.Hero.Hp - finalDmg);
            audioManager?.PlayCombatHit();

            // Apply enemy counter-tactic
            var enemy = _itemsAndEnemies?.Enemies.FirstOrDefault(e => e.Id == _state.Combat.EnemyId);
            if (enemy != null)
            {
                if (enemy.Tactics.Contains("LOCK_HIGHEST_DIE")) _foresight.LockHighestDie(1);
                if (enemy.Tactics.Contains("POISON_DIE")) _foresight.PoisonNormalDie(_rng);
                if (enemy.Tactics.Contains("CLOCK_ACCELERATOR"))
                    _clocks.AdvanceClock(string.IsNullOrEmpty(enemy.TacticClockId) ? ClockManager.EnemyReinforcementId : enemy.TacticClockId, 1);
            }

            StepGlobalTurn();
            CheckHeroVitals();
            SaveGame();
            SyncFullPresentation(immediateRegion: false);
        }

        private void FinishCombatVictory()
        {
            _state.Combat.IsActive = false;
            _state.RunStats.EnemiesDefeated++;
            TransitionToNode(_activeVictoryNodeId);
            StepGlobalTurn();
            SaveGame();
            SyncFullPresentation(immediateRegion: false);
        }

        private void TransitionToNode(string nextNodeId)
        {
            var node = _story.GetNode(nextNodeId);
            if (node == null) return;

            _state.CurrentNodeId = node.Id;
            if (node.Id.Contains("vaelgor") || (node.Speaker != null && node.Speaker.Contains("Vaelgor")))
            {
                _platformService?.UnlockAchievement(AchievementIds.ConfrontVaelgor);
            }
            if (!string.IsNullOrEmpty(node.LocationId))
            {
                _state.CurrentLocationId = node.LocationId;
                if (!_state.RunStats.RegionsVisited.Contains(node.LocationId))
                    _state.RunStats.RegionsVisited.Add(node.LocationId);
            }
        }

        private void StepGlobalTurn()
        {
            _state.RunStats.TotalTurns++;
            var adv = _foresight.AdvanceTurn(_rng);
            if (adv.PoisonExplosionDamage > 0)
            {
                _state.Hero.Hp = Math.Max(0, _state.Hero.Hp - adv.PoisonExplosionDamage);
            }
        }

        private void CheckHeroVitals()
        {
            if (_state.Hero.Hp > 0) return;
            var res = _scars.ResolveZeroHp(_state.Hero, _rng);
            if (res.IsGameOver)
            {
                _state.Combat.IsActive = false;
                _state.GameOverByFourthScar = true;
                _state.CurrentNodeId = "ending_fallen";
            }
        }

        private void SyncFullPresentation(bool immediateRegion)
        {
            var node = _story.GetNode(_state.CurrentNodeId);

            // Region 2.5D Living Stage + Ambience Crossfade
            if (parallaxStage != null)
            {
                if (immediateRegion)
                {
                    var p = parallaxStage.FindProfileById(_state.CurrentLocationId);
                    if (p != null) parallaxStage.ApplyRegionImmediate(p);
                }
                else if (parallaxStage.CurrentProfile == null || parallaxStage.CurrentProfile.regionId != _state.CurrentLocationId)
                {
                    parallaxStage.TransitionToRegion(_state.CurrentLocationId);
                }
            }
            audioManager?.CrossfadeRegionAmbience(_state.CurrentLocationId);
            atmosphereController?.RefreshFromClockManager();

            // Check Endings / 4th Scar Game Over -> Unlock Platform Achievement & Open CampaignSummaryUI
            if (_state.GameOverByFourthScar || (node != null && !string.IsNullOrEmpty(node.EndingType)))
            {
                string achId = AchievementIds.ResolveForEnding(node != null ? node.EndingType : string.Empty, _state.GameOverByFourthScar);
                if (!string.IsNullOrEmpty(achId))
                {
                    _platformService?.UnlockAchievement(achId);
                }
                npcPresenter?.HideCharacter();
                campaignSummaryUI?.ShowSummary(_state, _story, _clocks, _scars);
                return;
            }

            // Face-to-Face NPC framing based on speaker
            if (!_state.Combat.IsActive && npcPresenter != null && node != null)
            {
                string npcId = MapSpeakerToNpcProfileId(node.Speaker);
                if (!string.IsNullOrEmpty(npcId)) npcPresenter.ShowCharacter(npcId, isCombat: false);
                else npcPresenter.HideCharacter();
            }

            RefreshAllUi();
        }

        private void RefreshAllUi()
        {
            statusRailUI?.Refresh(_state, _clocks, _scars);
            foresightDockUI?.Refresh(_state, _foresight);

            var enemy = _itemsAndEnemies?.Enemies.FirstOrDefault(e => e.Id == _state.Combat.EnemyId);
            combatAndTradeUI?.Refresh(_state, enemy != null ? enemy.Name : _state.Combat.EnemyId, _awaitingPartialCostChoice);

            if (storyUI != null)
            {
                storyUI.gameObject.SetActive(!_state.Combat.IsActive);
                if (!_state.Combat.IsActive)
                {
                    var node = _story.GetNode(_state.CurrentNodeId);
                    var visible = _story.GetVisibleChoices(_state, _clocks, _state.CurrentNodeId);
                    storyUI.RenderNode(node, visible, _state, _foresight, _story);
                }
            }

            responsiveLayout?.ApplyTouchTargetSizing();
        }

        private int ConsumeSelectedForesightBonus(bool isSocial)
        {
            var armed = _foresight.GetSelectedDie();
            if (armed == null) return 0;
            var res = _foresight.ConsumeDie(armed.Id, isSocial);
            if (!res.Consumed) return 0;
            _state.RunStats.ForesightDiceUsed++;
            if (res.PoisonDamage > 0) _state.Hero.Hp = Math.Max(0, _state.Hero.Hp - res.PoisonDamage);
            return res.EffectiveBonus;
        }

        private void RecordRollStats(D20RollResult roll)
        {
            var r = _state.RunStats.Rolls;
            if (roll.Tier == D20OutcomeTier.Full) r.FullSuccess++;
            else if (roll.Tier == D20OutcomeTier.Partial) r.PartialSuccess++;
            else r.Failure++;
            if (roll.IsNatural20) r.Nat20++;
            if (roll.IsNatural1) r.Nat1++;
        }

        private void PlayRollSfx(D20RollResult roll)
        {
            if (audioManager == null) return;
            audioManager.PlayDiceRoll();
            if (roll.IsNatural20) audioManager.PlayNatural20();
            else if (roll.IsNatural1) audioManager.PlayNatural1();
        }

        private void PresentRollAndApply(D20RollResult roll, string note, Action onApply)
        {
            if (diceRollModalUI != null) diceRollModalUI.ShowRoll(roll, note, onApply);
            else onApply?.Invoke();
        }

        private static string MapSpeakerToNpcProfileId(string speaker)
        {
            if (string.IsNullOrEmpty(speaker)) return string.Empty;
            if (speaker.Contains("Alaric")) return "npc_alaric";
            if (speaker.Contains("Brokk")) return "npc_brokk";
            if (speaker.Contains("Lyra")) return "npc_lyra";
            if (speaker.Contains("Vaelgor")) return "npc_vaelgor";
            return string.Empty;
        }

        private static StatType ParseStat(string s)
        {
            switch ((s ?? string.Empty).ToLowerInvariant())
            {
                case "dex": return StatType.Dex;
                case "con": return StatType.Con;
                case "int": return StatType.Int;
                case "wis": return StatType.Wis;
                case "cha": return StatType.Cha;
                default: return StatType.Str;
            }
        }

        private void SaveGame()
        {
            try
            {
                string json = _saveManager.SaveGame(_state, _clocks, _foresight);
                _platformService?.SyncCloudSave(json);
            }
            catch
            {
                // Ignore save IO issues
            }
        }

        private bool TryLoadSavedGame()
        {
            var localResult = _saveManager.LoadGame();
            if (localResult.LoadedFromDisk)
            {
                ApplyLoadedEnvelope(localResult.Envelope);
                return true;
            }

            if (_platformService != null && _platformService.TryLoadCloudSave(out string cloudJson))
            {
                var cloudResult = _saveManager.DeserializeAndMigrate(cloudJson, loadedFromDisk: false);
                if (!cloudResult.RecoveredFromCorruption)
                {
                    ApplyLoadedEnvelope(cloudResult.Envelope);
                    return true;
                }
            }

            return false;
        }

        private void ApplyLoadedEnvelope(SaveFileEnvelope envelope)
        {
            _state = envelope.State ?? new GameState();
            _clocks.RestoreSnapshots(envelope.Clocks);
            _foresight = new ForesightPool(_rng);
            _foresight.RestoreSnapshot(envelope.ForesightPool, _rng);
        }
    }
}
