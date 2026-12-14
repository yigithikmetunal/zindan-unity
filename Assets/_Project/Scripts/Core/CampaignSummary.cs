using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Zindan.Core
{
    public enum CampaignEndingKind
    {
        Slayer,
        Pact,
        Crown,
        Fallen,
        GameOverFourthScar
    }

    public sealed class FactionLegacyItem
    {
        public FactionId Faction { get; set; }
        public string Name { get; set; }
        public int Score { get; set; }
        public string Standing { get; set; }
        public string Summary { get; set; }
    }

    public sealed class CampaignSummaryReport
    {
        public CampaignEndingKind EndingKind { get; set; }
        public bool IsVictory { get; set; }
        public string BadgeLabel { get; set; }
        public string HeroicTitle { get; set; }
        public string HeroicTitleReason { get; set; }
        public string RealmFateParagraph { get; set; }
        public List<FactionLegacyItem> FactionLegacies { get; set; } = new List<FactionLegacyItem>();
        public string ScarsNarrative { get; set; }
    }

    /// <summary>
    /// Pure C# campaign chronicle generator: resolves the 4 story endings & 4th-scar Game Over,
    /// computes dynamic Heroic Titles, faction legacies, scar narrative, and Markdown export.
    /// </summary>
    public static class CampaignSummary
    {
        public static CampaignEndingKind ResolveEndingKind(GameState state, StoryEngine storyEngine = null)
        {
            if (state.GameOverByFourthScar ||
                (state.Hero.Hp <= 0 && state.Hero.Scars.Count >= ScarManager.MaxScars))
            {
                return CampaignEndingKind.GameOverFourthScar;
            }

            string endingType = storyEngine?.GetNode(state.CurrentNodeId)?.EndingType ?? string.Empty;
            if (endingType == "slayer" || state.CurrentNodeId == "ending_slayer") return CampaignEndingKind.Slayer;
            if (endingType == "pact" || state.CurrentNodeId == "ending_pact") return CampaignEndingKind.Pact;
            if (endingType == "crown" || state.CurrentNodeId == "ending_crown") return CampaignEndingKind.Crown;
            return CampaignEndingKind.Fallen;
        }

        public static (string title, string reason) ComputeHeroicTitle(GameState state, CampaignEndingKind ending)
        {
            if (ending == CampaignEndingKind.GameOverFourthScar || ending == CampaignEndingKind.Fallen)
            {
                return ("Kızıl Zindan’ın Düşen Gölgesi", "Sefer Kızıl Zindan’ın derinliklerinde sona erdi.");
            }

            if (state.Hero.Scars.Count >= ScarManager.MaxScars)
            {
                return ("Yaralı Kurtulan", "Üç kalıcı yara izini göğüsleyerek zafere ulaştın.");
            }

            if (FactionSystem.HasHighReputation(state.Reputation, FactionId.Mages) && ending == CampaignEndingKind.Crown)
            {
                return ("Küllerin Mimarı", "Yıldızgözü Konseyi’nin gücüyle ejderha ateşini kendi düzenine bağladın.");
            }

            if (state.RunStats.Rolls.PartialSuccess >= 3 &&
                state.RunStats.Rolls.PartialSuccess >= state.RunStats.Rolls.FullSuccess)
            {
                return ("Bıçak Sırtında Yürüyen", "Ağır bedeller ödeyerek bıçak sırtında zafere yürüdün.");
            }

            if (ending == CampaignEndingKind.Pact)
                return ("Sessiz Antlaşmanın Elçisi", "Kılıç yerine gerçeği ve diplomasiyi seçtin.");

            if (ending == CampaignEndingKind.Crown)
                return ("Mühürlü Tacın Efendisi", "Külkanat Vaelgor’un ateşini iradene bağladın.");

            return state.RunStats.EnemiesDefeated >= 3
                ? ("Demir ve Kanın Hükümdarı", "Zorlu düşmanları çelik iradenle devirdin.")
                : ("Kızıl Şafağın Kılıcı", "Külkanat Vaelgor’u yenerek diyara şafak getirdin.");
        }

        public static CampaignSummaryReport Generate(
            GameState state,
            StoryEngine storyEngine = null,
            ScarManager scarManager = null)
        {
            var ending = ResolveEndingKind(state, storyEngine);
            bool isVictory = ending == CampaignEndingKind.Slayer
                || ending == CampaignEndingKind.Pact
                || ending == CampaignEndingKind.Crown;

            string badge;
            switch (ending)
            {
                case CampaignEndingKind.Slayer: badge = "ZAFER: KIZIL ŞAFAK — EJDERHA AVCISI"; break;
                case CampaignEndingKind.Pact: badge = "ZAFER: SESSİZ ANTLAŞMA"; break;
                case CampaignEndingKind.Crown: badge = "ZAFER: KÜLLERİN EFENDİSİ — MÜHÜRLÜ TAÇ"; break;
                case CampaignEndingKind.GameOverFourthScar: badge = "SEFER SONA ERDİ: 4. KALICI İZ"; break;
                default: badge = "SEFER SONA ERDİ: ZİNDANDA DÜŞÜŞ"; break;
            }

            var (title, reason) = ComputeHeroicTitle(state, ending);

            string nodeSummary = storyEngine?.GetNode(state.CurrentNodeId)?.EndingSummary;
            string realmFate = ending == CampaignEndingKind.GameOverFourthScar
                ? "Üç ağır yaranın ardından dördüncü darbe ölümlü sınırını aştı; Kızıl Zindan sessizliğe gömüldü."
                : (!string.IsNullOrEmpty(nodeSummary)
                    ? nodeSummary
                    : "Külkanat Vaelgor’un kaderiyle birlikte diyarın yeni çağı başladı.");

            var legacies = new List<FactionLegacyItem>
            {
                BuildFactionLegacy(FactionId.Kingdom, "Halk & Krallık", state.Reputation.Kingdom, isVictory),
                BuildFactionLegacy(FactionId.Dwarves, "Cüce Loncası", state.Reputation.Dwarves, isVictory),
                BuildFactionLegacy(FactionId.Mages, "Büyücü Konseyi", state.Reputation.Mages, isVictory)
            };

            string scarsNote = BuildScarsNarrative(state.Hero.Scars, scarManager, isVictory);

            return new CampaignSummaryReport
            {
                EndingKind = ending,
                IsVictory = isVictory,
                BadgeLabel = badge,
                HeroicTitle = title,
                HeroicTitleReason = reason,
                RealmFateParagraph = realmFate,
                FactionLegacies = legacies,
                ScarsNarrative = scarsNote
            };
        }

        private static FactionLegacyItem BuildFactionLegacy(
            FactionId faction,
            string name,
            int score,
            bool isVictory)
        {
            string standing = score >= FactionSystem.HighReputationThreshold
                ? "Yüksek İtibar"
                : score <= FactionSystem.LowReputationThreshold
                    ? "Düşük İtibar"
                    : "Nötr / Saygın";

            string summary = score >= FactionSystem.HighReputationThreshold
                ? (isVictory ? $"{name} adını altın harflerle kroniklere kazıdı." : $"{name} fedakârlığını yasla anıyor.")
                : score <= FactionSystem.LowReputationThreshold
                    ? $"{name} sefer boyunca bıraktığın izler yüzünden adını temkinle anıyor."
                    : $"{name} seferinin sonuçlarını ölçülü bir saygıyla kayda geçirdi.";

            return new FactionLegacyItem
            {
                Faction = faction,
                Name = name,
                Score = score,
                Standing = standing,
                Summary = summary
            };
        }

        private static string BuildScarsNarrative(
            List<string> scars,
            ScarManager scarManager,
            bool isVictory)
        {
            if (scars == null || scars.Count == 0)
            {
                return isVictory
                    ? "Bedeninde tek bir kalıcı yara taşımadan zafere ulaştın."
                    : "Hiç kalıcı iz biriktirmeden karanlığa sürüklendin.";
            }

            var names = scars.Select(id => scarManager?.GetScar(id)?.Name ?? id).ToList();
            return $"Taşıdığın {string.Join(", ", names)} izleri kahramanlık efsanene kalıcı olarak kazındı.";
        }

        public static string ExportMarkdown(GameState state, CampaignSummaryReport report, ClockManager clocks = null)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"# ZİNDAN — Sefer Kroniği: {state.Hero.Name}");
            sb.AppendLine();
            sb.AppendLine($"**Sonuç:** {report.BadgeLabel}");
            sb.AppendLine($"**Kazanılan Unvan:** *{report.HeroicTitle}*");
            sb.AppendLine($"**Toplam Tur:** {state.RunStats.TotalTurns}");
            sb.AppendLine($"**d20 Zarları:** Tam {state.RunStats.Rolls.FullSuccess} • Bedelli {state.RunStats.Rolls.PartialSuccess} • Başarısız {state.RunStats.Rolls.Failure}");
            sb.AppendLine($"**Harcanan Öngörü Zarı:** {state.RunStats.ForesightDiceUsed}");
            sb.AppendLine($"**Yenilen Düşman:** {state.RunStats.EnemiesDefeated}");
            sb.AppendLine($"**Keşfedilen Bölge:** {state.RunStats.RegionsVisited.Count} / 5");
            sb.AppendLine();
            sb.AppendLine("## Diyarın Kaderi");
            sb.AppendLine(report.RealmFateParagraph);
            sb.AppendLine();
            sb.AppendLine("## Fraksiyon Mirası");
            foreach (var fl in report.FactionLegacies)
            {
                sb.AppendLine($"- **{fl.Name}** ({fl.Score:+0;-0;0} — {fl.Standing}): {fl.Summary}");
            }
            if (clocks != null)
            {
                sb.AppendLine();
                sb.AppendLine("## Saatler");
                foreach (var clk in clocks.Clocks)
                {
                    sb.AppendLine($"- **{clk.Name}:** {clk.CurrentSegments}/{clk.TotalSegments}");
                }
            }
            sb.AppendLine();
            sb.AppendLine("## İzlerin Hikâyesi");
            sb.AppendLine(report.ScarsNarrative);
            return sb.ToString();
        }
    }
}
