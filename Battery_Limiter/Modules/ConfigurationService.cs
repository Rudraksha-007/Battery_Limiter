namespace Battery_Limiter.Services;

using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

public static class ConfigurationService{ 
    static string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static string configDir = Path.Combine(localAppData, "BatteryLimiter");
    static string configPath = Path.Combine(configDir, "config.json");


    public static void init()
    {
        if (!Directory.Exists(configDir))
        {
            Directory.CreateDirectory(configDir);
        }
        if (!File.Exists(configPath))
        {
            JsonObject config = new JsonObject
            {
                ["UpperLimit"] = 80,
                ["LowerLimit"] = 20
            };
            File.WriteAllText(configPath, config.ToJsonString());
        }
    }
    public static int fetchLimit(char t){
        if (!File.Exists(configPath))
        {
            return -1;
        }
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(configPath));
        if (t == 'u')
        {
            if (doc.RootElement.TryGetProperty("UpperLimit", out JsonElement value))
            {
                int upperLimit = value.GetInt32();
                return upperLimit;
            }
            else
            {
                return -1;
            }
        } else if (t == 'l')
        {
            if (doc.RootElement.TryGetProperty("LowerLimit", out JsonElement value))
            {
                int lowerLimit = value.GetInt32();
                return lowerLimit;
            }
            else
            {
                return -1;
            }
        }
        else
        {
            // fucking wrong input.
            return -2;
        }
    }
    public static int setLimit(char t, int limit){
        if (!File.Exists(configPath))
        {
            // fucking config file doesn't exist, create it.
            return -1;
        }
        JsonObject config = (JsonObject)JsonNode.Parse(File.ReadAllText(configPath))!;
        if(t=='u')
        {
            config["UpperLimit"] = limit;
        }
        else if(t=='l')
        {
            config["LowerLimit"] = limit;
        }
        else
        {
            // fucking wrong input.
            return -2;
        }
        File.WriteAllText(configPath, config.ToJsonString());
        return 0;
    }

    public static (int UpperLimit, int LowerLimit) load()
    {
        init();
        int upperLimit = fetchLimit('u');
        int lowerLimit = fetchLimit('l');
        return (upperLimit, lowerLimit);

    }
}
