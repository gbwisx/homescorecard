namespace HomeScorecard.Api;

public static class Catalog
{
    public const string House = "house";
    public const string ShoppingCenter = "shopping center";
    public const string Restaurant = "restaurant";

    public static readonly string[] Types = [House, ShoppingCenter, Restaurant];

    public static readonly IReadOnlyDictionary<string, string> Ratings = new Dictionary<string, string>
    {
        ["very-negative"] = "Very Negative",
        ["negative"] = "Negative",
        ["ok"] = "OK",
        ["positive"] = "Positive",
        ["very-positive"] = "Very Positive",
    };

    public static readonly IReadOnlyDictionary<string, string[]> CriteriaByType = new Dictionary<string, string[]>
    {
        [House] =
        [
            "Upkeep", "Affluence", "Aesthetics", "Safety",
            "Pollution (Noise, Environmental, etc.)", "Industrial Feel", "Politics",
            "Parking", "Lighting", "Sidewalks", "Nature Access", "Traffic",
        ],
        [ShoppingCenter] =
        [
            "Store Selection", "Anchor Stores", "Restaurants", "Upkeep", "Aesthetics",
            "Parking", "Traffic", "Safety", "Crowding", "Convenience",
        ],
        [Restaurant] = [],
    };

    public static readonly string[] Sentiments = ["plus", "minus"];
}
