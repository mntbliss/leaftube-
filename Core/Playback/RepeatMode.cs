using System.Text.Json.Serialization;

namespace leaftube.Core.Playback;

[JsonConverter(typeof(JsonStringEnumConverter<RepeatMode>))]
public enum RepeatMode
{
    Off,
    All,
    One,
}

public static class RepeatModeExtensions
{
    public static RepeatMode Next(this RepeatMode mode) => mode switch
    {
        RepeatMode.Off => RepeatMode.All,
        RepeatMode.All => RepeatMode.One,
        _ => RepeatMode.Off,
    };

    public static string IconName(this RepeatMode mode) => mode switch
    {
        RepeatMode.All => "repeat-all",
        RepeatMode.One => "repeat-one",
        _ => "no-repeat",
    };
}
