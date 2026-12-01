using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Task_Management_API.Dtos.Assistant;
using Task_Management_API.Services.Interfaces;

namespace Task_Management_API.Services;

public sealed class GeminiAssistantService : IAssistantService
{
    private const string DefaultModel = "gemini-3.5-flash-lite";
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly IAssistantContextStore _contextStore;

    public GeminiAssistantService(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        IAssistantContextStore contextStore)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _contextStore = contextStore;
    }

    public async Task<AssistantCommandDto> InterpretAsync(
        int userId,
        string conversationId,
        string message,
        CancellationToken cancellationToken)
    {
        var apiKey = _configuration["Gemini:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException(
                "Gemini API key is not configured. Set Gemini__ApiKey as an environment variable.");
        }

        var model = _configuration["Gemini:Model"] ?? DefaultModel;
        var endpoint = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent?key={Uri.EscapeDataString(apiKey)}";
        var history = _contextStore.Get(userId, conversationId)
            .Select(turn => new { role = turn.Role, parts = new[] { new { text = turn.Text } } })
            .ToArray();

        var request = new
        {
            systemInstruction = new
            {
                parts = new[]
                {
                    new { text = $"You are a task-management assistant. Current UTC date/time is {DateTimeOffset.UtcNow:O}. Return ONLY valid JSON with exactly these fields: intent, reply, taskId, title, priority, status, query, dueDate, frequency, daysOfWeekMask, daysOfWeek, timeOfDay, isActive. intent must be one of list_tasks, search_tasks, get_summary, get_overdue_tasks, create_task, create_recurring_task, get_recurring_tasks, update_due_date, alert_critical_tasks, complete_task, delete_task, help. For create_recurring_task, use title, frequency Daily or Weekly, daysOfWeek as Arabic or English day names when the user names days, daysOfWeekMask as a fallback using Sunday 1, Monday 2, Tuesday 4, Wednesday 8, Thursday 16, Friday 32, Saturday 64, timeOfDay as HH:mm:ss or null, and isActive true unless the user asks to pause it. For requests such as fasting Monday and Thursday, use daysOfWeek [\"الاثنين\",\"الخميس\"] and frequency Weekly. taskId is a number or null; never invent it. title, query, dueDate, frequency, timeOfDay are strings or null; daysOfWeekMask is a number or null; daysOfWeek is an array of strings or null; isActive is boolean or null. Understand Arabic and English day names and map them exactly. Keep reply concise in the user's language." }
                }
            },
            contents = history,
            generationConfig = new
            {
                temperature = 0.1,
                responseMimeType = "application/json"
            }
        };

        var client = _httpClientFactory.CreateClient("Gemini");
        using var response = await client.PostAsJsonAsync(endpoint, request, cancellationToken);
        var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Gemini request failed ({(int)response.StatusCode}).");
        }

        using var document = JsonDocument.Parse(responseText);
        var modelText = document.RootElement
            .GetProperty("candidates")[0]
            .GetProperty("content")
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString();

        if (string.IsNullOrWhiteSpace(modelText))
            throw new InvalidOperationException("Gemini returned an empty response.");

        var command = JsonSerializer.Deserialize<AssistantCommandDto>(
            modelText,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        return command ?? new AssistantCommandDto
        {
            Intent = "help",
            Reply = "أستطيع عرض مهامك أو إنشاء مهمة أو حذف مهمة برقمها."
        };
    }
}
