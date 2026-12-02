using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Task_Management_API.Dtos;
using Task_Management_API.Dtos.Auth;
using Task_Management_API.Services.Interfaces;

namespace Task_Management_API.Controllers
{
    [Route("[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;

        public AuthController(IAuthService authService)
        {
            _authService = authService;
        }
        [HttpPost("refresh")]
        [EnableRateLimiting("auth")]
        public async Task<IActionResult> RefreshToken(
        [FromBody] RefreshTokenDto request)
        {
            var result = await _authService.RefreshTokenAsync(
                request.RefreshToken);

            if (result == null)
                return Unauthorized("Invalid refresh token.");

            return Ok(result);
        }

        // POST: api/Auth/register
        [HttpPost("register")]
        [EnableRateLimiting("auth")]
        public async Task<ActionResult<AuthResponseDto>> Register(
            RegisterDto registerDto)
        {
            var response = await _authService.RegisterAsync(
                registerDto);

            if (response == null)
            {
                return Conflict(new
                {
                    message = "Email is already registered."
                });
            }

            return Ok(response);
        }


        // POST: api/Auth/login
        [HttpPost("login")]
        [EnableRateLimiting("auth")]
        public async Task<ActionResult<AuthResponseDto>> Login(
            LoginDto loginDto)
        {
            var response = await _authService.LoginAsync(
                loginDto);

            if (response == null)
            {
                return Unauthorized(new
                {
                    message = "Invalid email or password."
                });
            }

            return Ok(response);
        }
        [HttpPost("logout")]
        public async Task<IActionResult> Logout(
    [FromBody] RevokeRefreshTokenDto request)
        {
            var result = await _authService.LogoutAsync(
                request.RefreshToken);

            if (!result)
            {
                return BadRequest(new
                {
                    message = "Invalid or already revoked refresh token."
                });
            }

            return Ok(new
            {
                message = "Logged out successfully."
            });
        }
    }
    
}
