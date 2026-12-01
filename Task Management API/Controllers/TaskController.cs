using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Task_Management_API.Dtos.Tasks;
using Task_Management_API.Services.Interfaces;

namespace Task_Management_API.Controllers
{
    [Route("[controller]")]
    [ApiController]
    [Authorize]
    public class TaskController : ControllerBase
    {
        private readonly ITaskService _taskService;

        public TaskController(ITaskService taskService)
        {
            _taskService = taskService;
        }

        // GET: api/Task
        [HttpGet]
        public async Task<ActionResult<IEnumerable<TaskResponseDto>>> GetTasks()
        {
            var userId = GetCurrentUserId();
            var isAdmin = User.IsInRole("Admin");

            if (userId == null && !isAdmin)
            {
                return Unauthorized(new
                {
                    message = "Invalid user identity."
                });
            }

            var tasks = await _taskService.GetAllTasksAsync(
                userId,
                isAdmin);

            return Ok(tasks);
        }


        // GET: api/Task/5
        [HttpGet("{id:int}")]
        public async Task<ActionResult<TaskResponseDto>> GetTask(int id)
        {
            var userId = GetCurrentUserId();
            var isAdmin = User.IsInRole("Admin");

            if (userId == null && !isAdmin)
            {
                return Unauthorized(new
                {
                    message = "Invalid user identity."
                });
            }

            var task = await _taskService.GetTaskByIdAsync(
                id,
                userId,
                isAdmin);

            if (task == null)
            {
                return NotFound(new
                {
                    message = "Task not found."
                });
            }

            return Ok(task);
        }


        // POST: api/Task
        [HttpPost]
        public async Task<ActionResult<TaskResponseDto>> CreateTask(
            CreateTaskDto createDto)
        {
            var userId = GetCurrentUserId();

            if (userId == null)
            {
                return Unauthorized(new
                {
                    message = "Invalid user identity."
                });
            }

            var task = await _taskService.CreateTaskAsync(
                createDto,
                userId.Value);

            return CreatedAtAction(
                nameof(GetTask),
                new { id = task.Id },
                task);
        }


        // PUT: api/Task/5
        [HttpPut("{id:int}")]
        public async Task<ActionResult<TaskResponseDto>> UpdateTask(
            int id,
            UpdateTaskDto updateDto)
        {
            var userId = GetCurrentUserId();
            var isAdmin = User.IsInRole("Admin");

            if (userId == null && !isAdmin)
            {
                return Unauthorized(new
                {
                    message = "Invalid user identity."
                });
            }

            var task = await _taskService.UpdateTaskAsync(
                id,
                updateDto,
                userId,
                isAdmin);

            if (task == null)
            {
                return NotFound(new
                {
                    message = "Task not found."
                });
            }

            return Ok(task);
        }


        // DELETE: api/Task/5
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteTask(int id)
        {
            var userId = GetCurrentUserId();
            var isAdmin = User.IsInRole("Admin");

            if (userId == null && !isAdmin)
            {
                return Unauthorized(new
                {
                    message = "Invalid user identity."
                });
            }

            var result = await _taskService.DeleteTaskAsync(
                id,
                userId,
                isAdmin);

            if (!result)
            {
                return NotFound(new
                {
                    message = "Task not found."
                });
            }

            return NoContent();
        }


        // Get current logged-in user's ID
        private int? GetCurrentUserId()
        {
            var claim = User.FindFirst(ClaimTypes.NameIdentifier);

            if (claim == null)
            {
                return null;
            }

            return int.TryParse(claim.Value, out var id)
                ? id
                : null;
        }
    }
}
