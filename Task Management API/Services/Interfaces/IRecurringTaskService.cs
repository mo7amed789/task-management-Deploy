using Task_Management_API.Dtos.RecurringTasks;

namespace Task_Management_API.Services.Interfaces;

public interface IRecurringTaskService
{
    Task<IEnumerable<RecurringTaskResponseDto>> GetAllAsync(int? userId, bool isAdmin);
    Task<RecurringTaskResponseDto?> GetByIdAsync(int id, int? userId, bool isAdmin);
    Task<RecurringTaskResponseDto> CreateAsync(CreateRecurringTaskDto dto, int userId);
    Task<RecurringTaskResponseDto?> UpdateAsync(int id, UpdateRecurringTaskDto dto, int? userId, bool isAdmin);
    Task<bool> DeleteAsync(int id, int? userId, bool isAdmin);
}
