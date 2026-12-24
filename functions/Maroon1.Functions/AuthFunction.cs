using Maroon1.Functions.Auth;
using Maroon1.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Maroon1.Functions;

public class AuthFunction(
    ISubscriberRepository subscribers,
    ISqlConnectionFactory sqlConnectionFactory,
    JwtTokenService jwtTokenService,
    IOptions<AuthOptions> authOptions,
    ILogger<AuthFunction> logger)
{
    private readonly PasswordHasher<Subscriber> _passwordHasher = new();
    private readonly AuthOptions _authOptions = authOptions.Value;

    [Function("AuthRegister")]
    public async Task<IActionResult> Register(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "auth/register")] HttpRequest req,
        CancellationToken cancellationToken)
    {
        var gate = Gate();
        if (gate is not null)
        {
            return gate;
        }

        var body = await req.ReadFromJsonAsync<AuthCredentialsRequest>(cancellationToken);
        if (!TryValidateCredentials(body, out var phone, out var password, out var error))
        {
            return error;
        }

        var subscriber = new Subscriber
        {
            PhoneNumber = phone,
            DisplayName = null,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };
        subscriber.PasswordHash = _passwordHasher.HashPassword(subscriber, password);
        subscriber.MessageProtectionKey = MessageProtectionKeyGenerator.CreateBase64();

        try
        {
            subscriber.Id = await subscribers.InsertAsync(subscriber, cancellationToken);
        }
        catch (SubscriberPhoneConflictException)
        {
            return new ConflictObjectResult(new AuthErrorResponse
            {
                Error = "phone_taken",
                Message = "A subscriber already exists for this phone number.",
            });
        }

        var token = jwtTokenService.CreateToken(subscriber);
        logger.LogInformation("Subscriber registered. SubscriberId={SubscriberId}", subscriber.Id);
        return new ObjectResult(new AuthTokenResponse
        {
            SubscriberId = subscriber.Id,
            Token = token,
            LastChatAgentId = subscriber.LastChatAgentId,
            MessageProtectionKey = subscriber.MessageProtectionKey,
        })
        {
            StatusCode = StatusCodes.Status201Created,
        };
    }

    [Function("AuthLogin")]
    public async Task<IActionResult> Login(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "auth/login")] HttpRequest req,
        CancellationToken cancellationToken)
    {
        var gate = Gate();
        if (gate is not null)
        {
            return gate;
        }

        var body = await req.ReadFromJsonAsync<AuthCredentialsRequest>(cancellationToken);
        if (!TryValidateCredentials(body, out var phone, out var password, out var error))
        {
            return error;
        }

        var subscriber = await subscribers.GetByPhoneAsync(phone, cancellationToken);
        if (subscriber is null || !subscriber.IsActive)
        {
            return Unauthorized();
        }

        var verify = _passwordHasher.VerifyHashedPassword(subscriber, subscriber.PasswordHash, password);
        if (verify == PasswordVerificationResult.Failed)
        {
            return Unauthorized();
        }

        var messageKey = await subscribers.EnsureMessageProtectionKeyAsync(subscriber.Id, cancellationToken);
        var token = jwtTokenService.CreateToken(subscriber);
        return new OkObjectResult(new AuthTokenResponse
        {
            SubscriberId = subscriber.Id,
            Token = token,
            LastChatAgentId = subscriber.LastChatAgentId,
            MessageProtectionKey = messageKey,
        });
    }

    [Function("AuthMessageKey")]
    public async Task<IActionResult> GetMessageKey(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "auth/message-key")] HttpRequest req,
        CancellationToken cancellationToken)
    {
        var gate = Gate();
        if (gate is not null)
        {
            return gate;
        }

        var header = req.Headers.Authorization.ToString();
        if (!jwtTokenService.TryReadSubscriberId(header, out var subscriberId))
        {
            return Unauthorized();
        }

        var subscriber = await subscribers.GetByIdAsync(subscriberId, cancellationToken);
        if (subscriber is null || !subscriber.IsActive)
        {
            return Unauthorized();
        }

        var messageKey = await subscribers.EnsureMessageProtectionKeyAsync(subscriberId, cancellationToken);
        if (string.IsNullOrWhiteSpace(messageKey))
        {
            return new ObjectResult(new AuthErrorResponse
            {
                Error = "message_key_unavailable",
                Message = "Message protection key could not be loaded.",
            })
            {
                StatusCode = StatusCodes.Status503ServiceUnavailable,
            };
        }

        return new OkObjectResult(new AuthMessageKeyResponse { MessageProtectionKey = messageKey });
    }

    private IActionResult? Gate()
    {
        if (!sqlConnectionFactory.IsConfigured)
        {
            return new ObjectResult(new AuthErrorResponse
            {
                Error = "sql_not_configured",
                Message = "Set ConnectionStrings:Maroon1.",
            })
            {
                StatusCode = StatusCodes.Status503ServiceUnavailable,
            };
        }

        if (!jwtTokenService.IsConfigured)
        {
            return new ObjectResult(new AuthErrorResponse
            {
                Error = "auth_not_configured",
                Message = "Set Auth:JwtSigningKey in App Configuration (at least 32 characters; replace TBD).",
            })
            {
                StatusCode = StatusCodes.Status503ServiceUnavailable,
            };
        }

        return null;
    }

    private bool TryValidateCredentials(
        AuthCredentialsRequest? body,
        out string phone,
        out string password,
        out IActionResult error)
    {
        phone = "";
        password = body?.Password?.Trim() ?? "";
        error = new BadRequestObjectResult(new AuthErrorResponse());

        if (!PhoneNumbers.TryNormalize(body?.PhoneNumber, out phone))
        {
            error = new BadRequestObjectResult(new AuthErrorResponse
            {
                Error = "invalid_phone",
                Message = "phoneNumber must be E.164 (e.g. +15551234567).",
            });
            return false;
        }

        if (password.Length < _authOptions.MinimumPasswordLength)
        {
            error = new BadRequestObjectResult(new AuthErrorResponse
            {
                Error = "invalid_password",
                Message = $"Password must be at least {_authOptions.MinimumPasswordLength} characters.",
            });
            return false;
        }

        return true;
    }

    private static IActionResult Unauthorized() =>
        new ObjectResult(new AuthErrorResponse
        {
            Error = "invalid_credentials",
            Message = "Phone number or password is incorrect.",
        })
        {
            StatusCode = StatusCodes.Status401Unauthorized,
        };
}
