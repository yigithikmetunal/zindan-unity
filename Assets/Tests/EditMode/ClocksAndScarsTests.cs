using System.Collections.Generic;
using NUnit.Framework;
using Zindan.Core;

namespace Zindan.Tests
{
    [TestFixture]
    public sealed class ClocksAndScarsTests
    {
        [Test]
        public void Clocks_4_6_8Segments_AdvanceCorrectlyWith1And2Ticks()
        {
            var clocks = new ClockManager();

            clocks.AdvanceClock(ClockManager.EnemyReinforcementId, 1);
            clocks.AdvanceClock(ClockManager.EnemyReinforcementId, 2);
            Assert.AreEqual(3, clocks.GetClock(ClockManager.EnemyReinforcementId).CurrentSegments);

            clocks.AdvanceClock(ClockManager.AncientWeaknessId, 2);
            Assert.AreEqual(2, clocks.GetClock(ClockManager.AncientWeaknessId).CurrentSegments);

            clocks.AdvanceClock(ClockManager.DragonAwakeningId, 1);
            clocks.AdvanceClock(ClockManager.DragonAwakeningId, 2);
            Assert.AreEqual(3, clocks.GetClock(ClockManager.DragonAwakeningId).CurrentSegments);
        }

        [Test]
        public void ClockCompletion_FiresEventExactlyOnceAndResetsCleanly()
        {
            var clocks = new ClockManager();
            var fired = new List<string>();
            clocks.OnClockEventTriggered += evt => fired.Add(evt);

            clocks.AdvanceClock(ClockManager.EnemyReinforcementId, 3);
            Assert.AreEqual(0, fired.Count);

            var res = clocks.AdvanceClock(ClockManager.EnemyReinforcementId, 1);
            Assert.IsTrue(res.Completed);
            Assert.AreEqual(1, fired.Count);
            Assert.AreEqual("TRIGGER_ENEMY_REINFORCEMENT_AMBUSH", fired[0]);
            Assert.AreEqual(0, clocks.GetClock(ClockManager.EnemyReinforcementId).CurrentSegments);
            Assert.AreEqual(1, clocks.GetClock(ClockManager.EnemyReinforcementId).CompletedCount);
        }

        [Test]
        public void ClockOverflow_3Of4Plus2_DoesNotExceedCapOrDoubleTrigger()
        {
            var clocks = new ClockManager();
            int triggerCount = 0;
            clocks.OnClockEventTriggered += _ => triggerCount++;

            clocks.AdvanceClock(ClockManager.EnemyReinforcementId, 3);
            var overflow = clocks.AdvanceClock(ClockManager.EnemyReinforcementId, 2);

            Assert.IsTrue(overflow.Completed);
            Assert.AreEqual(1, triggerCount);
            Assert.AreEqual(0, clocks.GetClock(ClockManager.EnemyReinforcementId).CurrentSegments);
            Assert.LessOrEqual(clocks.GetClock(ClockManager.EnemyReinforcementId).CurrentSegments, 4);
        }

        [Test]
        public void DragonAwakening_FiresStageMilestones2_4_6_8_Deterministically()
        {
            var clocks = new ClockManager();
            var events = new List<string>();
            clocks.OnClockEventTriggered += e => events.Add(e);

            clocks.AdvanceClock(ClockManager.DragonAwakeningId, 2);
            CollectionAssert.Contains(events, "AWAKENING_STAGE_2");
            Assert.AreEqual(2, clocks.GetDragonAwakeningAtmosphereStage());

            clocks.AdvanceClock(ClockManager.DragonAwakeningId, 2); // 4/8
            CollectionAssert.Contains(events, "ATMOSPHERE_STAGE_4_VIGNETTE");
            Assert.AreEqual(4, clocks.GetDragonAwakeningAtmosphereStage());

            clocks.AdvanceClock(ClockManager.DragonAwakeningId, 2); // 6/8
            CollectionAssert.Contains(events, "TRIGGER_APPRENTICE_TAVERN_ECHO");
            Assert.AreEqual(6, clocks.GetDragonAwakeningAtmosphereStage());

            clocks.AdvanceClock(ClockManager.DragonAwakeningId, 2); // 8/8 -> completes
            CollectionAssert.Contains(events, "TRIGGER_DRAGON_AWAKENING_FLAME_WAVE");
            Assert.AreEqual(8, clocks.GetDragonAwakeningAtmosphereStage());
        }

        [Test]
        public void ScarManager_ZeroOrNegativeHp_GrantsFirst3ScarsAndRecovers40PercentHp()
        {
            var scars = new ScarManager();
            var rng = new FixedRandomProvider(0, 0, 0);
            var hero = new HeroState { Hp = 0, MaxHp = 50 };

            // 1st drop: deep_burn (-6 MaxHp => 44, 40% => 18)
            var drop1 = scars.ResolveZeroHp(hero, rng);
            Assert.IsFalse(drop1.IsGameOver);
            Assert.AreEqual("deep_burn", drop1.AwardedScar.Id);
            Assert.AreEqual(44, hero.MaxHp);
            Assert.AreEqual(18, hero.Hp);
            Assert.AreEqual(3, scars.GetDamageBonus(hero.Scars));

            // 2nd drop at negative HP (-15): cracked_ribs (+2 AC)
            hero.Hp = -15;
            var drop2 = scars.ResolveZeroHp(hero, rng);
            Assert.IsFalse(drop2.IsGameOver);
            Assert.AreEqual("cracked_ribs", drop2.AwardedScar.Id);
            Assert.AreEqual(2, scars.GetAcBonus(hero.Scars));
            Assert.AreEqual(18, hero.Hp);

            // 3rd drop: paranoia (+2 WIS, -2 CHA)
            hero.Hp = 0;
            var drop3 = scars.ResolveZeroHp(hero, rng);
            Assert.IsFalse(drop3.IsGameOver);
            Assert.AreEqual("paranoia", drop3.AwardedScar.Id);
            Assert.AreEqual(3, hero.Scars.Count);
            Assert.AreEqual(3, scars.GetStatBonus(hero.Scars, StatType.Wis)); // +1 ribs +2 paranoia
        }

        [Test]
        public void ScarManager_FourthDropWith3Scars_TriggersGameOverAndNeverAddsFourthScar()
        {
            var scars = new ScarManager();
            string firedEvent = null;
            scars.OnGameOverTriggered += e => firedEvent = e;

            var hero = new HeroState
            {
                Hp = 0,
                MaxHp = 44,
                Scars = new List<string> { "deep_burn", "cracked_ribs", "paranoia" }
            };

            var res = scars.ResolveZeroHp(hero, new FixedRandomProvider(0));
            Assert.IsTrue(res.IsGameOver);
            Assert.IsNull(res.AwardedScar);
            Assert.AreEqual(3, hero.Scars.Count);
            Assert.AreEqual(0, hero.Hp);
            Assert.AreEqual(ScarManager.GameOverEventId, firedEvent);
        }
    }
}
