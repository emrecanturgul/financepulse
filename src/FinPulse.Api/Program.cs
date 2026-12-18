using System.Globalization;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using FinPulse.Api.Authorization;
using FinPulse.Api.Endpoints;
using FinPulse.Api.ExceptionHandling;
using FinPulse.Api.OpenApi;
using FinPulse.Application;
using FinPulse.Api.Realtime;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Realtime;
using FinPulse.Domain.Enums;
using FinPulse.Infrastructure;
using FinPulse.Infrastructure.Authentication;
using FinPulse.Infrastructure.ExchangeRates;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using Serilog;

// Bootstrap logger: the real one is built from configuration later, so startup failures would otherwise go unlogged.
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // Sinks and levels live in appsettings so they can change per environment without a rebuild.
    builder.Services.AddSerilog((services, configuration) => configuration
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext());

    builder.Services.AddOpenApi(options =>
    {
        options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
        options.AddOperationTransformer<BearerSecurityRequirementTransformer>();
    });

    // Enums travel as names ("Manager"), so the client does not depend on their numeric values.
    builder.Services.ConfigureHttpJsonOptions(options =>
        options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

    // Comes from user-secrets in development; fail at startup rather than on the first query.
    var connectionString = builder.Configuration.GetConnectionString("FinPulse")
        ?? throw new InvalidOperationException("Connection string 'FinPulse' is missing. Set it with dotnet user-secrets.");
    var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();

    builder.Services.AddApplication();
    var evdsOptions = builder.Configuration.GetSection(EvdsOptions.SectionName).Get<EvdsOptions>() ?? new EvdsOptions();
    var ratesOptions = builder.Configuration.GetSection(ExchangeRatesOptions.SectionName).Get<ExchangeRatesOptions>() ?? new ExchangeRatesOptions();
    // Optional: without it rates are served from PostgreSQL only.
    var redisConnectionString = builder.Configuration.GetConnectionString("Redis");
    builder.Services.AddInfrastructure(connectionString, jwtOptions, evdsOptions, ratesOptions, redisConnectionString,
        // The demo ticker rewrites stored rates; only a development host may turn it on.
        demoTickAllowed: builder.Environment.IsDevelopment());
    builder.Services.Configure<LoginThrottleOptions>(builder.Configuration.GetSection(LoginThrottleOptions.SectionName));

    // Second brute-force layer (the per-account login throttle is the first): a per-IP budget for the anonymous
    // auth endpoints, which also caps how much PBKDF2 work (~90 ms per call) one client can make us do.
    var authRateLimit = builder.Configuration.GetSection("Security:AuthRateLimit");
    var authPermitLimit = authRateLimit.GetValue("PermitLimit", 20);
    var authWindow = TimeSpan.FromSeconds(authRateLimit.GetValue("WindowSeconds", 60));
    builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        // Behind a reverse proxy this needs forwarded headers, or every client shares the proxy's address (task 156).
        options.AddPolicy(RateLimitPolicies.Auth, context => RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = authPermitLimit, Window = authWindow, QueueLimit = 0 }));
        options.OnRejected = async (context, cancellationToken) =>
        {
            var http = context.HttpContext;
            // Path only: the IP address is personal data and the warning alone shows the pattern.
            http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("FinPulse.RateLimiting")
                .LogWarning("Rate limit exceeded for {Method} {Path}", http.Request.Method, http.Request.Path);

            if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                http.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);

            await http.RequestServices.GetRequiredService<IProblemDetailsService>().TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = http,
                ProblemDetails = new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Çok fazla istek.",
                    Detail = "Kısa sürede çok fazla istek gönderildi. Lütfen biraz bekleyip tekrar deneyin.",
                },
            });
        };
    });

    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(options =>
        {
            // Keep claim names as issued ("sub", "role") instead of .NET's long legacy claim URIs.
            options.MapInboundClaims = false;
            // "The signature is invalid" in WWW-Authenticate helps a forger more than a client; keep it for debugging only.
            options.IncludeErrorDetails = builder.Environment.IsDevelopment();
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = jwtOptions.Issuer,
                ValidAudience = jwtOptions.Audience,
                IssuerSigningKey = new SymmetricSecurityKey(jwtOptions.GetSigningKeyBytes()),
                // Accept only what we issue; blocks tokens that claim a different algorithm (e.g. "none").
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                NameClaimType = FinPulseClaimTypes.Email,
                RoleClaimType = FinPulseClaimTypes.Role,
                // The default 5 minutes would stretch a 15-minute token to 20.
                ClockSkew = TimeSpan.FromSeconds(30),
            };
            options.Events = new JwtBearerEvents
            {
                // Browsers cannot set headers on a WebSocket upgrade, so SignalR sends the token in the query string.
                // Accepted for hub paths only: anywhere else a token in a URL would end up in logs and proxies.
                OnMessageReceived = context =>
                {
                    var accessToken = context.Request.Query["access_token"];
                    if (!string.IsNullOrEmpty(accessToken) && context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                        context.Token = accessToken;
                    return Task.CompletedTask;
                },
            };
        });
    builder.Services.AddAuthorizationBuilder()
        .AddPolicy(Policies.Manager, policy => policy.RequireRole(nameof(UserRole.Manager)))
        // Secure by default: an endpoint someone forgets to protect still requires a signed-in user.
        .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

    // Enum names on the wire, like the HTTP API; camelCase property names are the SignalR default.
    builder.Services.AddSignalR()
        .AddJsonProtocol(options => options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
    builder.Services.Replace(ServiceDescriptor.Singleton<IRealtimeNotifier, SignalRRealtimeNotifier>());

    builder.Services.AddHttpContextAccessor();
    builder.Services.AddScoped<ICurrentUser, CurrentUser>();

    // Every error response uses the same RFC 9457 shape (with traceId), so the client parses errors one way.
    builder.Services.AddProblemDetails();
    // By default only Development throws for unreadable bodies; Production would answer 400 with an empty body.
    // Throwing everywhere lets BadHttpRequestExceptionHandler give the same answer in every environment.
    builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
    // Handlers are tried in registration order; the catch-all must stay last or it would swallow the specific ones.
    builder.Services.AddExceptionHandler<ValidationExceptionHandler>();
    builder.Services.AddExceptionHandler<AppExceptionHandler>();
    builder.Services.AddExceptionHandler<BadHttpRequestExceptionHandler>();
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

    var app = builder.Build();

    // Outside the exception handler so it logs the final status (400/500), not the raw exception on its way out.
    app.UseSerilogRequestLogging();

    // Catches exceptions thrown by every middleware and endpoint registered after it.
    app.UseExceptionHandler();

    if (app.Environment.IsDevelopment())
    {
        // The API description is public in development; the fallback policy would otherwise hide it.
        app.MapOpenApi().AllowAnonymous();
        // Interactive API docs at /scalar: paste the access token from /api/auth/login into the Bearer field.
        app.MapScalarApiReference(options => options
            .WithTitle("FinPulse API")
            .AddPreferredSecuritySchemes(BearerSecuritySchemeTransformer.SchemeName))
            .AllowAnonymous();
    }

    // Browsers then refuse plain HTTP for this host, closing the window before the first redirect. Skipped in development,
    // where it would stick to localhost for every other project too.
    if (!app.Environment.IsDevelopment())
        app.UseHsts();

    app.UseHttpsRedirection();

    app.UseRateLimiter();

    // Authentication reads the token and sets the user; authorization then decides if that user may continue.
    app.UseAuthentication();
    app.UseAuthorization();

    app.MapAuthEndpoints();
    app.MapUserEndpoints();
    app.MapCompanyEndpoints();
    app.MapCashPlanningEndpoints();
    app.MapCategoryEndpoints();
    app.MapTransactionEndpoints();
    app.MapExchangeRateEndpoints();
    app.MapCpiEndpoints();
    app.MapFxPositionEndpoints();
    app.MapReportEndpoints();
    app.MapBudgetEndpoints();
    app.MapCounterpartyEndpoints();
    app.MapInvoiceEndpoints();

    // Query strings are never logged: UseSerilogRequestLogging writes the path only, and Microsoft.AspNetCore stays at
    // Warning, so the access_token of a hub request does not reach the logs (LogLeakTests proves it).
    app.MapHub<FinanceHub>("/hubs/finance").RequireAuthorization();

    app.Run();
}
// dotnet-ef stops the host on purpose with HostAbortedException; that is not a crash.
catch (Exception exception) when (exception is not HostAbortedException)
{
    Log.Fatal(exception, "Application terminated unexpectedly");
}
finally
{
    // Sinks buffer writes; without a flush the last lines (often the crash reason) are lost.
    Log.CloseAndFlush();
}
