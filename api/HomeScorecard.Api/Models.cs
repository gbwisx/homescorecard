namespace HomeScorecard.Api;

public class Criterion
{
    public string Name { get; set; } = "";
    public string Sentiment { get; set; } = "";
}

// Shape of one entry in itinerary_locations.json (persisted as-is).
public class Stop
{
    public string Date { get; set; } = "";
    public string Address { get; set; } = "";
    public string Type { get; set; } = "";
    public string? PhotoUrl { get; set; }
    public string? ItineraryNote { get; set; }
    public string? TimeToNextDestination { get; set; }
    public string? DistanceToNextDestination { get; set; }
    public string? Rating { get; set; }
    public bool HasBeenRated { get; set; }
    public List<Criterion> Criteria { get; set; } = [];
    public string? Notes { get; set; }
}

// API representation: the stored fields plus the derived id (array index).
public record StopView(
    int Id,
    string Date,
    string Address,
    string Type,
    string? PhotoUrl,
    string? ItineraryNote,
    string? TimeToNextDestination,
    string? DistanceToNextDestination,
    string? Rating,
    bool HasBeenRated,
    List<Criterion> Criteria,
    string? Notes)
{
    public static StopView From(int id, Stop s) => new(
        id, s.Date, s.Address, s.Type, s.PhotoUrl, s.ItineraryNote,
        s.TimeToNextDestination, s.DistanceToNextDestination, s.Rating,
        s.HasBeenRated, s.Criteria.Select(c => new Criterion { Name = c.Name, Sentiment = c.Sentiment }).ToList(),
        s.Notes);
}

public enum StoreStatus { Ok, NotFound, Invalid }

public record StoreResult(StoreStatus Status, StopView? Stop = null, string? Error = null);
