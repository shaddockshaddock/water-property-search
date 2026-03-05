using System.Net.Http.Json;
using System.Text.Json;
using WaterViewProperties.Models;

namespace WaterViewProperties.Services;

/// <summary>
/// Wraps the Rentcast REST API for property searches.
/// API key is injected at HttpClient configuration time (Program.cs) from RENTCAST_API_KEY env var.
/// Docs: https://developers.rentcast.io/reference/property-search
/// </summary>
public class RentcastService(HttpClient http, ILogger<RentcastService> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Fetches properties in the given county and state from Rentcast.
    /// Returns an empty list (not an exception) if the county has no results.
    /// </summary>
    public async Task<IReadOnlyList<Property>> GetPropertiesAsync(
        string state,
        string county,
        int limit = 200,
        CancellationToken ct = default)
    {
        // Read key per-request so a missing key surfaces as a UI error, not a startup crash.
        var apiKey = Environment.GetEnvironmentVariable("RENTCAST_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new RentcastException(
                "RENTCAST_API_KEY environment variable is not set. " +
                "Set it before starting the app: $env:RENTCAST_API_KEY=\"your_key\"");

        // Rentcast accepts county without the word "County" — strip it defensively
        var cleanCounty = county.Replace(" County", "", StringComparison.OrdinalIgnoreCase).Trim();

        var url = $"properties?state={Uri.EscapeDataString(state)}" +
                  $"&county={Uri.EscapeDataString(cleanCounty)}" +
                  $"&limit={limit}";

        logger.LogInformation("Fetching Rentcast properties: {Url}", url);

        HttpResponseMessage response;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Add("X-Api-Key", apiKey);
            response = await http.SendAsync(request, ct);
        }
        catch (Exception ex)
        {
            throw new RentcastException($"Network error calling Rentcast API: {ex.Message}", ex);
        }

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            var message = response.StatusCode switch
            {
                System.Net.HttpStatusCode.Unauthorized =>
                    "Rentcast API key is invalid or missing. Check the RENTCAST_API_KEY environment variable.",
                System.Net.HttpStatusCode.TooManyRequests =>
                    "Rentcast rate limit exceeded. Please wait a moment and try again.",
                System.Net.HttpStatusCode.NotFound =>
                    $"No properties found for county '{cleanCounty}', state '{state}'.",
                _ => $"Rentcast API returned {(int)response.StatusCode}: {body}"
            };
            throw new RentcastException(message);
        }

        var properties = await response.Content
            .ReadFromJsonAsync<List<Property>>(JsonOptions, ct) ?? [];

        logger.LogInformation("Rentcast returned {Count} raw properties.", properties.Count);

        // Rentcast does not strictly enforce the county filter server-side — it can return
        // properties from neighbouring counties or the whole state.  Apply a client-side
        // filter: keep properties whose County field either matches or is empty/null
        // (empty means the API omitted it, so we give it the benefit of the doubt).
        var filtered = properties
            .Where(p => string.IsNullOrWhiteSpace(p.County) ||
                        p.County.Contains(cleanCounty, StringComparison.OrdinalIgnoreCase))
            .ToList();

        logger.LogInformation(
            "After county filter '{County}': {Kept} kept, {Dropped} dropped.",
            cleanCounty, filtered.Count, properties.Count - filtered.Count);

        return filtered;
    }
}

public class RentcastException(string message, Exception? inner = null)
    : Exception(message, inner);
