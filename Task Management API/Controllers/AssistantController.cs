using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System.Text.Json;
using Task_Management_API.Dtos.Assistant;
using Task_Management_API.Dtos.Tasks;
using Task_Management_API.Dtos.RecurringTasks;
using Task_Management_API.Enums;
using Task_Management_API.Mcp;
using Task_Management_API.Services.Interfaces;

namespace Task_Management_API.Controllers;

[Route("[controller]")]
[ApiController]
[Authorize]
public sealed class AssistantController : ControllerBase
{
    private readonly IAssistantService _assistantService;
    private readonly TaskTools _taskTools;
    private readonly IAssistantContextStore _contextStore;

    public AssistantController(
        IAssistantService assistantService,
        TaskTools taskTools,
        IAssistantContextStore contextStore)
    {
        _assistantService = assistantService;
        _taskTools = taskTools;
        _contextStore = contextStore;
    }

    [HttpPost]
    public async Task<ActionResult<AssistantResponseDto>> Ask(
        [FromBody] AssistantRequestDto request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Message)) return BadRequest(Failure("اكتب رسالة للمساعد."));
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdValue, out var userId)) return Unauthorized();
        var conversationId = string.IsNullOrWhiteSpace(request.ConversationId)
            ? Guid.NewGuid().ToString("N") : request.ConversationId.Trim();
        _contextStore.Add(userId, conversationId, "user", request.Message.Trim());
        AssistantCommandDto command;
        try
        {
            command = await _assistantService.InterpretAsync(
                userId, conversationId, request.Message.Trim(),
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new AssistantResponseDto
                {
                    Success = false,
                    Intent = "configuration_error",
                    Reply = exception.Message
                });
        }

        switch (command.Intent.Trim().ToLowerInvariant())
        {
            case "list_tasks":
            {
                var data = await _taskTools.GetMyTasks();
                return Ok(Finish(new AssistantResponseDto
                {
                    Success = true,
                    Intent = "list_tasks",
                    Reply = command.Reply,
                    Data = data
                }));
            }

            case "search_tasks":
            {
                if (string.IsNullOrWhiteSpace(command.Query)) return BadRequest(Failure("اكتب كلمة البحث."));
                var data = await _taskTools.SearchMyTasks(command.Query);
                return Ok(Finish(new AssistantResponseDto { Success = true, Intent = "search_tasks", Reply = command.Reply, Data = data }));
            }

            case "get_summary":
            {
                var data = await _taskTools.GetTaskSummary();
                return Ok(Finish(new AssistantResponseDto { Success = true, Intent = "get_summary", Reply = command.Reply, Data = data }));
            }

            case "get_overdue_tasks":
            {
                var data = await _taskTools.GetOverdueTasks();
                return Ok(Finish(new AssistantResponseDto { Success = true, Intent = "get_overdue_tasks", Reply = command.Reply, Data = data }));
            }

            case "create_task":
            {
                if (string.IsNullOrWhiteSpace(command.Title))
                    return BadRequest(Failure("اكتب عنوان المهمة بوضوح."));

                var data = await _taskTools.CreateTask(new CreateTaskDto
                {
                    Title = command.Title.Trim(),
                    Priority = ParsePriority(command.Priority),
                    DueDate = ParseDueDate(command.DueDate)
                });

                return Ok(Finish(new AssistantResponseDto
                {
                    Success = true,
                    Intent = "create_task",
                    Reply = string.IsNullOrWhiteSpace(command.Reply)
                        ? $"تم إنشاء المهمة: {command.Title}."
                        : command.Reply,
                    Data = data
                }));
            }

            case "create_recurring_task":
            {
                if (string.IsNullOrWhiteSpace(command.Title))
                    return BadRequest(Failure("اكتب اسم الخطة المتكررة بوضوح."));

                var data = await _taskTools.CreateRecurringTask(new CreateRecurringTaskDto
                {
                    Title = command.Title.Trim(),
                    Frequency = ParseRecurringFrequency(command.Frequency),
                    DaysOfWeekMask = command.DaysOfWeekMask ?? 0,
                    DaysOfWeek = command.DaysOfWeek,
                    TimeOfDay = ParseTimeOfDay(command.TimeOfDay),
                    IsActive = command.IsActive ?? true
                });

                return Ok(Finish(new AssistantResponseDto
                {
                    Success = true,
                    Intent = "create_recurring_task",
                    Reply = string.IsNullOrWhiteSpace(command.Reply) ? $"تمت إضافة الخطة المتكررة: {command.Title}." : command.Reply,
                    Data = data
                }));
            }

            case "get_recurring_tasks":
            {
                var data = await _taskTools.GetRecurringTasks();
                return Ok(Finish(new AssistantResponseDto { Success = true, Intent = "get_recurring_tasks", Reply = command.Reply, Data = data }));
            }

            case "delete_task":
            {
                if (command.TaskId is null)
                    return BadRequest(Failure("اذكر رقم المهمة التي تريد حذفها."));

                var data = await _taskTools.DeleteTask(command.TaskId.Value);
                return Ok(Finish(new AssistantResponseDto
                {
                    Success = true,
                    Intent = "delete_task",
                    Reply = string.IsNullOrWhiteSpace(command.Reply)
                        ? $"تم حذف المهمة رقم {command.TaskId}."
                        : command.Reply,
                    Data = data
                }));
            }

            case "complete_task":
            {
                if (command.TaskId is null) return BadRequest(Failure("اذكر رقم المهمة التي تريد إكمالها."));
                var data = await _taskTools.CompleteTask(command.TaskId.Value);
                return Ok(Finish(new AssistantResponseDto { Success = true, Intent = "complete_task", Reply = command.Reply, Data = data }));
            }

            case "update_due_date":
            {
                if (command.TaskId is null || string.IsNullOrWhiteSpace(command.DueDate))
                    return BadRequest(Failure("اذكر رقم المهمة والموعد الجديد بوضوح."));
                if (!DateTimeOffset.TryParse(command.DueDate, out var dueDate))
                    return BadRequest(Failure("لم أفهم الموعد. جرّب كتابة التاريخ والساعة بوضوح."));
                var data = await _taskTools.UpdateTaskDueDate(command.TaskId.Value, dueDate);
                return Ok(Finish(new AssistantResponseDto { Success = true, Intent = "update_due_date", Reply = string.IsNullOrWhiteSpace(command.Reply) ? "تم تعديل موعد المهمة." : command.Reply, Data = data }));
            }

            case "alert_critical_tasks":
            {
                var data = await _taskTools.AlertCriticalTasks(cancellationToken);
                return Ok(Finish(new AssistantResponseDto
                {
                    Success = true,
                    Intent = "alert_critical_tasks",
                    Reply = string.IsNullOrWhiteSpace(command.Reply) ? "تم فحص المهام الحرجة وإنشاء التنبيهات الجديدة." : command.Reply,
                    Data = data
                }));
            }

            default:
                return Ok(Finish(new AssistantResponseDto
                {
                    Success = true,
                    Intent = "help",
                    Reply = string.IsNullOrWhiteSpace(command.Reply)
                        ? "أستطيع عرض المهام والبحث فيها، إنشاء مهمة، تعديل موعدها، إكمالها أو حذفها، وعرض الملخص والمهام المتأخرة."
                        : command.Reply
                }));
        }

        AssistantResponseDto Finish(AssistantResponseDto response)
        {
            _contextStore.Add(userId, conversationId, "model", response.Reply + "\nDATA:" + JsonSerializer.Serialize(response.Data));
            response.ConversationId = conversationId;
            return response;
        }
    }

    private static AssistantResponseDto Failure(string message) => new()
    {
        Success = false,
        Intent = "validation_error",
        Reply = message
    };

    private static TaskPriority ParsePriority(string? value) =>
        Enum.TryParse<TaskPriority>(value, true, out var priority)
            ? priority
            : TaskPriority.Medium;

    private static DateTimeOffset? ParseDueDate(string? value) =>
        DateTimeOffset.TryParse(value, out var date) ? date : null;

    private static RecurringTaskFrequency ParseRecurringFrequency(string? value) =>
        string.Equals(value, "Weekly", StringComparison.OrdinalIgnoreCase) || value?.Contains("أسبوع", StringComparison.OrdinalIgnoreCase) == true
            ? RecurringTaskFrequency.Weekly
            : RecurringTaskFrequency.Daily;

    private static TimeSpan? ParseTimeOfDay(string? value) =>
        TimeSpan.TryParse(value, out var time) ? time : null;
}
