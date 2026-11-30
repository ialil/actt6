using System.Net;
using Microsoft.EntityFrameworkCore;
using RouteWatch.Core;
using Xunit;

namespace RouteWatch.Tests;

public sealed class ShipmentTests
{
    [Fact]
    public async Task TC01_ValidApiResponseProcessing_AndMismatchRejection()
    {
        await using var env = new TestEnvironment();
        await env.Service.InitializeAsync();
        env.Handler.Status = HttpStatusCode.OK;
        env.Handler.Body = TestEnvironment.Fixture("branch-001.json");

        var count = await env.Service.RefreshAsync("http://localhost:5080", "BR-001");

        Assert.Equal(2, count);
        Assert.NotNull(env.Handler.LastRequest);
        Assert.Contains("branchCode=BR-001", env.Handler.LastRequest!.Query);

        var saved = await env.Service.GetBranchAsync("BR-001");
        Assert.Equal(2, saved.Count);

        var t1 = Assert.Single(saved, s => s.TrackingNumber == "TRACK-01");
        Assert.Equal("BR-001", t1.BranchCode);
        Assert.Equal("Cagayan de Oro", t1.Origin);
        Assert.Equal("Valencia", t1.Destination);
        Assert.Equal("Pending", t1.Status);
        Assert.Equal(DateTimeOffset.Parse("2026-11-10T08:30:00Z"), t1.LastUpdatedUtc);

        var t2 = Assert.Single(saved, s => s.TrackingNumber == "TRACK-02");
        Assert.Equal("BR-001", t2.BranchCode);
        Assert.Equal("Depot, North", t2.Origin);
        Assert.Equal("Dock \"A\"", t2.Destination);
        Assert.Equal("InTransit", t2.Status);
        Assert.Equal(DateTimeOffset.Parse("2026-11-10T09:15:00Z"), t2.LastUpdatedUtc);

        env.Handler.Body = TestEnvironment.Fixture("branch-002.json");
        await Assert.ThrowsAsync<InvalidDataException>(() => env.Service.RefreshAsync("http://localhost:5080", "BR-001"));

        var afterMismatch = await env.Service.GetBranchAsync("BR-001");
        Assert.Equal(2, afterMismatch.Count);
        Assert.All(afterMismatch, s => Assert.Equal("BR-001", s.BranchCode));
    }

    [Fact]
    public async Task TC02_HttpFailurePreservation_KeepsExistingRecordsUnchanged()
    {
        await using var env = new TestEnvironment();
        await env.Service.InitializeAsync();
        env.Handler.Status = HttpStatusCode.OK;
        env.Handler.Body = TestEnvironment.Fixture("branch-001.json");
        await env.Service.RefreshAsync("http://localhost:5080", "BR-001");
        var before = (await env.Service.GetBranchAsync("BR-001")).ToList();

        env.Handler.Status = HttpStatusCode.InternalServerError;
        env.Handler.Body = TestEnvironment.Fixture("empty-001.json");

        await Assert.ThrowsAsync<HttpRequestException>(() => env.Service.RefreshAsync("http://localhost:5080", "BR-001"));

        var after = await env.Service.GetBranchAsync("BR-001");
        Assert.Equal(before.Count, after.Count);
        for (var i = 0; i < before.Count; i++)
        {
            Assert.Equal(before[i].TrackingNumber, after[i].TrackingNumber);
            Assert.Equal(before[i].Origin, after[i].Origin);
            Assert.Equal(before[i].Destination, after[i].Destination);
            Assert.Equal(before[i].Status, after[i].Status);
            Assert.Equal(before[i].LastUpdatedUtc, after[i].LastUpdatedUtc);
        }
    }

    [Fact]
    public async Task TC03_InvalidJsonRecovery_KeepsExistingRecordsUnchanged()
    {
        await using var env = new TestEnvironment();
        await env.Service.InitializeAsync();
        env.Handler.Status = HttpStatusCode.OK;
        env.Handler.Body = TestEnvironment.Fixture("branch-001.json");
        await env.Service.RefreshAsync("http://localhost:5080", "BR-001");
        var before = (await env.Service.GetBranchAsync("BR-001")).ToList();

        env.Handler.Status = HttpStatusCode.OK;
        env.Handler.Body = TestEnvironment.Fixture("invalid.json");

        await Assert.ThrowsAsync<InvalidDataException>(() => env.Service.RefreshAsync("http://localhost:5080", "BR-001"));

        var after = await env.Service.GetBranchAsync("BR-001");
        Assert.Equal(before.Count, after.Count);
        for (var i = 0; i < before.Count; i++)
        {
            Assert.Equal(before[i].TrackingNumber, after[i].TrackingNumber);
            Assert.Equal(before[i].Origin, after[i].Origin);
            Assert.Equal(before[i].Destination, after[i].Destination);
            Assert.Equal(before[i].Status, after[i].Status);
            Assert.Equal(before[i].LastUpdatedUtc, after[i].LastUpdatedUtc);
        }
    }

    [Fact]
    public async Task TC04_IdempotentSynchronization_UpsertsWithoutDeletingOmitted()
    {
        await using var env = new TestEnvironment();
        await env.Service.InitializeAsync();
        env.Handler.Status = HttpStatusCode.OK;
        env.Handler.Body = TestEnvironment.Fixture("branch-001.json");

        await env.Service.RefreshAsync("http://localhost:5080", "BR-001");
        await env.Service.RefreshAsync("http://localhost:5080", "BR-001");

        var afterTwice = await env.Service.GetBranchAsync("BR-001");
        Assert.Equal(2, afterTwice.Count);

        env.Handler.Body = TestEnvironment.Fixture("branch-001-update.json");
        await env.Service.RefreshAsync("http://localhost:5080", "BR-001");

        var afterUpdate = await env.Service.GetBranchAsync("BR-001");
        Assert.Equal(3, afterUpdate.Count);

        var t1 = Assert.Single(afterUpdate, s => s.TrackingNumber == "TRACK-01");
        Assert.Equal("Delivered", t1.Status);
        Assert.Equal(DateTimeOffset.Parse("2026-11-12T10:00:00Z"), t1.LastUpdatedUtc);

        var t2 = Assert.Single(afterUpdate, s => s.TrackingNumber == "TRACK-02");
        Assert.Equal("InTransit", t2.Status);
        Assert.Equal("Depot, North", t2.Origin);

        var t3 = Assert.Single(afterUpdate, s => s.TrackingNumber == "TRACK-03");
        Assert.Equal("Exception", t3.Status);
        Assert.Equal("Iligan", t3.Origin);
        Assert.Equal("Butuan", t3.Destination);

        env.Handler.Body = TestEnvironment.Fixture("empty-001.json");
        var emptyCount = await env.Service.RefreshAsync("http://localhost:5080", "BR-001");
        Assert.Equal(0, emptyCount);

        var afterEmpty = await env.Service.GetBranchAsync("BR-001");
        Assert.Equal(3, afterEmpty.Count);
        Assert.Contains(afterEmpty, s => s.TrackingNumber == "TRACK-02");
    }

    [Fact]
    public async Task TC05_BranchIsolation_SeparatesRecordsAndSummariesByBranch()
    {
        await using var env = new TestEnvironment();
        await env.Service.InitializeAsync();
        env.Handler.Status = HttpStatusCode.OK;

        env.Handler.Body = TestEnvironment.Fixture("branch-001.json");
        await env.Service.RefreshAsync("http://localhost:5080", "BR-001");

        env.Handler.Body = TestEnvironment.Fixture("branch-002.json");
        await env.Service.RefreshAsync("http://localhost:5080", "BR-002");

        var br1 = await env.Service.GetBranchAsync("BR-001");
        var br2 = await env.Service.GetBranchAsync("BR-002");

        Assert.Equal(2, br1.Count);
        Assert.All(br1, s => Assert.Equal("BR-001", s.BranchCode));
        Assert.Equal("Cagayan de Oro", br1.Single(s => s.TrackingNumber == "TRACK-01").Origin);

        Assert.Single(br2);
        Assert.All(br2, s => Assert.Equal("BR-002", s.BranchCode));
        Assert.Equal("Davao", br2.Single(s => s.TrackingNumber == "TRACK-01").Origin);

        var sum1 = ShipmentReports.Summarize(br1);
        Assert.Equal(2, sum1.Total);
        Assert.Equal(1, sum1.Pending);
        Assert.Equal(1, sum1.InTransit);
        Assert.Equal(0, sum1.Delivered);

        var sum2 = ShipmentReports.Summarize(br2);
        Assert.Equal(1, sum2.Total);
        Assert.Equal(1, sum2.Delivered);
        Assert.Equal(0, sum2.Pending);
        Assert.Equal(0, sum2.InTransit);
    }

    [Fact]
    public async Task TC06_FilteringAndSummaryAccuracy_PreservesFullBranchCounts()
    {
        await using var env = new TestEnvironment();
        await env.Service.InitializeAsync();
        env.Handler.Status = HttpStatusCode.OK;
        env.Handler.Body = TestEnvironment.Fixture("branch-001.json");
        await env.Service.RefreshAsync("http://localhost:5080", "BR-001");

        var branchRows = await env.Service.GetBranchAsync("BR-001");
        var summaryBefore = ShipmentReports.Summarize(branchRows);
        Assert.Equal(2, summaryBefore.Total);
        Assert.Equal(1, summaryBefore.Pending);
        Assert.Equal(1, summaryBefore.InTransit);
        Assert.Equal(0, summaryBefore.Delivered);
        Assert.Equal(0, summaryBefore.Exception);

        var filtered = ShipmentReports.Filter(branchRows, "InTransit");
        Assert.Single(filtered);
        Assert.Equal("TRACK-02", filtered[0].TrackingNumber);

        var summaryAfterFilter = ShipmentReports.Summarize(branchRows);
        Assert.Equal(summaryBefore, summaryAfterFilter);

        var restored = ShipmentReports.Filter(branchRows, "All");
        Assert.Equal(2, restored.Count);
        Assert.Contains(restored, s => s.TrackingNumber == "TRACK-01");
        Assert.Contains(restored, s => s.TrackingNumber == "TRACK-02");
    }

    [Fact]
    public void TC07_CsvExportCorrectness_EscapesCommasQuotesAndNewlines()
    {
        Shipment[] rows =
        [
            new()
            {
                TrackingNumber = "TRK-10",
                BranchCode = "BR-001",
                Origin = "Cagayan de Oro, Misamis Oriental",
                Destination = "Bay \"1\"\nPort",
                Status = "InTransit",
                LastUpdatedUtc = DateTimeOffset.Parse("2026-11-15T06:30:00Z")
            }
        ];

        var csv = ShipmentReports.Csv(rows);
        var records = ParseCsvRecords(csv);

        Assert.Equal(2, records.Count);
        Assert.Equal(["TrackingNumber", "Origin", "Destination", "Status", "LastUpdatedUtc"], records[0]);
        Assert.Equal("TRK-10", records[1][0]);
        Assert.Equal("Cagayan de Oro, Misamis Oriental", records[1][1]);
        Assert.Equal("Bay \"1\"\nPort", records[1][2]);
        Assert.Equal("InTransit", records[1][3]);
        Assert.Equal("2026-11-15T06:30:00Z", records[1][4]);
    }

    [Fact]
    public async Task TC08_PersistenceAcrossApplicationSessions_SurvivesContextDisposal()
    {
        await using var env = new TestEnvironment();
        await env.Service.InitializeAsync();
        env.Handler.Status = HttpStatusCode.OK;
        env.Handler.Body = TestEnvironment.Fixture("branch-001.json");
        await env.Service.RefreshAsync("http://localhost:5080", "BR-001");

        await using (var firstContext = new ShipmentDb(env.Options))
        {
            Assert.Equal(2, await firstContext.Shipments.CountAsync());
        }

        await using var secondContext = new ShipmentDb(env.Options);
        var persisted = await secondContext.Shipments
            .AsNoTracking()
            .Where(s => s.BranchCode == "BR-001")
            .OrderBy(s => s.TrackingNumber)
            .ToListAsync();

        Assert.Equal(2, persisted.Count);
        Assert.Equal("TRACK-01", persisted[0].TrackingNumber);
        Assert.Equal("Cagayan de Oro", persisted[0].Origin);
        Assert.Equal("TRACK-02", persisted[1].TrackingNumber);
        Assert.Equal("Dock \"A\"", persisted[1].Destination);
    }

    private static List<string[]> ParseCsvRecords(string csv)
    {
        var records = new List<string[]>();
        var fields = new List<string>();
        var field = new System.Text.StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < csv.Length; i++)
        {
            var c = csv[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < csv.Length && csv[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    field.Append(c);
                }
            }
            else
            {
                if (c == '"')
                {
                    inQuotes = true;
                }
                else if (c == ',')
                {
                    fields.Add(field.ToString());
                    field.Clear();
                }
                else if (c == '\r')
                {
                    if (i + 1 < csv.Length && csv[i + 1] == '\n') i++;
                    fields.Add(field.ToString());
                    field.Clear();
                    records.Add([.. fields]);
                    fields.Clear();
                }
                else if (c == '\n')
                {
                    fields.Add(field.ToString());
                    field.Clear();
                    records.Add([.. fields]);
                    fields.Clear();
                }
                else
                {
                    field.Append(c);
                }
            }
        }

        if (field.Length > 0 || fields.Count > 0)
        {
            fields.Add(field.ToString());
            records.Add([.. fields]);
        }

        return records;
    }
}
