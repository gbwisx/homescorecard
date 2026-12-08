using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace HomeScorecard.Api.Tests;

public class ApiFactory : WebApplicationFactory<Program>
{
    public const string Key = "test-key";
    public string Dir { get; } = Path.Combine(Path.GetTempPath(), "hsc-" + Guid.NewGuid().ToString("N"));
    public string DataFile => Path.Combine(Dir, "data", "stops.json");
    readonly string? _accessKey;
    readonly string _seedJson;

    public const string SeedJson = """
    [
      { "date": "Day 1", "address": "1 Main St", "type": "house", "photoUrl": null, "itineraryNote": null,
        "timeToNextDestination": "4 min", "distanceToNextDestination": "1 mi",
        "rating": null, "hasBeenRated": false, "criteria": [], "notes": null },
      { "date": "Day 1", "address": "Target", "type": "shopping center", "photoUrl": null, "itineraryNote": null,
        "timeToNextDestination": "4 min", "distanceToNextDestination": "1 mi",
        "rating": null, "hasBeenRated": false, "criteria": [], "notes": null },
      { "date": "Day 1", "address": "Diner", "type": "restaurant", "photoUrl": null, "itineraryNote": null,
        "timeToNextDestination": "4 min", "distanceToNextDestination": "1 mi",
        "rating": null, "hasBeenRated": false, "criteria": [], "notes": null }
    ]
    """;

    public ApiFactory(string? accessKey = Key, string seedJson = SeedJson)
    {
        _accessKey = accessKey;
        _seedJson = seedJson;
        Directory.CreateDirectory(Dir);
        File.WriteAllText(Path.Combine(Dir, "seed.json"), seedJson);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) =>
        {
            var settings = new Dictionary<string, string?>
            {
                ["Access:Key"] = _accessKey,
                ["Storage:FilePath"] = DataFile,
                ["Storage:SeedPath"] = Path.Combine(Dir, "seed.json"),
            };
            config.AddInMemoryCollection(settings);
        });
    }

    public HttpClient AuthedClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Access-Key", Key);
        return client;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(Dir)) Directory.Delete(Dir, true);
    }
}

public class ApiTests : IDisposable
{
    readonly ApiFactory _factory = new();
    readonly HttpClient _client;

    public ApiTests() => _client = _factory.AuthedClient();
    public void Dispose() => _factory.Dispose();

    static StringContent Json(string json) => new(json, System.Text.Encoding.UTF8, "application/json");

    Task<HttpResponseMessage> Patch(int id, string json) =>
        _client.PatchAsync($"/api/stops/{id}", Json(json));

    [Fact]
    public async Task Health_needs_no_key()
    {
        var res = await _factory.CreateClient().GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("wrong")]
    public async Task Api_rejects_missing_or_wrong_key(string? key)
    {
        var client = _factory.CreateClient();
        if (key is not null) client.DefaultRequestHeaders.Add("X-Access-Key", key);
        var res = await client.GetAsync("/api/stops");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Get_stops_returns_all_with_ids_in_order()
    {
        var stops = await _client.GetFromJsonAsync<JsonElement>("/api/stops");
        Assert.Equal(3, stops.GetArrayLength());
        Assert.Equal(1, stops[1].GetProperty("id").GetInt32());
        Assert.Equal("Target", stops[1].GetProperty("address").GetString());
    }

    [Fact]
    public async Task Get_unknown_stop_is_404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/stops/99")).StatusCode);
    }

    [Fact]
    public async Task Patch_rating_sets_hasBeenRated_and_persists_to_file()
    {
        var res = await Patch(0, """{ "rating": "positive" }""");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var stop = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(stop.GetProperty("hasBeenRated").GetBoolean());

        var onDisk = JsonDocument.Parse(File.ReadAllText(_factory.DataFile)).RootElement[0];
        Assert.Equal("positive", onDisk.GetProperty("rating").GetString());
        Assert.True(onDisk.GetProperty("hasBeenRated").GetBoolean());
        Assert.False(onDisk.TryGetProperty("id", out _));
        Assert.False(File.Exists(_factory.DataFile + ".tmp"));
    }

    [Theory]
    [InlineData(0, "Safety")]
    [InlineData(1, "Anchor Stores")]
    public async Task Clearing_rating_marks_stop_unrated_and_preserves_other_feedback(int id, string criterion)
    {
        var initial = $$"""{ "rating": "positive", "notes": "Keep this", "criteria": [{ "name": "{{criterion}}", "sentiment": "plus" }] }""";
        Assert.Equal(HttpStatusCode.OK, (await Patch(id, initial)).StatusCode);

        var res = await Patch(id, """{ "rating": null }""");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var stop = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, stop.GetProperty("rating").ValueKind);
        Assert.False(stop.GetProperty("hasBeenRated").GetBoolean());
        Assert.Equal("Keep this", stop.GetProperty("notes").GetString());
        Assert.Equal(criterion, stop.GetProperty("criteria")[0].GetProperty("name").GetString());

        var fetched = await _client.GetFromJsonAsync<JsonElement>($"/api/stops/{id}");
        Assert.Equal(JsonValueKind.Null, fetched.GetProperty("rating").ValueKind);
        Assert.False(fetched.GetProperty("hasBeenRated").GetBoolean());
        var onDisk = JsonDocument.Parse(File.ReadAllText(_factory.DataFile)).RootElement[id];
        Assert.Equal(JsonValueKind.Null, onDisk.GetProperty("rating").ValueKind);
        Assert.False(onDisk.GetProperty("hasBeenRated").GetBoolean());
    }

    [Fact]
    public async Task Patch_is_partial_and_does_not_clobber_other_fields()
    {
        await Patch(0, """{ "rating": "ok" }""");
        await Patch(0, """{ "notes": "  nice yard  " }""");
        await Patch(0, """{ "criteria": [ { "name": "Safety", "sentiment": "plus" } ] }""");

        var stop = await _client.GetFromJsonAsync<JsonElement>("/api/stops/0");
        Assert.Equal("ok", stop.GetProperty("rating").GetString());
        Assert.Equal("nice yard", stop.GetProperty("notes").GetString());
        Assert.Equal("Safety", stop.GetProperty("criteria")[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task Patch_empty_notes_become_null()
    {
        await Patch(0, """{ "notes": "x" }""");
        await Patch(0, """{ "notes": "   " }""");
        var stop = await _client.GetFromJsonAsync<JsonElement>("/api/stops/0");
        Assert.Equal(JsonValueKind.Null, stop.GetProperty("notes").ValueKind);
    }

    [Theory]
    [InlineData("""{ "rating": "meh" }""")]
    [InlineData("""{ "rating": 1 }""")]
    [InlineData("""{ "criteria": [ { "name": "Anchor Stores", "sentiment": "plus" } ] }""")] // wrong type for a house
    [InlineData("""{ "criteria": [ { "name": "Safety", "sentiment": "great" } ] }""")]
    [InlineData("""{ "criteria": [ { "name": "Safety" } ] }""")]
    [InlineData("""{ "criteria": [ { "name": "Safety", "sentiment": "plus" }, { "name": "Safety", "sentiment": "minus" } ] }""")]
    public async Task Patch_rejects_invalid_input(string body)
    {
        var res = await Patch(0, body);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Patch_ignores_read_only_fields()
    {
        await Patch(0, """{ "address": "hacked", "type": "restaurant", "hasBeenRated": true, "rating": "negative" }""");
        var stop = await _client.GetFromJsonAsync<JsonElement>("/api/stops/0");
        Assert.Equal("1 Main St", stop.GetProperty("address").GetString());
        Assert.Equal("house", stop.GetProperty("type").GetString());
    }

    [Fact]
    public async Task Patch_with_only_criteria_does_not_mark_rated()
    {
        await Patch(1, """{ "criteria": [ { "name": "Anchor Stores", "sentiment": "minus" } ] }""");
        var stop = await _client.GetFromJsonAsync<JsonElement>("/api/stops/1");
        Assert.False(stop.GetProperty("hasBeenRated").GetBoolean());
    }

    [Fact]
    public async Task Patch_on_restaurant_is_rejected()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Patch(2, """{ "rating": "ok" }""")).StatusCode);
    }

    [Fact]
    public async Task Complete_marks_restaurant_done_and_is_idempotent()
    {
        for (var i = 0; i < 2; i++)
        {
            var res = await _client.PostAsync("/api/stops/2/complete", null);
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
            var stop = await res.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(stop.GetProperty("hasBeenRated").GetBoolean());
            Assert.Equal(JsonValueKind.Null, stop.GetProperty("rating").ValueKind);
        }
    }

    [Fact]
    public async Task Complete_on_non_restaurant_is_rejected()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsync("/api/stops/0/complete", null)).StatusCode);
    }

    [Fact]
    public async Task Criteria_endpoint_lists_types_and_ratings()
    {
        var c = await _client.GetFromJsonAsync<JsonElement>("/api/criteria");
        Assert.Equal(12, c.GetProperty("criteriaByType").GetProperty("house").GetArrayLength());
        Assert.Equal(10, c.GetProperty("criteriaByType").GetProperty("shopping center").GetArrayLength());
        Assert.Equal(5, c.GetProperty("ratings").GetArrayLength());
    }

    [Fact]
    public async Task Existing_data_file_is_not_overwritten_by_seed()
    {
        await Patch(0, """{ "rating": "very-positive" }""");
        // A second host pointed at the already-rated file keeps the rating.
        using var again = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
            b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Access:Key"] = ApiFactory.Key,
                ["Storage:FilePath"] = _factory.DataFile,
                ["Storage:SeedPath"] = Path.Combine(_factory.Dir, "seed.json"),
            })));
        var client = again.CreateClient();
        client.DefaultRequestHeaders.Add("X-Access-Key", ApiFactory.Key);
        var stop = await client.GetFromJsonAsync<JsonElement>("/api/stops/0");
        Assert.Equal("very-positive", stop.GetProperty("rating").GetString());
    }
}

public class StartupTests
{
    [Fact]
    public void Startup_fails_without_access_key()
    {
        using var factory = new ApiFactory(accessKey: null);
        Assert.ThrowsAny<Exception>(() => factory.CreateClient());
    }

    [Fact]
    public void Startup_fails_on_invalid_type()
    {
        var bad = ApiFactory.SeedJson.Replace("\"restaurant\"", "\"castle\"");
        using var factory = new ApiFactory(seedJson: bad);
        Assert.ThrowsAny<Exception>(() => factory.CreateClient());
    }
}
