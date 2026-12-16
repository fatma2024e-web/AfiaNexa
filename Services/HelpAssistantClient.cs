using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace MediLink.Services;

public sealed class HelpAssistantOptions
{
    public string ServiceBaseUrl { get; set; } = "http://127.0.0.1:8001";
    public int TimeoutSeconds { get; set; } = 120;
    public string ApiKey { get; set; } = string.Empty;
}

public sealed record HelpChatTurn(string Role, string Content);

public sealed record HelpAssistantResult(
    bool Succeeded,
    string? Answer,
    bool Grounded,
    IReadOnlyList<string> Sources,
    string? ErrorCode,
    string? UserFriendlyError)
{
    public static HelpAssistantResult Ok(string answer, bool grounded, IReadOnlyList<string> sources) =>
        new(true, answer, grounded, sources, null, null);

    public static HelpAssistantResult Fail(string errorCode, string userFriendlyError) =>
        new(false, null, false, [], errorCode, userFriendlyError);
}

public sealed record HelpPlanResult(
    bool Succeeded,
    string Mode,
    string? Tool,
    IReadOnlyDictionary<string, string?> Args,
    string? ClarifyMessage,
    string? ErrorCode,
    string? UserFriendlyError);

public sealed record HelpFormatResult(
    bool Succeeded,
    string? Answer,
    string? ErrorCode,
    string? UserFriendlyError);

public sealed class HelpAssistantClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly HelpAssistantOptions _options;
    private readonly ILogger<HelpAssistantClient> _logger;

    public HelpAssistantClient(
        HttpClient http,
        IOptions<HelpAssistantOptions> options,
        ILogger<HelpAssistantClient> logger)
    {
        _http = http;
        _options = options.Value;
        _logger = logger;

        var baseUrl = string.IsNullOrWhiteSpace(_options.ServiceBaseUrl)
            ? "http://127.0.0.1:8001"
            : _options.ServiceBaseUrl.TrimEnd('/');

        _http.BaseAddress = new Uri(baseUrl + "/");
        var timeoutSeconds = Math.Clamp(_options.TimeoutSeconds, 5, 180);
        _http.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
    }

    public async Task<HelpPlanResult> PlanAsync(
        string question,
        bool isArabic,
        CancellationToken cancellationToken = default)
    {
        var (ok, body, errCode, errMsg) = await PostJsonAsync("plan", new { question = question.Trim() }, isArabic, cancellationToken);
        if (!ok || body is null)
        {
            return new HelpPlanResult(false, "error", null, new Dictionary<string, string?>(), null, errCode, errMsg);
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<PlanPayload>(body, JsonOptions);
            if (parsed is null || string.IsNullOrWhiteSpace(parsed.Mode))
            {
                return new HelpPlanResult(false, "error", null, new Dictionary<string, string?>(), null, "invalid_response",
                    isArabic ? "استجابة غير صالحة من المساعد الذكي." : "Invalid response from AI planner.");
            }

            return new HelpPlanResult(
                true,
                parsed.Mode,
                parsed.Tool,
                parsed.Args ?? new Dictionary<string, string?>(),
                parsed.Message,
                null,
                null);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Failed to parse /plan JSON.");
            return new HelpPlanResult(false, "error", null, new Dictionary<string, string?>(), null, "invalid_response",
                isArabic ? "تعذر قراءة تصنيف الطلب." : "Could not parse AI routing response.");
        }
    }

    public async Task<HelpFormatResult> FormatOperationalAsync(
        string question,
        OperationalToolResult toolResult,
        bool isArabic,
        CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            question = question.Trim(),
            tool = toolResult.ToolName,
            data = toolResult.StructuredData,
            retrievedAtUtc = toolResult.RetrievedAtUtc.ToString("yyyy-MM-dd HH:mm") + " UTC",
            language = isArabic ? "ar" : "en",
            fallbackSummary = toolResult.SummaryText
        };

        var (ok, body, errCode, errMsg) = await PostJsonAsync("format", payload, isArabic, cancellationToken);
        if (!ok || body is null)
        {
            return new HelpFormatResult(false, null, errCode, errMsg);
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<FormatPayload>(body, JsonOptions);
            if (parsed is null || string.IsNullOrWhiteSpace(parsed.Answer))
            {
                return new HelpFormatResult(true, toolResult.SummaryText, null, null);
            }

            return new HelpFormatResult(true, parsed.Answer.Trim(), null, null);
        }
        catch (JsonException)
        {
            return new HelpFormatResult(true, toolResult.SummaryText, null, null);
        }
    }

    public async Task<HelpAssistantResult> AskAsync(
        string question,
        IReadOnlyList<HelpChatTurn>? history,
        bool isArabic,
        CancellationToken cancellationToken = default)
    {
        var cleanQuestion = (question ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(cleanQuestion))
        {
            return HelpAssistantResult.Fail(
                "invalid_question",
                isArabic ? "يرجى إدخال سؤال قبل الإرسال." : "Please enter a question before sending.");
        }

        var safeHistory = (history ?? [])
            .Where(t => (t.Role == "user" || t.Role == "assistant") && !string.IsNullOrWhiteSpace(t.Content))
            .TakeLast(4)
            .Select(t => new { role = t.Role, content = t.Content.Trim() })
            .ToList();

        var (ok, body, errCode, errMsg) = await PostJsonAsync("ask", new { question = cleanQuestion, history = safeHistory }, isArabic, cancellationToken);
        if (!ok || body is null)
        {
            return HelpAssistantResult.Fail(errCode ?? "service_unavailable", errMsg ?? "AI service unavailable.");
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<RagSuccessPayload>(body, JsonOptions);
            if (parsed is null || string.IsNullOrWhiteSpace(parsed.Answer))
            {
                return HelpAssistantResult.Fail(
                    "invalid_response",
                    isArabic ? "استجابة غير صالحة من خدمة المساعد الذكي." : "Received an invalid response from the AI Help Assistant service.");
            }

            return HelpAssistantResult.Ok(parsed.Answer.Trim(), parsed.Grounded, parsed.Sources ?? []);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Failed to parse JSON response from /ask.");
            return HelpAssistantResult.Fail(
                "invalid_response",
                isArabic ? "حدث خطأ أثناء قراءة استجابة المساعد الذكي." : "An error occurred while reading the AI Help Assistant response.");
        }
    }

    private async Task<(bool Ok, string? Body, string? ErrorCode, string? UserError)> PostJsonAsync(
        string relativePath,
        object bodyObject,
        bool isArabic,
        CancellationToken cancellationToken)
    {
        var payloadJson = JsonSerializer.Serialize(bodyObject);
        using var request = new HttpRequestMessage(HttpMethod.Post, relativePath)
        {
            Content = new StringContent(payloadJson, Encoding.UTF8, "application/json")
        };

        if (!string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            request.Headers.Add("X-MediLink-Service-Key", _options.ApiKey.Trim());
        }

        try
        {
            using var response = await _http.SendAsync(request, cancellationToken);
            var rawBody = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.StatusCode == HttpStatusCode.ServiceUnavailable)
            {
                var errCode = TryReadErrorCode(rawBody) ?? "ollama_unavailable";
                _logger.LogWarning("AI service {Path} returned 503 ({ErrorCode}).", relativePath, errCode);
                return (false, null, errCode, isArabic
                    ? "محرك الذكاء الاصطناعي المحلي (Ollama) غير متاح حالياً. تأكد من تشغيل Ollama ثم أعد المحاولة."
                    : "The local AI engine (Ollama) is currently unavailable. Please ensure Ollama is running and try again.");
            }

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                _logger.LogError("AI service rejected the configured service key (401).");
                return (false, null, "service_auth_failed", isArabic
                    ? "تعذر التحقق من الاتصال بخدمة المساعد الذكي."
                    : "Unable to authenticate with the AI Help Assistant service.");
            }

            if (!response.IsSuccessStatusCode)
            {
                var errCode = TryReadErrorCode(rawBody) ?? $"http_{(int)response.StatusCode}";
                _logger.LogWarning("AI service {Path} returned HTTP {StatusCode} ({ErrorCode}).",
                    relativePath, (int)response.StatusCode, errCode);
                return (false, null, errCode, isArabic
                    ? "تعذر إتمام الطلب عبر خدمة المساعد الذكي. يرجى المحاولة مرة أخرى."
                    : "The AI Help Assistant could not process your request right now. Please try again.");
            }

            return (true, rawBody, null, null);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("AI service request {Path} timed out after {Timeout}s.", relativePath, _http.Timeout.TotalSeconds);
            return (false, null, "timeout", isArabic
                ? "استغرق المساعد الذكي وقتاً أطول من المتوقع للرد. يرجى المحاولة مرة أخرى."
                : "The AI Help Assistant took too long to respond. Please try again.");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Could not connect to Python AI service at {BaseAddress}.", _http.BaseAddress);
            return (false, null, "service_unavailable", isArabic
                ? "خدمة المساعد الذكي غير متصلة حالياً. تأكد من تشغيل خادم المساعد المحلي ثم أعد المحاولة."
                : "The AI Help Assistant service is currently unavailable. Make sure the local AI service is running and try again.");
        }
    }

    private static string? TryReadErrorCode(string rawBody)
    {
        if (string.IsNullOrWhiteSpace(rawBody)) return null;
        try
        {
            using var doc = JsonDocument.Parse(rawBody);
            if (doc.RootElement.TryGetProperty("error", out var prop))
            {
                return prop.GetString();
            }
        }
        catch (JsonException)
        {
        }
        return null;
    }

    private sealed record PlanPayload(string? Mode, string? Tool, Dictionary<string, string?>? Args, string? Message);
    private sealed record FormatPayload(string? Answer);
    private sealed record RagSuccessPayload(string? Answer, bool Grounded, List<string>? Sources);
}
