using System;

namespace Zindan.Core
{
    /// <summary>
    /// Connects the 3 factions (Halk & Krallık, Cüce Loncası, Büyücü Konseyi) directly to gameplay mechanics:
    /// - High Rep (>= +3): Kingdom rest clock shield (1x), Dwarf wear negate (1x/combat) + 30% repair discount,
    ///   Mage free lowest Foresight die reroll (1x per 3-turn cycle).
    /// - Low Rep (<= -1): Dialogue & exploration d20 Full Success threshold rises from 15+ to 16+ in that faction's region.
    /// </summary>
    public static class FactionSystem
    {
        public const int HighReputationThreshold = 3;
        public const int LowReputationThreshold = -1;
        public const int LowReputationD20Threshold = 16;
        public const double DwarfRepairDiscountRate = 0.30;

        public static FactionId? GetControllingFaction(string locationId)
        {
            switch (locationId)
            {
                case "tavern":
                case "forest":
                    return FactionId.Kingdom;
                case "mines":
                    return FactionId.Dwarves;
                case "tower":
                    return FactionId.Mages;
                default:
                    return null;
            }
        }

        public static bool HasHighReputation(FactionReputation rep, FactionId faction)
        {
            return rep != null && rep.Get(faction) >= HighReputationThreshold;
        }

        public static bool HasLowReputation(FactionReputation rep, FactionId faction)
        {
            return rep != null && rep.Get(faction) <= LowReputationThreshold;
        }

        public static int GetDialogueFullThreshold(string locationId, FactionReputation rep)
        {
            var controlling = GetControllingFaction(locationId);
            if (controlling.HasValue && HasLowReputation(rep, controlling.Value))
            {
                return LowReputationD20Threshold;
            }
            return D20Engine.DefaultFullThreshold;
        }

        /// <summary>
        /// Performs a Tavern rest: restores Hero HP & Mana to max.
        /// If Halk & Krallık High Reputation is active and unused, blocks Ejderha'nın Uyanışı +1 once.
        /// </summary>
        public static bool PerformTavernRest(GameState state, ClockManager clocks)
        {
            state.Hero.Hp = state.Hero.MaxHp;
            state.Hero.Mana = state.Hero.MaxMana;

            bool shielded =
                state.CurrentLocationId == "tavern" &&
                HasHighReputation(state.Reputation, FactionId.Kingdom) &&
                !state.KingdomRestShieldUsed;

            if (shielded)
            {
                state.KingdomRestShieldUsed = true;
                return true; // Clock shielded!
            }

            clocks.AdvanceClock(ClockManager.DragonAwakeningId, 1);
            return false;
        }

        /// <summary>
        /// Executes Büyücü Konseyi's High Reputation perk: 1x free reroll of lowest Foresight die per 3-turn cycle.
        /// </summary>
        public static bool TryMageFreeReroll(GameState state, ForesightPool pool, IRandomProvider rng)
        {
            if (!HasHighReputation(state.Reputation, FactionId.Mages)) return false;
            return pool.RerollLowestDie(rng);
        }
    }
}
