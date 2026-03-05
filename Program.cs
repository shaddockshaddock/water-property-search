using WaterViewProperties.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Register Rentcast HTTP client — API key is read lazily per-request in RentcastService
// so a missing key shows a UI error rather than crashing the app on startup.
builder.Services.AddHttpClient<RentcastService>(client =>
{
    client.BaseAddress = new Uri("https://api.rentcast.io/v1/");
    client.Timeout = TimeSpan.FromSeconds(30);
});

// Register USGS National Hydrography Dataset HTTP client (no auth required)
builder.Services.AddHttpClient<UsgsNhdService>(client =>
{
    client.BaseAddress = new Uri("https://hydro.nationalmap.gov/arcgis/rest/services/NHDPlus_HR/MapServer/");
    client.Timeout = TimeSpan.FromSeconds(20);
});

builder.Services.AddScoped<PropertySearchService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler(err => err.Run(async ctx =>
    {
        ctx.Response.StatusCode = 500;
        ctx.Response.ContentType = "text/plain";
        await ctx.Response.WriteAsync("An unexpected error occurred. Check server logs.");
    }));
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseStaticFiles();
app.UseAntiforgery();

app.MapRazorComponents<WaterViewProperties.Components.App>()
    .AddInteractiveServerRenderMode();

app.Run();
