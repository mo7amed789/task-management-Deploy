using Task_Management_API.Dtos;
using Task_Management_API.Dtos.Auth;

namespace Task_Management_API.Services.Interfaces
{
    public interface IAuthService
    {
        Task<AuthResponseDto?> RegisterAsync(RegisterDto registerDto);

        Task<AuthResponseDto?> LoginAsync(LoginDto loginDto);

        Task<AuthResponseDto?> RefreshTokenAsync(
            string refreshToken);

        Task<bool> LogoutAsync(
            string refreshToken);
    }
}