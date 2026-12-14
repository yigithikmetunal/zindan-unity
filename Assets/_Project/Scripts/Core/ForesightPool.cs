using System;
using System.Collections.Generic;
using System.Linq;

namespace Zindan.Core
{
    public enum ForesightDieStatus
    {
        Normal,
        Locked,
        Poisoned
    }

    public enum ForesightUseMode
    {
        D20Boost,
        CombatDamage,
        TradeDiscount
    }

    [Serializable]
    public sealed class ForesightDie
    {
        public string Id { get; set; }
        public int Value { get; set; }
        public bool Used { get; set; }
        public ForesightDieStatus Status { get; set; } = ForesightDieStatus.Normal;
        public int LockTurnsRemaining { get; set; }
        public bool SocialAmplified { get; set; } // Bard 2x boost for dialogue/trade

        public ForesightDie() { }

        public ForesightDie(string id, int value)
        {
            Id = id;
            Value = Math.Max(1, Math.Min(6, value));
        }
    }

    public sealed class ForesightTurnAdvanceResult
    {
        public int NewTurnCounter { get; set; }
        public bool Refreshed { get; set; }
        public int PoisonExplosionDamage { get; set; }
    }

    public sealed class ForesightConsumeResult
    {
        public bool Consumed { get; set; }
        public ForesightDie Die { get; set; }
        public int EffectiveBonus { get; set; }
        public int PoisonDamage { get; set; }
    }

    /// <summary>
    /// Pre-rolled 3d6 Foresight Pool that refreshes every 3 turns (turn % 3 == 1).
    /// Supports Locked (3 HP shatter), Poisoned (3 HP on spend or expiry explosion),
    /// Büyücü Konseyi free lowest-die reroll, and context-aware usage modes.
    /// </summary>
    public sealed class ForesightPool
    {
        public const int CycleTurns = 3;
        public const int PoolSize = 3;
        public const int LockBreakHpCost = 3;
        public const int PoisonDamageAmount = 3;

        private readonly List<ForesightDie> _dice = new List<ForesightDie>();
        private int _nextIdSeed = 1;

        public int TurnCounter { get; private set; } = 1;
        public string SelectedDieId { get; private set; }
        public ForesightUseMode SelectedMode { get; private set; } = ForesightUseMode.D20Boost;
        public bool MageRerollUsedThisCycle { get; private set; }
        public IReadOnlyList<ForesightDie> Dice => _dice;

        public int TurnsUntilRefresh
        {
            get
            {
                int safeTurn = Math.Max(1, TurnCounter);
                return CycleTurns - ((safeTurn - 1) % CycleTurns);
            }
        }

        public ForesightPool(IRandomProvider rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            RollFreshPool(rng);
        }

        private void RollFreshPool(IRandomProvider rng)
        {
            _dice.Clear();
            for (int i = 0; i < PoolSize; i++)
            {
                int val = Math.Max(1, Math.Min(6, rng.RollDie(6)));
                _dice.Add(new ForesightDie($"fd6-{_nextIdSeed++}", val));
            }
            SelectedDieId = null;
            MageRerollUsedThisCycle = false;
        }

        public ForesightTurnAdvanceResult AdvanceTurn(IRandomProvider rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            TurnCounter++;
            bool shouldRefresh = TurnCounter % CycleTurns == 1;

            if (shouldRefresh)
            {
                int unspentPoisoned = _dice.Count(d => !d.Used && d.Status == ForesightDieStatus.Poisoned);
                int explosionDamage = unspentPoisoned * PoisonDamageAmount;
                RollFreshPool(rng);

                return new ForesightTurnAdvanceResult
                {
                    NewTurnCounter = TurnCounter,
                    Refreshed = true,
                    PoisonExplosionDamage = explosionDamage
                };
            }

            // Decrement temporary lock timers
            foreach (var d in _dice)
            {
                if (!d.Used && d.Status == ForesightDieStatus.Locked)
                {
                    d.LockTurnsRemaining = Math.Max(0, d.LockTurnsRemaining - 1);
                    if (d.LockTurnsRemaining == 0)
                    {
                        d.Status = ForesightDieStatus.Normal;
                    }
                }
            }

            return new ForesightTurnAdvanceResult
            {
                NewTurnCounter = TurnCounter,
                Refreshed = false,
                PoisonExplosionDamage = 0
            };
        }

        public ForesightDie GetSelectedDie()
        {
            if (string.IsNullOrEmpty(SelectedDieId)) return null;
            return _dice.FirstOrDefault(d => d.Id == SelectedDieId && !d.Used && d.Status != ForesightDieStatus.Locked);
        }

        public bool SelectDie(string dieId, ForesightUseMode? mode = null)
        {
            if (string.IsNullOrEmpty(dieId))
            {
                SelectedDieId = null;
                if (mode.HasValue) SelectedMode = mode.Value;
                return true;
            }

            var target = _dice.FirstOrDefault(d => d.Id == dieId && !d.Used && d.Status != ForesightDieStatus.Locked);
            if (target == null) return false;

            SelectedDieId = target.Id;
            if (mode.HasValue) SelectedMode = mode.Value;
            return true;
        }

        public bool SetMode(ForesightUseMode mode, CombatStance currentStance = CombatStance.Balanced)
        {
            if (mode == ForesightUseMode.CombatDamage && !D20Engine.GetStanceRules(currentStance).AllowExtraPowerDamage)
            {
                return false;
            }
            SelectedMode = mode;
            return true;
        }

        public ForesightConsumeResult ConsumeDie(string dieId, bool isSocialContext = false)
        {
            var die = _dice.FirstOrDefault(d => d.Id == dieId && !d.Used && d.Status != ForesightDieStatus.Locked);
            if (die == null)
            {
                return new ForesightConsumeResult { Consumed = false };
            }

            int poisonDamage = die.Status == ForesightDieStatus.Poisoned ? PoisonDamageAmount : 0;
            int effectiveBonus = (isSocialContext && die.SocialAmplified) ? die.Value * 2 : die.Value;

            die.Used = true;
            die.Status = ForesightDieStatus.Normal;
            die.LockTurnsRemaining = 0;

            if (SelectedDieId == dieId)
            {
                SelectedDieId = null;
            }

            return new ForesightConsumeResult
            {
                Consumed = true,
                Die = die,
                EffectiveBonus = effectiveBonus,
                PoisonDamage = poisonDamage
            };
        }

        public ForesightDie LockHighestDie(int turns = 1)
        {
            var candidates = _dice.Where(d => !d.Used && d.Status != ForesightDieStatus.Locked).ToList();
            if (candidates.Count == 0) return null;

            var highest = candidates.OrderByDescending(d => d.Value).First();
            highest.Status = ForesightDieStatus.Locked;
            highest.LockTurnsRemaining = Math.Max(1, turns);
            if (SelectedDieId == highest.Id) SelectedDieId = null;
            return highest;
        }

        public ForesightDie PoisonNormalDie(IRandomProvider rng)
        {
            var candidates = _dice.Where(d => !d.Used && d.Status == ForesightDieStatus.Normal).ToList();
            if (candidates.Count == 0) return null;

            int idx = rng.NextInt(0, candidates.Count);
            var target = candidates[idx];
            target.Status = ForesightDieStatus.Poisoned;
            return target;
        }

        public bool UnlockDieWithHp(HeroState hero, string dieId)
        {
            if (hero == null) return false;
            var die = _dice.FirstOrDefault(d => d.Id == dieId && !d.Used && d.Status == ForesightDieStatus.Locked);
            if (die == null) return false;
            if (hero.Hp <= LockBreakHpCost) return false;

            hero.Hp -= LockBreakHpCost;
            die.Status = ForesightDieStatus.Normal;
            die.LockTurnsRemaining = 0;
            SelectedDieId = die.Id;
            return true;
        }

        public bool RerollLowestDie(IRandomProvider rng)
        {
            if (MageRerollUsedThisCycle) return false;
            var candidates = _dice.Where(d => !d.Used && d.Status != ForesightDieStatus.Locked).ToList();
            if (candidates.Count == 0) return false;

            var lowest = candidates.OrderBy(d => d.Value).First();
            lowest.Value = Math.Max(1, Math.Min(6, rng.RollDie(6)));
            MageRerollUsedThisCycle = true;
            return true;
        }

        internal void InsertSplitDie(string afterDieId, int newValue)
        {
            int idx = _dice.FindIndex(d => d.Id == afterDieId);
            var splitDie = new ForesightDie($"fd6-{_nextIdSeed++}", newValue);
            if (idx >= 0 && idx < _dice.Count - 1)
                _dice.Insert(idx + 1, splitDie);
            else
                _dice.Add(splitDie);
        }

        internal void RemoveDie(string dieId)
        {
            _dice.RemoveAll(d => d.Id == dieId);
            if (SelectedDieId == dieId) SelectedDieId = null;
        }

        public ForesightPoolSnapshot ExportSnapshot()
        {
            var copy = new List<ForesightDie>(_dice.Count);
            foreach (var d in _dice)
            {
                copy.Add(new ForesightDie(d.Id, d.Value)
                {
                    Used = d.Used,
                    Status = d.Status,
                    LockTurnsRemaining = d.LockTurnsRemaining,
                    SocialAmplified = d.SocialAmplified
                });
            }

            return new ForesightPoolSnapshot
            {
                TurnCounter = TurnCounter,
                SelectedDieId = SelectedDieId,
                SelectedMode = SelectedMode,
                MageRerollUsedThisCycle = MageRerollUsedThisCycle,
                Dice = copy
            };
        }

        public void RestoreSnapshot(ForesightPoolSnapshot snapshot, IRandomProvider fallbackRng)
        {
            if (snapshot == null || snapshot.Dice == null || snapshot.Dice.Count == 0)
            {
                TurnCounter = Math.Max(1, snapshot?.TurnCounter ?? 1);
                if (fallbackRng != null) RollFreshPool(fallbackRng);
                return;
            }

            TurnCounter = Math.Max(1, snapshot.TurnCounter);
            SelectedMode = snapshot.SelectedMode;
            MageRerollUsedThisCycle = snapshot.MageRerollUsedThisCycle;

            _dice.Clear();
            int idx = 1;
            foreach (var d in snapshot.Dice)
            {
                if (d == null) continue;
                string safeId = string.IsNullOrEmpty(d.Id) ? $"fd6-{idx}" : d.Id;
                _dice.Add(new ForesightDie(safeId, Math.Max(1, Math.Min(6, d.Value)))
                {
                    Used = d.Used,
                    Status = d.Status,
                    LockTurnsRemaining = Math.Max(0, d.LockTurnsRemaining),
                    SocialAmplified = d.SocialAmplified
                });
                idx++;
            }

            _nextIdSeed = Math.Max(_nextIdSeed, _dice.Count + 1);
            SelectedDieId = _dice.Any(d => d.Id == snapshot.SelectedDieId && !d.Used && d.Status != ForesightDieStatus.Locked)
                ? snapshot.SelectedDieId
                : null;
        }
    }

    [Serializable]
    public sealed class ForesightPoolSnapshot
    {
        public int TurnCounter { get; set; } = 1;
        public string SelectedDieId { get; set; }
        public ForesightUseMode SelectedMode { get; set; } = ForesightUseMode.D20Boost;
        public bool MageRerollUsedThisCycle { get; set; }
        public List<ForesightDie> Dice { get; set; } = new List<ForesightDie>();
    }
}
