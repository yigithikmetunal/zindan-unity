using System;
using System.IO;
using NUnit.Framework;
using Zindan.Core;
using Zindan.Data;
using Zindan.Platform;

namespace Zindan.Tests
{
    [TestFixture]
    public sealed class SaveAndResponsiveTests
    {
        private string _tempDir;

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "zindan_save_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                if (Directory.Exists(_tempDir))
                    Directory.Delete(_tempDir, recursive: true);
            }
            catch
            {
                // Ignore temp cleanup races
            }
        }

        // ======================== SAVE MANAGER TESTS ========================

        [Test]
        public void SaveManager_AtomicWriteAndRead_PreservesAllStateClocksAndForesightPool()
        {
            var manager = new SaveManager(_tempDir);
            var rng = new FixedRandomProvider(6, 4, 2, 0);
            var foresight = new ForesightPool(rng);
            foresight.LockHighestDie(1);
            foresight.PoisonNormalDie(rng);

            var clocks = new ClockManager();
            clocks.AdvanceClock(ClockManager.DragonAwakeningId, 5);
            clocks.AdvanceClock(ClockManager.AncientWeaknessId, 3);

            var state = new GameState
            {
                CurrentNodeId = "tower_lyra_confront",
                CurrentLocationId = "tower",
                KingdomRestShieldUsed = true
            };
            state.Hero.Name = "Kaelen";
            state.Hero.ClassId = HeroClassId.Mage;
            state.Hero.Hp = 34;
            state.Hero.WeaponCondition = EquipmentCondition.Worn;
            state.Hero.ArmorCondition = EquipmentCondition.Broken;
            state.Hero.Scars.Add("scar_deep_burn");
            state.StoryFlags.Add("saved_apprentice");
            state.Clues.Add("clue_council_parchment");
            state.Reputation.Dwarves = 4;
            state.Reputation.Mages = -2;
            state.RunStats.TotalTurns = 14;
            state.RunStats.Rolls.FullSuccess = 6;
            state.RunStats.Rolls.Nat20 = 1;
            state.RunStats.ForesightDiceUsed = 5;
            state.RunStats.EnemiesDefeated = 3;
            state.RunStats.GoldSpent = 45;
            state.RunStats.RegionsVisited.Add("tower");

            string rawJson = manager.SaveGame(state, clocks, foresight);

            Assert.That(File.Exists(manager.SaveFilePath), Is.True);
            Assert.That(File.Exists(manager.TempSaveFilePath), Is.False, "Atomic .tmp file must be replaced cleanly.");
            Assert.That(rawJson, Does.Contain("\"saveVersion\": 2"));

            var loaded = manager.LoadGame();
            Assert.That(loaded.LoadedFromDisk, Is.True);
            Assert.That(loaded.RecoveredFromCorruption, Is.False);
            Assert.That(loaded.WasMigrated, Is.False);
            Assert.That(loaded.Envelope.SaveVersion, Is.EqualTo(SaveManager.CurrentSaveVersion));

            var restoredState = loaded.Envelope.State;
            Assert.That(restoredState.Hero.Name, Is.EqualTo("Kaelen"));
            Assert.That(restoredState.Hero.ClassId, Is.EqualTo(HeroClassId.Mage));
            Assert.That(restoredState.Hero.WeaponCondition, Is.EqualTo(EquipmentCondition.Worn));
            Assert.That(restoredState.Hero.ArmorCondition, Is.EqualTo(EquipmentCondition.Broken));
            Assert.That(restoredState.Hero.Scars, Contains.Item("scar_deep_burn"));
            Assert.That(restoredState.StoryFlags, Contains.Item("saved_apprentice"));
            Assert.That(restoredState.Clues, Contains.Item("clue_council_parchment"));
            Assert.That(restoredState.Reputation.Dwarves, Is.EqualTo(4));
            Assert.That(restoredState.Reputation.Mages, Is.EqualTo(-2));
            Assert.That(restoredState.CurrentLocationId, Is.EqualTo("tower"));
            Assert.That(restoredState.CurrentNodeId, Is.EqualTo("tower_lyra_confront"));
            Assert.That(restoredState.RunStats.TotalTurns, Is.EqualTo(14));
            Assert.That(restoredState.RunStats.GoldSpent, Is.EqualTo(45));

            var restoredClocks = new ClockManager();
            restoredClocks.RestoreSnapshots(loaded.Envelope.Clocks);
            Assert.That(restoredClocks.GetClock(ClockManager.DragonAwakeningId).CurrentSegments, Is.EqualTo(5));
            Assert.That(restoredClocks.GetClock(ClockManager.AncientWeaknessId).CurrentSegments, Is.EqualTo(3));

            var restoredPool = new ForesightPool(new FixedRandomProvider(1, 1, 1));
            restoredPool.RestoreSnapshot(loaded.Envelope.ForesightPool, new FixedRandomProvider(1, 1, 1));
            Assert.That(restoredPool.Dice.Count, Is.EqualTo(3));
            Assert.That(restoredPool.Dice[0].Status, Is.EqualTo(ForesightDieStatus.Locked));
            Assert.That(restoredPool.Dice[1].Status, Is.EqualTo(ForesightDieStatus.Poisoned));
        }

        [Test]
        public void SaveManager_CorruptSaveFile_RecoversCleanlyWithBackupAndNoThrow()
        {
            var manager = new SaveManager(_tempDir);
            File.WriteAllText(manager.SaveFilePath, "{ \"saveVersion\": 2, \"state\": CORRUPT_TRUNCATED");

            var loaded = manager.LoadGame();

            Assert.That(loaded.LoadedFromDisk, Is.False);
            Assert.That(loaded.RecoveredFromCorruption, Is.True);
            Assert.That(loaded.Envelope, Is.Not.Null);
            Assert.That(loaded.Envelope.State.CurrentLocationId, Is.EqualTo("tavern"));
            Assert.That(File.Exists(manager.CorruptBackupPath), Is.True);
        }

        [Test]
        public void SaveManager_LegacyVersion1AndBareV0_MigratesMissingFieldsWithoutCrashing()
        {
            var manager = new SaveManager(_tempDir);

            // Legacy v1 save missing RunStats, StoryFlags, Clues, Clocks, Stats, and containing an out-of-range die
            string legacyV1Json = @"{
                ""saveVersion"": 1,
                ""state"": {
                    ""Hero"": { ""Name"": ""EskiKahraman"", ""Hp"": 999, ""MaxHp"": 40, ""Stats"": null, ""Scars"": null },
                    ""CurrentNodeId"": """",
                    ""CurrentLocationId"": """",
                    ""StoryFlags"": null,
                    ""Clues"": null,
                    ""RunStats"": null
                },
                ""clocks"": null,
                ""foresightPool"": {
                    ""TurnCounter"": 0,
                    ""Dice"": [ { ""Id"": ""d1"", ""Value"": 99 } ]
                }
            }";

            File.WriteAllText(manager.SaveFilePath, legacyV1Json);
            var migrated = manager.LoadGame();

            Assert.That(migrated.LoadedFromDisk, Is.True);
            Assert.That(migrated.WasMigrated, Is.True);
            Assert.That(migrated.SourceVersion, Is.EqualTo(1));
            Assert.That(migrated.Envelope.SaveVersion, Is.EqualTo(SaveManager.CurrentSaveVersion));
            Assert.That(migrated.Envelope.State.Hero.Name, Is.EqualTo("EskiKahraman"));
            Assert.That(migrated.Envelope.State.Hero.Hp, Is.EqualTo(40));
            Assert.That(migrated.Envelope.State.Hero.Stats.Str, Is.EqualTo(14));
            Assert.That(migrated.Envelope.State.CurrentLocationId, Is.EqualTo("tavern"));
            Assert.That(migrated.Envelope.State.CurrentNodeId, Is.EqualTo("tavern_intro"));
            Assert.That(migrated.Envelope.State.StoryFlags, Is.Not.Null);
            Assert.That(migrated.Envelope.State.Clues, Is.Not.Null);
            Assert.That(migrated.Envelope.State.RunStats.Rolls, Is.Not.Null);
            Assert.That(migrated.Envelope.ForesightPool.TurnCounter, Is.EqualTo(1));
            Assert.That(migrated.Envelope.ForesightPool.Dice[0].Value, Is.EqualTo(6));

            // Legacy v0 bare GameState without SaveFileEnvelope wrapper
            string bareV0Json = @"{ ""Hero"": { ""Name"": ""V0Gezgin"" }, ""CurrentLocationId"": ""mines"" }";
            var v0Loaded = manager.DeserializeAndMigrate(bareV0Json, loadedFromDisk: true);
            Assert.That(v0Loaded.WasMigrated, Is.True);
            Assert.That(v0Loaded.Envelope.SaveVersion, Is.EqualTo(SaveManager.CurrentSaveVersion));
            Assert.That(v0Loaded.Envelope.State.Hero.Name, Is.EqualTo("V0Gezgin"));
            Assert.That(v0Loaded.Envelope.State.CurrentLocationId, Is.EqualTo("mines"));
        }

        [Test]
        public void SaveManager_HallOfFame_SavesCompletedRunsSeparatelyAndHandlesCorruption()
        {
            var manager = new SaveManager(_tempDir);
            var state = new GameState();
            state.Hero.Name = "Lyria";
            state.RunStats.TotalTurns = 22;
            state.RunStats.EnemiesDefeated = 5;

            var report = new CampaignSummaryReport
            {
                IsVictory = true,
                EndingKind = CampaignEndingKind.Crown,
                BadgeLabel = "ZAFER: KÜLLERİN EFENDİSİ",
                HeroicTitle = "Küllerin Mimarı"
            };

            var entries = manager.RecordCompletedRun(state, report);

            Assert.That(File.Exists(manager.HallOfFameFilePath), Is.True);
            Assert.That(File.Exists(manager.SaveFilePath), Is.False, "Hall of Fame must stay separate from active save.");
            Assert.That(entries.Count, Is.EqualTo(1));
            Assert.That(entries[0].HeroName, Is.EqualTo("Lyria"));
            Assert.That(entries[0].HeroicTitle, Is.EqualTo("Küllerin Mimarı"));

            // Corrupt hall_of_fame.json should recover gracefully to empty list
            File.WriteAllText(manager.HallOfFameFilePath, "BROKEN_JSON[[[");
            Assert.That(manager.LoadHallOfFame().Count, Is.EqualTo(0));
        }

        // ======================== PLATFORM & RESPONSIVE TESTS ========================

        [Test]
        public void PlatformService_LocalImplementation_TracksAchievementsCloudSaveAndEndingMapping()
        {
            var platform = new LocalPlatformService(PlatformType.MobileIOS);
            Assert.That(platform.GetPlatformType(), Is.EqualTo(PlatformType.MobileIOS));

            Assert.That(platform.UnlockAchievement(AchievementIds.ConfrontVaelgor), Is.True);
            Assert.That(platform.IsAchievementUnlocked(AchievementIds.ConfrontVaelgor), Is.True);
            Assert.That(platform.SyncCloudSave("{\"saveVersion\":2}"), Is.True);
            Assert.That(platform.TryLoadCloudSave(out string loaded), Is.True);
            Assert.That(loaded, Is.EqualTo("{\"saveVersion\":2}"));

            Assert.That(AchievementIds.ResolveForEnding("ash_lord", false), Is.EqualTo(AchievementIds.EndingAshLord));
            Assert.That(AchievementIds.ResolveForEnding("iron_and_blood", false), Is.EqualTo(AchievementIds.EndingIronAndBlood));
            Assert.That(AchievementIds.ResolveForEnding("silent_pact", false), Is.EqualTo(AchievementIds.EndingSilentPact));
            Assert.That(AchievementIds.ResolveForEnding("red_dawn", false), Is.EqualTo(AchievementIds.EndingRedDawn));
            Assert.That(AchievementIds.ResolveForEnding("ash_lord", true), Is.EqualTo(AchievementIds.FourthScarFallen));
        }

        [Test]
        public void ResponsiveLayoutCalculator_WideDesktopPc_PinsStatusRailAndEnablesKeyboardShortcuts()
        {
            var profile = ResponsiveLayoutCalculator.Evaluate(1920, 1080, 96f, PlatformType.PcSteam);

            Assert.That(profile.Mode, Is.EqualTo(LayoutMode.WideDesktop));
            Assert.That(profile.StatusRailPinned, Is.True);
            Assert.That(profile.UseSlideOutDrawer, Is.False);
            Assert.That(profile.EnableKeyboardShortcuts, Is.True);
            Assert.That(profile.StoryPanelMaxWidth, Is.EqualTo(760f));
        }

        [Test]
        public void ResponsiveLayoutCalculator_NarrowMobileAndPhone_UsesSlideOutDrawerAnd48dpTouchTargets()
        {
            // iPhone 15 Pro landscape (wide aspect but handheld iOS platform)
            var iosLandscape = ResponsiveLayoutCalculator.Evaluate(2556, 1179, 460f, PlatformType.MobileIOS);
            Assert.That(iosLandscape.Mode, Is.EqualTo(LayoutMode.NarrowMobile));
            Assert.That(iosLandscape.StatusRailPinned, Is.False);
            Assert.That(iosLandscape.UseSlideOutDrawer, Is.True);
            Assert.That(iosLandscape.EnableKeyboardShortcuts, Is.False);
            Assert.That(iosLandscape.MinTouchTargetUnits, Is.GreaterThanOrEqualTo(64f));

            // Narrow portrait mobile viewport even on Editor
            var portrait = ResponsiveLayoutCalculator.Evaluate(1080, 2340, 420f, PlatformType.Editor);
            Assert.That(portrait.Mode, Is.EqualTo(LayoutMode.NarrowMobile));
            Assert.That(portrait.UseSlideOutDrawer, Is.True);
            Assert.That(portrait.CanvasMatchWidthOrHeight, Is.EqualTo(0f));
        }

        [Test]
        public void ResponsiveLayoutCalculator_MobileSafeArea_ComputesNotchAndHomeIndicatorAnchors()
        {
            // Simulated iPhone Dynamic Island (top 177px) + bottom home indicator (102px) on 1179x2556
            var anchors = ResponsiveLayoutCalculator.ComputeSafeAreaAnchors(0f, 102f, 1179f, 2277f, 1179, 2556);

            Assert.That(anchors.MinX, Is.EqualTo(0f).Within(0.001f));
            Assert.That(anchors.MaxX, Is.EqualTo(1f).Within(0.001f));
            Assert.That(anchors.MinY, Is.EqualTo(102f / 2556f).Within(0.001f));
            Assert.That(anchors.MaxY, Is.EqualTo((102f + 2277f) / 2556f).Within(0.001f));

            // Invalid screen dimensions must safely fall back to full rect [0..1]
            var fallback = ResponsiveLayoutCalculator.ComputeSafeAreaAnchors(0f, 0f, 0f, 0f, 0, 0);
            Assert.That(fallback.MinX, Is.EqualTo(0f));
            Assert.That(fallback.MaxY, Is.EqualTo(1f));
        }
    }
}
