using Estaleiro.Domain.Scheduling;
using Estaleiro.Infrastructure.Persistence;
using Estaleiro.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using PlanTaskEntity = Estaleiro.Infrastructure.Persistence.Entities.PlanTask;
using TaskLinkEntity = Estaleiro.Infrastructure.Persistence.Entities.TaskLink;

namespace Estaleiro.Infrastructure.Tests.Persistence;

[Collection(PersistenceCollection.Name)]
public sealed class CrudRoundTripTests(PostgresFixture fixture)
{
    [Fact]
    public async Task Tender_revision_task_tree_and_link_round_trip()
    {
        fixture.SkipUnlessAvailable();
        var cancellationToken = TestContext.Current.CancellationToken;

        var tender = new Tender
        {
            Id = Guid.NewGuid(),
            Reference = $"058/25-{Guid.NewGuid():N}",
            Title = "Requalificação da Escola Básica",
            DonoDaObra = "Município de Gaia",
            Municipality = "Vila Nova de Gaia",
            PrazoDays = 90,
            PrazoKind = PrazoKind.Corridos,
            ContractPrice = 1_234_567.89m,
            ProposalDeadline = new DateOnly(2026, 9, 1),
            Status = TenderStatus.Proposta,
        };

        var revision = new PlanRevision
        {
            Id = Guid.NewGuid(),
            TenderId = tender.Id,
            Number = 1,
            Cause = RevisionCause.Proposta,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        tender.Revisions.Add(revision);

        var chapter = new PlanTaskEntity
        {
            Id = Guid.NewGuid(),
            RevisionId = revision.Id,
            DocId = 1,
            OrderIndex = 1,
            OutlineLevel = 1,
            Name = "DEMOLIÇÕES",
            DurationWm = 30 * 480,
            IsSummary = true,
        };
        var leafA = new PlanTaskEntity
        {
            Id = Guid.NewGuid(),
            RevisionId = revision.Id,
            DocId = 2,
            ParentId = chapter.Id,
            OrderIndex = 2,
            OutlineLevel = 2,
            Name = "Demolição de alvenarias existentes",
            ArticleCode = "1.1.1",
            Quantity = 152.375m,
            Unit = "m2",
            UnitPrice = 12.34m,
            DurationWm = 10 * 480,
            ScheduledStartWm = 0,
            ScheduledFinishWm = 10 * 480,
            TotalSlackWm = 0,
            IsCritical = true,
        };
        var leafB = new PlanTaskEntity
        {
            Id = Guid.NewGuid(),
            RevisionId = revision.Id,
            DocId = 3,
            ParentId = chapter.Id,
            OrderIndex = 3,
            OutlineLevel = 2,
            Name = "Remoção de entulhos a vazadouro",
            ArticleCode = "1.1.2",
            Quantity = 85m,
            Unit = "m3",
            UnitPrice = 24.5m,
            DurationWm = 20 * 480,
            Pinned = true,
        };
        var milestone = new PlanTaskEntity
        {
            Id = Guid.NewGuid(),
            RevisionId = revision.Id,
            DocId = 4,
            OrderIndex = 4,
            OutlineLevel = 1,
            Name = "CONCLUSÃO DA EMPREITADA",
            DurationWm = 0,
            IsMilestone = true,
            MilestoneKind = MilestoneKind.End,
        };
        revision.Tasks.Add(chapter);
        revision.Tasks.Add(leafA);
        revision.Tasks.Add(leafB);
        revision.Tasks.Add(milestone);

        var link = new TaskLinkEntity
        {
            Id = Guid.NewGuid(),
            RevisionId = revision.Id,
            PredecessorTaskId = leafA.Id,
            SuccessorTaskId = leafB.Id,
            Type = LinkType.StartToStart,
            LagWm = 7 * 480,
        };
        revision.Links.Add(link);

        await using (var context = fixture.CreateContext())
        {
            context.Tenders.Add(tender);
            await context.SaveChangesAsync(cancellationToken);
        }

        await using (var context = fixture.CreateContext())
        {
            var loaded = await context.Tenders
                .Include(t => t.Revisions).ThenInclude(r => r.Tasks)
                .Include(t => t.Revisions).ThenInclude(r => r.Links)
                .SingleAsync(t => t.Id == tender.Id, cancellationToken);

            Assert.Equal(tender.Reference, loaded.Reference);
            Assert.Equal(PrazoKind.Corridos, loaded.PrazoKind);
            Assert.Equal(TenderStatus.Proposta, loaded.Status);
            Assert.Equal(1_234_567.89m, loaded.ContractPrice);
            Assert.Equal(new DateOnly(2026, 9, 1), loaded.ProposalDeadline);
            Assert.Equal(TenantDefaults.DefaultTenantId, loaded.TenantId);

            var loadedRevision = Assert.Single(loaded.Revisions);
            Assert.Equal(RevisionCause.Proposta, loadedRevision.Cause);
            Assert.Null(loadedRevision.ApprovedAt);
            Assert.Equal(4, loadedRevision.Tasks.Count);

            var loadedChapter = loadedRevision.Tasks.Single(t => t.Name == "DEMOLIÇÕES");
            Assert.True(loadedChapter.IsSummary);
            Assert.Equal(2, loadedChapter.Children.Count);
            Assert.All(loadedChapter.Children, child => Assert.Equal(loadedChapter.Id, child.ParentId));

            var loadedLeafA = loadedRevision.Tasks.Single(t => t.ArticleCode == "1.1.1");
            Assert.Equal(152.375m, loadedLeafA.Quantity);
            Assert.Equal("m2", loadedLeafA.Unit);
            Assert.Equal(12.34m, loadedLeafA.UnitPrice);
            Assert.True(loadedLeafA.IsCritical);
            Assert.Equal(0, loadedLeafA.TotalSlackWm);

            var loadedMilestone = loadedRevision.Tasks.Single(t => t.IsMilestone);
            Assert.Equal(MilestoneKind.End, loadedMilestone.MilestoneKind);
            Assert.Equal(0, loadedMilestone.DurationWm);

            var loadedLink = Assert.Single(loadedRevision.Links);
            Assert.Equal(LinkType.StartToStart, loadedLink.Type);
            Assert.Equal(7 * 480, loadedLink.LagWm);
            Assert.Equal(leafA.Id, loadedLink.PredecessorTaskId);
            Assert.Equal(leafB.Id, loadedLink.SuccessorTaskId);
        }

        // Enums must be stored as the documented text spellings, not integers.
        await using (var context = fixture.CreateContext())
        {
            var storedStatus = await context.Database
                .SqlQuery<string>($"""SELECT status AS "Value" FROM tenders WHERE id = {tender.Id}""")
                .SingleAsync(cancellationToken);
            Assert.Equal("proposta", storedStatus);

            var storedKind = await context.Database
                .SqlQuery<string>($"""SELECT prazo_kind AS "Value" FROM tenders WHERE id = {tender.Id}""")
                .SingleAsync(cancellationToken);
            Assert.Equal("corridos", storedKind);

            var storedLinkType = await context.Database
                .SqlQuery<string>($"""SELECT type AS "Value" FROM task_links WHERE id = {link.Id}""")
                .SingleAsync(cancellationToken);
            Assert.Equal("SS", storedLinkType);

            var storedCause = await context.Database
                .SqlQuery<string>($"""SELECT cause AS "Value" FROM plan_revisions WHERE id = {revision.Id}""")
                .SingleAsync(cancellationToken);
            Assert.Equal("Proposta", storedCause);
        }

        // Delete cascades tender → revisions → tasks (children removed before parents).
        await using (var context = fixture.CreateContext())
        {
            var toDelete = await context.Tenders.SingleAsync(t => t.Id == tender.Id, cancellationToken);
            context.Tenders.Remove(toDelete);
            await context.SaveChangesAsync(cancellationToken);

            Assert.False(await context.PlanRevisions.AnyAsync(r => r.TenderId == tender.Id, cancellationToken));
            Assert.False(await context.PlanTasks.AnyAsync(t => t.RevisionId == revision.Id, cancellationToken));
            Assert.False(await context.TaskLinks.AnyAsync(l => l.RevisionId == revision.Id, cancellationToken));
        }
    }
}
