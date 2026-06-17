using System.Text;
using Microsoft.AspNetCore.RateLimiting;
using Application.Interfaces;
using Application.Services;
using Infrastructure.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Api.Hubs;
using Api.Middleware;
using Api.Services;
using FluentValidation;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .WriteTo.Console()
    .WriteTo.File("logs/api-.log", rollingInterval: RollingInterval.Day)
    .CreateLogger();

builder.Host.UseSerilog();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

var jwtSettings = builder.Configuration.GetSection("Jwt");
var secret = jwtSettings["Secret"]!;
var key = Encoding.UTF8.GetBytes(secret);

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(key),
        ValidateIssuer = true,
        ValidIssuer = jwtSettings["Issuer"],
        ValidateAudience = true,
        ValidAudience = jwtSettings["Audience"],
        ClockSkew = TimeSpan.Zero
    };
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var accessToken = context.Request.Query["access_token"];
            if (!string.IsNullOrEmpty(accessToken))
                context.Token = accessToken;
            return Task.CompletedTask;
        }
    };
});

builder.Services.AddAuthorization();

builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("general", opt =>
    {
        opt.PermitLimit = 100;
        opt.Window = TimeSpan.FromMinutes(1);
        opt.QueueProcessingOrder = System.Threading.RateLimiting.QueueProcessingOrder.OldestFirst;
        opt.QueueLimit = 2;
    });
    options.AddFixedWindowLimiter("auth", opt =>
    {
        opt.PermitLimit = 10;
        opt.Window = TimeSpan.FromMinutes(1);
        opt.QueueProcessingOrder = System.Threading.RateLimiting.QueueProcessingOrder.OldestFirst;
        opt.QueueLimit = 0;
    });
    options.RejectionStatusCode = 429;
});

builder.Services.AddValidatorsFromAssemblyContaining<Application.Validators.LoginRequestValidator>();

builder.Services.AddScoped<IJwtService, JwtService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IUserRepository, Infrastructure.Repositories.UserRepository>();
builder.Services.AddScoped<ICurrentUserService, Api.Services.CurrentUserService>();
builder.Services.AddScoped<IAuditService, Api.Services.AuditService>();
builder.Services.AddSingleton<WakeOnLanService>();
builder.Services.AddScoped<Infrastructure.Services.GuacamoleService>();
builder.Services.AddHttpContextAccessor();

builder.Services.AddSignalR();
builder.Services.AddHostedService<ProcessCleanupService>();
builder.Services.AddHostedService<WorkstationStatusService>();
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins("http://localhost", "http://localhost:5173", "http://localhost:3000")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseHsts();
}

app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseSerilogRequestLogging();
app.UseRateLimiter();
app.UseCors("AllowFrontend");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHub<NotificationHub>("/hubs/notifications").RequireAuthorization();
app.MapHub<AgentHub>("/hubs/agents");

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    db.Database.Migrate();

    try
    {
        db.Database.ExecuteSqlRaw("ALTER TABLE \"Devices\" ADD COLUMN IF NOT EXISTS \"UpdatedAt\" timestamp with time zone NULL;");
    }
    catch { }

    try
    {
        db.Database.ExecuteSqlRaw("""
            UPDATE "Regions" SET "Name" = 'Брестская область' WHERE "Id" = '10000000-0000-0000-0000-000000000001';
            UPDATE "Regions" SET "Name" = 'Витебская область' WHERE "Id" = '10000000-0000-0000-0000-000000000002';
            UPDATE "Regions" SET "Name" = 'Гомельская область' WHERE "Id" = '10000000-0000-0000-0000-000000000003';
            UPDATE "Regions" SET "Name" = 'Гродненская область' WHERE "Id" = '10000000-0000-0000-0000-000000000004';
            UPDATE "Regions" SET "Name" = 'Минская область' WHERE "Id" = '10000000-0000-0000-0000-000000000005';
            UPDATE "Regions" SET "Name" = 'Могилёвская область' WHERE "Id" = '10000000-0000-0000-0000-000000000006';
            UPDATE "Regions" SET "Name" = 'г. Минск' WHERE "Id" = '10000000-0000-0000-0000-000000000007';
            """);
    }
    catch { }

    // One-time cleanup: disconnect all devices belonging to offline workstations
    try
    {
        db.Database.ExecuteSqlRaw("""
            UPDATE "Devices" SET "IsConnected" = false
            WHERE "WorkstationId" IN (
                SELECT "Id" FROM "Workstations" WHERE "Status" = 'offline'
            );
            """);
    }
    catch { }

    SeedOvd(db, "20000000-0000-0000-0000-000000000001", "Барановичский РОВД", Guid.Parse("10000000-0000-0000-0000-000000000001"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000002", "Брестский РОВД", Guid.Parse("10000000-0000-0000-0000-000000000001"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000003", "Пинский РОВД", Guid.Parse("10000000-0000-0000-0000-000000000001"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000004", "Кобринский РОВД", Guid.Parse("10000000-0000-0000-0000-000000000001"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000005", "Березовский РОВД", Guid.Parse("10000000-0000-0000-0000-000000000001"));

    SeedOvd(db, "20000000-0000-0000-0000-000000000006", "Витебский РОВД", Guid.Parse("10000000-0000-0000-0000-000000000002"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000007", "Оршанский РОВД", Guid.Parse("10000000-0000-0000-0000-000000000002"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000008", "Полоцкий РОВД", Guid.Parse("10000000-0000-0000-0000-000000000002"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000009", "Новополоцкий ГОВД", Guid.Parse("10000000-0000-0000-0000-000000000002"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000010", "Глубокский РОВД", Guid.Parse("10000000-0000-0000-0000-000000000002"));

    SeedOvd(db, "20000000-0000-0000-0000-000000000011", "Гомельский РОВД", Guid.Parse("10000000-0000-0000-0000-000000000003"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000012", "Мозырский РОВД", Guid.Parse("10000000-0000-0000-0000-000000000003"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000013", "Жлобинский РОВД", Guid.Parse("10000000-0000-0000-0000-000000000003"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000014", "Светлогорский ГОВД", Guid.Parse("10000000-0000-0000-0000-000000000003"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000015", "Речицкий РОВД", Guid.Parse("10000000-0000-0000-0000-000000000003"));

    SeedOvd(db, "20000000-0000-0000-0000-000000000016", "Гродненский РОВД", Guid.Parse("10000000-0000-0000-0000-000000000004"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000017", "Лидский РОВД", Guid.Parse("10000000-0000-0000-0000-000000000004"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000018", "Слонимский РОВД", Guid.Parse("10000000-0000-0000-0000-000000000004"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000019", "Волковысский РОВД", Guid.Parse("10000000-0000-0000-0000-000000000004"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000020", "Новогрудский РОВД", Guid.Parse("10000000-0000-0000-0000-000000000004"));

    SeedOvd(db, "20000000-0000-0000-0000-000000000021", "Молодечненский РОВД", Guid.Parse("10000000-0000-0000-0000-000000000005"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000022", "Борисовский РОВД", Guid.Parse("10000000-0000-0000-0000-000000000005"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000023", "Солигорский ГОВД", Guid.Parse("10000000-0000-0000-0000-000000000005"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000024", "Жодинский ГОВД", Guid.Parse("10000000-0000-0000-0000-000000000005"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000025", "Слуцкий РОВД", Guid.Parse("10000000-0000-0000-0000-000000000005"));

    SeedOvd(db, "20000000-0000-0000-0000-000000000026", "Могилёвский РОВД", Guid.Parse("10000000-0000-0000-0000-000000000006"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000027", "Бобруйский РОВД", Guid.Parse("10000000-0000-0000-0000-000000000006"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000028", "Горецкий РОВД", Guid.Parse("10000000-0000-0000-0000-000000000006"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000029", "Осиповичский РОВД", Guid.Parse("10000000-0000-0000-0000-000000000006"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000030", "Кричевский РОВД", Guid.Parse("10000000-0000-0000-0000-000000000006"));

    SeedOvd(db, "20000000-0000-0000-0000-000000000031", "Заводской РУВД г. Минска", Guid.Parse("10000000-0000-0000-0000-000000000007"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000032", "Московский РУВД г. Минска", Guid.Parse("10000000-0000-0000-0000-000000000007"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000033", "Фрунзенский РУВД г. Минска", Guid.Parse("10000000-0000-0000-0000-000000000007"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000034", "Ленинский РУВД г. Минска", Guid.Parse("10000000-0000-0000-0000-000000000007"));
    SeedOvd(db, "20000000-0000-0000-0000-000000000035", "Партизанский РУВД г. Минска", Guid.Parse("10000000-0000-0000-0000-000000000007"));

    SeedUser(db, "99999999-9999-9999-9999-999999999999", "admin", "admin123", "11111111-1111-1111-1111-111111111111", null, null);
    SeedUser(db, "88888888-8888-8888-8888-888888888888", "regional", "regional123", "22222222-2222-2222-2222-222222222222", Guid.Parse("10000000-0000-0000-0000-000000000005"), null);
    SeedUser(db, "77777777-7777-7777-7777-777777777777", "ovd", "ovd123", "33333333-3333-3333-3333-333333333333", Guid.Parse("10000000-0000-0000-0000-000000000005"), Guid.Parse("20000000-0000-0000-0000-000000000014"));
    SeedUser(db, "66666666-6666-6666-6666-666666666666", "auditor", "auditor123", "44444444-4444-4444-4444-444444444444", null, null);
}

app.Run();

static void SeedUser(ApplicationDbContext db, string id, string username, string password, string roleId, Guid? regionId, Guid? ovdId)
{
    if (!db.Users.Any(u => u.Username == username))
    {
        db.Users.Add(new Domain.Entities.User
        {
            Id = Guid.Parse(id),
            Username = username,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            RoleId = Guid.Parse(roleId),
            RegionId = regionId,
            OvdId = ovdId,
            CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        });
        db.SaveChanges();
    }
}

static void SeedOvd(ApplicationDbContext db, string id, string name, Guid regionId)
{
    var ovdId = Guid.Parse(id);
    if (!db.Ovds.Any(o => o.Id == ovdId))
    {
        db.Ovds.Add(new Domain.Entities.Ovd
        {
            Id = ovdId,
            Name = name,
            RegionId = regionId
        });
        db.SaveChanges();
    }
}
