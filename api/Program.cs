using Maroon1.Api.Configuration;
using Maroon1.Api.Twilio;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);
builder.AddMaroon1Configuration();
builder.AddMaroon1DataServices();

builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.MapGet("/", () => Results.Ok(new
{
    name = "maroon1",
    description = "Central Twilio wrapper and webhook processing API (foundation)",
}));

app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));

if (app.Services.GetService<Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckService>() is not null)
{
    app.MapHealthChecks("/ready", new HealthCheckOptions
    {
        Predicate = check => check.Tags.Contains("ready"),
    });
}

app.MapTwilioWebhooks();

app.Run();

public partial class Program;