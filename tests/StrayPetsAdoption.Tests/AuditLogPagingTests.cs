using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Areas.Admin.Controllers;
using StrayPetsAdoption.Web.Areas.Admin.ViewModels;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Moderation;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Tests;

/// <summary>Server-side paging of the admin audit log: the page size cap, clamped pages, kept filters, SQL paging.</summary>
public class AuditLogPagingTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task Default_query_loads_the_first_25_newest_first_with_a_range()
    {
        await AddLogsAsync(30);
        await using var db = _database.CreateContext();

        var page = await new ModerationHistory(db).SearchAsync(AuditLogQuery.Create());

        Assert.Equal((25, 1, 2, 30), (page.PageSize, page.PageNumber, page.TotalPages, page.TotalCount));
        Assert.Equal((1, 25), (page.FirstItem, page.LastItem));
        Assert.Equal("Log 30", page.Items[0].Reason);
    }

    [Theory]
    [InlineData(null, 25)]
    [InlineData(0, 25)]
    [InlineData(-5, 25)]
    [InlineData(1, 1)]
    [InlineData(50, 50)]
    [InlineData(100, 100)]
    [InlineData(101, 100)]
    [InlineData(int.MaxValue, 100)]
    public void Page_size_is_capped_at_100_and_defaults_to_25(int? asked, int expected)
    {
        Assert.Equal(expected, AuditLogQuery.Create(pageSize: asked).Page.Size);
        Assert.Equal(expected, PageRequest.Of(1, asked).Size);
    }

    [Theory]
    [InlineData(null, 1)]
    [InlineData(0, 1)]
    [InlineData(-3, 1)]
    [InlineData(7, 7)]
    public void Page_number_below_one_means_the_first(int? asked, int expected) =>
        Assert.Equal(expected, AuditLogQuery.Create(page: asked).Page.Number);

    [Theory]
    [InlineData(3)]
    [InlineData(999)]
    [InlineData(int.MaxValue)]
    public async Task A_page_past_the_end_shows_the_last_page(int asked)
    {
        await AddLogsAsync(55);
        await using var db = _database.CreateContext();

        var page = await new ModerationHistory(db).SearchAsync(AuditLogQuery.Create(page: asked, pageSize: 25));

        Assert.Equal((3, 3), (page.PageNumber, page.TotalPages));
        Assert.Equal(["Log 5", "Log 4", "Log 3", "Log 2", "Log 1"], page.Items.Select(e => e.Reason));
        Assert.Equal((51, 55), (page.FirstItem, page.LastItem));
    }

    [Fact]
    public async Task An_empty_log_has_one_empty_page()
    {
        await using var db = _database.CreateContext();
        var page = await new ModerationHistory(db).SearchAsync(AuditLogQuery.Create(page: 4));

        Assert.Equal((1, 1, 0, 0, 0), (page.PageNumber, page.TotalPages, page.TotalCount, page.FirstItem, page.LastItem));
    }

    [Fact]
    public void Query_drops_unknown_actions_and_trims_the_search()
    {
        var query = AuditLogQuery.Create((ModerationAction)999, "  " + new string('x', 150) + "  ");

        Assert.Null(query.Action);
        Assert.Equal(AuditLogQuery.MaxSearchLength, query.Search!.Length);
        Assert.Null(AuditLogQuery.Create(search: "   ").Search);
    }

    [Fact]
    public async Task Only_the_page_is_read_and_filtering_counting_and_paging_run_in_sql()
    {
        await AddLogsAsync(120, ModerationAction.ListingEdited);
        await AddLogsAsync(40, ModerationAction.UserWarned);
        var sql = new SqlRecorder();
        await using var db = _database.CreateContext(sql);

        var page = await new ModerationHistory(db).SearchAsync(
            AuditLogQuery.Create(ModerationAction.ListingEdited, "Log", page: 3, pageSize: 10));

        Assert.Equal((10, 120, 12, 3), (page.Items.Count, page.TotalCount, page.TotalPages, page.PageNumber));
        Assert.All(page.Items, e => Assert.Equal(ModerationAction.ListingEdited, e.Action));

        // Two round trips: a COUNT and the page itself, each filtered in the database.
        Assert.Equal(2, sql.Commands.Count);
        var count = Assert.Single(sql.Commands, c => c.Contains("COUNT(", StringComparison.OrdinalIgnoreCase));
        var rows = Assert.Single(sql.Commands, c => !c.Contains("COUNT(*)", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("\"Action\" =", count);
        Assert.Contains("\"Action\" =", rows);
        Assert.Contains("ORDER BY", rows);
        Assert.Contains("LIMIT", rows);
        Assert.Contains("OFFSET", rows);

        // Rows are projected without tracking: nothing is held by the context.
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task The_model_has_indexes_for_newest_first_paging()
    {
        await using var db = _database.CreateContext();
        var indexes = db.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(ModerationLog))!.GetIndexes()
            .Select(i => (string.Join(",", i.Properties.Select(p => p.Name)), string.Join(",", i.IsDescending ?? [])))
            .ToList();

        Assert.Contains(("CreatedAt,Id", ""), indexes);
        Assert.Contains(("Action,CreatedAt,Id", "False,True,True"), indexes);
    }

    [Fact]
    public async Task Controller_clamps_page_and_size_and_keeps_the_filters()
    {
        await AddLogsAsync(130, ModerationAction.ListingEdited);
        await using var db = _database.CreateContext();
        var controller = new AuditLogsController(new ModerationHistory(db));

        var view = Assert.IsType<ViewResult>(await controller.Index(ModerationAction.ListingEdited, " Log ", page: 9, pageSize: 1000, pageNumber: null));
        var model = Assert.IsType<AuditLogViewModel>(view.Model);

        Assert.Equal((100, 2, 2), (model.PageSize, model.Results.PageNumber, model.Results.TotalPages));
        Assert.Equal(30, model.Results.Items.Count);
        Assert.Equal(new Dictionary<string, string?>
        {
            ["type"] = "ListingEdited",
            ["search"] = "Log",
            ["pageSize"] = "100",
            ["page"] = "1",
        }, model.RouteFor(1));
    }

    [Fact]
    public async Task Controller_still_reads_the_old_pageNumber_and_leaves_defaults_out_of_links()
    {
        await AddLogsAsync(30);
        await using var db = _database.CreateContext();
        var controller = new AuditLogsController(new ModerationHistory(db));

        var view = Assert.IsType<ViewResult>(await controller.Index(null, null, page: null, pageSize: null, pageNumber: 2));
        var model = Assert.IsType<AuditLogViewModel>(view.Model);

        Assert.Equal((2, 25, 26, 30), (model.Results.PageNumber, model.PageSize, model.Results.FirstItem, model.Results.LastItem));
        Assert.Equal(new Dictionary<string, string?> { ["type"] = null, ["search"] = null, ["pageSize"] = null, ["page"] = "1" }, model.RouteFor(1));
    }

    [Theory]
    [InlineData(1, 1, "")]
    [InlineData(1, 5, "1 2 3 4 5")]
    [InlineData(1, 10, "1 2 3 … 10")]
    [InlineData(5, 10, "1 2 3 4 5 6 7 … 10")]
    [InlineData(6, 12, "1 … 4 5 6 7 8 … 12")]
    [InlineData(12, 12, "1 … 10 11 12")]
    [InlineData(99, 12, "1 … 10 11 12")]
    public void Pager_shows_first_last_and_two_either_side(int current, int total, string expected) =>
        Assert.Equal(expected, string.Join(" ", PageWindow.For(current, total).Select(p => p?.ToString() ?? "…")));

    private async Task AddLogsAsync(int count, ModerationAction action = ModerationAction.ListingEdited)
    {
        await using var db = _database.CreateContext();
        var start = await db.ModerationLogs.CountAsync(l => l.Action == action);
        for (var i = 1; i <= count; i++)
        {
            _database.Clock.Advance(TimeSpan.FromSeconds(1));
            db.ModerationLogs.Add(new ModerationLog { AdminId = _database.Admin.Id, Action = action, Reason = $"Log {start + i}" });
            await db.SaveChangesAsync();
        }
    }

    public void Dispose() => _database.Dispose();
}
