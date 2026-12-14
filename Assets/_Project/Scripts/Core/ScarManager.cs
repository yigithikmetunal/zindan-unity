using System;
using System.Collections.Generic;
using System.Linq;

namespace Zindan.Core
{
    public sealed class ZeroHpResolution
    {
        public bool IsGameOver { get; set; }
        public ScarData AwardedScar { get; set; }
        public int RecoveredHp { get; set; }
        public string EventId { get; set; } = string.Empty;
    }

    /// <summary>
    /// Handles Permanent Scars recovery (first 3 drops to 0 HP grant a Scar and recover HP to 40%)
    /// and enforces the 4th-drop Game Over boundary.
    /// </summary>
    public sealed class ScarManager
    {
        public const int MaxScars = 3;
        public const float RecoveryHpRatio = 0.4f;
        public const string GameOverEventId = "TRIGGER_FOURTH_SCAR_GAME_OVER";

        private readonly Dictionary<string, ScarData> _catalog = new Dictionary<string, ScarData>();
        private readonly List<string> _orderedIds = new List<string>();

        public event Action<string> OnGameOverTriggered;
        public event Action<ScarData> OnScarAwarded;

        public IReadOnlyDictionary<string, ScarData> Catalog => _catalog;

        public ScarManager()
        {
            RegisterDefaultScars();
        }

        public ScarManager(ScarsDatabase database)
        {
            if (database == null || database.Scars == null || database.Scars.Count == 0)
            {
                RegisterDefaultScars();
                return;
            }

            foreach (var sc in database.Scars)
            {
                _catalog[sc.Id] = sc;
                _orderedIds.Add(sc.Id);
            }
        }

        private void RegisterDefaultScars()
        {
            var defaults = new[]
            {
                new ScarData
                {
                    Id = "deep_burn",
                    Name = "Derin Yanık",
                    Description = "Ejderha koruyla dağlanmış yara izi.",
                    AdvantageText = "+3 Savaş Hasarı, +1 GÜÇ",
                    DisadvantageText = "-6 Maksimum Can, -1 KAR",
                    StatModifiers = new StatBlock { Str = 1, Cha = -1 },
                    MaxHpDelta = -6,
                    BonusDamage = 3
                },
                new ScarData
                {
                    Id = "cracked_ribs",
                    Name = "Çatlak Kaburga",
                    Description = "Nefesini daraltır ama her saldırıyı önceden okutur.",
                    AdvantageText = "+2 Zırh Sınıfı, +1 BİL",
                    DisadvantageText = "-1 DAY, -1 ÇEV",
                    StatModifiers = new StatBlock { Con = -1, Dex = -1, Wis = 1 },
                    AcBonus = 2
                },
                new ScarData
                {
                    Id = "paranoia",
                    Name = "Paranoya",
                    Description = "Kimseye güvenmezsin ama hiçbir yalan gözünden kaçmaz.",
                    AdvantageText = "+2 BİL, +1 ZEK",
                    DisadvantageText = "-2 KAR",
                    StatModifiers = new StatBlock { Cha = -2, Wis = 2, Int = 1 }
                }
            };

            foreach (var sc in defaults)
            {
                _catalog[sc.Id] = sc;
                _orderedIds.Add(sc.Id);
            }
        }

        public ScarData GetScar(string scarId)
        {
            return _catalog.TryGetValue(scarId, out var sc) ? sc : null;
        }

        public int GetStatBonus(IEnumerable<string> heroScars, StatType stat)
        {
            if (heroScars == null) return 0;
            int total = 0;
            foreach (var id in heroScars)
            {
                if (_catalog.TryGetValue(id, out var sc) && sc.StatModifiers != null)
                {
                    total += sc.StatModifiers.Get(stat);
                }
            }
            return total;
        }

        public int GetAcBonus(IEnumerable<string> heroScars)
        {
            if (heroScars == null) return 0;
            return heroScars.Sum(id => _catalog.TryGetValue(id, out var sc) ? sc.AcBonus : 0);
        }

        public int GetDamageBonus(IEnumerable<string> heroScars)
        {
            if (heroScars == null) return 0;
            return heroScars.Sum(id => _catalog.TryGetValue(id, out var sc) ? sc.BonusDamage : 0);
        }

        public ZeroHpResolution ResolveZeroHp(HeroState hero, IRandomProvider rng)
        {
            if (hero == null) throw new ArgumentNullException(nameof(hero));
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            if (hero.Hp > 0)
            {
                return new ZeroHpResolution { IsGameOver = false, RecoveredHp = hero.Hp };
            }

            if (hero.Scars.Count >= MaxScars)
            {
                hero.Hp = 0;
                OnGameOverTriggered?.Invoke(GameOverEventId);
                return new ZeroHpResolution
                {
                    IsGameOver = true,
                    AwardedScar = null,
                    RecoveredHp = 0,
                    EventId = GameOverEventId
                };
            }

            var available = _orderedIds.Where(id => !hero.Scars.Contains(id)).ToList();
            string pickedId = available.Count > 0
                ? available[rng.NextInt(0, available.Count)]
                : _orderedIds[0];

            var scar = _catalog[pickedId];
            hero.MaxHp = Math.Max(14, hero.MaxHp + scar.MaxHpDelta);
            hero.Hp = Math.Max(1, (int)Math.Round(hero.MaxHp * RecoveryHpRatio, MidpointRounding.AwayFromZero));
            hero.Scars.Add(scar.Id);

            OnScarAwarded?.Invoke(scar);
            return new ZeroHpResolution
            {
                IsGameOver = false,
                AwardedScar = scar,
                RecoveredHp = hero.Hp
            };
        }
    }
}
