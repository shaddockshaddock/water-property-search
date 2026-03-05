using System.ComponentModel.DataAnnotations;

namespace WaterViewProperties.Models;

public class SearchParameters
{
    [Required(ErrorMessage = "State is required (e.g. TX, CA, FL).")]
    [StringLength(2, MinimumLength = 2, ErrorMessage = "Use the 2-letter state abbreviation.")]
    public string State { get; set; } = string.Empty;

    [Required(ErrorMessage = "County name is required.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "County name must be at least 2 characters.")]
    public string County { get; set; } = string.Empty;

    /// <summary>Search radius in miles for water-feature proximity.</summary>
    [Range(0.1, 5.0, ErrorMessage = "Radius must be between 0.1 and 5.0 miles.")]
    public double RadiusMiles { get; set; } = 0.5;

    /// <summary>Maximum properties to fetch from Rentcast (API max is 500).</summary>
    [Range(1, 500)]
    public int Limit { get; set; } = 200;

    public bool IncludeStreamsRivers { get; set; } = true;
    public bool IncludeLakesPonds { get; set; } = true;
    public bool IncludeReservoirs { get; set; } = true;

    /// <summary>Converts radius to meters for USGS geometry buffer queries.</summary>
    public double RadiusMeters => RadiusMiles * 1609.344;

    public bool AnyFeatureTypeSelected =>
        IncludeStreamsRivers || IncludeLakesPonds || IncludeReservoirs;
}
