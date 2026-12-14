using System;
using System.Collections.Generic;
using System.Linq;

namespace Zindan.Core
{
    /// <summary>
    /// Pure C# branching story & clue evaluation engine loaded directly from story.json.
    /// Evaluates storyFlags, clues, permanent scars, Dragon Awakening echo (6/8+),
    /// and Külkanat Vaelgor final confrontation conditions.
    /// </summary>
    public sealed class StoryEngine
    {
        private readonly StoryDatabase _database;
        private readonly Dictionary<string, StoryNodeData> _nodesById;
        private readonly HashSet<string> _evidenceClueIds;

        public StoryDatabase Database => _database;

        public StoryEngine(StoryDatabase database)
        {
            _database = database ?? throw new ArgumentNullException(nameof(database));
            _nodesById = database.Nodes.ToDictionary(n => n.Id, n => n);
            _evidenceClueIds = new HashSet<string>(
                database.StoryFlags.Where(f => f.IsEvidence).Select(f => f.Id));
        }

        public StoryNodeData GetNode(string nodeId)
        {
            return _nodesById.TryGetValue(nodeId, out var node) ? node : null;
        }

        public bool HasFlag(GameState state, string flag)
        {
            if (string.IsNullOrEmpty(flag)) return false;
            return state.Flags.Contains(flag)
                || state.StoryFlags.Contains(flag)
                || state.Clues.Contains(flag);
        }

        public bool HasClue(GameState state, string clueId)
        {
            if (string.IsNullOrEmpty(clueId)) return false;
            return state.Clues.Contains(clueId)
                || state.StoryFlags.Contains(clueId)
                || state.Flags.Contains(clueId);
        }

        public int GetEvidenceClueCount(GameState state)
        {
            return _evidenceClueIds.Count(id => HasClue(state, id));
        }

        public bool IsApprenticeEchoReady(GameState state, ClockManager clocks)
        {
            return HasClue(state, "saved_apprentice")
                && !HasFlag(state, "apprentice_echo_claimed")
                && clocks.GetDragonAwakeningProgress() >= 6;
        }

        public bool CanConfrontVaelgorWithTruth(GameState state, ClockManager clocks, int minClues = 2)
        {
            bool weaknessDone = clocks.IsAncientWeaknessComplete() || HasFlag(state, "discovered_weakness");
            return weaknessDone || GetEvidenceClueCount(state) >= minClues;
        }

        public bool IsChoiceVisible(GameState state, ClockManager clocks, StoryChoiceData choice)
        {
            var c = choice.Conditions;
            if (c == null) return true;

            if (!string.IsNullOrEmpty(c.RequireFlag) && !HasFlag(state, c.RequireFlag)) return false;
            if (!string.IsNullOrEmpty(c.HideIfFlag) && HasFlag(state, c.HideIfFlag)) return false;
            if (!string.IsNullOrEmpty(c.RequireStoryFlag) && !HasFlag(state, c.RequireStoryFlag)) return false;
            if (!string.IsNullOrEmpty(c.HideIfStoryFlag) && HasFlag(state, c.HideIfStoryFlag)) return false;
            if (!string.IsNullOrEmpty(c.RequireClue) && !HasClue(state, c.RequireClue)) return false;
            if (!string.IsNullOrEmpty(c.HideIfClue) && HasClue(state, c.HideIfClue)) return false;
            if (!string.IsNullOrEmpty(c.RequireScar) && !state.Hero.Scars.Contains(c.RequireScar)) return false;
            if (c.RequireMinClues > 0 && GetEvidenceClueCount(state) < c.RequireMinClues) return false;
            if (c.RequireAwakeningMin > 0 && clocks.GetDragonAwakeningProgress() < c.RequireAwakeningMin) return false;
            if (c.RequireWeaknessFullOrMinClues > 0 &&
                !CanConfrontVaelgorWithTruth(state, clocks, c.RequireWeaknessFullOrMinClues))
            {
                return false;
            }

            return true;
        }

        public bool IsChoiceActionable(GameState state, ForesightPool pool, StoryChoiceData choice)
        {
            var c = choice.Conditions;
            if (c == null) return true;

            if (c.RequireGold > 0 && state.Hero.Gold < c.RequireGold) return false;
            if (!string.IsNullOrEmpty(c.RequireItemId) && !state.Hero.InventoryItemIds.Contains(c.RequireItemId)) return false;
            if (c.RequireUnusedForesightDie && !pool.Dice.Any(d => !d.Used && d.Status != ForesightDieStatus.Locked)) return false;

            return true;
        }

        public List<StoryChoiceData> GetVisibleChoices(GameState state, ClockManager clocks, string nodeId)
        {
            var node = GetNode(nodeId);
            if (node == null) return new List<StoryChoiceData>();
            return node.Choices.Where(ch => IsChoiceVisible(state, clocks, ch)).ToList();
        }

        public void ApplyEffect(GameState state, ClockManager clocks, ForesightPool pool, StoryChoiceEffectData effect)
        {
            if (effect == null) return;

            if (effect.FullRest)
            {
                FactionSystem.PerformTavernRest(state, clocks);
            }

            if (effect.HpDelta != 0)
                state.Hero.Hp = Math.Max(0, Math.Min(state.Hero.MaxHp, state.Hero.Hp + effect.HpDelta));
            if (effect.ManaDelta != 0)
                state.Hero.Mana = Math.Max(0, Math.Min(state.Hero.MaxMana, state.Hero.Mana + effect.ManaDelta));
            if (effect.GoldDelta != 0)
            {
                if (effect.GoldDelta < 0) state.RunStats.GoldSpent += Math.Abs(effect.GoldDelta);
                state.Hero.Gold = Math.Max(0, state.Hero.Gold + effect.GoldDelta);
            }

            foreach (var itemId in effect.AddItemIds)
            {
                if (!string.IsNullOrEmpty(itemId))
                    state.Hero.InventoryItemIds.Add(itemId);
            }

            if (!string.IsNullOrEmpty(effect.RemoveItemId))
                state.Hero.InventoryItemIds.Remove(effect.RemoveItemId);

            foreach (var f in effect.SetFlags)
                if (!state.Flags.Contains(f)) state.Flags.Add(f);

            foreach (var sf in effect.SetStoryFlags)
            {
                if (!state.StoryFlags.Contains(sf)) state.StoryFlags.Add(sf);
                if (!state.Flags.Contains(sf)) state.Flags.Add(sf);
            }

            foreach (var clue in effect.AddClues)
            {
                if (!state.Clues.Contains(clue)) state.Clues.Add(clue);
                if (!state.StoryFlags.Contains(clue)) state.StoryFlags.Add(clue);
            }

            if (effect.Reputation != null)
            {
                state.Reputation.Kingdom += effect.Reputation.Kingdom;
                state.Reputation.Dwarves += effect.Reputation.Dwarves;
                state.Reputation.Mages += effect.Reputation.Mages;
            }

            if (effect.SpendForesightDie && pool != null)
            {
                var die = pool.GetSelectedDie()
                    ?? pool.Dice.FirstOrDefault(d => !d.Used && d.Status != ForesightDieStatus.Locked);
                if (die != null)
                {
                    var res = pool.ConsumeDie(die.Id);
                    if (res.Consumed)
                    {
                        state.RunStats.ForesightDiceUsed++;
                        if (res.PoisonDamage > 0)
                            state.Hero.Hp = Math.Max(0, state.Hero.Hp - res.PoisonDamage);
                    }
                }
            }

            if (effect.AdvanceClock != null && effect.AdvanceClock.Amount > 0)
            {
                clocks.AdvanceClock(effect.AdvanceClock.ClockId, effect.AdvanceClock.Amount);
            }
        }
    }
}
