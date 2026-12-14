using System.Linq;
using NUnit.Framework;
using Zindan.Core;

namespace Zindan.Tests
{
    [TestFixture]
    public sealed class ForesightPoolTests
    {
        [Test]
        public void InitialPool_RollsThreeD6AndCalculatesTurnsUntilRefresh()
        {
            var pool = new ForesightPool(new FixedRandomProvider(2, 5, 6));
            Assert.AreEqual(1, pool.TurnCounter);
            Assert.AreEqual(3, pool.TurnsUntilRefresh);
            CollectionAssert.AreEqual(new[] { 2, 5, 6 }, pool.Dice.Select(d => d.Value).ToArray());
        }

        [Test]
        public void ThreeTurnCycle_RefreshesStrictlyOnTurnMod3Equals1_AndClearsUnusedDice()
        {
            var rng = new FixedRandomProvider(1, 3, 5, 6, 4, 2);
            var pool = new ForesightPool(rng);

            pool.ConsumeDie(pool.Dice[0].Id);
            Assert.IsTrue(pool.Dice[0].Used);

            var t2 = pool.AdvanceTurn(rng);
            Assert.IsFalse(t2.Refreshed);
            Assert.AreEqual(2, pool.TurnCounter);
            Assert.AreEqual(2, pool.TurnsUntilRefresh);

            var t3 = pool.AdvanceTurn(rng);
            Assert.IsFalse(t3.Refreshed);
            Assert.AreEqual(3, pool.TurnCounter);
            Assert.AreEqual(1, pool.TurnsUntilRefresh);

            var t4 = pool.AdvanceTurn(rng);
            Assert.IsTrue(t4.Refreshed);
            Assert.AreEqual(4, pool.TurnCounter);
            Assert.AreEqual(3, pool.TurnsUntilRefresh);
            CollectionAssert.AreEqual(new[] { 6, 4, 2 }, pool.Dice.Select(d => d.Value).ToArray());
            Assert.IsTrue(pool.Dice.All(d => !d.Used));
        }

        [Test]
        public void LockedDie_BlocksDirectUse_CanBeShatteredWith3Hp_OrExpiresAfter1Turn()
        {
            var rng = new FixedRandomProvider(2, 6, 4);
            var pool = new ForesightPool(rng);
            var hero = new HeroState { Hp = 30, MaxHp = 50 };

            var locked = pool.LockHighestDie(turns: 1);
            Assert.IsNotNull(locked);
            Assert.AreEqual(6, locked.Value);
            Assert.AreEqual(ForesightDieStatus.Locked, locked.Status);

            Assert.IsFalse(pool.SelectDie(locked.Id));
            Assert.IsFalse(pool.ConsumeDie(locked.Id).Consumed);

            // Shatter lock with 3 HP
            Assert.IsTrue(pool.UnlockDieWithHp(hero, locked.Id));
            Assert.AreEqual(27, hero.Hp);
            Assert.AreEqual(ForesightDieStatus.Normal, locked.Status);
            Assert.AreEqual(locked.Id, pool.SelectedDieId);

            // Lock again and verify natural 1-turn expiry
            pool.LockHighestDie(turns: 1);
            pool.AdvanceTurn(rng);
            Assert.AreEqual(ForesightDieStatus.Normal, pool.Dice[1].Status);
        }

        [Test]
        public void PoisonedDie_Deals3DamageOnSpend_AndExplodesOnThirdTurnRefreshIfUnspent()
        {
            var pool = new ForesightPool(new FixedRandomProvider(5, 3, 2));
            var poisoned = pool.PoisonNormalDie(new FixedRandomProvider(0));
            Assert.AreEqual(ForesightDieStatus.Poisoned, poisoned.Status);

            var spend = pool.ConsumeDie(poisoned.Id);
            Assert.IsTrue(spend.Consumed);
            Assert.AreEqual(5, spend.EffectiveBonus);
            Assert.AreEqual(ForesightPool.PoisonDamageAmount, spend.PoisonDamage);

            // Now poison another die and leave it unspent until refresh
            var poisoned2 = pool.PoisonNormalDie(new FixedRandomProvider(0));
            Assert.AreEqual(ForesightDieStatus.Poisoned, poisoned2.Status);

            var refreshRng = new FixedRandomProvider(4, 4, 4);
            pool.AdvanceTurn(refreshRng); // turn 2
            pool.AdvanceTurn(refreshRng); // turn 3
            var t4 = pool.AdvanceTurn(refreshRng); // turn 4 refresh
            Assert.IsTrue(t4.Refreshed);
            Assert.AreEqual(ForesightPool.PoisonDamageAmount, t4.PoisonExplosionDamage);
        }

        [Test]
        public void ConsumeDie_PreventsDoubleSpendingSameDie()
        {
            var pool = new ForesightPool(new FixedRandomProvider(6, 5, 4));
            string id = pool.Dice[0].Id;

            Assert.IsTrue(pool.ConsumeDie(id).Consumed);
            Assert.IsFalse(pool.ConsumeDie(id).Consumed);
        }

        [Test]
        public void TradeHaggle_SupportsDirectForesightDiscountAndD20PartialSuccessTiers()
        {
            var state = new GameState();
            state.Hero.Stats.Cha = 12; // +1 mod
            var clocks = new ClockManager();

            // Direct Foresight Discount: die value 4 -> 4 * 5 = 20 gold (capped at 50% of 60 = 30)
            var poolDirect = new ForesightPool(new FixedRandomProvider(4, 2, 1));
            poolDirect.SelectDie(poolDirect.Dice[0].Id, ForesightUseMode.TradeDiscount);
            var engine = new D20Engine(new FixedRandomProvider(14, 10, 5));

            var directRes = engine.ResolveTradeHaggle(state, poolDirect, clocks, itemBasePrice: 60);
            Assert.IsTrue(directRes.UsedDirectForesightDiscount);
            Assert.AreEqual(20, directRes.DiscountGold);
            Assert.AreEqual(0, directRes.ThreatClockAdded);

            // d20 Haggle Full (14 + 1 = 15) -> 30% discount, 0 clock
            var poolEmpty = new ForesightPool(new FixedRandomProvider(1, 1, 1));
            var fullRes = engine.ResolveTradeHaggle(state, poolEmpty, clocks, itemBasePrice: 100);
            Assert.AreEqual(D20OutcomeTier.Full, fullRes.Roll.Tier);
            Assert.AreEqual(30, fullRes.DiscountGold);
            Assert.AreEqual(0, clocks.GetClock(ClockManager.DragonAwakeningId).CurrentSegments);

            // d20 Haggle Partial (10 + 1 = 11) -> 15% discount, Threat +1
            var partialRes = engine.ResolveTradeHaggle(state, poolEmpty, clocks, itemBasePrice: 100);
            Assert.AreEqual(D20OutcomeTier.Partial, partialRes.Roll.Tier);
            Assert.AreEqual(15, partialRes.DiscountGold);
            Assert.AreEqual(1, clocks.GetClock(ClockManager.DragonAwakeningId).CurrentSegments);

            // d20 Haggle Fail (5 + 1 = 6) -> 0 discount, Threat +2
            var failRes = engine.ResolveTradeHaggle(state, poolEmpty, clocks, itemBasePrice: 100);
            Assert.AreEqual(D20OutcomeTier.Fail, failRes.Roll.Tier);
            Assert.AreEqual(0, failRes.DiscountGold);
            Assert.AreEqual(3, clocks.GetClock(ClockManager.DragonAwakeningId).CurrentSegments);
        }
    }
}
