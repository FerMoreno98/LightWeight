
using System.Security.Claims;
using System.Text;
using FluentMigrator.Runner;
using LightWeight.App.Authentication;
using LightWeight.App.Exceptions;
using LightWeight.App.Extensions;
using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Infrastructure;
using LightWeight.Auth.Infrastructure.Services;
using LightWeight.BodyMetrics.Infrastructure;
using LightWeight.Dashboard.Infrastructure;
using LightWeight.DeviceIntegration.Infrastructure;
using LightWeight.DeviceIntegration.Api;
using LightWeight.Neat.Api;
using LightWeight.Neat.Infrastructure;
using LightWeight.Nutrition.Infrastructure;
using LightWeight.shared.Migrations;
using LightWeight.UserProfile.Infrastructure;
using LightWeight.Training.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.IdentityModel.Tokens;
using LightWeight.Training.Api;
using LightWeight.BodyMetrics.Api;
using LightWeight.Dashboard.Api;
using LightWeight.Mcp;
using Serilog;
var builder = WebApplication.CreateBuilder(args);

// Destinos y niveles en appsettings.json; los módulos solo usan ILogger
builder.Host.UseSerilog((context, services, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext());

// Behind the proxy (Caddy) every request comes from the proxy: the real IP and https arrive in
// X-Forwarded-For / X-Forwarded-Proto. They are only trusted from the networks in
// ForwardedHeaders:KnownNetworks (production: the compose network, which only Caddy can reach the API from).
// Without the setting only localhost is trusted, as by default
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    string[] knownNetworks = builder.Configuration.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>() ?? [];
    if (knownNetworks.Length > 0)
    {
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
        foreach (string network in knownNetworks)
            options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
    }
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? throw new InvalidOperationException("Cors:AllowedOrigins not configured");
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

builder.Services
    .AddAuthModule(builder.Configuration)
    .AddUserProfileModule(builder.Configuration)
    .AddTrainingModule(builder.Configuration)
    .AddBodyMetricsModule(builder.Configuration)
    .AddNutritionModule(builder.Configuration)
    .AddNeatModule(builder.Configuration)
    .AddDeviceIntegrationModule(builder.Configuration)
    .AddDashboardModule(builder.Configuration);
builder.Services.AddAuthRateLimiting();
builder.Services.AddLightWeightMcp();

// Registrar el orquestador
builder.Services.AddScoped<IMigrationOrchestrator, MigrationOrchestrator>();

// Toda excepción que llegue al host se responde como ProblemDetails
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// Configurar autorización SIN política por defecto
builder.Services.AddAuthorization(options =>
{
    // No establecemos FallbackPolicy, así que por defecto NO requiere autenticación
    // Solo agregamos políticas nombradas si las necesitamos
    options.AddPolicy(PatAuthenticationHandler.McpReadPolicy, policy =>
    {
        policy.AddAuthenticationSchemes(PatAuthenticationHandler.SchemeName, PatAuthenticationHandler.McpOAuthScheme);
        policy.RequireAuthenticatedUser();
        policy.RequireClaim("scope", PersonalAccessToken.McpReadScope);
    });
});
var oauthOptions = new OAuthOptions();
builder.Configuration.GetSection(OAuthOptions.Section).Bind(oauthOptions);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Secret"]!)),
            ValidateIssuer   = true,
            ValidIssuer      = builder.Configuration["Jwt:Issuer"],
            ValidateAudience = true,
            ValidAudience    = builder.Configuration["Jwt:Audience"],
            ValidateLifetime = true
        };
    })
    .AddScheme<AuthenticationSchemeOptions, PatAuthenticationHandler>(PatAuthenticationHandler.SchemeName, _ => { })
    .AddJwtBearer(PatAuthenticationHandler.McpOAuthScheme, options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = OAuthOptions.DeriveMcpSigningKey(builder.Configuration["Jwt:Secret"]!),
            ValidateIssuer = true,
            ValidIssuer = oauthOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = oauthOptions.McpResourceUri,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                string? auth = context.Request.Headers.Authorization.FirstOrDefault();
                if (!string.IsNullOrEmpty(auth)
                    && auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                    && auth["Bearer ".Length..].TrimStart().StartsWith(PersonalAccessToken.TokenPrefixMarker, StringComparison.Ordinal))
                {
                    context.NoResult();
                }
                return Task.CompletedTask;
            },
            OnTokenValidated = context =>
            {
                if (!string.Equals(context.Principal?.FindFirst("token_use")?.Value, OAuthOptions.McpTokenUse, StringComparison.Ordinal))
                    context.Fail("Invalid token use");
                return Task.CompletedTask;
            },
            OnChallenge = context =>
            {
                // Avoid duplicate WWW-Authenticate headers when challenged alongside the "Pat" scheme
                context.HandleResponse();
                if (!context.Response.HasStarted)
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    if (string.IsNullOrEmpty(context.Response.Headers.WWWAuthenticate))
                        context.Response.Headers.WWWAuthenticate = PatAuthenticationHandler.BuildMcpWwwAuthenticateHeader(oauthOptions);
                }
                return Task.CompletedTask;
            }
        };
    });
var app = builder.Build();
// First: everything after it (logs, rate limiting, refresh tokens) sees the user's IP and not the proxy's
app.UseForwardedHeaders();
// Antes que el manejador de excepciones, para registrar el estado final de cada respuesta
app.UseSerilogRequestLogging(options =>
{
    options.MessageTemplate = "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms for user {UserId}";
    options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
        diagnosticContext.Set("UserId", httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier));
});
// Captura lo que lance cualquier middleware posterior
app.UseExceptionHandler();
app.UseHttpsRedirection();

app.UseCors("AllowFrontend");
// Before UseAuthentication so unauthenticated floods against OTP or /api/mcp (invalid PATs)
// are rejected with 429 before touching the database
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();
// Ejecutar migraciones de forma ordenada
await app.RunModuleMigrationsAsync();
await app.SeedTrainingDataAsync();

// 2. Mapear los endpoints de cada módulo
app.MapAuthEndpoints();
app.MapUserProfileEndpoints();
app.MapTrainingEndpoints();
app.MapBodyMetricsEndpoints();
app.MapNeatEndpoints();
app.MapDashboardEndpoints();
app.MapDeviceIntegrationEndpoints();
app.MapLightWeightMcp(PatAuthenticationHandler.McpReadPolicy);




app.Run();


