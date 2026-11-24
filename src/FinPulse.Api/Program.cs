using FinPulse.Api.ExceptionHandling;
using FinPulse.Application;
using FinPulse.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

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

// First in the pipeline so it catches exceptions thrown by every middleware and endpoint after it.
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

record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}
