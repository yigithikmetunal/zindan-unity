using NUnit.Framework;
using Zindan.Core;

namespace Zindan.Tests
{
    [TestFixture]
    public sealed class D20AndStancesTests
    {
        [Test]
        public void ClassifyOutcome_StandardThresholdsAndNaturalCrits_AreExact()
        {
            Assert.AreEqual(D20OutcomeTier.Full, D20Engine.ClassifyOutcome(15, 15));
            Assert.AreEqual(D20OutcomeTier.Partial, D20Engine.ClassifyOutcome(14, 14));
            Assert.AreEqual(D20OutcomeTier.Partial, D20Engine.ClassifyOutcome(10, 10));
            Assert.AreEqual(D20OutcomeTier.Fail, D20Engine.ClassifyOutcome(9, 9));
            Assert.AreEqual(D20OutcomeTier.Full, D20Engine.ClassifyOutcome(20, 11));
            Assert.AreEqual(D20OutcomeTier.Fail, D20Engine.ClassifyOutcome(1, 19));
        }

        [Test]
        public void RollCheck_ForesightBoost_ElevatesPartialToFullSuccess()
        {
            var engine = new D20Engine(new FixedRandomProvider(11, 11));

            var baseRoll = engine.RollCheck("İkna", modifier: 0, foresightBonus: 0);
            Assert.AreEqual(11, baseRoll.Total);
            Assert.AreEqual(D20OutcomeTier.Partial, baseRoll.Tier);

            var boosted = engine.RollCheck("İkna", modifier: 0, foresightBonus: 4);
            Assert.AreEqual(15, boosted.Total);
            Assert.AreEqual(D20OutcomeTier.Full, boosted.Tier);
        }

        [Test]
        public void AggressiveStance_LowersFullThresholdTo13_AddsDamage_AndMultipliesIncomingFailDamage()
        {
            var rules = D20Engine.GetStanceRules(CombatStance.Aggressive);
            Assert.AreEqual(13, rules.FullSuccessThreshold);
            Assert.AreEqual(2, rules.DamageDelta);
            Assert.IsTrue(rules.AllowExtraPowerDamage);

            var engine = new D20Engine(new FixedRandomProvider(13, 12));
            Assert.AreEqual(D20OutcomeTier.Full, engine.RollCombatAction("Saldırı", 0, CombatStance.Aggressive).Tier);
            Assert.AreEqual(D20OutcomeTier.Partial, engine.RollCombatAction("Saldırı", 0, CombatStance.Aggressive).Tier);

            // 7 * 1.5 = 10.5 -> Ceiling 11 on Fail; unchanged on Full/Partial
            Assert.AreEqual(11, D20Engine.CalculateIncomingDamageWithStance(7, CombatStance.Aggressive, D20OutcomeTier.Fail));
            Assert.AreEqual(7, D20Engine.CalculateIncomingDamageWithStance(7, CombatStance.Aggressive, D20OutcomeTier.Full));
        }

        [Test]
        public void BalancedStance_UsesStandard15ThresholdAndNormalDamage()
        {
            var rules = D20Engine.GetStanceRules(CombatStance.Balanced);
            Assert.AreEqual(15, rules.FullSuccessThreshold);
            Assert.AreEqual(0, rules.DamageDelta);
            Assert.IsFalse(rules.PreventsClockOnPartial);
            Assert.AreEqual(9, D20Engine.CalculateIncomingDamageWithStance(9, CombatStance.Balanced, D20OutcomeTier.Fail));
        }

        [Test]
        public void DefensiveStance_PreventsClockOnPartial_ReducesDamage_AndDisablesExtraPower()
        {
            var rules = D20Engine.GetStanceRules(CombatStance.Defensive);
            Assert.AreEqual(15, rules.FullSuccessThreshold);
            Assert.AreEqual(-2, rules.DamageDelta);
            Assert.IsTrue(rules.PreventsClockOnPartial);
            Assert.AreEqual(2, rules.DefensivePartialHpCost);
            Assert.IsFalse(rules.AllowExtraPowerDamage);

            var pool = new ForesightPool(new FixedRandomProvider(5, 4, 3));
            Assert.IsFalse(pool.SetMode(ForesightUseMode.CombatDamage, CombatStance.Defensive));
            Assert.IsTrue(pool.SetMode(ForesightUseMode.D20Boost, CombatStance.Defensive));
        }

        [Test]
        public void LowReputationRegion_RaisesDialogueFullSuccessThresholdTo16()
        {
            var rep = new FactionReputation { Mages = -1 };
            var engine = new D20Engine(new FixedRandomProvider(15, 16, 15));

            // In Yıldızgözü Kulesi (Mages region) -> 15 is Partial, 16 is Full
            var tower15 = engine.RollRegionalDialogueOrExplore("Arkanik İkna", 0, "tower", rep);
            var tower16 = engine.RollRegionalDialogueOrExplore("Arkanik İkna", 0, "tower", rep);
            Assert.AreEqual(16, tower15.FullThreshold);
            Assert.AreEqual(D20OutcomeTier.Partial, tower15.Tier);
            Assert.AreEqual(D20OutcomeTier.Full, tower16.Tier);

            // In neutral Mines -> 15 remains Full
            var mines15 = engine.RollRegionalDialogueOrExplore("Keşif", 0, "mines", rep);
            Assert.AreEqual(15, mines15.FullThreshold);
            Assert.AreEqual(D20OutcomeTier.Full, mines15.Tier);
        }
    }
}
