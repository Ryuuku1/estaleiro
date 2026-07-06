using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Domain.Tests.Golden;

/// <summary>
/// Re-runs the full reference pipeline (<c>build_plan.py</c>) in C# for the 058/25 golden plan:
/// chapter windows from the PT tipo, chapter links, the manual TRABALHOS PREPARATÓRIOS block,
/// chapter-end FF milestones, start/end milestones, §10.1 distribution for every other chapter
/// and the final bottom-up rollup. All tables verbatim from the reference script.
/// </summary>
internal static class PlanBuilder09025
{
    private const LinkType FS = LinkType.FinishToStart;
    private const LinkType SS = LinkType.StartToStart;
    private const LinkType FF = LinkType.FinishToFinish;

    /// <summary>id PT Final → (start day, duration days) — from the 058/25 PT tipo.</summary>
    public static readonly IReadOnlyDictionary<int, (int StartDay, int DurationDays)> Chapters =
        new Dictionary<int, (int, int)>
        {
            [2] = (0, 90),     // TRABALHOS PREPARATORIOS
            [22] = (0, 30),    // DEMOLICOES
            [127] = (7, 30),   // ESTRUTURAS
            [175] = (15, 75),  // ARQUITECTURA
            [625] = (15, 75),  // INST. AGUA/INCENDIO/DRENAGEM
            [696] = (15, 75),  // ELETRICOS
            [903] = (15, 75),  // TELECOMUNICACOES
            [985] = (15, 75),  // SEGURANCA ATIVA
            [1081] = (15, 75), // AVAC
            [1300] = (15, 75), // SEG. CONTRA INCENDIOS
            [1336] = (60, 20), // PAISAGISMO
            [1385] = (60, 30), // ELEVADORES
            [1390] = (60, 30), // GASES MEDICINAIS
            [1419] = (15, 30), // ACUSTICA
            [1426] = (0, 60),  // OMISSOES
        };

    /// <summary>Chapter-level links (successor id → predecessors) — copied from the PT tipo.</summary>
    public static readonly IReadOnlyDictionary<int, IReadOnlyList<DayLink>> ChapterLinks =
        new Dictionary<int, IReadOnlyList<DayLink>>
        {
            [2] = [new DayLink(1, FS, 0)],
            [22] = [new DayLink(2, SS, 0)],
            [127] = [new DayLink(22, SS, 7)],
            [175] = [new DayLink(22, SS, 15)],
            [625] = [new DayLink(175, SS, 0)],
            [696] = [new DayLink(175, SS, 0)],
            [903] = [new DayLink(175, SS, 0)],
            [985] = [new DayLink(175, SS, 0)],
            [1081] = [new DayLink(175, SS, 0)],
            [1300] = [new DayLink(175, SS, 0)],
            [1336] = [new DayLink(2, SS, 60)],
            [1385] = [new DayLink(2, SS, 60)],
            [1390] = [new DayLink(2, SS, 60)],
            [1419] = [new DayLink(1081, SS, 0)],
            [1426] = [new DayLink(22, SS, 0)],
        };

    /// <summary>Chapter "total line" milestones (budget artefacts) → FF+0 with their chapter.</summary>
    public static readonly IReadOnlyDictionary<int, int> ChapterEndMilestones =
        new Dictionary<int, int>
        {
            [21] = 2,
            [126] = 22,
            [174] = 127,
            [624] = 175,
            [695] = 625,
            [902] = 696,
            [984] = 903,
            [1080] = 985,
            [1299] = 1081,
            [1335] = 1300,
            [1384] = 1336,
            [1389] = 1385,
            [1418] = 1390,
            [1425] = 1419,
            [1497] = 1426,
        };

    /// <summary>TRABALHOS PREPARATÓRIOS — manual assignment (id → (start day, dur, preds)).</summary>
    public static readonly IReadOnlyDictionary<int, (int StartDay, int DurationDays, IReadOnlyList<DayLink> Preds)> TpManual =
        new Dictionary<int, (int, int, IReadOnlyList<DayLink>)>
        {
            [5] = (0, 7, []),                            // Montagem estaleiro
            [6] = (7, 76, [new DayLink(5, FS, 0)]),      // Manutencao estaleiro
            [7] = (83, 7, [new DayLink(6, FS, 0)]),      // Desmontagem estaleiro
            [9] = (0, 90, []),                           // Aplicacao PSS
            [11] = (0, 90, []),                          // Aplicacao PGR
            [13] = (0, 90, []),                          // Aplicacao plano qualidade
            [15] = (0, 5, []),                           // Painel de obra
            [16] = (85, 5, [new DayLink(15, SS, 85)]),   // Placa inox financiamento
            [18] = (80, 10, [new DayLink(5, SS, 80)]),   // Compilacao tecnica
            [20] = (80, 10, [new DayLink(5, SS, 80)]),   // Telas finais
        };

    /// <summary>Runs the full pipeline over the reconstructed WBS and returns the assignments.</summary>
    public static DistributionPlan Build(GoldenSchedule golden)
    {
        var plan = new DistributionPlan();
        var distributor = new DurationDistributor();

        // capitulo TRABALHOS PREPARATORIOS (manual)
        plan.Assign(2, 0, 90, ChapterLinks[2]);
        foreach (var (taskId, (startDay, durationDays, preds)) in TpManual)
        {
            plan.Assign(taskId, startDay, durationDays, preds);
        }

        // restantes capitulos (distribuicao generica §10.1)
        foreach (var (chapterId, (startDay, durationDays)) in Chapters)
        {
            if (chapterId == 2)
            {
                continue;
            }

            plan.Assign(chapterId, startDay, durationDays, ChapterLinks[chapterId]);
            distributor.Distribute(golden.WbsById[chapterId], startDay, durationDays, plan);
        }

        // marcos
        plan.Assign(1, 0, 0, [], isMilestone: true); // INICIO DA EMPREITADA
        foreach (var (milestoneId, chapterId) in ChapterEndMilestones)
        {
            var (startDay, durationDays) = Chapters[chapterId];
            plan.Assign(milestoneId, startDay + durationDays, 0, [new DayLink(chapterId, FF, 0)], isMilestone: true);
        }

        plan.Assign(1498, 90, 0, [new DayLink(1, SS, 90)], isMilestone: true); // TOTAL (fim, dia 90)

        // rollup de resumos sem atribuicao (bottom-up)
        foreach (var root in golden.WbsRoots)
        {
            plan.Rollup(root);
        }

        return plan;
    }
}
