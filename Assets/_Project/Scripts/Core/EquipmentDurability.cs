using System;
using System.Collections.Generic;
using System.Linq;

namespace Zindan.Core
{
    public enum EquipmentCondition
    {
        Intact,
        Worn,
        Broken
    }

    public sealed class WearOutcome
    {
        public bool NegatedByDwarves { get; set; }
        public EquipmentCondition NewCondition { get; set; }
    }

    public sealed class RepairOutcome
    {
        public bool Repaired { get; set; }
        public int GoldCost { get; set; }
        public bool DwarfDiscountApplied { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    /// <summary>
    /// 3-tier equipment durability system (Intact / Worn / Broken) with
    /// Cüce Loncası High Reputation wear negation (1x/combat) and 30% repair discount.
    /// </summary>
    public static class EquipmentDurability
    {
        public static int GetWeaponDamagePenalty(EquipmentCondition condition)
        {
            switch (condition)
            {
                case EquipmentCondition.Worn: return -2;
                case EquipmentCondition.Broken: return -4;
                default: return 0;
            }
        }

        public static int GetArmorIncomingDamageBonus(EquipmentCondition condition)
        {
            switch (condition)
            {
                case EquipmentCondition.Worn: return 1;
                case EquipmentCondition.Broken: return 3;
                default: return 0;
            }
        }

        public static EquipmentCondition Degrade(EquipmentCondition current)
        {
            return current == EquipmentCondition.Intact
                ? EquipmentCondition.Worn
                : EquipmentCondition.Broken;
        }

        public static WearOutcome ApplyWear(GameState state, EquipmentSlot slot)
        {
            var current = slot == EquipmentSlot.Weapon
                ? state.Hero.WeaponCondition
                : state.Hero.ArmorCondition;

            bool canDwarfNegate =
                FactionSystem.HasHighReputation(state.Reputation, FactionId.Dwarves) &&
                state.Combat.IsActive &&
                !state.Combat.DwarfWearNegatedThisCombat;

            if (canDwarfNegate)
            {
                state.Combat.DwarfWearNegatedThisCombat = true;
                return new WearOutcome
                {
                    NegatedByDwarves = true,
                    NewCondition = current
                };
            }

            var next = Degrade(current);
            if (slot == EquipmentSlot.Weapon) state.Hero.WeaponCondition = next;
            else state.Hero.ArmorCondition = next;

            return new WearOutcome
            {
                NegatedByDwarves = false,
                NewCondition = next
            };
        }

        public static (int baseCost, int finalCost, bool dwarfDiscount) GetRepairCost(
            int itemBasePrice,
            EquipmentCondition condition,
            FactionReputation reputation)
        {
            if (condition == EquipmentCondition.Intact)
                return (0, 0, false);

            int price = itemBasePrice > 0 ? itemBasePrice : 30;
            int baseCost = condition == EquipmentCondition.Worn
                ? Math.Max(8, (int)Math.Round(price * 0.25))
                : Math.Max(16, (int)Math.Round(price * 0.50));

            bool dwarfDiscount = FactionSystem.HasHighReputation(reputation, FactionId.Dwarves);
            int finalCost = dwarfDiscount
                ? Math.Max(4, (int)Math.Round(baseCost * (1.0 - FactionSystem.DwarfRepairDiscountRate)))
                : baseCost;

            return (baseCost, finalCost, dwarfDiscount);
        }

        public static RepairOutcome Repair(
            GameState state,
            EquipmentSlot slot,
            IEnumerable<ItemData> itemsCatalog = null)
        {
            if (state.Combat.IsActive)
                return new RepairOutcome { Repaired = false, Message = "Çarpışma sırasında tamir yapılamaz." };

            bool validLocation =
                state.CurrentLocationId == "tavern" || state.CurrentLocationId == "mines";
            if (!validLocation)
                return new RepairOutcome { Repaired = false, Message = "Tamir için Han veya Demirçekiç Madenlerine dön." };

            var condition = slot == EquipmentSlot.Weapon
                ? state.Hero.WeaponCondition
                : state.Hero.ArmorCondition;

            if (condition == EquipmentCondition.Intact)
                return new RepairOutcome { Repaired = false, Message = "Ekipman zaten Sağlam." };

            string itemId = slot == EquipmentSlot.Weapon
                ? state.Hero.EquippedWeaponId
                : state.Hero.EquippedArmorId;

            int itemPrice = itemsCatalog?.FirstOrDefault(i => i.Id == itemId)?.Price ?? 30;
            var (_, finalCost, dwarfDiscount) = GetRepairCost(itemPrice, condition, state.Reputation);

            if (state.Hero.Gold < finalCost)
                return new RepairOutcome { Repaired = false, GoldCost = finalCost, Message = "Yetersiz altın." };

            state.Hero.Gold -= finalCost;
            state.RunStats.GoldSpent += finalCost;

            if (slot == EquipmentSlot.Weapon) state.Hero.WeaponCondition = EquipmentCondition.Intact;
            else state.Hero.ArmorCondition = EquipmentCondition.Intact;

            return new RepairOutcome
            {
                Repaired = true,
                GoldCost = finalCost,
                DwarfDiscountApplied = dwarfDiscount,
                Message = "Ekipman Sağlam duruma tamir edildi."
            };
        }
    }
}
