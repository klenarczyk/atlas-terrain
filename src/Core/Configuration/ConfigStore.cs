using System.Text.Json;

namespace Atlas.Core.Configuration;

public static class ConfigStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        IncludeFields = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static AtlasConfig LoadOrDefault(string filePath)
    {
        if (!File.Exists(filePath))
        {
            var defaultConfig = new AtlasConfig();
            Save(filePath, defaultConfig);
            return defaultConfig;
        }

        var json = File.ReadAllText(filePath);
        return JsonSerializer.Deserialize<AtlasConfig>(json, JsonOptions) ?? new AtlasConfig();
    }

    public static void Save(string filePath, AtlasConfig config)
    {
        var dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        var json = JsonSerializer.Serialize(config, JsonOptions);
        File.WriteAllText(filePath, json);
    }
}