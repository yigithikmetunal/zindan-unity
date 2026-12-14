using System;
using System.Collections.Generic;
using System.Linq;

namespace Zindan.Core
{
    public enum ClockType
    {
        Threat,
        Progress
    }

    public sealed class GameClock
    {
        public string Id { get; }
        public string Name { get; }
        public string Description { get; }
        public int TotalSegments { get; }
        public int CurrentSegments { get; internal set; }
        public ClockType Type { get; }
        public string OnCompleteEventId { get; }
        public bool ResetOnComplete { get; }
        public int CompletedCount { get; internal set; }
        public List<ClockStageTriggerData> StageTriggers { get; }

        public GameClock(
            string id,
            string name,
            string description,
            int totalSegments,
            ClockType type,
            string onCompleteEventId,
            bool resetOnComplete = true,
            List<ClockStageTriggerData> stageTriggers = null)
        {
            if (totalSegments != 4 && totalSegments != 6 && totalSegments != 8)
                throw new ArgumentException("Clock totalSegments must be 4, 6, or 8.", nameof(totalSegments));

            Id = id;
            Name = name;
            Description = description;
            TotalSegments = totalSegments;
            Type = type;
            OnCompleteEventId = onCompleteEventId;
            ResetOnComplete = resetOnComplete;
            StageTriggers = stageTriggers ?? new List<ClockStageTriggerData>();
        }
    }

    public sealed class ClockAdvanceResult
    {
        public bool Completed { get; set; }
        public int NewSegments { get; set; }
        public List<string> FiredEventIds { get; } = new List<string>();
    }

    /// <summary>
    /// Manages 4/6/8-segment Threat and Progress clocks with strict overflow protection
    /// and deterministic stage milestone events (including Dragon Awakening 2/4/6/8 stages).
    /// </summary>
    public sealed class ClockManager
    {
        public const string DragonAwakeningId = "clock_dragon_awakening";
        public const string EnemyReinforcementId = "clock_enemy_reinforcement";
        public const string AncientWeaknessId = "clock_ancient_weakness";

        private readonly Dictionary<string, GameClock> _clocks = new Dictionary<string, GameClock>();

        public event Action<string> OnClockEventTriggered;

        public IReadOnlyCollection<GameClock> Clocks => _clocks.Values;

        public ClockManager()
        {
            RegisterDefaultClocks();
        }

        public ClockManager(ClocksDatabase database)
        {
            if (database == null || database.Clocks == null || database.Clocks.Count == 0)
            {
                RegisterDefaultClocks();
                return;
            }

            foreach (var c in database.Clocks)
            {
                var type = string.Equals(c.Type, "PROGRESS", StringComparison.OrdinalIgnoreCase)
                    ? ClockType.Progress
                    : ClockType.Threat;

                var clock = new GameClock(
                    c.Id,
                    c.Name,
                    c.Description,
                    c.TotalSegments,
                    type,
                    c.OnCompleteEventId,
                    c.ResetOnComplete,
                    c.StageTriggers != null ? new List<ClockStageTriggerData>(c.StageTriggers) : null);

                clock.CurrentSegments = Math.Max(0, Math.Min(c.TotalSegments - 1, c.InitialSegments));
                _clocks[clock.Id] = clock;
            }
        }

        private void RegisterDefaultClocks()
        {
            _clocks[DragonAwakeningId] = new GameClock(
                DragonAwakeningId,
                "Ejderha’nın Uyanışı",
                "Dinlendiğinde veya başarısız zarlarda ilerler. Dolduğunda Kızıl Alev Dalgası vurur (-8 Can).",
                8,
                ClockType.Threat,
                "TRIGGER_DRAGON_AWAKENING_FLAME_WAVE",
                true,
                new List<ClockStageTriggerData>
                {
                    new ClockStageTriggerData { AtSegments = 2, EventId = "AWAKENING_STAGE_2", Description = "İlk kıpırtı." },
                    new ClockStageTriggerData { AtSegments = 4, EventId = "ATMOSPHERE_STAGE_4_VIGNETTE", Description = "Hafif kızıl gölge." },
                    new ClockStageTriggerData { AtSegments = 6, EventId = "TRIGGER_APPRENTICE_TAVERN_ECHO", Description = "Çırak yankısı ve nabız." },
                    new ClockStageTriggerData { AtSegments = 8, EventId = "TRIGGER_DRAGON_AWAKENING_FLAME_WAVE", Description = "Kızıl Alev Dalgası." }
                });

            _clocks[EnemyReinforcementId] = new GameClock(
                EnemyReinforcementId,
                "Düşman Baskısı",
                "Çarpışma bedelleriyle dolar. Dolduğunda pusu darbesi (-7 Can) tetikler.",
                4,
                ClockType.Threat,
                "TRIGGER_ENEMY_REINFORCEMENT_AMBUSH",
                true);

            _clocks[AncientWeaknessId] = new GameClock(
                AncientWeaknessId,
                "Kadim Zayıflık",
                "Keşif ve arşivlerle ilerler. Dolduğunda Vaelgor yüzleşmesini açar.",
                6,
                ClockType.Progress,
                "TRIGGER_ANCIENT_WEAKNESS_REVEALED",
                true);
        }

        public GameClock GetClock(string clockId)
        {
            return _clocks.TryGetValue(clockId, out var clk) ? clk : null;
        }

        public int GetDragonAwakeningProgress()
        {
            var clk = GetClock(DragonAwakeningId);
            if (clk == null) return 0;
            return clk.CompletedCount > 0 ? clk.TotalSegments : clk.CurrentSegments;
        }

        public int GetDragonAwakeningAtmosphereStage()
        {
            var clk = GetClock(DragonAwakeningId);
            if (clk == null) return 0;
            if (clk.CompletedCount > 0 || clk.CurrentSegments >= 7) return 8;
            if (clk.CurrentSegments >= 5) return 6;
            if (clk.CurrentSegments >= 3) return 4;
            if (clk.CurrentSegments >= 1) return 2;
            return 0;
        }

        public bool IsAncientWeaknessComplete()
        {
            var clk = GetClock(AncientWeaknessId);
            return clk != null && (clk.CompletedCount > 0 || clk.CurrentSegments >= clk.TotalSegments);
        }

        public ClockAdvanceResult AdvanceClock(string clockId, int amount)
        {
            var result = new ClockAdvanceResult();
            if (amount <= 0) return result;
            if (!_clocks.TryGetValue(clockId, out var clock)) return result;

            int previous = clock.CurrentSegments;
            int rawNext = previous + amount;
            int clampedReached = Math.Min(clock.TotalSegments, rawNext);

            // Fire intermediate stage triggers crossed during this step (excluding completion event duplicate)
            foreach (var trigger in clock.StageTriggers.OrderBy(t => t.AtSegments))
            {
                if (trigger.AtSegments > previous &&
                    trigger.AtSegments <= clampedReached &&
                    trigger.EventId != clock.OnCompleteEventId)
                {
                    result.FiredEventIds.Add(trigger.EventId);
                    OnClockEventTriggered?.Invoke(trigger.EventId);
                }
            }

            if (rawNext >= clock.TotalSegments)
            {
                clock.CompletedCount++;
                clock.CurrentSegments = clock.ResetOnComplete ? 0 : clock.TotalSegments;
                result.Completed = true;
                result.NewSegments = clock.CurrentSegments;

                if (!string.IsNullOrEmpty(clock.OnCompleteEventId))
                {
                    result.FiredEventIds.Add(clock.OnCompleteEventId);
                    OnClockEventTriggered?.Invoke(clock.OnCompleteEventId);
                }
            }
            else
            {
                clock.CurrentSegments = rawNext;
                result.Completed = false;
                result.NewSegments = clock.CurrentSegments;
            }

            return result;
        }

        /// <summary>
        /// Pulls a clock back by `amount` segments (clamped at 0). Used by Bard manipulation.
        /// </summary>
        public bool RewindClock(string clockId, int amount)
        {
            if (amount <= 0) return false;
            if (!_clocks.TryGetValue(clockId, out var clock)) return false;
            if (clock.CurrentSegments <= 0) return false;

            clock.CurrentSegments = Math.Max(0, clock.CurrentSegments - amount);
            return true;
        }

        public List<ClockSnapshot> ExportSnapshots()
        {
            var list = new List<ClockSnapshot>(_clocks.Count);
            foreach (var clk in _clocks.Values)
            {
                list.Add(new ClockSnapshot
                {
                    Id = clk.Id,
                    CurrentSegments = clk.CurrentSegments,
                    CompletedCount = clk.CompletedCount
                });
            }
            return list;
        }

        public void RestoreSnapshots(IEnumerable<ClockSnapshot> snapshots)
        {
            if (snapshots == null) return;
            foreach (var snap in snapshots)
            {
                if (snap == null || string.IsNullOrEmpty(snap.Id)) continue;
                if (!_clocks.TryGetValue(snap.Id, out var clk)) continue;
                clk.CurrentSegments = Math.Max(0, Math.Min(clk.TotalSegments, snap.CurrentSegments));
                clk.CompletedCount = Math.Max(0, snap.CompletedCount);
            }
        }
    }

    [Serializable]
    public sealed class ClockSnapshot
    {
        public string Id { get; set; } = string.Empty;
        public int CurrentSegments { get; set; }
        public int CompletedCount { get; set; }
    }
}
