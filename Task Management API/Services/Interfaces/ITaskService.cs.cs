using Task_Management_API.Dtos.Tasks;

namespace Task_Management_API.Services.Interfaces
{
    public interface ITaskService
    {
        Task<IEnumerable<TaskResponseDto>> GetAllTasksAsync(
            int? userId,
            bool isAdmin);

        Task<TaskResponseDto?> GetTaskByIdAsync(
            int id,
            int? userId,
            bool isAdmin);

        Task<TaskResponseDto> CreateTaskAsync(
            CreateTaskDto createTaskDto,
            int userId);

        Task<TaskResponseDto?> UpdateTaskAsync(
            int id,
            UpdateTaskDto updateTaskDto,
            int? userId,
            bool isAdmin);

        Task<bool> DeleteTaskAsync(
            int id,
            int? userId,
            bool isAdmin);
    }
}