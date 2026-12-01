using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Task_Management_API.Dtos.User;
using Task_Management_API.Services.Interfaces;

namespace Task_Management_API.Controllers
{
    [Route("[controller]")]
    [ApiController]
    [Authorize]
    public class UserController : ControllerBase
    {
        private const string AdminRole = "Admin";

        private readonly IUserService _userService;

        public UserController(IUserService userService)
        {
            _userService = userService;
        }
        // =====================================================
        // USER ENDPOINTS
        // =====================================================
        // GET: api/User/me
        [HttpGet("me")]
        public async Task<ActionResult<UserResponseDto>> GetMyProfile()
        {
            var userId = GetCurrentUserId();

            if (userId == null)
            {
                return Unauthorized(new
                {
                    message = "Invalid user identity."
                });
            }

            var user = await _userService.GetMyProfileAsync(
                userId.Value);

            if (user == null)
            {
                return NotFound(new
                {
                    message = "User not found."
                });
            }

            return Ok(user);
        }
        // PUT: api/User/me
        [HttpPut("me")]
        public async Task<ActionResult<UserResponseDto>> UpdateMyProfile(
            UpdateUserDto userDto)
        {
            var userId = GetCurrentUserId();

            if (userId == null)
            {
                return Unauthorized(new
                {
                    message = "Invalid user identity."
                });
            }

            var user = await _userService.UpdateMyProfileAsync(
                userId.Value,
                userDto);

            if (user == null)
            {
                return Conflict(new
                {
                    message = "Email is already in use."
                });
            }

            return Ok(user);
        }
        // DELETE: api/User/me
        [HttpDelete("me")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> DeleteMyAccount()
        {
            var userId = GetCurrentUserId();

            if (userId == null)
            {
                return Unauthorized(new
                {
                    message = "Invalid user identity."
                });
            }

            var result = await _userService.DeleteMyAccountAsync(
                userId.Value);

            if (!result)
            {
                return BadRequest(new
                {
                    message = "Admin cannot delete himself."
                });
            }

            return NoContent();
        }

        // =====================================================
        // ADMIN ENDPOINTS
        // =====================================================

        // GET: api/User
        [HttpGet]
        [Authorize(Roles = AdminRole)]
        public async Task<ActionResult<IEnumerable<UserResponseDto>>>
            GetAllUsers()
        {
            var users = await _userService.GetAllUsersAsync();

            return Ok(users);
        }
        [HttpGet("{id:int}")]
        [Authorize(Roles = AdminRole)]
        public async Task<ActionResult<UserResponseDto>>
            GetUserById(int id)
        {
            var user = await _userService.GetUserByIdAsync(id);

            if (user == null)
            {
                return NotFound(new
                {
                    message = "User not found."
                });
            }

            return Ok(user);
        }
        // PUT: api/User/5
        [HttpPut("{id:int}")]
        [Authorize(Roles = AdminRole)]
        public async Task<ActionResult<UserResponseDto>> UpdateUser(
            int id,
            UpdateUserDto userDto)
        {
            var user = await _userService.UpdateUserAsync(
                id,
                userDto);

            if (user == null)
            {
                return Conflict(new
                {
                    message = "Email is already in use."
                });
            }

            return Ok(user);
        }
        // PUT: api/User/5/role
        [HttpPut("{id:int}/role")]
        [Authorize(Roles = AdminRole)]
        public async Task<IActionResult> UpdateUserRole(
            int id,
            UpdateUserRoleDto roleDto)
        {
            var currentAdminId = GetCurrentUserId();

            if (currentAdminId == null)
            {
                return Unauthorized(new
                {
                    message = "Invalid user identity."
                });
            }
            var user = await _userService.UpdateUserRoleAsync(
                id,
                roleDto?.Role,
                currentAdminId.Value);

            if (user == null)
            {
                return BadRequest(new
                {
                    message = "Invalid role or operation is not allowed."
                });
            }
            return Ok(user);
        }
        // DELETE: api/User/5
        [HttpDelete("{id:int}")]
        [Authorize(Roles = AdminRole)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> DeleteUserById(int id)
        {
            var currentAdminId = GetCurrentUserId();

            if (currentAdminId == null)
            {
                return Unauthorized(new
                {
                    message = "Invalid user identity."
                });
            }
            var result = await _userService.DeleteUserByIdAsync(
                id,
                currentAdminId.Value);

            if (!result)
            {
                return BadRequest(new
                {
                    message = "User cannot be deleted."
                });
            }
            return NoContent();
        }
        private int? GetCurrentUserId()
        {
            var userIdClaim =
                User.FindFirst(ClaimTypes.NameIdentifier);

            if (userIdClaim == null)
            {
                return null;
            }
            return int.TryParse(
                userIdClaim.Value,
                out var userId)
                    ? userId
                    : null;
        }
    }
}
