namespace WaterViewProperties.Models;

/// <summary>
/// Combines a Rentcast property with nearby water features found via USGS NHD.
/// </summary>
public class PropertyWithWaterInfo
{
    public required Property Property { get; init; }

    /// <summary>All water features found within the search radius.</summary>
    public IReadOnlyList<WaterFeature> NearbyWaterFeatures { get; init; } = [];

    public bool HasWaterNearby => NearbyWaterFeatures.Count > 0;

    /// <summary>Best display name: named features first, then category labels.</summary>
    public string NearestWaterSummary
    {
        get
        {
            if (!HasWaterNearby) return "None found";

            // Prefer named features
            var named = NearbyWaterFeatures.FirstOrDefault(f => !string.IsNullOrWhiteSpace(f.Name));
            if (named is not null)
            {
                var extra = NearbyWaterFeatures.Count > 1
                    ? $" (+{NearbyWaterFeatures.Count - 1} more)"
                    : string.Empty;
                return $"{named.DisplayName}{extra}";
            }

            // Fall back to unique category labels
            var labels = NearbyWaterFeatures
                .Select(f => f.CategoryLabel)
                .Distinct()
                .Take(2)
                .ToList();

            return string.Join(", ", labels) +
                   (NearbyWaterFeatures.Count > 2 ? $" (+{NearbyWaterFeatures.Count - 2} more)" : string.Empty);
        }
    }
}
