using System.Text.Json;
using System.Text.Json.Nodes;

namespace HomeScorecard.Api;

// In-memory copy of itinerary_locations.json, persisted atomically on every write.
public class StopStore
{
    public const int MaxNotesLength = 5000;

    static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };

    readonly object _lock = new();
    readonly string _path;
    readonly List<Stop> _stops;

    public StopStore(string path, string? seedPath)
    {
        _path = Path.GetFullPath(path);
        var dir = Path.GetDirectoryName(_path)!;
        Directory.CreateDirectory(dir);

        // An existing data file is never overwritten, so ratings survive redeploys.
        if (!File.Exists(_path))
        {
            if (seedPath is null || !File.Exists(seedPath))
                throw new InvalidOperationException(
                    $"Data file '{_path}' does not exist and no seed file was found at '{seedPath}'.");
            File.Copy(seedPath, _path);
        }

        _stops = JsonSerializer.Deserialize<List<Stop>>(File.ReadAllText(_path), JsonOptions)
                 ?? throw new InvalidOperationException($"'{_path}' is empty or invalid.");
        Validate(_stops);
    }

    static void Validate(List<Stop> stops)
    {
        for (var i = 0; i < stops.Count; i++)
        {
            var s = stops[i];
            if (!Catalog.Types.Contains(s.Type))
                throw new InvalidOperationException(
                    $"Stop {i} ('{s.Address}') has invalid type '{s.Type}'. Expected one of: {string.Join(", ", Catalog.Types)}.");
        }
    }

    public IReadOnlyList<StopView> GetAll()
    {
        lock (_lock) return _stops.Select((s, i) => StopView.From(i, s)).ToList();
    }

    public StopView? Get(int id)
    {
        lock (_lock) return InRange(id) ? StopView.From(id, _stops[id]) : null;
    }

    public StoreResult Update(int id, JsonObject patch)
    {
        lock (_lock)
        {
            if (!InRange(id)) return new(StoreStatus.NotFound);
            var stop = _stops[id];
            if (stop.Type == Catalog.Restaurant)
                return Invalid("Restaurant stops cannot be rated, tagged, or annotated.");

            string? rating = stop.Rating;
            List<Criterion>? criteria = null;
            string? notes = stop.Notes;

            if (patch.TryGetPropertyValue("rating", out var ratingNode))
            {
                if (ratingNode is null) rating = null;
                else if (ratingNode is JsonValue rv && rv.TryGetValue<string>(out var r) && Catalog.Ratings.ContainsKey(r))
                    rating = r;
                else return Invalid($"rating must be null or one of: {string.Join(", ", Catalog.Ratings.Keys)}.");
            }

            if (patch.TryGetPropertyValue("criteria", out var criteriaNode))
            {
                var parsed = ParseCriteria(criteriaNode, stop.Type, out var error);
                if (parsed is null) return Invalid(error!);
                criteria = parsed;
            }

            if (patch.TryGetPropertyValue("notes", out var notesNode))
            {
                if (notesNode is null) notes = null;
                else if (notesNode is JsonValue nv && nv.TryGetValue<string>(out var n))
                {
                    n = n.Trim();
                    if (n.Length > MaxNotesLength) return Invalid($"notes must be at most {MaxNotesLength} characters.");
                    notes = n.Length == 0 ? null : n;
                }
                else return Invalid("notes must be a string or null.");
            }

            stop.Rating = rating;
            stop.HasBeenRated = rating is not null;
            if (criteria is not null) stop.Criteria = criteria;
            stop.Notes = notes;
            Persist();
            return new(StoreStatus.Ok, StopView.From(id, stop));
        }
    }

    public StoreResult Complete(int id)
    {
        lock (_lock)
        {
            if (!InRange(id)) return new(StoreStatus.NotFound);
            var stop = _stops[id];
            if (stop.Type != Catalog.Restaurant)
                return Invalid("Only restaurant stops can be marked complete.");
            if (!stop.HasBeenRated)
            {
                stop.HasBeenRated = true;
                Persist();
            }
            return new(StoreStatus.Ok, StopView.From(id, stop));
        }
    }

    static List<Criterion>? ParseCriteria(JsonNode? node, string type, out string? error)
    {
        error = null;
        if (node is not JsonArray arr)
        {
            error = "criteria must be an array.";
            return null;
        }

        var allowed = Catalog.CriteriaByType[type];
        var result = new List<Criterion>();
        foreach (var item in arr)
        {
            var name = item?["name"] is JsonValue nv && nv.TryGetValue<string>(out var n) ? n : null;
            var sentiment = item?["sentiment"] is JsonValue sv && sv.TryGetValue<string>(out var s) ? s : null;
            if (name is null || !allowed.Contains(name))
            {
                error = $"Unknown criterion '{name}' for type '{type}'.";
                return null;
            }
            if (sentiment is null || !Catalog.Sentiments.Contains(sentiment))
            {
                error = $"sentiment for '{name}' must be 'plus' or 'minus'.";
                return null;
            }
            if (result.Any(c => c.Name == name))
            {
                error = $"Criterion '{name}' is listed more than once.";
                return null;
            }
            result.Add(new Criterion { Name = name, Sentiment = sentiment });
        }
        return result;
    }

    static StoreResult Invalid(string error) => new(StoreStatus.Invalid, null, error);

    bool InRange(int id) => id >= 0 && id < _stops.Count;

    // Write a temp file next to the original, then rename over it.
    void Persist()
    {
        var tmp = _path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(_stops, JsonOptions));
        File.Move(tmp, _path, overwrite: true);
    }
}
