using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using WaterViewProperties.Models;

namespace WaterViewProperties.Services;

/// <summary>
/// Queries the USGS National Hydrography Dataset (NHD) via The National Map ArcGIS REST API.
///
/// Service root: https://hydro.nationalmap.gov/arcgis/rest/services/NHDPlus_HR/MapServer
///
/// Layer IDs used (verify at the service URL above with ?f=json):
///   Layer 2  — NHDFlowline  (streams, rivers, creeks — linear features)
///   Layer 8  — NHDWaterbody (lakes, ponds, reservoirs — polygon features)
///
/// The query uses a point + buffer geometry, so any feature whose geometry
/// intersects the buffer circle around a property coordinate qualifies.
/// No authentication is required for this public service.
/// </summary>
public class UsgsNhdService(HttpClient http, ILogger<UsgsNhdService> logger)
{
    // NHDPlus_HR MapServer layer IDs (verified via service metadata ?f=json)
    //   3 = NetworkNHDFlowline    (rivers, streams, creeks — routed network)
    //   4 = NonNetworkNHDFlowline (smaller/non-routed streams, ditches)
    //   9 = NHDWaterbody          (lakes, ponds, reservoirs — polygons)
    private const int NetworkFlowlineLayerId    = 3;
    private const int NonNetworkFlowlineLayerId = 4;
    private const int WaterbodyLayerId          = 9;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Returns water features within <paramref name="radiusMeters"/> of the given coordinate.
    /// Only feature types matching the enabled flags are queried.
    /// </summary>
    public async Task<IReadOnlyList<WaterFeature>> GetNearbyWaterFeaturesAsync(
        double latitude,
        double longitude,
        double radiusMeters,
        bool includeStreamsRivers,
        bool includeLakesPonds,
        bool includeReservoirs,
        CancellationToken ct = default)
    {
        var tasks = new List<Task<IReadOnlyList<WaterFeature>>>();

        if (includeStreamsRivers)
        {
            var ftypes = BuildFTypeFilter([NhdFType.StreamRiver, NhdFType.CanalDitch]);
            // Query both routed network flowlines and non-network (smaller creeks/ditches)
            tasks.Add(QueryLayerAsync(NetworkFlowlineLayerId,    latitude, longitude, radiusMeters, ftypes, ct));
            tasks.Add(QueryLayerAsync(NonNetworkFlowlineLayerId, latitude, longitude, radiusMeters, ftypes, ct));
        }

        if (includeLakesPonds || includeReservoirs)
        {
            var ftypes = new List<int>();
            if (includeLakesPonds) ftypes.Add(NhdFType.LakePond);
            if (includeReservoirs) ftypes.Add(NhdFType.Reservoir);
            tasks.Add(QueryLayerAsync(WaterbodyLayerId, latitude, longitude, radiusMeters, BuildFTypeFilter(ftypes), ct));
        }

        var results = await Task.WhenAll(tasks);
        return results.SelectMany(r => r).ToList();
    }

    private async Task<IReadOnlyList<WaterFeature>> QueryLayerAsync(
        int layerId,
        double lat,
        double lon,
        double radiusMeters,
        string ftypeWhere,
        CancellationToken ct)
    {
        // ArcGIS REST query: point + distance buffer, returns intersecting features
        var url = $"{layerId}/query" +
                  $"?geometry={lon},{lat}" +
                  $"&geometryType=esriGeometryPoint" +
                  $"&inSR=4326" +
                  $"&spatialRel=esriSpatialRelIntersects" +
                  $"&distance={radiusMeters:F1}" +
                  $"&units=esriSRUnit_Meter" +
                  $"&where={Uri.EscapeDataString(ftypeWhere)}" +
                  $"&outFields=GNIS_Name,FType,FCode" +
                  $"&returnGeometry=false" +
                  $"&resultRecordCount=20" +
                  $"&f=json";

        try
        {
            var response = await http.GetFromJsonAsync<ArcGisQueryResponse>(url, JsonOptions, ct);
            if (response?.Features is null) return [];

            return response.Features
                .Select(f => new WaterFeature
                {
                    Name = f.Attributes?.GnisName,
                    FType = f.Attributes?.FType ?? 0,
                    FCode = f.Attributes?.FCode ?? 0,
                    Category = WaterFeature.CategoryFromFType(f.Attributes?.FType ?? 0)
                })
                .ToList();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Log and return empty — a single property's USGS failure shouldn't abort the whole search
            logger.LogWarning(ex,
                "USGS NHD query failed for layer {Layer} at ({Lat},{Lon}).", layerId, lat, lon);
            return [];
        }
    }

    private static string BuildFTypeFilter(IEnumerable<int> fTypes)
    {
        var list = fTypes.ToList();
        if (list.Count == 0) return "1=1";
        return "FType IN (" + string.Join(",", list) + ")";
    }

    // --- ArcGIS REST response models (internal, not exposed outside service) ---

    private sealed class ArcGisQueryResponse
    {
        [JsonPropertyName("features")]
        public List<ArcGisFeature>? Features { get; set; }

        [JsonPropertyName("error")]
        public ArcGisError? Error { get; set; }
    }

    private sealed class ArcGisFeature
    {
        [JsonPropertyName("attributes")]
        public ArcGisAttributes? Attributes { get; set; }
    }

    private sealed class ArcGisAttributes
    {
        [JsonPropertyName("GNIS_Name")]
        public string? GnisName { get; set; }

        [JsonPropertyName("FType")]
        public int FType { get; set; }

        [JsonPropertyName("FCode")]
        public int FCode { get; set; }
    }

    private sealed class ArcGisError
    {
        [JsonPropertyName("code")]
        public int Code { get; set; }

        [JsonPropertyName("message")]
        public string? Message { get; set; }
    }
}
