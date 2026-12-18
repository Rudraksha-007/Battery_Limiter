namespace Battery_Limiter.Services;

using System;
using System.IO;
using System.Text.Json;

public static ConfigurationService{ 
    string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    string configDir = Path.Combine(localAppData, "BatteryLimiter");
    string configPath = Path.Combine(configDir, "config.json");

    int fetchLimit(char t){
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
        } else if (t == 'l')
        {
            if (doc.RootElement.TryGetProperty("LowerLimit", out JsonElement value))
            {
                int lowerLimit = value.GetInt32();
                return lowerLimit;
            }
        }
        else
        {
            // fucking wrong input.
            return -2;
        }
    }
    void setLimit(char t, int limit){

    }
}