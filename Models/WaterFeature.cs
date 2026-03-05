namespace WaterViewProperties.Models;

/// <summary>
/// NHD FType codes for water features we care about.
/// Reference: https://nhd.usgs.gov/userGuide/Robohelpfiles/NHD_User_Guide/Feature_Catalog/Hydrography_Dataset/Complete_FCode_List.htm
/// </summary>
public static class NhdFType
{
    public const int StreamRiver = 460;   // Rivers, streams, creeks
    public const int CanalDitch = 420;    // Canals, ditches
    public const int LakePond = 390;      // Lakes, ponds
    public const int Reservoir = 436;     // Reservoirs
    public const int Swamp = 466;         // Swamp/marsh
}

public enum WaterFeatureCategory
{
    StreamRiverCreek,
    LakePond,
    Reservoir,
    Other
}

/// <summary>
/// Represents a water feature returned from the USGS NHD ArcGIS REST service.
/// </summary>
public class WaterFeature
{
    public string? Name { get; set; }
    public int FType { get; set; }
    public int FCode { get; set; }
    public WaterFeatureCategory Category { get; init; }

    public string CategoryLabel => Category switch
    {
        WaterFeatureCategory.StreamRiverCreek => "Stream / River / Creek",
        WaterFeatureCategory.LakePond => "Lake / Pond",
        WaterFeatureCategory.Reservoir => "Reservoir",
        _ => "Water Feature"
    };

    public string DisplayName => string.IsNullOrWhiteSpace(Name)
        ? CategoryLabel
        : Name;

    public static WaterFeatureCategory CategoryFromFType(int fType) => fType switch
    {
        NhdFType.StreamRiver or NhdFType.CanalDitch => WaterFeatureCategory.StreamRiverCreek,
        NhdFType.LakePond => WaterFeatureCategory.LakePond,
        NhdFType.Reservoir => WaterFeatureCategory.Reservoir,
        _ => WaterFeatureCategory.Other
    };
}
