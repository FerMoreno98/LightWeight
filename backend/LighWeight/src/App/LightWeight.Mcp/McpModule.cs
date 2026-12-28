using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.AspNetCore;

namespace LightWeight.Mcp;

public static class McpModule
{
    public const string McpRoute = "/api/mcp";
    public const string McpRateLimitPolicy = "mcp";

    public static IServiceCollection AddLightWeightMcp(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<CurrentMcpUser>();

        services.AddMcpServer(options =>
            {
                options.ServerInfo = new()
                {
                    Name = "LightWeight",
                    Version = "1.0.0"
                };
            })
            .WithHttpTransport(options =>
            {
                options.SessionMode = HttpServerSessionMode.Stateless;
            })
            .WithToolsFromAssembly(typeof(McpModule).Assembly)
            .WithPromptsFromAssembly(typeof(McpModule).Assembly)
            .WithRequestFilters(filters => filters.AddCallToolFilter(McpErrorFilter.ExplainExpectedErrors));

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            // Runs before authentication so invalid-PAT floods are rejected with 429 before hitting PostgreSQL
            options.AddPolicy(McpRateLimitPolicy, httpContext =>
            {
                string partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey,
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 120,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    });
            });
        });

        return services;
    }

    public static IEndpointRouteBuilder MapLightWeightMcp(this IEndpointRouteBuilder app, string authorizationPolicy)
    {
        app.MapMcp(McpRoute)
            .RequireAuthorization(authorizationPolicy)
            .RequireRateLimiting(McpRateLimitPolicy);

        return app;
    }
}
