
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;
using System.ComponentModel;
using System.Security.Claims;
using Task_Management_API.Data;
using Task_Management_API.Dtos.RecurringTasks;
using Task_Management_API.Dtos.Tasks;
using Task_Management_API.Enums;
using Task_Management_API.Exceptions;
using Task_Management_API.Models;
using Task_Management_API.Services;
using Task_Management_API.Services.Interfaces;

namespace Task_Management_API.Mcp;

[McpServerToolType]
[Authorize]
public sealed class TaskTools
{
    private readonly ITaskService _taskService;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly AppDbContext _db;
    private readonly IRecurringTaskService _recurringTaskService;
    private readonly IEntitlementService _entitlementService;

    public TaskTools(
    ITaskService taskService,
    IHttpContextAccessor httpContextAccessor,
    AppDbContext db,
    IRecurringTaskService recurringTaskService,
    IEntitlementService entitlementService)
    {
        _taskService = taskService;
        _httpContextAccessor = httpContextAccessor;
        _db = db;
        _recurringTaskService = recurringTaskService;
        _entitlementService = entitlementService;
    }

    private int GetCurrentUserId()
    {
        var user = _httpContextAccessor.HttpContext?.User;

        if (user?.Identity?.IsAuthenticated != true)
        {
            throw new UnauthorizedAccessException(
                "يجب تسجيل الدخول أولاً.");
        }

        var claim = user.FindFirst(ClaimTypes.NameIdentifier);

        if (claim is null ||
            !int.TryParse(claim.Value, out var userId))
        {
            throw new UnauthorizedAccessException(
                "تعذر تحديد هوية المستخدم.");
        }

        return userId;
    }


    // 1. Get all tasks belonging to the current user
    [McpServerTool]
    [Description("يعرض جميع مهام المستخدم الذي سجّل دخوله فقط.")]
    public async Task<object> GetMyTasks()
    {
        var userId = await GetMcpUserIdAsync();

        var tasks = (
            await _taskService.GetAllTasksAsync(
                userId,
                isAdmin: false)
        ).ToList();

        return new
        {
            Count = tasks.Count,
            Tasks = tasks
        };
    }

    // 2. Get a specific task belonging to the current user
    [McpServerTool]
    [Description("يجلب مهمة باستخدام رقمها، بشرط أن تكون من مهام المستخدم الحالي.")]
    public async Task<object> GetTaskById(
        [Description("رقم المهمة المطلوب جلبها.")]
        int id)
    {
        var userId = await GetMcpUserIdAsync();

        var task = await _taskService.GetTaskByIdAsync(
            id,
            userId,
            isAdmin: false);

        return task is null
            ? throw new KeyNotFoundException(
                $"لم يتم العثور على المهمة رقم {id} أو ليس لديك صلاحية الوصول إليها.")
            : task;
    }

    // 3. Create a task for the current user
    [McpServerTool]
    [Description("ينشئ مهمة جديدة للمستخدم الحالي.")]
    public async Task<object> CreateTask(
        [Description("بيانات المهمة الجديدة.")]
        CreateTaskDto input)
    {
        var userId = await GetMcpUserIdAsync();

        var createdTask = await _taskService.CreateTaskAsync(
            input,
            userId);

        return new
        {
            Success = true,
            Message = "تم إنشاء المهمة بنجاح.",
            Task = createdTask
        };
    }

    // 4. Update a task belonging to the current user
    [McpServerTool]
    [Description("يعدّل بيانات مهمة يملكها المستخدم الحالي.")]
    public async Task<object> UpdateTask(
        [Description("رقم المهمة المطلوب تعديلها.")]
        int id,
        [Description("البيانات الجديدة للمهمة.")]
        UpdateTaskDto input)
    {
        var userId = await GetMcpUserIdAsync();

        var updatedTask = await _taskService.UpdateTaskAsync(
            id,
            input,
            userId,
            isAdmin: false);

        return updatedTask is null
            ? throw new KeyNotFoundException(
                $"لم يتم العثور على المهمة رقم {id} أو ليس لديك صلاحية تعديلها.")
            : new
            {
                Success = true,
                Message = "تم تعديل المهمة بنجاح.",
                Task = updatedTask
            };
    }

    // 5. Delete a task belonging to the current user
    [McpServerTool]
    [Description("يحذف مهمة يملكها المستخدم الحالي.")]
    public async Task<object> DeleteTask(
        [Description("رقم المهمة المطلوب حذفها.")]
        int id)
    {
        var userId = await GetMcpUserIdAsync();

        var deleted = await _taskService.DeleteTaskAsync(
            id,
            userId,
            isAdmin: false);

        if (!deleted)
        {
            throw new KeyNotFoundException(
                $"لم يتم العثور على المهمة رقم {id} أو ليس لديك صلاحية حذفها.");
        }

        return new
        {
            Success = true,
            Message = "تم حذف المهمة بنجاح.",
            TaskId = id
        };
    }

    [McpServerTool]
    [Description("يبحث في مهام المستخدم الحالي بالعنوان أو الوصف.")]
    public async Task<object> SearchMyTasks(
        [Description("كلمة البحث في عنوان المهمة أو وصفها.")] string query)
    {
        var userId = await GetMcpUserIdAsync();
        var normalized = query?.Trim() ?? string.Empty;
        if (normalized.Length == 0)
            return new { Count = 0, Tasks = Array.Empty<TaskResponseDto>() };

        var tasks = (await _taskService.GetAllTasksAsync(userId, false))
            .Where(task => task.Title.Contains(normalized, StringComparison.OrdinalIgnoreCase)
                || (task.Description?.Contains(normalized, StringComparison.OrdinalIgnoreCase) ?? false))
            .ToList();

        return new { Count = tasks.Count, Query = normalized, Tasks = tasks };
    }

    [McpServerTool]
    [Description("يعطي ملخصاً سريعاً لمهام المستخدم: الإجمالي والحالات والأولوية والمهام المتأخرة.")]
    public async Task<object> GetTaskSummary()
    {
        var userId = await GetMcpUserIdAsync();
        var tasks = (await _taskService.GetAllTasksAsync(userId, false)).ToList();
        var now = DateTimeOffset.UtcNow;
        return new
        {
            Total = tasks.Count,
            Todo = tasks.Count(t => t.Status == TaskStatuse.Todo),
            InProgress = tasks.Count(t => t.Status == TaskStatuse.InProgress),
            Completed = tasks.Count(t => t.Status == TaskStatuse.Completed),
            Cancelled = tasks.Count(t => t.Status == TaskStatuse.Cancelled),
            HighPriority = tasks.Count(t => t.Priority is TaskPriority.High or TaskPriority.Critical),
            Overdue = tasks.Count(t => t.Status != TaskStatuse.Completed && t.DueDate < now),
            Tasks = tasks
        };
    }

    [McpServerTool]
    [Description("يعرض المهام غير المكتملة التي تجاوزت موعدها.")]
    public async Task<object> GetOverdueTasks()
    {
        var userId = await GetMcpUserIdAsync();
        var now = DateTimeOffset.UtcNow;
        var tasks = (await _taskService.GetAllTasksAsync(userId, false))
            .Where(task => task.Status != TaskStatuse.Completed && task.DueDate.HasValue && task.DueDate.Value < now)
            .OrderBy(task => task.DueDate)
            .ToList();
        return new { Count = tasks.Count, Tasks = tasks };
    }

    [McpServerTool]
    [Description("يضع مهمة المستخدم الحالي كمكتملة باستخدام رقمها.")]
    public async Task<object> CompleteTask(
        [Description("رقم المهمة.")] int id)
    {
        var userId = await GetMcpUserIdAsync();
        var task = await _taskService.GetTaskByIdAsync(id, userId, false)
            ?? throw new KeyNotFoundException($"لم يتم العثور على المهمة رقم {id}.");
        var updated = await _taskService.UpdateTaskAsync(id, new UpdateTaskDto
        {
            Title = task.Title,
            Description = task.Description,
            Status = TaskStatuse.Completed,
            Priority = task.Priority,
            DueDate = task.DueDate
        }, userId, false);
        return new { Success = updated is not null, Message = "تم إكمال المهمة.", Task = updated };
    }

    [McpServerTool]
    [Description("يعدّل موعد استحقاق مهمة يملكها المستخدم الحالي فقط.")]
    public async Task<object> UpdateTaskDueDate(
        [Description("رقم المهمة.")] int id,
        [Description("الموعد الجديد بصيغة ISO-8601.")] DateTimeOffset dueDate)
    {
        var userId = await GetMcpUserIdAsync();
        var task = await _taskService.GetTaskByIdAsync(id, userId, false)
            ?? throw new KeyNotFoundException($"لم يتم العثور على المهمة رقم {id}.");
        var updated = await _taskService.UpdateTaskAsync(id, new UpdateTaskDto
        {
            Title = task.Title,
            Description = task.Description,
            Status = task.Status,
            Priority = task.Priority,
            DueDate = dueDate
        }, userId, false);
        return new { Success = updated is not null, Message = "تم تعديل موعد المهمة.", Task = updated };
    }

    [McpServerTool]
    [Description("ينشئ تنبيهات إضافية لمهام المستخدم ذات الأولوية الحرجة، مع منع تكرار التنبيه لنفس المهمة.")]
    public async Task<object> AlertCriticalTasks(CancellationToken cancellationToken)
    {
        var userId = await GetMcpUserIdAsync();
        var criticalTasks = await _db.Task.AsNoTracking()
            .Where(task => task.UserId == userId && task.Priority == TaskPriority.Critical && !task.IsCompleted)
            .Select(task => new { task.Id, task.Title, task.DueDate })
            .ToListAsync(cancellationToken);

        var taskIds = criticalTasks.Select(task => task.Id).ToList();
        var existingIds = await _db.Notifications
            .Where(notification => notification.UserId == userId
                && notification.Type == "CriticalTask"
                && notification.TaskId.HasValue
                && taskIds.Contains(notification.TaskId.Value))
            .Select(notification => notification.TaskId!.Value)
            .ToListAsync(cancellationToken);

        var newNotifications = criticalTasks
            .Where(task => !existingIds.Contains(task.Id))
            .Select(task => new Notification
            {
                UserId = userId,
                Title = "مهمة حرجة تحتاج انتباهك",
                Message = $"المهمة '{task.Title}' ذات أولوية حرجة. يرجى مراجعتها.",
                Type = "CriticalTask",
                TaskId = task.Id,
                IsRead = false,
                CreatedAt = DateTimeOffset.UtcNow
            })
            .ToList();

        if (newNotifications.Count > 0)
        {
            _db.Notifications.AddRange(newNotifications);
            await _db.SaveChangesAsync(cancellationToken);
        }

        return new
        {
            CriticalCount = criticalTasks.Count,
            AlertsCreated = newNotifications.Count,
            Tasks = criticalTasks
        };
    }

    [McpServerTool]
    [Description("يعرض الخطط والمهام المتكررة المنفصلة عن المهام اليومية، مثل الصيام أو قراءة القرآن.")]
    public async Task<object> GetRecurringTasks()
    {
        var userId = await GetMcpUserIdAsync();
        var tasks = (await _recurringTaskService.GetAllAsync(userId, false)).ToList();
        return new { Count = tasks.Count, Tasks = tasks };
    }

    [McpServerTool]
    [Description("ينشئ خطة متكررة يومية أو أسبوعية. استخدم DaysOfWeekMask: الأحد 1، الاثنين 2، الثلاثاء 4، الأربعاء 8، الخميس 16، الجمعة 32، السبت 64.")]
    public async Task<object> CreateRecurringTask(CreateRecurringTaskDto input)
    {
        var item = await _recurringTaskService.CreateAsync(input, await GetMcpUserIdAsync());
        return new { Success = true, Task = item };
    }

    [McpServerTool]
    [Description("يعدّل خطة متكررة يملكها المستخدم الحالي.")]
    public async Task<object> UpdateRecurringTask(int id, UpdateRecurringTaskDto input)
    {
        var item = await _recurringTaskService.UpdateAsync(id, input, await GetMcpUserIdAsync(), false)
            ?? throw new KeyNotFoundException("لم يتم العثور على الخطة المتكررة.");
        return new { Success = true, Task = item };
    }

    [McpServerTool]
    [Description("يحذف خطة متكررة يملكها المستخدم الحالي.")]
    public async Task<object> DeleteRecurringTask(int id)
    {
        if (!await _recurringTaskService.DeleteAsync(id, await GetMcpUserIdAsync(), false))
            throw new KeyNotFoundException("لم يتم العثور على الخطة المتكررة.");
        return new { Success = true, TaskId = id };
    }
    private async Task<int> GetMcpUserIdAsync()
    {
        var userId = GetCurrentUserId();

        var canUseMcp =
            await _entitlementService.CanUseMcpAsync(userId);

        if (!canUseMcp)
        {
            throw new ProSubscriptionRequiredException();
        }

        return userId;
    }
}
