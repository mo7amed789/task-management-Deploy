using Task_Management_API.Models;

namespace Task_Management_API.Services.Interfaces
{
    public interface IJwtService
    {
        string GenerateAccessToken(User user);
        DateTime GetAccessTokenExpiration();
    }
}