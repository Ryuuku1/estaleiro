using Microsoft.EntityFrameworkCore;

namespace Estaleiro.Infrastructure.Tests.Persistence;

[Collection(PersistenceCollection.Name)]
public sealed class MigrationTests(PostgresFixture fixture)
{
    [Fact]
    public async Task InitialBaseline_migration_applies_cleanly_and_creates_all_tables()
    {
        fixture.SkipUnlessAvailable();
        var cancellationToken = TestContext.Current.CancellationToken;

        await using var context = fixture.CreateContext();
        // The fixture already ran MigrateAsync; assert it is idempotent and complete.
        await context.Database.MigrateAsync(cancellationToken);
        var pending = await context.Database.GetPendingMigrationsAsync(cancellationToken);
        Assert.Empty(pending);

        var tables = await context.Database
            .SqlQuery<string>(
                $"""
                 SELECT table_name AS "Value" FROM information_schema.tables
                 WHERE table_schema = 'public' AND table_type = 'BASE TABLE'
                 """)
            .ToListAsync(cancellationToken);

        string[] expected =
            ["tenders", "plan_revisions", "plan_tasks", "task_links", "jobs", "profiles", "audit_entries"];
        foreach (var table in expected)
        {
            Assert.Contains(table, tables);
        }
    }

    [Fact]
    public async Task Columns_are_snake_case_with_expected_types()
    {
        fixture.SkipUnlessAvailable();
        var cancellationToken = TestContext.Current.CancellationToken;

        await using var context = fixture.CreateContext();
        var columns = await context.Database
            .SqlQuery<string>(
                $"""
                 SELECT column_name || ':' || data_type AS "Value"
                 FROM information_schema.columns WHERE table_name = 'plan_tasks'
                 """)
            .ToListAsync(cancellationToken);

        Assert.Contains("scheduled_start_wm:integer", columns);
        Assert.Contains("scheduled_finish_wm:integer", columns);
        Assert.Contains("total_slack_wm:integer", columns);
        Assert.Contains("is_critical:boolean", columns);
        Assert.Contains("article_code:character varying", columns);
        Assert.Contains("quantity:numeric", columns);

        var jobColumns = await context.Database
            .SqlQuery<string>(
                $"""
                 SELECT column_name || ':' || data_type AS "Value"
                 FROM information_schema.columns WHERE table_name = 'jobs'
                 """)
            .ToListAsync(cancellationToken);

        Assert.Contains("payload:jsonb", jobColumns);
        Assert.Contains("result:jsonb", jobColumns);
        Assert.Contains("created_at:timestamp with time zone", jobColumns);
    }
}
