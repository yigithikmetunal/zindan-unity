using System;
using System.Collections.Generic;
using System.Linq;

namespace Zindan.Core
{
    public enum ManipulationSchool
    {
        Warrior,
        Rogue,
        Mage,
        Bard
    }

    public sealed class ManipulationResult
    {
        public bool Applied { get; set; }
        public bool OverloadTriggered { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    /// <summary>
    /// Class-specific Foresight d6 manipulation rules, strictly preserving [1..6] die bounds:
    /// - Warrior (Knight): +1 (-2 HP) or +2 (-4 HP)
    /// - Rogue: Flip (7 - value) or Split (value >= 2 into ceil/floor)
    /// - Mage: Combine two dice (clamped to 6; sum > 6 triggers Overload: -3 HP + Threat Clock +1)
    /// - Bard: Rewind a Threat Clock by -1 (spends die) OR amplify die 2x for dialogue/trade
    /// - Custom: Allows selecting any 2 ManipulationSchools!
    /// </summary>
    public static class DiceManipulation
    {
        private static int ClampD6(int v) => Math.Max(1, Math.Min(6, v));

        public static bool CanUseSchool(
            HeroClassId classId,
            ManipulationSchool school,
            IReadOnlyCollection<ManipulationSchool> customSchools = null)
        {
            switch (classId)
            {
                case HeroClassId.Knight: return school == ManipulationSchool.Warrior;
                case HeroClassId.Rogue: return school == ManipulationSchool.Rogue;
                case HeroClassId.Mage: return school == ManipulationSchool.Mage;
                case HeroClassId.Bard: return school == ManipulationSchool.Bard;
                case HeroClassId.Custom:
                    return customSchools != null && customSchools.Contains(school);
                default:
                    return false;
            }
        }

        public static ManipulationResult WarriorBoost(
            HeroState hero,
            ForesightPool pool,
            string dieId,
            int boost)
        {
            if (boost != 1 && boost != 2)
                return new ManipulationResult { Applied = false, Message = "Savaşçı yalnızca +1 veya +2 artırabilir." };

            var die = pool.Dice.FirstOrDefault(d => d.Id == dieId && !d.Used && d.Status != ForesightDieStatus.Locked);
            if (die == null)
                return new ManipulationResult { Applied = false, Message = "Kullanılabilir Öngörü zarı bulunamadı." };

            int hpCost = boost == 2 ? 4 : 2;
            if (hero.Hp <= hpCost)
                return new ManipulationResult { Applied = false, Message = $"Yetersiz can (en az {hpCost + 1} Can gerekir)." };

            int oldVal = die.Value;
            die.Value = ClampD6(die.Value + boost);
            hero.Hp -= hpCost;

            return new ManipulationResult
            {
                Applied = true,
                Message = $"Savaşçı Zorlaması: {oldVal} → {die.Value} (-{hpCost} Can)."
            };
        }

        public static ManipulationResult RogueFlip(ForesightPool pool, string dieId)
        {
            var die = pool.Dice.FirstOrDefault(d => d.Id == dieId && !d.Used && d.Status != ForesightDieStatus.Locked);
            if (die == null)
                return new ManipulationResult { Applied = false, Message = "Kullanılabilir Öngörü zarı bulunamadı." };

            int oldVal = die.Value;
            die.Value = ClampD6(7 - die.Value);

            return new ManipulationResult
            {
                Applied = true,
                Message = $"Hırsız Hilesi: {oldVal} → {die.Value}."
            };
        }

        public static ManipulationResult RogueSplit(ForesightPool pool, string dieId)
        {
            var die = pool.Dice.FirstOrDefault(d => d.Id == dieId && !d.Used && d.Status != ForesightDieStatus.Locked);
            if (die == null)
                return new ManipulationResult { Applied = false, Message = "Kullanılabilir Öngörü zarı bulunamadı." };

            if (die.Value < 2)
                return new ManipulationResult { Applied = false, Message = "1 değerindeki zar ikiye bölünemez." };

            int original = die.Value;
            int first = ClampD6((int)Math.Ceiling(original / 2.0));
            int second = ClampD6((int)Math.Floor(original / 2.0));

            die.Value = first;
            pool.InsertSplitDie(die.Id, second);

            return new ManipulationResult
            {
                Applied = true,
                Message = $"Hırsız Bölmesi: {original} → {first} ve {second}."
            };
        }

        public static ManipulationResult MageCombine(
            HeroState hero,
            ForesightPool pool,
            ClockManager clocks,
            string firstDieId,
            string secondDieId,
            bool inCombat)
        {
            if (firstDieId == secondDieId)
                return new ManipulationResult { Applied = false, Message = "Aynı zar kendisiyle birleştirilemez." };

            var first = pool.Dice.FirstOrDefault(d => d.Id == firstDieId && !d.Used && d.Status != ForesightDieStatus.Locked);
            var second = pool.Dice.FirstOrDefault(d => d.Id == secondDieId && !d.Used && d.Status != ForesightDieStatus.Locked);
            if (first == null || second == null)
                return new ManipulationResult { Applied = false, Message = "Birleştirmek için iki kullanılabilir zar gerekir." };

            int rawSum = first.Value + second.Value;
            bool overload = rawSum > 6;
            first.Value = ClampD6(rawSum);
            pool.RemoveDie(second.Id);

            if (overload)
            {
                hero.Hp = Math.Max(0, hero.Hp - 3);
                string threatClockId = inCombat ? ClockManager.EnemyReinforcementId : ClockManager.DragonAwakeningId;
                clocks.AdvanceClock(threatClockId, 1);
            }

            return new ManipulationResult
            {
                Applied = true,
                OverloadTriggered = overload,
                Message = overload
                    ? $"Büyücü Birleştirmesi ({rawSum} → 6) — AŞIRI YÜK! (-3 Can, Tehdit Saati +1)"
                    : $"Büyücü Birleştirmesi → {first.Value}."
            };
        }

        /// <summary>
        /// Bard Ability A: Spends an unused Foresight die to rewind an active Threat Clock by -1 segment.
        /// </summary>
        public static ManipulationResult BardRewindThreatClock(
            ForesightPool pool,
            ClockManager clocks,
            string dieId,
            string threatClockId)
        {
            var clock = clocks.GetClock(threatClockId);
            if (clock == null || clock.Type != ClockType.Threat || clock.CurrentSegments <= 0)
                return new ManipulationResult { Applied = false, Message = "Geri çekilecek ilerlemiş bir Tehdit Saati yok." };

            var consumed = pool.ConsumeDie(dieId);
            if (!consumed.Consumed)
                return new ManipulationResult { Applied = false, Message = "Kullanılabilir Öngörü zarı bulunamadı." };

            clocks.RewindClock(threatClockId, 1);
            return new ManipulationResult
            {
                Applied = true,
                Message = $"Ozan Ezgisi: {clock.Name} Saati -1 dilim geri çekildi."
            };
        }

        /// <summary>
        /// Bard Ability B: Amplifies an unused Foresight die to grant 2x bonus in dialogue or trade checks.
        /// </summary>
        public static ManipulationResult BardAmplifySocialDie(ForesightPool pool, string dieId)
        {
            var die = pool.Dice.FirstOrDefault(d => d.Id == dieId && !d.Used && d.Status != ForesightDieStatus.Locked);
            if (die == null)
                return new ManipulationResult { Applied = false, Message = "Kullanılabilir Öngörü zarı bulunamadı." };

            if (die.SocialAmplified)
                return new ManipulationResult { Applied = false, Message = "Bu zar zaten 2× Ozan etkisi taşıyor." };

            die.SocialAmplified = true;
            return new ManipulationResult
            {
                Applied = true,
                Message = $"Ozan Belagati: (+{die.Value}) zarı diyalog ve ticarette 2× (+{die.Value * 2}) etki verir."
            };
        }
    }
}
