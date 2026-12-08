using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using HomeScorecard.Api;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var accessKey = app.Configuration["Access:Key"];
if (string.IsNullOrWhiteSpace(accessKey))
    throw new InvalidOperationException("Access:Key (env var Access__Key) must be configured.");
var accessKeyBytes = Encoding.UTF8.GetBytes(accessKey);

var store = new StopStore(
    app.Configuration["Storage:FilePath"] ?? "data/itinerary_locations.json",
    app.Configuration["Storage:SeedPath"]);

app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
    await next();
});

// Simple obscurity gate: every /api request needs the secret key header.
app.Use(async (ctx, next) =>
{
    if (ctx.Request.Path.StartsWithSegments("/api"))
    {
        var provided = Encoding.UTF8.GetBytes(ctx.Request.Headers["X-Access-Key"].ToString());
        if (!CryptographicOperations.FixedTimeEquals(provided, accessKeyBytes))
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }
    }
    await next();
});

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

var api = app.MapGroup("/api");

api.MapGet("/stops", () => store.GetAll());

api.MapGet("/stops/{id:int}", (int id) =>
    store.Get(id) is { } stop ? Results.Ok(stop) : Results.NotFound());

api.MapPatch("/stops/{id:int}", (int id, JsonObject patch) => ToResult(store.Update(id, patch)));

api.MapPost("/stops/{id:int}/complete", (int id) => ToResult(store.Complete(id)));

api.MapGet("/criteria", () => new
{
    criteriaByType = Catalog.CriteriaByType,
    ratings = Catalog.Ratings.Select(r => new { value = r.Key, label = r.Value }),
});

api.MapFallback(() => Results.NotFound());

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapFallbackToFile("index.html");

app.Run();

static IResult ToResult(StoreResult r) => r.Status switch
{
    StoreStatus.Ok => Results.Ok(r.Stop),
    StoreStatus.NotFound => Results.NotFound(),
    _ => Results.BadRequest(new { error = r.Error }),
};

public partial class Program;
