using Microsoft.Extensions.Configuration;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace BPDeliveryHUD;

public sealed class AppSettings
{
    public string DashboardUrl { get; init; } = "https://deliveryadmin.bushardspharmacy.com/";
    public string ApiBaseUrl { get; init; } = "https://delivery.bushardspharmacy.com";
    public string ApiKey { get; init; } = string.Empty;
    public string EmployeeId { get; init; } = "LJ";
    // Optional: set to auto-fill the dashboard login form on first load.
    public string DashboardUsername { get; init; } = string.Empty;
    public string DashboardPassword { get; init; } = string.Empty;
    public string[] PioneerProcessNames { get; init; } = ["PioneerRx"];

    // Window title fragments — any foreground window whose title contains one of these is treated as PioneerRx.
    public string[] PioneerTitleFragments { get; init; } = ["Bushard's Pharmacy"];
    public int? HudX { get; init; }
    public int? HudY { get; init; }
    public int HudMarginRight { get; init; } = 16;
    public int HudMarginBottom { get; init; } = 16;
    public int CompactWidth { get; init; } = 260;
    public int CompactHeight { get; init; } = 34;
    public int ExpandedHeight { get; init; } = 150;
    public int DataRefreshSeconds { get; init; } = 30;
    public int ForegroundPollMilliseconds { get; init; } = 250;

    public static AppSettings Load()
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
            .Build();

        return config.Get<AppSettings>() ?? new AppSettings();
    }

    public bool HasFixedPosition => HudX.HasValue && HudY.HasValue;

    public static void SaveHudPosition(int x, int y)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        JsonObject root;

        if (File.Exists(path))
        {
            root = JsonNode.Parse(File.ReadAllText(path))?.AsObject() ?? new JsonObject();
        }
        else
        {
            root = new JsonObject();
        }

        root["HudX"] = x;
        root["HudY"] = y;
        File.WriteAllText(path, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }
}
