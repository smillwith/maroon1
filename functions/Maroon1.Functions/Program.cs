using Maroon1.Agent;
using Maroon1.Configuration;
using Maroon1.Persistence;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.Hosting;

var builder = FunctionsApplication.CreateBuilder(args);

builder.ConfigureFunctionsWebApplication();

builder.Configuration.AddMaroon1Configuration();
builder.Services.AddMaroon1Persistence();
builder.Services.AddMaroon1Agent(builder.Configuration);

builder.Build().Run();