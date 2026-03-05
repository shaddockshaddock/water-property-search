using System.Text.Json.Serialization;

namespace WaterViewProperties.Models;

/// <summary>
/// Represents a property record returned by the Rentcast /v1/properties endpoint.
/// </summary>
public class Property
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("addressLine1")]
    public string? AddressLine1 { get; set; }

    [JsonPropertyName("addressLine2")]
    public string? AddressLine2 { get; set; }

    [JsonPropertyName("city")]
    public string? City { get; set; }

    [JsonPropertyName("state")]
    public string? State { get; set; }

    [JsonPropertyName("zipCode")]
    public string? ZipCode { get; set; }

    [JsonPropertyName("county")]
    public string? County { get; set; }

    [JsonPropertyName("latitude")]
    public double? Latitude { get; set; }

    [JsonPropertyName("longitude")]
    public double? Longitude { get; set; }

    [JsonPropertyName("propertyType")]
    public string? PropertyType { get; set; }

    [JsonPropertyName("bedrooms")]
    public int? Bedrooms { get; set; }

    [JsonPropertyName("bathrooms")]
    public double? Bathrooms { get; set; }

    [JsonPropertyName("squareFootage")]
    public int? SquareFootage { get; set; }

    [JsonPropertyName("lotSize")]
    public int? LotSize { get; set; }

    [JsonPropertyName("yearBuilt")]
    public int? YearBuilt { get; set; }

    [JsonPropertyName("lastSalePrice")]
    public decimal? LastSalePrice { get; set; }

    [JsonPropertyName("lastSaleDate")]
    public string? LastSaleDate { get; set; }

    [JsonPropertyName("hoa")]
    public HoaInfo? Hoa { get; set; }

    public bool HasCoordinates => Latitude.HasValue && Longitude.HasValue;

    public string FormattedAddress =>
        string.Join(", ",
            new[] { AddressLine1, City, State, ZipCode }
            .Where(x => !string.IsNullOrWhiteSpace(x)));
}

public class HoaInfo
{
    [JsonPropertyName("fee")]
    public decimal? Fee { get; set; }

    [JsonPropertyName("frequency")]
    public string? Frequency { get; set; }
}
