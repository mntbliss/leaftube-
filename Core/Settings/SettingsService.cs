using System.Text.Json;

namespace leaftube.Core.Settings;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };

    public AppSettings Settings { get; private set; } = new();
    public string SettingsFilePath { get; private set; } = "";

    public AppSettings Load()
    {
        SettingsFilePath = ResolveSettingsPath();
        var defaultsPath = ResolveDefaultsPath();
        var defaults = ReadSettingsFile(defaultsPath) ?? new AppSettings();

        if (!File.Exists(SettingsFilePath))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsFilePath)!);
            Settings = defaults;
            Save();
            return Settings;
        }

        Settings = ReadSettingsFile(SettingsFilePath) ?? defaults;
        ReplaceOldDefaults(Settings.DiscordRichPresence);
        return Settings;
    }

    // The settings file also keeps what the user never changed, so a new default would not reach it by itself.
    private static void ReplaceOldDefaults(DiscordRichPresenceSettings discord)
    {
        var defaults = new DiscordRichPresenceSettings();
        if (discord.WatchButtonText == "watch 🍃") discord.WatchButtonText = defaults.WatchButtonText;
        if (discord.ListenButtonText == "listen 🍃") discord.ListenButtonText = defaults.ListenButtonText;
        if (discord.CustomButtonUrl == "https://github.com/mntbliss/leaftube-/releases/latest") discord.CustomButtonUrl = defaults.CustomButtonUrl;
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsFilePath)!);
        var json = JsonSerializer.Serialize(Settings, JsonOptions);
        File.WriteAllText(SettingsFilePath, json);
    }

    private static AppSettings? ReadSettingsFile(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    private static string ResolveDefaultsPath()
    {
        var outputDefaults = Path.Combine(AppContext.BaseDirectory, "configs", "settings-defaults.json");
        if (File.Exists(outputDefaults)) return outputDefaults;

        return FindRepoConfigFile("settings-defaults.json") ?? outputDefaults;
    }

    private static string ResolveSettingsPath()
    {
        var repoSettings = FindRepoConfigFile("settings.json");
        if (repoSettings is not null) return repoSettings;

        var appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "leaftube");
        return Path.Combine(appData, "settings.json");
    }

    private static string? FindRepoConfigFile(string fileName)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        string? fallback = null;
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "configs", fileName);
            if (File.Exists(candidate))
            {
                if (File.Exists(Path.Combine(directory.FullName, "leaftube.csproj")))
                    return candidate;
                fallback ??= candidate;
            }
            directory = directory.Parent;
        }
        return fallback;
    }
}
