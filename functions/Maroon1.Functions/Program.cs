using Maroon1.Agent;
using Maroon1.Configuration;
using Maroon1.Functions.Auth;
using Maroon1.Functions.Chat;
using Maroon1.Functions.Twilio;
using Maroon1.Persistence;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = FunctionsApplication.CreateBuilder(args);

builder.ConfigureFunctionsWebApplication();
builder.UseMiddleware<WebCorsMiddleware>();
builder.Configuration.AddMaroon1Configuration();

builder.Services.Configure<AuthOptions>(builder.Configuration.GetSection(AuthOptions.SectionName));
builder.Services.Configure<WebCorsOptions>(builder.Configuration.GetSection(WebCorsOptions.SectionName));
builder.Services.Configure<ChatOptions>(builder.Configuration.GetSection(ChatOptions.SectionName));
builder.Services.Configure<TwilioOptions>(builder.Configuration.GetSection(TwilioOptions.SectionName));
builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddMaroon1Persistence();
builder.Services.AddMaroon1DatabaseMigrations();
builder.Services.AddMaroon1Agent(builder.Configuration);
builder.Services.AddHttpClient<ISmsSender, TwilioSmsSender>();
builder.Services.AddSingleton<AgentChatService>();
builder.Services.AddSingleton<IChatAgentTurnQueue, StorageChatAgentTurnQueue>();
builder.Services.AddSingleton<SmsInboundProcessor>();

builder.Build().Run();
