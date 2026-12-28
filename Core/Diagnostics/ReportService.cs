using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace leaftube.Core.Diagnostics;

// Sends an error report to the developer's Telegram chat. The bot is set in configs/telegram.json:
// { "botToken": "123:abc", "chatId": "456" }
// That file is not in git. It is copied next to the app, so everyone who has the app can read the token.
internal sealed class ReportService
{
    private const string TelegramUrl = "https://api.telegram.org/bot";

    private readonly HttpClient http;
    private readonly TelegramBot? bot;

    public ReportService() : this(new HttpClient { Timeout = TimeSpan.FromSeconds(20) }, Path.Combine(AppContext.BaseDirectory, "configs", "telegram.json"))
    {
    }

    internal ReportService(HttpClient http, string botFile)
    {
        this.http = http;
        bot = ReadBot(botFile);
    }

    public bool CanSend => bot is not null;

    // As a file, because a Telegram message has room for only 4096 characters.
    public async Task<bool> SendAsync(string report)
    {
        if (bot is null) return false;
        try
        {
            var file = new ByteArrayContent(Encoding.UTF8.GetBytes(report));
            file.Headers.ContentType = new MediaTypeHeaderValue("text/plain") { CharSet = "utf-8" };
            using var form = new MultipartFormDataContent
            {
                { new StringContent(bot.ChatId), "chat_id" },
                { new StringContent("leaftube error report"), "caption" },
                { file, "document", "report.txt" },
            };
            using var response = await http.PostAsync(TelegramUrl + bot.BotToken + "/sendDocument", form);
            if (response.IsSuccessStatusCode) return true;
            ErrorLog.Write($"report refused with {(int)response.StatusCode}", null);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            ErrorLog.Write("report", exception);
        }
        return false;
    }

    private static TelegramBot? ReadBot(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            // The chat id can be written with or without quotes.
            var read = JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
            var token = read?["botToken"]?.ToString() ?? "";
            var chatId = read?["chatId"]?.ToString() ?? "";
            return token.Length == 0 || chatId.Length == 0 ? null : new TelegramBot(token, chatId);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            ErrorLog.Write("telegram.json", exception);
            return null;
        }
    }

    private sealed record TelegramBot(string BotToken, string ChatId);
}
