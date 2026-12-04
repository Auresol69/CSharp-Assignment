using InteractHub_Shared.Data;
using InteractHub_Worker;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;
using InteractHub_Shared.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR.StackExchangeRedis;
using InteractHub_Shared.Data.Entities;
using InteractHub_Worker.Moderation;

var builder = Host.CreateApplicationBuilder(args);

var redisConnection = Environment.GetEnvironmentVariable("REDIS_CONNECTION_STRING")
    ?? builder.Configuration.GetConnectionString("Redis")
    ?? "localhost:6379";

var sqlConnection = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured for InteractHub_Worker.");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(sqlConnection));

builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
    ConnectionMultiplexer.Connect(redisConnection));

builder.Services.AddSignalR().AddStackExchangeRedis(options =>
{
    options.Configuration = ConfigurationOptions.Parse(redisConnection);
});

builder.Services.AddLogging();
builder.Services.AddOptions();

builder.Services.AddDataProtection();

// Đăng ký Identity (Để dùng được UserManager trong NotificationService)
builder.Services.AddIdentityCore<ApplicationUser>()
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();

builder.Services.AddHostedService<RedisStreamWorker>();
builder.Services.AddHostedService<PostModerationStreamWorker>();

builder.Services.AddHttpClient<IQwenModerationClient, QwenModerationClient>(client =>
{
    var moderationUrl = builder.Configuration["QwenModeration:BaseUrl"] ?? "http://qwen-moderation:8000/";
    client.BaseAddress = new Uri(moderationUrl);
    client.Timeout = TimeSpan.FromSeconds(90);
});

builder.Services.AddScoped<IPresenceService, PresenceService>();

builder.Services.AddScoped<INotificationService, NotificationService>();

var host = builder.Build();
host.Run();
