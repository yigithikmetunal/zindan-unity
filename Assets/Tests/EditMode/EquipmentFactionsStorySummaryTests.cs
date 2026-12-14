using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Zindan.Core;

namespace Zindan.Tests
{
    [TestFixture]
    public sealed class EquipmentFactionsStorySummaryTests
    {
        private static string FindDataFile(string fileName)
        {
            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, "Assets", "_Project", "Data", fileName);
                if (File.Exists(candidate)) return candidate;
                dir = dir.Parent;
            }

            return Path.Combine("Assets", "_Project", "Data", fileName);
        }

        private StoryEngine LoadRealStoryEngine()
        {
            var db = GameDataLoader.LoadFromFile<StoryDatabase>(FindDataFile("story.json"));
            return new StoryEngine(db);
        }

        [Test]
        public void EquipmentDurability_AppliesPenalties_AndRepairsOnlyInTavernOrMines()
        {
            Assert.AreEqual(0, EquipmentDurability.GetWeaponDamagePenalty(EquipmentCondition.Intact));
            Assert.AreEqual(-2, EquipmentDurability.GetWeaponDamagePenalty(EquipmentCondition.Worn));
            Assert.AreEqual(-4, EquipmentDurability.GetWeaponDamagePenalty(EquipmentCondition.Broken));
            Assert.AreEqual(1, EquipmentDurability.GetArmorIncomingDamageBonus(EquipmentCondition.Worn));
            Assert.AreEqual(3, EquipmentDurability.GetArmorIncomingDamageBonus(EquipmentCondition.Broken));

            var state = new GameState { CurrentLocationId = "forest" };
            state.Hero.Gold = 60;
            EquipmentDurability.ApplyWear(state, EquipmentSlot.Weapon);
            Assert.AreEqual(EquipmentCondition.Worn, state.Hero.WeaponCondition);

            // Blocked in Forest
            Assert.IsFalse(EquipmentDurability.Repair(state, EquipmentSlot.Weapon).Repaired);

            // Succeeds in Mines
            state.CurrentLocationId = "mines";
            var repaired = EquipmentDurability.Repair(state, EquipmentSlot.Weapon);
            Assert.IsTrue(repaired.Repaired);
            Assert.AreEqual(EquipmentCondition.Intact, state.Hero.WeaponCondition);
            Assert.Less(state.Hero.Gold, 60);
        }

        [Test]
        public void DwarfHighReputation_NegatesFirstWearPerCombat_AndGives30PercentRepairDiscount()
        {
            var state = new GameState
            {
                Reputation = new FactionReputation { Dwarves = 3 },
                Combat = new CombatState { IsActive = true }
            };

            var firstWear = EquipmentDurability.ApplyWear(state, EquipmentSlot.Weapon);
            Assert.IsTrue(firstWear.NegatedByDwarves);
            Assert.AreEqual(EquipmentCondition.Intact, state.Hero.WeaponCondition);

            var secondWear = EquipmentDurability.ApplyWear(state, EquipmentSlot.Weapon);
            Assert.IsFalse(secondWear.NegatedByDwarves);
            Assert.AreEqual(EquipmentCondition.Worn, state.Hero.WeaponCondition);

            var neutral = EquipmentDurability.GetRepairCost(100, EquipmentCondition.Broken, new FactionReputation());
            var dwarf = EquipmentDurability.GetRepairCost(100, EquipmentCondition.Broken, state.Reputation);
            Assert.IsTrue(dwarf.dwarfDiscount);
            Assert.AreEqual((int)Math.Round(neutral.baseCost * 0.70), dwarf.finalCost);
        }

        [Test]
        public void MageHighReputation_RerollsLowestDieOncePer3TurnCycle()
        {
            var state = new GameState { Reputation = new FactionReputation { Mages = 3 } };
            var pool = new ForesightPool(new FixedRandomProvider(5, 1, 4));

            Assert.IsTrue(FactionSystem.TryMageFreeReroll(state, pool, new FixedRandomProvider(6)));
            Assert.AreEqual(6, pool.Dice[1].Value);
            Assert.IsFalse(FactionSystem.TryMageFreeReroll(state, pool, new FixedRandomProvider(6)));
        }

        [Test]
        public void KingdomHighReputation_ShieldsTavernRestClockOnce()
        {
            var state = new GameState
            {
                CurrentLocationId = "tavern",
                Reputation = new FactionReputation { Kingdom = 3 }
            };
            var clocks = new ClockManager();

            Assert.IsTrue(FactionSystem.PerformTavernRest(state, clocks));
            Assert.AreEqual(0, clocks.GetClock(ClockManager.DragonAwakeningId).CurrentSegments);

            // Second rest advances clock normally
            Assert.IsFalse(FactionSystem.PerformTavernRest(state, clocks));
            Assert.AreEqual(1, clocks.GetClock(ClockManager.DragonAwakeningId).CurrentSegments);
        }

        [Test]
        public void StoryEngine_LoadsRealJson_AndClueCouncilParchmentUnlocksLyraConfrontation()
        {
            var story = LoadRealStoryEngine();
            var clocks = new ClockManager();
            var state = new GameState();

            Assert.IsFalse(story.GetVisibleChoices(state, clocks, "tower_entry").Any(c => c.Id == "tower_expose_lyra"));

            state.Clues.Add("clue_council_parchment");
            Assert.IsTrue(story.GetVisibleChoices(state, clocks, "tower_entry").Any(c => c.Id == "tower_expose_lyra"));
        }

        [Test]
        public void StoryEngine_SavedApprenticeAndAwakening6_UnlocksTavernEcho()
        {
            var story = LoadRealStoryEngine();
            var clocks = new ClockManager();
            var state = new GameState();
            state.Clues.Add("saved_apprentice");

            clocks.AdvanceClock(ClockManager.DragonAwakeningId, 5);
            Assert.IsFalse(story.IsApprenticeEchoReady(state, clocks));
            Assert.IsFalse(story.GetVisibleChoices(state, clocks, "tavern_hub").Any(c => c.Id == "tavern_apprentice_echo_choice"));

            clocks.AdvanceClock(ClockManager.DragonAwakeningId, 1); // 6/8
            Assert.IsTrue(story.IsApprenticeEchoReady(state, clocks));
            Assert.IsTrue(story.GetVisibleChoices(state, clocks, "tavern_hub").Any(c => c.Id == "tavern_apprentice_echo_choice"));
        }

        [Test]
        public void StoryEngine_WeaknessFullOrTwoClues_UnlocksVaelgorTruth_AndScarDialoguesWork()
        {
            var story = LoadRealStoryEngine();
            var clocks = new ClockManager();
            var state = new GameState();

            Assert.IsFalse(story.CanConfrontVaelgorWithTruth(state, clocks));
            Assert.IsFalse(story.GetVisibleChoices(state, clocks, "lair_entry").Any(c => c.Id == "lair_confront_vaelgor"));

            // Unlock via 2 evidence clues
            state.Clues.Add("clue_broken_seal");
            state.Clues.Add("clue_alaric_tribute");
            Assert.IsTrue(story.CanConfrontVaelgorWithTruth(state, clocks));
            Assert.IsTrue(story.GetVisibleChoices(state, clocks, "lair_entry").Any(c => c.Id == "lair_confront_vaelgor"));

            // Unlock via Ancient Weakness 6/6 even with 0 clues
            var cleanState = new GameState();
            clocks.AdvanceClock(ClockManager.AncientWeaknessId, 6);
            Assert.IsTrue(story.CanConfrontVaelgorWithTruth(cleanState, clocks));

            // Scar-reactive choices (Paranoia -> Alaric, Deep Burn -> Brokk)
            cleanState.Hero.Scars.Add("paranoia");
            cleanState.Hero.Scars.Add("deep_burn");
            Assert.IsTrue(story.GetVisibleChoices(cleanState, clocks, "tavern_hub").Any(c => c.Id == "tavern_press_alaric_paranoia"));
            Assert.IsTrue(story.GetVisibleChoices(cleanState, clocks, "mines_entry").Any(c => c.Id == "mines_deep_burn_respect"));
        }

        [Test]
        public void CampaignSummary_ComputesEndingsDynamicTitlesAndMarkdownChronicle()
        {
            var story = LoadRealStoryEngine();
            var scars = new ScarManager();

            // 3 scars victory -> Yaralı Kurtulan
            var scarredWin = new GameState { CurrentNodeId = "ending_slayer" };
            scarredWin.Hero.Name = "Kaelen";
            scarredWin.Hero.Scars.AddRange(new[] { "deep_burn", "cracked_ribs", "paranoia" });
            scarredWin.Reputation.Kingdom = 4;
            var rep1 = CampaignSummary.Generate(scarredWin, story, scars);
            Assert.AreEqual(CampaignEndingKind.Slayer, rep1.EndingKind);
            Assert.IsTrue(rep1.IsVictory);
            Assert.AreEqual("Yaralı Kurtulan", rep1.HeroicTitle);

            // 4th Scar Game Over -> Kızıl Zindan'ın Düşen Gölgesi
            var gameOver = new GameState { CurrentNodeId = "ending_fallen", GameOverByFourthScar = true };
            gameOver.Hero.Hp = 0;
            var rep2 = CampaignSummary.Generate(gameOver, story, scars);
            Assert.AreEqual(CampaignEndingKind.GameOverFourthScar, rep2.EndingKind);
            Assert.IsFalse(rep2.IsVictory);
            Assert.AreEqual("Kızıl Zindan’ın Düşen Gölgesi", rep2.HeroicTitle);

            // Markdown chronicle contains core fields
            string md = CampaignSummary.ExportMarkdown(scarredWin, rep1, new ClockManager());
            StringAssert.Contains("# ZİNDAN — Sefer Kroniği: Kaelen", md);
            StringAssert.Contains("Yaralı Kurtulan", md);
            StringAssert.Contains("## Fraksiyon Mirası", md);
            StringAssert.Contains("Derin Yanık", md);
        }
    }
}
