using Maroon1.Configuration;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddMaroon1Configuration();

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

app.Run();

public partial class Program;