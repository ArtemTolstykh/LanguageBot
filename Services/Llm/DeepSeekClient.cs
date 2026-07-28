using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LanguageBot0._0.Services.Llm;

public class DeepSeekClient : IDeepSeekClient
{
    private readonly HttpClient _httpClient;
    private readonly DeepSeekOptions _options;
    private readonly ILogger<DeepSeekClient> _logger;

    public DeepSeekClient(
        HttpClient httpClient,
        IOptions<DeepSeekOptions> options,
        ILogger<DeepSeekClient> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;

        if (!string.IsNullOrWhiteSpace(_options.BaseUrl))
        {
            _httpClient.BaseAddress = new Uri(_options.BaseUrl.TrimEnd('/') + "/");
        }

        if (!string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            _httpClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", _options.ApiKey);
        }
    }

    // 1. Одиночный запрос (перенаправляет в основной метод)
    public Task<string> GetCompletionAsync(string prompt, CancellationToken ct = default)
    {
        var messages = new[] { ChatMessage.User(prompt) };
        return GetCompletionAsync(messages, ct);
    }

    // 2. Основной метод: отправляет весь массив messages в DeepSeek API
    public async Task<string> GetCompletionAsync(IEnumerable<ChatMessage> messages, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            _logger.LogError("DeepSeek API Key не настроен в .env");
            throw new InvalidOperationException("DeepSeek API Key is missing.");
        }

        var requestBody = new
        {
            model = _options.Model,
            messages = messages.Select(m => new { role = m.Role, content = m.Content }),
            temperature = 0.7,
            stream = false
        };

        var jsonPayload = JsonSerializer.Serialize(requestBody);
        using var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

        try
        {
            var response = await _httpClient.PostAsync("chat/completions", content, ct);
            var responseJson = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Ошибка DeepSeek API ({StatusCode}): {Response}", response.StatusCode, responseJson);
                response.EnsureSuccessStatusCode();
            }

            using var doc = JsonDocument.Parse(responseJson);
            var result = doc.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString();

            return result ?? string.Empty;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Исключение при выполнении запроса к DeepSeek API");
            throw;
        }
    }
}