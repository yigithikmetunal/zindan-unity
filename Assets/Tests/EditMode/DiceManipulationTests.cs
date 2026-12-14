using System.Linq;
using NUnit.Framework;
using Zindan.Core;

namespace Zindan.Tests
{
    [TestFixture]
    public sealed class DiceManipulationTests
    {
        [Test]
        public void WarriorBoost_Adds1Or2_DeductsHp_AndNeverExceeds6()
        {
            var hero = new HeroState { Hp = 30, MaxHp = 50 };
            var pool = new ForesightPool(new FixedRandomProvider(4, 5, 2));

            var b1 = DiceManipulation.WarriorBoost(hero, pool, pool.Dice[0].Id, 1);
            Assert.IsTrue(b1.Applied);
            Assert.AreEqual(5, pool.Dice[0].Value);
            Assert.AreEqual(28, hero.Hp);

            // 5 + 2 must clamp strictly to 6
            var b2 = DiceManipulation.WarriorBoost(hero, pool, pool.Dice[1].Id, 2);
            Assert.IsTrue(b2.Applied);
            Assert.AreEqual(6, pool.Dice[1].Value);
            Assert.AreEqual(24, hero.Hp);

            // Blocked if HP too low
            hero.Hp = 4;
            var blocked = DiceManipulation.WarriorBoost(hero, pool, pool.Dice[2].Id, 2);
            Assert.IsFalse(blocked.Applied);
            Assert.AreEqual(4, hero.Hp);
        }

        [Test]
        public void RogueFlip_FlipsAllSixFacesToOppositeWithinBounds()
        {
            int[] inputs = { 1, 2, 3, 4, 5, 6 };
            int[] expected = { 6, 5, 4, 3, 2, 1 };

            for (int i = 0; i < inputs.Length; i++)
            {
                var pool = new ForesightPool(new FixedRandomProvider(inputs[i], 3, 3));
                var res = DiceManipulation.RogueFlip(pool, pool.Dice[0].Id);
                Assert.IsTrue(res.Applied);
                Assert.AreEqual(expected[i], pool.Dice[0].Value);
                Assert.That(pool.Dice[0].Value, Is.InRange(1, 6));
            }
        }

        [Test]
        public void RogueSplit_Splits2Through6IntoValidDice_AndRejects1()
        {
            var pool5 = new ForesightPool(new FixedRandomProvider(5, 2, 1));
            var split5 = DiceManipulation.RogueSplit(pool5, pool5.Dice[0].Id);
            Assert.IsTrue(split5.Applied);
            CollectionAssert.AreEqual(new[] { 3, 2, 2, 1 }, pool5.Dice.Select(d => d.Value).ToArray());

            var reject1 = DiceManipulation.RogueSplit(pool5, pool5.Dice[3].Id);
            Assert.IsFalse(reject1.Applied);
        }

        [Test]
        public void MageCombine_HandlesNormalCombineAndOverloadAbove6()
        {
            var hero = new HeroState { Hp = 40, MaxHp = 50 };
            var clocks = new ClockManager();

            // Normal combine: 2 + 3 = 5, no overload
            var poolNormal = new ForesightPool(new FixedRandomProvider(2, 3, 4));
            var normalRes = DiceManipulation.MageCombine(hero, poolNormal, clocks, poolNormal.Dice[0].Id, poolNormal.Dice[1].Id, inCombat: false);
            Assert.IsTrue(normalRes.Applied);
            Assert.IsFalse(normalRes.OverloadTriggered);
            CollectionAssert.AreEqual(new[] { 5, 4 }, poolNormal.Dice.Select(d => d.Value).ToArray());
            Assert.AreEqual(40, hero.Hp);

            // Overload combine: 4 + 5 = 9 -> clamped to 6, -3 HP, Threat Clock +1
            var poolOver = new ForesightPool(new FixedRandomProvider(4, 5, 2));
            var overRes = DiceManipulation.MageCombine(hero, poolOver, clocks, poolOver.Dice[0].Id, poolOver.Dice[1].Id, inCombat: false);
            Assert.IsTrue(overRes.Applied);
            Assert.IsTrue(overRes.OverloadTriggered);
            Assert.AreEqual(6, poolOver.Dice[0].Value);
            Assert.AreEqual(37, hero.Hp);
            Assert.AreEqual(1, clocks.GetClock(ClockManager.DragonAwakeningId).CurrentSegments);
        }

        [Test]
        public void BardManipulation_RewindsThreatClockBy1_AndAmplifiesSocialDie2x()
        {
            var clocks = new ClockManager();
            clocks.AdvanceClock(ClockManager.DragonAwakeningId, 3);

            var pool = new ForesightPool(new FixedRandomProvider(2, 4, 5));

            // Rewind Threat Clock 3 -> 2 by spending die-1
            var rewind = DiceManipulation.BardRewindThreatClock(pool, clocks, pool.Dice[0].Id, ClockManager.DragonAwakeningId);
            Assert.IsTrue(rewind.Applied);
            Assert.IsTrue(pool.Dice[0].Used);
            Assert.AreEqual(2, clocks.GetClock(ClockManager.DragonAwakeningId).CurrentSegments);

            // Amplify die-2 (+4) -> 2x (+8) in social context, normal (+4) outside social
            var amp = DiceManipulation.BardAmplifySocialDie(pool, pool.Dice[1].Id);
            Assert.IsTrue(amp.Applied);
            var consumedSocial = pool.ConsumeDie(pool.Dice[1].Id, isSocialContext: true);
            Assert.AreEqual(8, consumedSocial.EffectiveBonus);
        }

        [Test]
        public void CustomClass_AllowsOnlySelectedManipulationSchools()
        {
            var chosen = new[] { ManipulationSchool.Warrior, ManipulationSchool.Bard };
            Assert.IsTrue(DiceManipulation.CanUseSchool(HeroClassId.Custom, ManipulationSchool.Warrior, chosen));
            Assert.IsTrue(DiceManipulation.CanUseSchool(HeroClassId.Custom, ManipulationSchool.Bard, chosen));
            Assert.IsFalse(DiceManipulation.CanUseSchool(HeroClassId.Custom, ManipulationSchool.Mage, chosen));
            Assert.IsFalse(DiceManipulation.CanUseSchool(HeroClassId.Custom, ManipulationSchool.Rogue, chosen));
        }
    }
}
