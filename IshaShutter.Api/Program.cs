using System.Text;
using IshaShutter.Api.Data;
using IshaShutter.Api.Security;
using IshaShutter.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache();
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
});
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddScoped<IDocumentNumberService, DocumentNumberService>();
builder.Services.AddScoped<ILicenseService, LicenseService>();
builder.Services.AddSingleton<ILoginThrottleService, LoginThrottleService>();
builder.Services.AddHostedService<DbKeepAliveService>();

var rawConnStr = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured.");
var pgConnStr = BuildPostgresConnectionString(rawConnStr);
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(pgConnStr, npgsql =>
    {
        npgsql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorCodesToAdd: null);
        npgsql.CommandTimeout(30);
    }));

static string BuildPostgresConnectionString(string raw)
{
    if (!raw.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
        !raw.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
    {
        return raw;
    }

    var uri = new Uri(raw);
    var userInfo = uri.UserInfo.Split(':', 2);
    var connBuilder = new NpgsqlConnectionStringBuilder
    {
        Host = uri.Host,
        Port = uri.IsDefaultPort ? 5432 : uri.Port,
        Database = uri.AbsolutePath.TrimStart('/'),
        Username = Uri.UnescapeDataString(userInfo[0]),
        Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty,
        SslMode = SslMode.Require,
        KeepAlive = 30,
        MinPoolSize = 1,
        Timeout = 30
    };

    var query = QueryHelpers.ParseQuery(uri.Query);
    if (query.TryGetValue("sslmode", out var sslMode) &&
        Enum.TryParse<SslMode>(sslMode.ToString(), true, out var parsedSsl))
    {
        connBuilder.SslMode = parsedSsl;
    }
    if (query.TryGetValue("channel_binding", out var cb) &&
        Enum.TryParse<ChannelBinding>(cb.ToString(), true, out var parsedCb))
    {
        connBuilder.ChannelBinding = parsedCb;
    }

    return connBuilder.ConnectionString;
}

var jwtKey = builder.Configuration["Jwt:Key"] ?? throw new InvalidOperationException("Jwt:Key is not configured.");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        policy.AllowAnyOrigin()
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders("X-License-Status", "X-License-Expired");
    });
});

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Isha Shutter Billing API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Example: 'Bearer {token}'",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

// Run database migrations & seed in the background so Kestrel binds $PORT immediately
// and CORS preflight (OPTIONS) / health checks never 502 during cold starts.
var dbReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
if (!EF.IsDesignTime)
{
    _ = Task.Run(async () =>
    {
        const int maxAttempts = 3;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                using var scope = app.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await DbInitializer.InitializeAsync(db);
                dbReady.TrySetResult();
                return;
            }
            catch (Exception ex) when (attempt < maxAttempts)
            {
                app.Logger.LogWarning(ex, "Database initialization attempt {Attempt} failed; retrying...", attempt);
                await Task.Delay(TimeSpan.FromSeconds(2));
            }
            catch (Exception ex)
            {
                app.Logger.LogError(ex, "Database initialization failed after {MaxAttempts} attempts.", maxAttempts);
                dbReady.TrySetException(ex);
            }
        }
    });
}
else
{
    dbReady.TrySetResult();
}

app.UseSwagger();
app.UseSwaggerUI();

app.UseResponseCompression();
app.UseCors("FrontendPolicy");

app.Use(async (context, next) =>
{
    if (!HttpMethods.IsOptions(context.Request.Method) &&
        context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase) &&
        !context.Request.Path.Equals("/api/health", StringComparison.OrdinalIgnoreCase))
    {
        await dbReady.Task;
    }
    await next();
});

var wwwrootPath = Path.Combine(app.Environment.ContentRootPath, "wwwroot");
Directory.CreateDirectory(wwwrootPath);
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        ctx.Context.Response.Headers.Append("Access-Control-Allow-Origin", "*");
    }
});

app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<LicenseMiddleware>();

app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.MapGet("/api/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.MapGet("/api/keepalive", async (AppDbContext db, CancellationToken ct) =>
{
    await dbReady.Task;
    await db.Database.ExecuteSqlRawAsync("SELECT 1", ct);
    return Results.Ok(new { status = "ok", db = "connected", utc = DateTime.UtcNow });
}).AllowAnonymous();
app.MapControllers();

app.Run();
