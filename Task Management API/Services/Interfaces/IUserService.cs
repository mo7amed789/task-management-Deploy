using Task_Management_API.Dtos.User;

namespace Task_Management_API.Services.Interfaces
{
    public interface IUserService
    {
        Task<UserResponseDto?> GetMyProfileAsync(int userId);

        Task<UserResponseDto?> UpdateMyProfileAsync(
            int userId,
            UpdateUserDto userDto);

        Task<bool> DeleteMyAccountAsync(int userId);

        Task<IEnumerable<UserResponseDto>> GetAllUsersAsync();

        Task<UserResponseDto?> GetUserByIdAsync(int id);

        Task<UserResponseDto?> UpdateUserAsync(
            int id,
            UpdateUserDto userDto);

        Task<UserResponseDto?> UpdateUserRoleAsync(
            int id,
            string? role,
            int currentAdminId);

        Task<bool> DeleteUserByIdAsync(
            int id,
            int currentAdminId);
    }
}