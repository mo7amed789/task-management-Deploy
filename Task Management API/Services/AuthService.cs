using AsyncTask = System.Threading.Tasks.Task;

using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using Task_Management_API.Data;
using Task_Management_API.Dtos;
using Task_Management_API.Dtos.Auth;
using Task_Management_API.Models;
using Task_Management_API.Services.Interfaces;

namespace Task_Management_API.Services
{
    public class AuthService : IAuthService
    {
        private readonly AppDbContext _context;
        private readonly IJwtService _jwtService;

        public AuthService(
            AppDbContext context,
            IJwtService jwtService)
        {
            _context = context;
            _jwtService = jwtService;
        }
        // ============================================================
        // LOGOUT
        // ============================================================
        public async Task<bool> LogoutAsync(string refreshToken)
        {
            if (string.IsNullOrWhiteSpace(refreshToken))
                return false;

            var tokenHash = HashRefreshToken(refreshToken);

            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable);

            try
            {
                var storedToken = await _context.RefreshTokens
                    .FirstOrDefaultAsync(x =>
                        x.TokenHash == tokenHash);

                if (storedToken == null)
                {
                    await transaction.RollbackAsync();
                    return false;
                }

                // Refresh token was already revoked.
                // This may indicate token reuse.
                if (storedToken.RevokedAt != null)
                {
                    await RevokeTokenFamilyInternalAsync(
                        storedToken.FamilyId);

                    await transaction.CommitAsync();

                    return false;
                }

                var user = await _context.Users
                    .FirstOrDefaultAsync(x =>
                        x.Id == storedToken.UserId);

                if (user == null)
                {
                    await transaction.RollbackAsync();
                    return false;
                }

                // Revoke current refresh token
                storedToken.RevokedAt = DateTime.UtcNow;

                // Invalidate all existing access tokens
                user.TokenVersion++;

                await _context.SaveChangesAsync();

                await transaction.CommitAsync();

                return true;
            }
            catch
            {
                await transaction.RollbackAsync();
                return false;
            }
        }

        // ============================================================
        // REFRESH TOKEN
        // ============================================================

        public async Task<AuthResponseDto?> RefreshTokenAsync(
            string refreshToken)
        {
            if (string.IsNullOrWhiteSpace(refreshToken))
                return null;

            var tokenHash = HashRefreshToken(refreshToken);

            /*
             * SERIALIZABLE
             *
             * This is important for the following race condition:
             *
             * Request A ──┐
             *              ├── same refresh token
             * Request B ──┘
             *
             * Without proper concurrency control, both requests
             * could read RevokedAt == null before either request
             * saves the change.
             *
             * Serializable makes the operation atomic from the
             * application's point of view.
             */

            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable);

            try
            {
                // ----------------------------------------------------
                // 1. Find refresh token
                // ----------------------------------------------------

                var storedToken = await _context.RefreshTokens
                    .FirstOrDefaultAsync(x =>
                        x.TokenHash == tokenHash);

                if (storedToken == null)
                {
                    await transaction.RollbackAsync();
                    return null;
                }

                // ----------------------------------------------------
                // 2. Detect refresh token reuse
                // ----------------------------------------------------

                if (storedToken.RevokedAt != null)
                {
                    /*
                     * Someone is trying to use an old refresh token.
                     *
                     * This can indicate:
                     *
                     * - Token theft
                     * - Replay attack
                     * - Compromised client
                     *
                     * Therefore revoke the entire token family.
                     */

                    await RevokeTokenFamilyInternalAsync(
                        storedToken.FamilyId);

                    await transaction.CommitAsync();

                    return null;
                }

                // ----------------------------------------------------
                // 3. Check expiration
                // ----------------------------------------------------

                if (storedToken.ExpiresAt <= DateTime.UtcNow)
                {
                    await transaction.RollbackAsync();
                    return null;
                }

                // ----------------------------------------------------
                // 4. Find user
                // ----------------------------------------------------

                var user = await _context.Users
                    .FirstOrDefaultAsync(x =>
                        x.Id == storedToken.UserId);

                if (user == null)
                {
                    await transaction.RollbackAsync();
                    return null;
                }

                // ----------------------------------------------------
                // 5. Revoke old refresh token
                // ----------------------------------------------------

                storedToken.RevokedAt = DateTime.UtcNow;

                // ----------------------------------------------------
                // 6. Generate new Access Token
                // ----------------------------------------------------

                var accessToken =
                    _jwtService.GenerateAccessToken(user);

                var accessTokenExpiresAt =
                    _jwtService.GetAccessTokenExpiration();

                // ----------------------------------------------------
                // 7. Generate new Refresh Token
                // ----------------------------------------------------

                var newRefreshToken =
                    GenerateRefreshToken();

                var newRefreshTokenExpiresAt =
                    DateTime.UtcNow.AddDays(7);

                // ----------------------------------------------------
                // 8. Create new refresh token
                //
                // IMPORTANT:
                // Same FamilyId
                // ----------------------------------------------------

                var newRefreshTokenEntity = new RefreshToken
                {
                    TokenHash =
                        HashRefreshToken(newRefreshToken),

                    UserId = user.Id,

                    FamilyId =
                        storedToken.FamilyId,

                    CreatedAt =
                        DateTime.UtcNow,

                    ExpiresAt =
                        newRefreshTokenExpiresAt,

                    RevokedAt = null
                };

                _context.RefreshTokens.Add(
                    newRefreshTokenEntity);

                // ----------------------------------------------------
                // 9. Save everything atomically
                // ----------------------------------------------------

                await _context.SaveChangesAsync();

                // ----------------------------------------------------
                // 10. Commit
                // ----------------------------------------------------

                await transaction.CommitAsync();

                // ----------------------------------------------------
                // 11. Return new tokens
                // ----------------------------------------------------

                return new AuthResponseDto
                {
                    UserId = user.Id,
                    Name = user.Name,
                    Email = user.Email,
                    Role = user.Role,

                    AccessToken = accessToken,
                    RefreshToken = newRefreshToken,

                    AccessTokenExpiresAt =
                        accessTokenExpiresAt,

                    RefreshTokenExpiresAt =
                        newRefreshTokenExpiresAt,

                    RevokedAt = null
                };
            }
            catch (DbUpdateException)
            {
                await transaction.RollbackAsync();

                return null;
            }
            catch
            {
                await transaction.RollbackAsync();

                return null;
            }
        }

        // ============================================================
        // REGISTER
        // ============================================================

        public async Task<AuthResponseDto?> RegisterAsync(
            RegisterDto registerDto)
        {
            if (registerDto == null)
                return null;

            var normalizedEmail =
                registerDto.Email
                    .Trim()
                    .ToLowerInvariant();

            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            try
            {
                // ----------------------------------------------------
                // Check email
                // ----------------------------------------------------

                var emailExists =
                    await _context.Users
                        .AnyAsync(u =>
                            u.Email == normalizedEmail);

                if (emailExists)
                {
                    await transaction.RollbackAsync();
                    return null;
                }

                // ----------------------------------------------------
                // Hash password
                // ----------------------------------------------------

                var passwordHash =
                    BCrypt.Net.BCrypt.HashPassword(
                        registerDto.Password);

                // ----------------------------------------------------
                // Create user
                // ----------------------------------------------------

                var user = new User
                {
                    Name =
                        registerDto.Name.Trim(),

                    Email =
                        normalizedEmail,

                    HashPassword =
                        passwordHash,

                    Role = "User"
                };

                _context.Users.Add(user);

                // The database generates the user id. Persist the user before
                // creating the access token so NameIdentifier contains the
                // real id instead of the default value 0.
                await _context.SaveChangesAsync();

                // ----------------------------------------------------
                // Generate Access Token
                // ----------------------------------------------------

                var accessToken =
                    _jwtService.GenerateAccessToken(user);

                var accessTokenExpiresAt =
                    _jwtService.GetAccessTokenExpiration();

                // ----------------------------------------------------
                // Generate Refresh Token
                // ----------------------------------------------------

                var refreshToken =
                    GenerateRefreshToken();

                var refreshTokenExpiresAt =
                    DateTime.UtcNow.AddDays(7);

                var familyId =
                    Guid.NewGuid();

                // ----------------------------------------------------
                // Create Refresh Token Entity
                // ----------------------------------------------------

                var refreshTokenEntity =
                    new RefreshToken
                    {
                        TokenHash =
                            HashRefreshToken(
                                refreshToken),

                        FamilyId =
                            familyId,

                        User =
                            user,

                        CreatedAt =
                            DateTime.UtcNow,

                        ExpiresAt =
                            refreshTokenExpiresAt,

                        RevokedAt = null
                    };

                _context.RefreshTokens.Add(
                    refreshTokenEntity);

                // ----------------------------------------------------
                // Save
                // ----------------------------------------------------

                await _context.SaveChangesAsync();

                await transaction.CommitAsync();

                // ----------------------------------------------------
                // Response
                // ----------------------------------------------------

                return new AuthResponseDto
                {
                    UserId = user.Id,
                    Name = user.Name,
                    Email = user.Email,
                    Role = user.Role,

                    AccessToken =
                        accessToken,

                    RefreshToken =
                        refreshToken,

                    AccessTokenExpiresAt =
                        accessTokenExpiresAt,

                    RefreshTokenExpiresAt =
                        refreshTokenExpiresAt,

                    RevokedAt = null
                };
            }
            catch (DbUpdateException)
            {
                await transaction.RollbackAsync();

                return null;
            }
            catch
            {
                await transaction.RollbackAsync();

                return null;
            }
        }

        // ============================================================
        // LOGIN
        // ============================================================

        public async Task<AuthResponseDto?> LoginAsync(
            LoginDto loginDto)
        {
            if (loginDto == null)
                return null;

            var normalizedEmail =
                loginDto.Email
                    .Trim()
                    .ToLowerInvariant();

            // Login does not modify existing data until the
            // refresh token is created, so a normal query is enough.
            var user = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    u => u.Email == normalizedEmail);

            if (user == null)
                return null;

            // --------------------------------------------------------
            // Verify password
            // --------------------------------------------------------

            var passwordValid =
                BCrypt.Net.BCrypt.Verify(
                    loginDto.Password,
                    user.HashPassword);

            if (!passwordValid)
                return null;

            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            try
            {
                // ----------------------------------------------------
                // Generate Access Token
                // ----------------------------------------------------

                var accessToken =
                    _jwtService.GenerateAccessToken(user);

                var accessTokenExpiresAt =
                    _jwtService.GetAccessTokenExpiration();

                // ----------------------------------------------------
                // Generate Refresh Token
                // ----------------------------------------------------

                var refreshToken =
                    GenerateRefreshToken();

                var refreshTokenExpiresAt =
                    DateTime.UtcNow.AddDays(7);

                var familyId =
                    Guid.NewGuid();

                // ----------------------------------------------------
                // Store Refresh Token HASH
                // ----------------------------------------------------

                var refreshTokenEntity =
                    new RefreshToken
                    {
                        FamilyId =
                            familyId,

                        TokenHash =
                            HashRefreshToken(
                                refreshToken),

                        UserId =
                            user.Id,

                        CreatedAt =
                            DateTime.UtcNow,

                        ExpiresAt =
                            refreshTokenExpiresAt,

                        RevokedAt = null
                    };

                _context.RefreshTokens.Add(
                    refreshTokenEntity);

                // ----------------------------------------------------
                // Save
                // ----------------------------------------------------

                await _context.SaveChangesAsync();

                await transaction.CommitAsync();

                // ----------------------------------------------------
                // Response
                // ----------------------------------------------------

                return new AuthResponseDto
                {
                    UserId = user.Id,
                    Name = user.Name,
                    Email = user.Email,
                    Role = user.Role,

                    AccessToken =
                        accessToken,

                    RefreshToken =
                        refreshToken,

                    AccessTokenExpiresAt =
                        accessTokenExpiresAt,

                    RefreshTokenExpiresAt =
                        refreshTokenExpiresAt,

                    RevokedAt = null
                };
            }
            catch (DbUpdateException)
            {
                await transaction.RollbackAsync();

                return null;
            }
            catch
            {
                await transaction.RollbackAsync();

                return null;
            }
        }
        // ============================================================
        // REVOKE TOKEN FAMILY
        // ============================================================
        private async AsyncTask RevokeTokenFamilyInternalAsync(
            Guid familyId)
        {
            var tokens =
                await _context.RefreshTokens
                    .Where(x =>
                        x.FamilyId == familyId &&
                        x.RevokedAt == null)
                    .ToListAsync();

            var now =
                DateTime.UtcNow;

            foreach (var token in tokens)
            {
                token.RevokedAt = now;
            }

            await _context.SaveChangesAsync();
        }
        // ============================================================
        // GENERATE REFRESH TOKEN
        // ============================================================
        private static string GenerateRefreshToken()
        {
            var randomBytes =
                RandomNumberGenerator.GetBytes(64);

            return Convert.ToBase64String(
                randomBytes);
        }
        // ============================================================
        // HASH REFRESH TOKEN
        // ============================================================
        private static string HashRefreshToken(
            string refreshToken)
        {
            var bytes =
                Encoding.UTF8.GetBytes(
                    refreshToken);

            var hash =
                SHA256.HashData(bytes);

            return Convert.ToHexString(hash);
        }
    }
}
