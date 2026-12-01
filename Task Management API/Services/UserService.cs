using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Task_Management_API.Data;
using Task_Management_API.Dtos.User;
using Task_Management_API.Services.Interfaces;

namespace Task_Management_API.Services
{
    public class UserService : IUserService
    {
        private const string AdminRole = "Admin";
        private const string UserRole = "User";

        private static readonly string[] AllowedRoles =
        {
            UserRole,
            AdminRole
        };

        private const int MaxSerializableAttempts = 3;

        private readonly AppDbContext _context;

        public UserService(AppDbContext context)
        {
            _context = context;
        }

        // =====================================================
        // USER
        // =====================================================

        public async Task<UserResponseDto?> GetMyProfileAsync(int userId)
        {
            var user = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == userId);

            if (user == null)
            {
                return null;
            }

            return MapToResponse(user);
        }


        public async Task<UserResponseDto?> UpdateMyProfileAsync(
            int userId,
            UpdateUserDto userDto)
        {
            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.Id == userId);

            if (user == null)
            {
                return null;
            }

            return await ApplyUserUpdateAsync(user, userDto);
        }


        public async Task<bool> DeleteMyAccountAsync(int userId)
        {
            return await RunSerializableAsync(async () =>
            {
                var user = await _context.Users
                    .FirstOrDefaultAsync(u => u.Id == userId);

                if (user == null)
                {
                    return false;
                }

                // Admin cannot delete himself
                if (user.Role == AdminRole)
                {
                    return false;
                }

                _context.Users.Remove(user);

                await _context.SaveChangesAsync();

                return true;
            });
        }


        // =====================================================
        // ADMIN
        // =====================================================

        public async Task<IEnumerable<UserResponseDto>> GetAllUsersAsync()
        {
            return await _context.Users
                .AsNoTracking()
                .Select(user => new UserResponseDto
                {
                    Id = user.Id,
                    Name = user.Name,
                    Email = user.Email,
                    Role = user.Role
                })
                .ToListAsync();
        }


        public async Task<UserResponseDto?> GetUserByIdAsync(int id)
        {
            var user = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == id);

            if (user == null)
            {
                return null;
            }

            return MapToResponse(user);
        }


        public async Task<UserResponseDto?> UpdateUserAsync(
            int id,
            UpdateUserDto userDto)
        {
            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.Id == id);

            if (user == null)
            {
                return null;
            }

            return await ApplyUserUpdateAsync(user, userDto);
        }


        public async Task<UserResponseDto?> UpdateUserRoleAsync(
            int id,
            string? role,
            int currentAdminId)
        {
            var newRole = NormalizeRole(role);

            if (newRole == null)
            {
                return null;
            }

            if (currentAdminId == id && newRole != AdminRole)
            {
                return null;
            }

            return await RunSerializableAsync(async () =>
            {
                var user = await _context.Users
                    .FirstOrDefaultAsync(u => u.Id == id);

                if (user == null)
                {
                    return null;
                }

                // Nothing to change
                if (user.Role == newRole)
                {
                    return MapToResponse(user);
                }

                // Prevent removing the last Admin
                if (user.Role == AdminRole && newRole != AdminRole)
                {
                    var adminCount = await _context.Users
                        .CountAsync(u => u.Role == AdminRole);

                    if (adminCount <= 1)
                    {
                        return null;
                    }
                }

                user.Role = newRole;

                // Force token invalidation
                user.TokenVersion++;

                await _context.SaveChangesAsync();

                return MapToResponse(user);
            });
        }


        public async Task<bool> DeleteUserByIdAsync(
            int id,
            int currentAdminId)
        {
            if (currentAdminId == id)
            {
                return false;
            }

            return await RunSerializableAsync(async () =>
            {
                var user = await _context.Users
                    .FirstOrDefaultAsync(u => u.Id == id);

                if (user == null)
                {
                    return false;
                }

                // Prevent deleting the last Admin
                if (user.Role == AdminRole)
                {
                    var adminCount = await _context.Users
                        .CountAsync(u => u.Role == AdminRole);

                    if (adminCount <= 1)
                    {
                        return false;
                    }
                }

                _context.Users.Remove(user);

                await _context.SaveChangesAsync();

                return true;
            });
        }


        // =====================================================
        // SHARED BUSINESS LOGIC
        // =====================================================

        private async Task<UserResponseDto?> ApplyUserUpdateAsync(
            Models.User user,
            UpdateUserDto userDto)
        {
            if (!string.IsNullOrWhiteSpace(userDto.Name))
            {
                user.Name = userDto.Name.Trim();
            }

            if (!string.IsNullOrWhiteSpace(userDto.Email))
            {
                var normalizedEmail =
                    userDto.Email.Trim().ToLowerInvariant();

                var emailExists = await _context.Users
                    .AnyAsync(u =>
                        u.Email == normalizedEmail &&
                        u.Id != user.Id);

                if (emailExists)
                {
                    return null;
                }

                user.Email = normalizedEmail;
            }

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                return null;
            }

            return MapToResponse(user);
        }


        // =====================================================
        // TRANSACTION / DEADLOCK
        // =====================================================

        private async Task<T> RunSerializableAsync<T>(
            Func<Task<T>> operation)
        {
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    await using var transaction =
                        await _context.Database.BeginTransactionAsync(
                            IsolationLevel.Serializable);

                    var result = await operation();

                    await transaction.CommitAsync();

                    return result;
                }
                catch (Exception ex) when (IsDeadlock(ex))
                {
                    _context.ChangeTracker.Clear();

                    if (attempt >= MaxSerializableAttempts)
                    {
                        throw new InvalidOperationException(
                            "The server is busy, please try again.",
                            ex);
                    }

                    await Task.Delay(
                        TimeSpan.FromMilliseconds(50 * attempt));
                }
            }
        }


        // =====================================================
        // HELPERS
        // =====================================================

        private static string? NormalizeRole(string? role)
        {
            if (string.IsNullOrWhiteSpace(role))
            {
                return null;
            }

            return AllowedRoles.FirstOrDefault(r =>
                r.Equals(
                    role.Trim(),
                    StringComparison.OrdinalIgnoreCase));
        }


        private static bool IsUniqueViolation(Exception ex)
        {
            return ContainsSqlError(ex, 2601, 2627);
        }


        private static bool IsDeadlock(Exception ex)
        {
            return ContainsSqlError(ex, 1205);
        }


        private static bool ContainsSqlError(
            Exception? ex,
            params int[] numbers)
        {
            for (
                var current = ex;
                current != null;
                current = current.InnerException)
            {
                if (current is SqlException sql &&
                    numbers.Contains(sql.Number))
                {
                    return true;
                }
            }

            return false;
        }


        private static UserResponseDto MapToResponse(
            Models.User user)
        {
            return new UserResponseDto
            {
                Id = user.Id,
                Name = user.Name,
                Email = user.Email,
                Role = user.Role
            };
        }
    }
}