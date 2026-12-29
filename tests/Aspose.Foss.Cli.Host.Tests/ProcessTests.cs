using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Host.Tests;

public class ProcessTests
{
    [Theory]
    [InlineData("http-get")]
    [InlineData("web-get")]
    public async Task A_request_a_command_makes_never_connects_and_is_reported_as_NETWORK_BLOCKED(string command)
    {
        using var listener = new LoopbackListener();
        await ReachDirectly(listener);

        JsonObject result = Expect.Success(Toy.Run("toy", command, "--url", listener.Url));

        Assert.Equal(1, listener.Connections);
        Assert.Contains(Origin(listener.Port), BlockedMessage(result));
    }

    [Theory]
    [InlineData("http-get")]
    [InlineData("web-get")]
    public void A_blocked_request_fails_immediately_with_zero_connections_to_loopback(string command)
    {
        using var listener = new LoopbackListener();
        var elapsed = Stopwatch.StartNew();

        JsonObject result = Expect.Success(Toy.Run("toy", command, "--url", listener.Url));
        elapsed.Stop();

        Assert.Equal(0, listener.Connections);
        Assert.Contains(Origin(listener.Port), BlockedMessage(result));
        Assert.True(elapsed.Elapsed < TimeSpan.FromSeconds(5), $"Blocked request took {elapsed.Elapsed}.");
    }

    [Fact]
    public void NETWORK_BLOCKED_names_each_destination_once_without_its_path()
    {
        using var listener = new LoopbackListener();
        string origin = Origin(listener.Port);

        JsonObject result = Expect.Success(Toy.Run("toy", "http-get", "--url", origin + "/first-path", "--url", origin + "/second-path"));

        string message = BlockedMessage(result);
        Assert.Single(message.Split(origin).Skip(1));
        Assert.DoesNotContain("first-path", message);
        Assert.DoesNotContain("second-path", message);
    }

    [Fact]
    public void NETWORK_BLOCKED_names_at_most_20_destinations()
    {
        // Distinct loopback ports, all five digits so that no origin is a prefix of another.
        string[] origins = [.. Enumerable.Range(40001, 25).Select(Origin)];

        JsonObject result = Expect.Success(Toy.Run(["toy", "http-get", .. origins.SelectMany(origin => new[] { "--url", origin + "/" })]));

        string message = BlockedMessage(result);
        Assert.Equal(20, origins.Count(origin => message.Contains(origin, StringComparison.Ordinal)));
    }

    [Fact]
    public void A_failed_command_reports_no_blocked_request()
    {
        using var listener = new LoopbackListener();

        CliRun run = Toy.Run("toy", "http-get", "--url", listener.Url, "--then-fail");

        Expect.Failure(run, "ENGINE_ERROR", 6);
        Assert.DoesNotContain("NETWORK_BLOCKED", run.Stderr);
        Assert.Equal(0, listener.Connections);
    }

    [Fact]
    public void A_command_runs_in_en_US_whatever_the_callers_culture_and_ui_culture()
    {
        // Run does not restore the culture, so the test puts back what it found.
        CultureInfo culture = CultureInfo.CurrentCulture;
        CultureInfo uiCulture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        CultureInfo.CurrentUICulture = new CultureInfo("de-DE");
        CliRun run;
        try
        {
            run = Toy.Run("toy", "culture");
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = uiCulture;
        }

        JsonObject result = Expect.Success(run);
        Assert.Equal("en-US", (string?)result["name"]);
        Assert.Equal("en-US", (string?)result["uiName"]);
    }

    private static string Origin(int port) => $"http://127.0.0.1:{port}";

    private static string BlockedMessage(JsonObject result) =>
        (string)Assert.Single(result["warnings"]!.AsArray(), item => (string?)item!["code"] == "NETWORK_BLOCKED")!["message"]!;

    // The positive control: the listener sees a request that bypasses every proxy, so a count of
    // one after the command means the command's own request never arrived.
    private static async Task ReachDirectly(LoopbackListener listener)
    {
        using var client = new HttpClient(new SocketsHttpHandler { UseProxy = false });
        (await client.GetAsync(listener.Url, TestContext.Current.CancellationToken)).Dispose();
        Assert.Equal(1, listener.Connections);
    }
}
