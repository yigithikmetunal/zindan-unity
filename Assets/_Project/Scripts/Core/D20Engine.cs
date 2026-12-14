using System;

namespace Zindan.Core
{
    public enum D20OutcomeTier
    {
        Full,
        Partial,
        Fail
    }

    public enum CombatStance
    {
        Aggressive,
        Balanced,
        Defensive
    }

    public sealed class StanceRules
    {
        public CombatStance Stance { get; }
        public int FullSuccessThreshold { get; }
        public int DamageDelta { get; }
        public float FailIncomingMultiplier { get; }
        public bool PreventsClockOnPartial { get; }
        public int DefensivePartialHpCost { get; }
        public bool AllowExtraPowerDamage { get; }

        public StanceRules(
            CombatStance stance,
            int fullSuccessThreshold,
            int damageDelta,
            float failIncomingMultiplier,
            bool preventsClockOnPartial,
            int defensivePartialHpCost,
            bool allowExtraPowerDamage)
        {
            Stance = stance;
            FullSuccessThreshold = fullSuccessThreshold;
            DamageDelta = damageDelta;
            FailIncomingMultiplier = failIncomingMultiplier;
            PreventsClockOnPartial = preventsClockOnPartial;
            DefensivePartialHpCost = defensivePartialHpCost;
            AllowExtraPowerDamage = allowExtraPowerDamage;
        }
    }

    public sealed class D20RollResult
    {
        public string Label { get; }
        public int RawRoll { get; }
        public int Modifier { get; }
        public int ForesightBonus { get; }
        public int Total { get; }
        public int FullThreshold { get; }
        public D20OutcomeTier Tier { get; }
        public bool IsNatural20 => RawRoll == 20;
        public bool IsNatural1 => RawRoll == 1;
        public bool IsActionExecuted => Tier == D20OutcomeTier.Full || Tier == D20OutcomeTier.Partial;

        public D20RollResult(
            string label,
            int rawRoll,
            int modifier,
            int foresightBonus,
            int total,
            int fullThreshold,
            D20OutcomeTier tier)
        {
            Label = label;
            RawRoll = rawRoll;
            Modifier = modifier;
            ForesightBonus = foresightBonus;
            Total = total;
            FullThreshold = fullThreshold;
            Tier = tier;
        }
    }

    public sealed class TradeHaggleResult
    {
        public D20RollResult Roll { get; set; }
        public int DiscountGold { get; set; }
        public int ThreatClockAdded { get; set; }
        public int PoisonDamageTaken { get; set; }
        public bool UsedDirectForesightDiscount { get; set; }
    }

    /// <summary>
    /// Unified 1d20 Partial-Success resolution engine supporting Combat Stances,
    /// Foresight boosts, and Faction Low-Reputation regional thresholds.
    /// </summary>
    public sealed class D20Engine
    {
        public const int DefaultFullThreshold = 15;
        public const int PartialSuccessThreshold = 10;

        private readonly IRandomProvider _rng;

        public D20Engine(IRandomProvider rng)
        {
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
        }

        public static StanceRules GetStanceRules(CombatStance stance)
        {
            switch (stance)
            {
                case CombatStance.Aggressive:
                    return new StanceRules(CombatStance.Aggressive, 13, +2, 1.5f, false, 0, true);
                case CombatStance.Defensive:
                    return new StanceRules(CombatStance.Defensive, 15, -2, 1.0f, true, 2, false);
                default:
                    return new StanceRules(CombatStance.Balanced, 15, 0, 1.0f, false, 0, true);
            }
        }

        public static D20OutcomeTier ClassifyOutcome(int rawRoll, int total, int fullThreshold = DefaultFullThreshold)
        {
            if (rawRoll == 20) return D20OutcomeTier.Full;
            if (rawRoll == 1) return D20OutcomeTier.Fail;
            if (total >= fullThreshold) return D20OutcomeTier.Full;
            if (total >= PartialSuccessThreshold) return D20OutcomeTier.Partial;
            return D20OutcomeTier.Fail;
        }

        public D20RollResult RollCheck(
            string label,
            int modifier,
            int foresightBonus = 0,
            int fullThreshold = DefaultFullThreshold)
        {
            int raw = Math.Max(1, Math.Min(20, _rng.RollDie(20)));
            int total = raw + modifier + foresightBonus;
            var tier = ClassifyOutcome(raw, total, fullThreshold);
            return new D20RollResult(label, raw, modifier, foresightBonus, total, fullThreshold, tier);
        }

        public D20RollResult RollCombatAction(
            string label,
            int modifier,
            CombatStance stance,
            int foresightBonus = 0)
        {
            var rules = GetStanceRules(stance);
            return RollCheck(label, modifier, foresightBonus, rules.FullSuccessThreshold);
        }

        public D20RollResult RollRegionalDialogueOrExplore(
            string label,
            int modifier,
            string locationId,
            FactionReputation reputation,
            int foresightBonus = 0)
        {
            int fullThreshold = FactionSystem.GetDialogueFullThreshold(locationId, reputation);
            return RollCheck(label, modifier, foresightBonus, fullThreshold);
        }

        public static int CalculateIncomingDamageWithStance(
            int baseDamage,
            CombatStance stance,
            D20OutcomeTier? lastPlayerOutcome)
        {
            var rules = GetStanceRules(stance);
            if (lastPlayerOutcome == D20OutcomeTier.Fail && rules.FailIncomingMultiplier > 1.0f)
            {
                return (int)Math.Ceiling(baseDamage * rules.FailIncomingMultiplier);
            }
            return baseDamage;
        }

        public TradeHaggleResult ResolveTradeHaggle(
            GameState state,
            ForesightPool pool,
            ClockManager clocks,
            int itemBasePrice)
        {
            var result = new TradeHaggleResult();
            var armed = pool.GetSelectedDie();

            // Mode A: Direct flat discount via Foresight die
            if (armed != null && pool.SelectedMode == ForesightUseMode.TradeDiscount)
            {
                var consume = pool.ConsumeDie(armed.Id);
                result.UsedDirectForesightDiscount = true;
                result.PoisonDamageTaken = consume.PoisonDamage;
                if (consume.PoisonDamage > 0)
                {
                    state.Hero.Hp = Math.Max(0, state.Hero.Hp - consume.PoisonDamage);
                }

                int effectiveVal = consume.EffectiveBonus;
                int maxCap = (int)Math.Floor(itemBasePrice * 0.5);
                result.DiscountGold = Math.Min(maxCap, effectiveVal * 5);
                state.RunStats.ForesightDiceUsed++;
                return result;
            }

            // Mode B: 1d20 + CHA (+ optional Foresight d20 boost)
            int foresightBonus = 0;
            if (armed != null && pool.SelectedMode == ForesightUseMode.D20Boost)
            {
                var consume = pool.ConsumeDie(armed.Id);
                foresightBonus = consume.EffectiveBonus;
                result.PoisonDamageTaken = consume.PoisonDamage;
                if (consume.PoisonDamage > 0)
                {
                    state.Hero.Hp = Math.Max(0, state.Hero.Hp - consume.PoisonDamage);
                }
                state.RunStats.ForesightDiceUsed++;
            }

            int chaMod = StatBlock.CalculateModifier(state.Hero.Stats.Cha);
            int fullThreshold = FactionSystem.GetDialogueFullThreshold(state.CurrentLocationId, state.Reputation);
            var roll = RollCheck("Pazarlık", chaMod, foresightBonus, fullThreshold);
            result.Roll = roll;

            if (roll.Tier == D20OutcomeTier.Full)
            {
                result.DiscountGold = Math.Max(4, (int)Math.Round(itemBasePrice * 0.30));
            }
            else if (roll.Tier == D20OutcomeTier.Partial)
            {
                result.DiscountGold = Math.Max(2, (int)Math.Round(itemBasePrice * 0.15));
                result.ThreatClockAdded = 1;
                clocks.AdvanceClock(ClockManager.DragonAwakeningId, 1);
            }
            else
            {
                result.DiscountGold = 0;
                result.ThreatClockAdded = 2;
                clocks.AdvanceClock(ClockManager.DragonAwakeningId, 2);
            }

            return result;
        }
    }
}
