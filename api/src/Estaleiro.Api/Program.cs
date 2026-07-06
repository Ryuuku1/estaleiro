using System.Globalization;
using System.Reflection;
using Estaleiro.Api.Auth;
using Estaleiro.Api.Endpoints;
using Estaleiro.Api.ErrorHandling;
using Estaleiro.Api.Middleware;
using Estaleiro.Api.Options;
using Estaleiro.Application;
using Estaleiro.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // Render injects PORT; locally we default to 5000 (§6.1 env matrix).
    var port = Environment.GetEnvironmentVariable("PORT") ?? "5000";
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

    // --- Logging: Serilog, structured, to stdout (NFR-8; Render reads log streams). ---
    builder.Host.UseSerilog((context, loggerConfiguration) =>
    {
        loggerConfiguration
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
            .Enrich.FromLogContext();
        if (context.HostingEnvironment.IsDevelopment())
        {
            loggerConfiguration.WriteTo.Console(formatProvider: CultureInfo.InvariantCulture);
        }
        else
        {
            loggerConfiguration.WriteTo.Console(new CompactJsonFormatter());
        }
    });

    // --- Config-bound options, validated at startup (fail fast on missing env). ---
    builder.Services.AddOptions<SupabaseOptions>()
        .BindConfiguration(SupabaseOptions.SectionName)
        .ValidateDataAnnotations()
        .ValidateOnStart();
    builder.Services.AddOptions<CorsSettings>()
        .BindConfiguration(CorsSettings.SectionName)
        .ValidateDataAnnotations()
        .ValidateOnStart();

    // --- AuthN: Supabase asymmetric JWTs (ES256 via JWKS), pure resource server (§6). ---
    // Metadata/JWKS are fetched lazily on the first token validation, never at startup, so the
    // API boots and serves /health without Supabase running.
    builder.Services
        .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer();
    builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
        .Configure<IOptions<SupabaseOptions>, IHostEnvironment>((jwt, supabaseOptions, environment) =>
        {
            var supabase = supabaseOptions.Value;
            jwt.MetadataAddress = $"{supabase.Issuer.TrimEnd('/')}/.well-known/openid-configuration";
            jwt.RequireHttpsMetadata = environment.IsProduction();
            jwt.TokenValidationParameters = new TokenValidationParameters
            {
                // Pinned explicitly — known discovery quirk with custom domains (§6).
                ValidIssuer = supabase.Issuer,
                ValidAudience = supabase.Audience,
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
            };
        });
    builder.Services.AddSingleton<IClaimsTransformation, SupabaseClaimsTransformer>();

    // --- AuthZ: Admin ⊇ Planner ⊇ Viewer; everything requires auth unless opted out. ---
    builder.Services.AddAuthorization(options =>
    {
        AuthorizationPolicies.Configure(options);
        options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
    });

    // --- CORS: exact-origin allowlist from config (§6.1); bearer tokens, no credentials. ---
    var corsSettings = builder.Configuration.GetSection(CorsSettings.SectionName).Get<CorsSettings>()
        ?? new CorsSettings();
    builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
        policy.WithOrigins(corsSettings.AllowedOrigins).AllowAnyHeader().AllowAnyMethod()));

    // --- Errors: RFC 9457 ProblemDetails for every unhandled exception. ---
    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

    // --- OpenAPI (built-in 3.1) in Development only. ---
    builder.Services.AddOpenApi();

    // --- Layers (§9 composition root). ---
    builder.Services.AddEstaleiroApplication();
    builder.Services.AddEstaleiroInfrastructure(builder.Configuration);

    var app = builder.Build();

    app.UseExceptionHandler();
    app.UseSerilogRequestLogging();
    app.UseCors();
    app.UseAuthentication();
    app.UseAuthorization();
    app.UseMiddleware<ProfileProvisioningMiddleware>();

    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi().AllowAnonymous();
    }

    var version = typeof(Program).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? typeof(Program).Assembly.GetName().Version?.ToString()
        ?? "unknown";
    app.MapGet("/health", () => Results.Ok(new HealthResponse("ok", version)))
        .AllowAnonymous();

    app.MapEstaleiroApi();

    app.Run();
}
catch (Exception exception) when (exception is not HostAbortedException)
{
    Log.Fatal(exception, "Estaleiro API terminated unexpectedly.");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

/// <summary>Payload of the anonymous <c>GET /health</c> endpoint (Render health checks).</summary>
internal sealed record HealthResponse(string Status, string Version);
