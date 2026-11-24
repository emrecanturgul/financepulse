using FinPulse.Api.ExceptionHandling;
using FinPulse.Application;
using FinPulse.Infrastructure;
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

    // Add services to the container.
    // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
    builder.Services.AddOpenApi();

    // Comes from user-secrets in development; fail at startup rather than on the first query.
    var connectionString = builder.Configuration.GetConnectionString("FinPulse")
        ?? throw new InvalidOperationException("Connection string 'FinPulse' is missing. Set it with dotnet user-secrets.");
    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(connectionString);

    // Every error response uses the same RFC 9457 shape (with traceId), so the client parses errors one way.
    builder.Services.AddProblemDetails();
    // Handlers are tried in registration order; the catch-all must stay last or it would swallow validation errors.
    builder.Services.AddExceptionHandler<ValidationExceptionHandler>();
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

    var app = builder.Build();

    // Outside the exception handler so it logs the final status (400/500), not the raw exception on its way out.
    app.UseSerilogRequestLogging();

    // Catches exceptions thrown by every middleware and endpoint registered after it.
    app.UseExceptionHandler();

    // Configure the HTTP request pipeline.
    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
    }

    app.UseHttpsRedirection();

    var summaries = new[]
    {
        "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
    };

    app.MapGet("/weatherforecast", () =>
    {
        var forecast =  Enumerable.Range(1, 5).Select(index =>
            new WeatherForecast
            (
                DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
                Random.Shared.Next(-20, 55),
                summaries[Random.Shared.Next(summaries.Length)]
            ))
            .ToArray();
        return forecast;
    })
    .WithName("GetWeatherForecast");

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

record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}
