using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Task_Management_API.Data;
using Task_Management_API.Exceptions;
using Task_Management_API.Services;
using Task_Management_API.Services.Background;
using Task_Management_API.Services.Interfaces;
using Task_Management_API.Mcp;
namespace Task_Management_API
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);
            // =====================================================
            // DATABASE
            // =====================================================
            builder.Services.AddDbContext<AppDbContext>(options =>
                options.UseSqlServer(
                    builder.Configuration.GetConnectionString(
                        "DefaultConnection")
                    ?? throw new InvalidOperationException(
                        "Connection string 'DefaultConnection' not found."))
            );
            // =====================================================
            // SERVICES
            // =====================================================
            builder.Services.AddScoped<IAuthService, AuthService>();
            builder.Services.AddScoped<IJwtService, JwtService>();
            builder.Services.AddScoped<ITaskService, TaskService>();
            builder.Services.AddScoped<IRecurringTaskService, RecurringTaskService>();
            builder.Services.AddScoped<IUserService, UserService>();
            builder.Services.AddHostedService<TaskDeadlineWorker>();
            builder.Services.AddScoped<INotificationService, NotificationService>();
            builder.Services.AddHttpClient("Gemini");
            builder.Services.AddScoped<IAssistantService, GeminiAssistantService>();
            builder.Services.AddSingleton<IAssistantContextStore, AssistantContextStore>();
            builder.Services.AddHttpContextAccessor();
            builder.Services.AddScoped<TaskTools>();
            builder.Services.AddAuthorization();
            builder.Services.AddProblemDetails();
            builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
            builder.Services.AddScoped<IEntitlementService, EntitlementService>();
            builder.Services.AddHttpClient("Paymob");
            builder.Services.AddScoped<IPaymentProvider, PaymobPaymentProvider>();
            builder.Services.AddScoped<IPaymentService, PaymentService>();
            // =====================================================
            // RATE LIMITING
            // =====================================================
            var paymentsPerMinute = builder.Configuration
                .GetValue<int?>("RateLimiting:PaymentsPerMinute") ?? 5;
            var authPerMinute = builder.Configuration
                .GetValue<int?>("RateLimiting:AuthPerMinute") ?? 10;
            builder.Services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode =
                    StatusCodes.Status429TooManyRequests;
                // One bucket per authenticated user so a single account cannot
                // flood checkout creation, falling back to the client IP.
                options.AddPolicy("payments-create", context =>
                {
                    var userId = context.User
                        .FindFirst(ClaimTypes.NameIdentifier)?.Value;
                    var key = !string.IsNullOrEmpty(userId)
                        ? $"user:{userId}"
                        : $"ip:{context.Connection.RemoteIpAddress}";
                    return RateLimitPartition.GetFixedWindowLimiter(
                        key,
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = paymentsPerMinute,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0,
                            AutoReplenishment = true
                        });
                });
                options.AddPolicy("auth", context =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        $"ip:{context.Connection.RemoteIpAddress}",
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = authPerMinute,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0,
                            AutoReplenishment = true
                        }));
            });
            // =====================================================
            // CONTROLLERS
            // =====================================================
            builder.Services
                .AddControllers()
                .AddJsonOptions(options =>
                {
                    options.JsonSerializerOptions.Converters.Add(
                        new JsonStringEnumConverter());
                });
             // =====================================================
             // SWAGGER
             // =====================================================
             builder.Services.AddEndpointsApiExplorer();
             builder.Services.AddSwaggerGen(options =>
             {
                 options.SwaggerDoc(
                     "v1",
                     new OpenApiInfo
                     {
                         Title = "Task Management API",
                         Version = "v1"
                     });
                 const string schemeName = "Bearer";
                 options.AddSecurityDefinition(
                     schemeName,
                     new OpenApiSecurityScheme
                     {
                         Name = "Authorization",
                         Type = SecuritySchemeType.Http,
                         Scheme = "bearer",
                         BearerFormat = "JWT",
                         In = ParameterLocation.Header,
                         Description = "Enter a JWT token. Swagger UI will send it as: Bearer {token}."
                     });
                 options.AddSecurityRequirement(
                     document =>
                         new OpenApiSecurityRequirement
                         {
                             [
                                 new OpenApiSecuritySchemeReference(
                                     schemeName,
                                     document)
                             ] = new List<string>()
                         });
             });
            // =====================================================
            // CORS
            // =====================================================
            builder.Services.AddCors(options =>
            {
                options.AddDefaultPolicy(policy =>
                {
                    policy
                        .WithOrigins(
                            "http://localhost:3000",
                            "http://localhost:5173",
                            "http://localhost:4173")
                        .AllowAnyHeader()
                        .AllowAnyMethod();
                });
            });
            // =====================================================
            // JWT SETTINGS
            // =====================================================
            var jwtKey = builder.Configuration["Jwt:Key"]
                ?? throw new InvalidOperationException(
                    "JWT Key is not configured.");
            var jwtIssuer = builder.Configuration["Jwt:Issuer"]
                ?? throw new InvalidOperationException(
                    "JWT Issuer is not configured.");
            var jwtAudience = builder.Configuration["Jwt:Audience"]
                ?? throw new InvalidOperationException(
                    "JWT Audience is not configured.");
            // =====================================================
            // AUTHENTICATION
            // =====================================================
            builder.Services
                .AddAuthentication(
                    JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    options.TokenValidationParameters =
                        new TokenValidationParameters
                        {
                            ValidateIssuer = true,
                            ValidateAudience = true,
                            ValidateLifetime = true,
                            ValidateIssuerSigningKey = true,
                            ValidIssuer = jwtIssuer,
                            ValidAudience = jwtAudience,
                            IssuerSigningKey =
                                new SymmetricSecurityKey(
                                    Encoding.UTF8.GetBytes(jwtKey)),
                            ClockSkew = TimeSpan.Zero
                        };
                    // =================================================
                    // JWT EVENTS
                    // =================================================
                    options.Events = new JwtBearerEvents
                    {
                        // ---------------------------------------------
                        // Read Authorization Header
                        // ---------------------------------------------
                        OnMessageReceived = context =>
                        {
                            var loggerFactory =
                                context.HttpContext
                                    .RequestServices
                                    .GetService<
                                        Microsoft.Extensions.Logging
                                            .ILoggerFactory>();
                            var logger =
                                loggerFactory?
                                    .CreateLogger("JwtBearerEvents");
                            var auth =
                                context.Request.Headers["Authorization"]
                                    .FirstOrDefault();
                            if (!string.IsNullOrEmpty(auth))
                            {
                                if (auth.StartsWith(
                                    "Bearer ",
                                    StringComparison.OrdinalIgnoreCase))
                                {
                                    context.Token =
                                        auth.Substring(
                                            "Bearer ".Length)
                                        .Trim();
                                }
                                else
                                {
                                    context.Token = auth.Trim();
                                }
                                try
                                {
                                    var preview =
                                        context.Token?.Length > 8
                                            ? context.Token.Substring(0, 8)
                                                + "..."
                                            : context.Token;
                                    logger?.LogInformation(
                                        "Authorization header received; " +
                                        "token preview: {preview}",
                                        preview);
                                }
                                catch
                                {
                                    // Ignore logging errors
                                }
                            }
                            return Task.CompletedTask;
                        },
                        // ---------------------------------------------
                        // Token Validated
                        // ---------------------------------------------
                        OnTokenValidated = async context =>
                        {
                            var loggerFactory =
                                context.HttpContext
                                    .RequestServices
                                    .GetService<
                                        Microsoft.Extensions.Logging
                                            .ILoggerFactory>();
                            var logger =
                                loggerFactory?
                                    .CreateLogger("JwtBearerEvents");
                            logger?.LogInformation(
                                "Token validated; checking user " +
                                "and token version.");
                            var dbContext =
                                context.HttpContext
                                    .RequestServices
                                    .GetRequiredService<AppDbContext>();
                            var userIdClaim =
                                context.Principal?
                                    .FindFirst(
                                        ClaimTypes.NameIdentifier);
                            var tokenVersionClaim =
                                context.Principal?
                                    .FindFirst("TokenVersion");
                            if (userIdClaim == null ||
                                tokenVersionClaim == null)
                            {
                                logger?.LogWarning(
                                    "Token missing required claims.");
                                context.Fail("Invalid token.");
                                return;
                            }
                            if (!int.TryParse(
                                    userIdClaim.Value,
                                    out var userId) ||
                                !int.TryParse(
                                    tokenVersionClaim.Value,
                                    out var tokenVersion))
                            {
                                logger?.LogWarning(
                                    "Token claims have invalid format.");
                                context.Fail("Invalid token.");
                                return;
                            }
                            var user =
                                await dbContext.Users
                                    .AsNoTracking()
                                    .FirstOrDefaultAsync(
                                        u => u.Id == userId);
                            if (user == null)
                            {
                                logger?.LogWarning(
                                    "User not found for id {userId}",
                                    userId);
                                context.Fail(
                                    "User no longer exists.");
                                return;
                            }
                            if (user.TokenVersion != tokenVersion)
                            {
                                logger?.LogWarning(
                                    "Token version mismatch for user " +
                                    "{userId}: token={tokenVersion} " +
                                    "db={dbVersion}",
                                    userId,
                                    tokenVersion,
                                    user.TokenVersion);

                                context.Fail(
                                    "Token has been revoked.");
                                return;
                            }
                            logger?.LogInformation(
                                "Token accepted for user {userId}",
                                userId);
                        },
                        // ---------------------------------------------
                        // Authentication Failed
                        // ---------------------------------------------
                        OnAuthenticationFailed = context =>
                        {
                            var loggerFactory =
                                context.HttpContext
                                    .RequestServices
                                    .GetService<
                                        Microsoft.Extensions.Logging
                                            .ILoggerFactory>();
                            var logger =
                                loggerFactory?
                                    .CreateLogger("JwtBearerEvents");
                            logger?.LogError(
                                context.Exception,
                                "Authentication failed.");

                            return Task.CompletedTask;
                        },
                        // ---------------------------------------------
                        // Authentication Challenge
                        // ---------------------------------------------
                        OnChallenge = context =>
                        {
                            var loggerFactory =
                                context.HttpContext
                                    .RequestServices
                                    .GetService<
                                        Microsoft.Extensions.Logging
                                            .ILoggerFactory>();
                            var logger =
                                loggerFactory?
                                    .CreateLogger("JwtBearerEvents");
                            logger?.LogWarning(
                                "Authentication challenge triggered. " +
                                "Error: {error}, Description: {desc}",
                                context.Error,
                                context.ErrorDescription);
                            return Task.CompletedTask;
                        }
                    };
                });
            builder.Services
           .AddMcpServer()
           .WithHttpTransport()
           .AddAuthorizationFilters()
           // Register the tool type directly so tools/list is populated
           // independently of assembly scanning/calling-assembly behavior.
           .WithTools<Task_Management_API.Mcp.TaskTools>();
            // =====================================================
            // BUILD APPLICATION
            // =====================================================
            var app = builder.Build();
            // =====================================================
            // HTTP PIPELINE
            // =====================================================
             app.UseSwagger();
             app.UseSwaggerUI(options =>
             {
                 options.SwaggerEndpoint(
                     "../swagger/v1/swagger.json",
                     "Task Management API v1");
                 options.RoutePrefix = "swagger";
             });
            app.UseExceptionHandler();
            app.UseCors();
            app.UseAuthentication();
            app.UseAuthorization();
            // Runs after authorization so the payment policy can key on the
            // authenticated user rather than only the remote IP.
            app.UseRateLimiter();
            app.MapControllers();
            // Keep the MCP endpoint on the conventional /mcp path. Calling
            // MapMcp() without a pattern maps the Streamable HTTP transport
            // at the application root, which makes clients configured with
            // /mcp fail with a 404.
            app.MapMcp("/mcp").RequireAuthorization();
            app.Run();
        }
    }
}
