# Water-View Property Finder

A Blazor Server web application that helps buyers and investors discover properties located near water features — rivers, creeks, lakes, ponds, and reservoirs. Enter any US county and state, set a search radius, and the app cross-references live property data with the federal hydrographic database to surface only the properties that qualify.

---

## What It Does

1. **Fetches properties** from the Rentcast API for the specified county and state (up to 500 per search).
2. **Cross-references each property** against the USGS National Hydrography Dataset (NHD) to find water features within a configurable radius (0.1 – 5.0 miles).
3. **Returns only matching properties**, ranked by the number of nearby water features, along with the feature names and categories.

Results can be sorted by water feature count, last sale price, year built, or square footage, and filtered by address in real time.

---

## Tech Stack

| Layer | Technology |
|---|---|
| Framework | ASP.NET Core / Blazor Server (.NET 10) |
| UI | Blazor Interactive Server Components |
| Styling | Bootstrap 5 + Bootstrap Icons |
| HTTP | `IHttpClientFactory` / typed `HttpClient` |
| Concurrency | `SemaphoreSlim` + `Task.WhenAll` for parallel USGS queries |
| Configuration | `IConfiguration` / environment variables |
| Serialization | `System.Text.Json` |

No database — all data is fetched live from external APIs per search.

---

## External APIs

### Rentcast Property API
- **Purpose:** Property search by county and state — returns address, coordinates, property type, bedrooms/bathrooms, square footage, year built, and last sale price.
- **Endpoint:** `GET https://api.rentcast.io/v1/properties`
- **Auth:** API key via `X-Api-Key` request header.
- **Docs:** [developers.rentcast.io](https://developers.rentcast.io/reference/property-search)
- **Cost:** Paid API — a free tier is available with limited monthly requests.

### USGS National Hydrography Dataset (NHD) — The National Map
- **Purpose:** Authoritative federal dataset of US surface water features. Queried with a point + buffer geometry to find features intersecting a circle around each property coordinate.
- **Endpoint:** `https://hydro.nationalmap.gov/arcgis/rest/services/NHDPlus_HR/MapServer/`
  - Layer 3 — NHDFlowline (routed network: rivers, streams, creeks)
  - Layer 4 — NonNetworkNHDFlowline (smaller streams, ditches, canals)
  - Layer 9 — NHDWaterbody (lakes, ponds, reservoirs — polygons)
- **Auth:** None — fully public service.
- **Docs:** [The National Map ArcGIS REST Services](https://hydro.nationalmap.gov/arcgis/rest/services/NHDPlus_HR/MapServer)

---

## Project Structure

```
├── Components/
│   ├── Pages/Home.razor        # Main search UI (Interactive Server)
│   └── Layout/                 # App shell and nav
├── Models/
│   ├── Property.cs             # Rentcast property record
│   ├── WaterFeature.cs         # NHD feature with category/display helpers
│   ├── SearchParameters.cs     # Validated form model
│   └── PropertyWithWaterInfo.cs
├── Services/
│   ├── RentcastService.cs      # Rentcast API client
│   ├── UsgsNhdService.cs       # USGS NHD ArcGIS REST client
│   └── PropertySearchService.cs # Orchestrator — parallel USGS queries
├── Program.cs                  # DI setup, HttpClient config
└── appsettings.json            # Non-sensitive config (radius, concurrency)
```

---

## Setup & Running Locally

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- A [Rentcast API key](https://app.rentcast.io/app/api-keys) (free tier available)

### 1. Clone the repository

```bash
git clone https://github.com/shaddockshaddock/water-property-search.git
cd water-property-search
```

### 2. Set your Rentcast API key

The API key is never stored in source — it is read from an environment variable at runtime.

**PowerShell:**
```powershell
$env:RENTCAST_API_KEY = "your_api_key_here"
```

**Bash / macOS / Linux:**
```bash
export RENTCAST_API_KEY="your_api_key_here"
```

### 3. Run the app

```bash
dotnet run
```

Then open [https://localhost:5001](https://localhost:5001) in your browser.

---

## Configuration

`appsettings.json` exposes two optional settings:

```json
{
  "WaterProximity": {
    "MaxConcurrentUsgsRequests": 5,
    "DefaultRadiusMiles": 0.5
  }
}
```

| Setting | Default | Description |
|---|---|---|
| `MaxConcurrentUsgsRequests` | `5` | Max parallel USGS queries per search. Increase for speed, decrease to be polite to the public service. |
| `DefaultRadiusMiles` | `0.5` | Pre-filled radius in the UI. |

---

## How the Water Proximity Check Works

For each property that has GPS coordinates, the app sends an ArcGIS REST spatial query to USGS:

```
GET /NHDPlus_HR/MapServer/{layerId}/query
    ?geometry={lon},{lat}
    &geometryType=esriGeometryPoint
    &distance={radiusMeters}
    &units=esriSRUnit_Meter
    &spatialRel=esriSpatialRelIntersects
    &where=FType IN (460,420,390,436)
```

Any water feature whose geometry intersects the buffer circle qualifies. Flowlines (rivers/streams) and waterbodies (lakes/reservoirs) are queried on separate layers in parallel. USGS query failures for individual properties are logged and skipped — they do not abort the overall search.

---

## License

MIT
