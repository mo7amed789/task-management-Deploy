using Microsoft.EntityFrameworkCore;
using Task_Management_API.Data;
using Task_Management_API.Dtos.Tasks;
using Task_Management_API.Enums;
using Task_Management_API.Services.Interfaces;
using System.Data;
using Task_Management_API.Exceptions;

namespace Task_Management_API.Services
{
    public class TaskService : ITaskService
    {
        private readonly AppDbContext _context;
        private readonly IEntitlementService _entitlementService;

        public TaskService(AppDbContext context,IEntitlementService entitlementService)
        {
            _context = context;
            _entitlementService = entitlementService;
        }

        // GET ALL TASKS
        public async Task<IEnumerable<TaskResponseDto>> GetAllTasksAsync(
            int? userId,
            bool isAdmin)
        {
            var query = _context.Set<Models.Task>()
                .AsNoTracking()
                .AsQueryable();

            // Normal users can only see their own tasks
            if (!isAdmin)
            {
                query = query.Where(t => t.UserId == userId);
            }

            return await query
                .Select(t => new TaskResponseDto
                {
                    Id = t.Id,
                    Title = t.Title,
                    Description = t.Description,
                    Status = t.Status,
                    Priority = t.Priority,
                    CreatedAt = t.CreatedAt,
                    DueDate = t.DueDate
                })
                .ToListAsync();
        }


        // GET TASK BY ID
        public async Task<TaskResponseDto> GetTaskByIdAsync(
            int id,
            int? userId,
            bool isAdmin)
        {
            var task = await _context.Set<Models.Task>()
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == id);

            if (task == null)
            {
                return null;
            }

            // Normal users can only access their own task
            if (!isAdmin && task.UserId != userId)
            {
                return null;
            }

            return new TaskResponseDto
            {
                Id = task.Id,
                Title = task.Title,
                Description = task.Description,
                Status = task.Status,
                Priority = task.Priority,
                CreatedAt = task.CreatedAt,
                DueDate = task.DueDate
            };
        }


        // CREATE TASK
        public async Task<TaskResponseDto> CreateTaskAsync(
            CreateTaskDto createTaskDto,
            int userId)
        {
            await using var transaction =
            await _context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable);

            var canCreate =
                await _entitlementService.CanCreateTaskAsync(userId);

            if (!canCreate)
            {
                var plan =
                    await _entitlementService.GetCurrentPlanAsync(userId);

                throw new PlanLimitExceededException(
                    $"Your current plan allows up to " +
                    $"{plan.ActiveTaskLimit} active tasks.");
            }
            var task = new Models.Task
            {
                Title = createTaskDto.Title.Trim(),

                Description = string.IsNullOrWhiteSpace(
                    createTaskDto.Description)
                    ? null
                    : createTaskDto.Description.Trim(),

                CreatedAt = DateTime.UtcNow,

                UserId = userId,

                Status = TaskStatuse.Todo,
                Priority = createTaskDto.Priority,
                DueDate = createTaskDto.DueDate,
                IsCompleted = false,
                DeadlineNotificationSent = false
            };

            _context.Set<Models.Task>().Add(task);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
            return new TaskResponseDto
            {
                Id = task.Id,
                Title = task.Title,
                Description = task.Description,
                Status = task.Status,
                Priority = task.Priority,
                CreatedAt = task.CreatedAt,
                DueDate = task.DueDate
            };
        }


        // UPDATE TASK
        public async Task<TaskResponseDto> UpdateTaskAsync(
            int id,
            UpdateTaskDto updateTaskDto,
            int? userId,
            bool isAdmin)
        {
            var task = await _context.Set<Models.Task>()
                .FirstOrDefaultAsync(t => t.Id == id);

            if (task == null)
            {
                return null;
            }

            // Normal users can only update their own tasks
            if (!isAdmin && task.UserId != userId)
            {
                return null;
            }

            task.Title = updateTaskDto.Title.Trim();

            task.Description = string.IsNullOrWhiteSpace(
                updateTaskDto.Description)
                ? null
                : updateTaskDto.Description.Trim();

            task.Status = updateTaskDto.Status;
            task.Priority = updateTaskDto.Priority;

            if (task.DueDate != updateTaskDto.DueDate)
            {
                task.DeadlineNotificationSent = false;
            }

            task.DueDate = updateTaskDto.DueDate;
            task.IsCompleted = updateTaskDto.Status == TaskStatuse.Completed;

            await _context.SaveChangesAsync();

            return new TaskResponseDto
            {
                Id = task.Id,
                Title = task.Title,
                Description = task.Description,
                Status = task.Status,
                Priority = task.Priority,
                CreatedAt = task.CreatedAt,
                DueDate = task.DueDate
            };
        }


        // DELETE TASK
        public async Task<bool> DeleteTaskAsync(
            int id,
            int? userId,
            bool isAdmin)
        {
            var task = await _context.Set<Models.Task>()
                .FirstOrDefaultAsync(t => t.Id == id);

            if (task == null)
            {
                return false;
            }

            // Normal users can only delete their own tasks
            if (!isAdmin && task.UserId != userId)
            {
                return false;
            }

            var notifications = await _context.Notifications
                .Where(n => n.TaskId == id)
                .ToListAsync();
            if (notifications.Any())
            {
                _context.Notifications.RemoveRange(notifications);
            }

            _context.Set<Models.Task>().Remove(task);

            await _context.SaveChangesAsync();

            return true;
        }
    }
}