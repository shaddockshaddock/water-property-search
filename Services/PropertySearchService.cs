using WaterViewProperties.Models;

namespace WaterViewProperties.Services;

/// <summary>
/// Orchestrates the full property search:
///   1. Fetch properties from Rentcast for the given county/state.
///   2. For each property that has coordinates, query USGS NHD for water features
///      within the configured radius.
///   3. Return only the properties where at least one qualifying water feature was found.
///
/// USGS queries run in parallel, capped by a semaphore to avoid overwhelming the service.
/// </summary>
public class PropertySearchService(
    RentcastService rentcast,
    UsgsNhdService usgsNhd,
    IConfiguration config,
    ILogger<PropertySearchService> logger)
{
    private readonly int _maxConcurrent =
        config.GetValue<int>("WaterProximity:MaxConcurrentUsgsRequests", 5);

    public async Task<SearchResult> SearchAsync(
        SearchParameters parameters,
        IProgress<SearchProgress>? progress = null,
        CancellationToken ct = default)
    {
        if (!parameters.AnyFeatureTypeSelected)
        {
            return SearchResult.Failure("Select at least one water feature type to search for.");
        }

        // --- Step 1: Fetch properties from Rentcast ---
        progress?.Report(new SearchProgress("Fetching properties from Rentcast…", 0));

        IReadOnlyList<Property> properties;
        try
        {
            properties = await rentcast.GetPropertiesAsync(
                parameters.State.ToUpperInvariant(),
                parameters.County,
                parameters.Limit,
                ct);
        }
        catch (RentcastException ex)
        {
            return SearchResult.Failure(ex.Message);
        }

        if (properties.Count == 0)
        {
            return SearchResult.Success([], totalFetched: 0, skippedNoCoords: 0,
                propertiesChecked: 0, totalWaterFeatures: 0);
        }

        var geocoded = properties.Where(p => p.HasCoordinates).ToList();
        var skippedNoCoords = properties.Count - geocoded.Count;

        if (geocoded.Count == 0)
        {
            return SearchResult.Success([], totalFetched: properties.Count,
                skippedNoCoords: skippedNoCoords, propertiesChecked: 0, totalWaterFeatures: 0);
        }

        // --- Step 2: Check water proximity for each geo-coded property ---
        progress?.Report(new SearchProgress(
            $"Checking water proximity for {geocoded.Count} properties…", 5));

        var semaphore = new SemaphoreSlim(_maxConcurrent, _maxConcurrent);
        var completed = 0;
        var totalWaterFeatures = 0;
        var results = new System.Collections.Concurrent.ConcurrentBag<PropertyWithWaterInfo>();

        var tasks = geocoded.Select(async property =>
        {
            await semaphore.WaitAsync(ct);
            try
            {
                var features = await usgsNhd.GetNearbyWaterFeaturesAsync(
                    property.Latitude!.Value,
                    property.Longitude!.Value,
                    parameters.RadiusMeters,
                    parameters.IncludeStreamsRivers,
                    parameters.IncludeLakesPonds,
                    parameters.IncludeReservoirs,
                    ct);

                if (features.Count > 0)
                {
                    Interlocked.Add(ref totalWaterFeatures, features.Count);
                    results.Add(new PropertyWithWaterInfo
                    {
                        Property = property,
                        NearbyWaterFeatures = features
                    });
                }
            }
            finally
            {
                semaphore.Release();
                var done = Interlocked.Increment(ref completed);
                var pct = 5 + (int)(done / (double)geocoded.Count * 90);
                progress?.Report(new SearchProgress(
                    $"Checked {done} of {geocoded.Count} properties…", pct));
            }
        });

        await Task.WhenAll(tasks);

        progress?.Report(new SearchProgress("Done.", 100));

        var sorted = results
            .OrderByDescending(r => r.NearbyWaterFeatures.Count)
            .ThenBy(r => r.Property.FormattedAddress)
            .ToList();

        logger.LogInformation(
            "Search complete. {Total} fetched, {Geocoded} geocoded, {Matches} near water, {Features} total water features.",
            properties.Count, geocoded.Count, sorted.Count, totalWaterFeatures);

        return SearchResult.Success(sorted, properties.Count, skippedNoCoords, geocoded.Count, totalWaterFeatures);
    }
}

public sealed record SearchProgress(string Message, int PercentComplete);

public sealed class SearchResult
{
    public bool IsSuccess { get; private init; }
    public string? ErrorMessage { get; private init; }
    public IReadOnlyList<PropertyWithWaterInfo> Properties { get; private init; } = [];

    /// <summary>Total properties returned by Rentcast.</summary>
    public int TotalFetched { get; private init; }

    /// <summary>Properties dropped because Rentcast returned no lat/lon.</summary>
    public int SkippedNoCoordinates { get; private init; }

    /// <summary>Properties that had coordinates and were sent to USGS for checking.</summary>
    public int PropertiesChecked { get; private init; }

    /// <summary>Sum of all water features found across all matching properties.</summary>
    public int TotalWaterFeaturesFound { get; private init; }

    /// <summary>Properties that had at least one water feature within the radius.</summary>
    public int PropertiesWithWater => Properties.Count;

    /// <summary>Properties checked but with no water features in range.</summary>
    public int PropertiesFilteredOut => PropertiesChecked - PropertiesWithWater;

    public static SearchResult Success(
        IReadOnlyList<PropertyWithWaterInfo> properties,
        int totalFetched,
        int skippedNoCoords,
        int propertiesChecked,
        int totalWaterFeatures) => new()
        {
            IsSuccess = true,
            Properties = properties,
            TotalFetched = totalFetched,
            SkippedNoCoordinates = skippedNoCoords,
            PropertiesChecked = propertiesChecked,
            TotalWaterFeaturesFound = totalWaterFeatures
        };

    public static SearchResult Failure(string message) => new()
    {
        IsSuccess = false,
        ErrorMessage = message
    };
}
