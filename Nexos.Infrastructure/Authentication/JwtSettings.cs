using System.Globalization;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Nexos.Infrastructure.Authentication;

public sealed class JwtSettings
{
    public const string SigningKeyEnvironmentVariable = "NEXOS_JWT_KEY";
    public const string ExpirationMinutesEnvironmentVariable = "NEXOS_JWT_EXPIRES_MINUTES";
    public const string IssuerEnvironmentVariable = "NEXOS_JWT_ISSUER";
    public const string AudienceEnvironmentVariable = "NEXOS_JWT_AUDIENCE";

    private JwtSettings(
        SymmetricSecurityKey signingKey,
        string issuer,
        string audience,
        TimeSpan tokenLifetime)
    {
        SigningKey = signingKey;
        Issuer = issuer;
        Audience = audience;
        TokenLifetime = tokenLifetime;
    }

    public SymmetricSecurityKey SigningKey { get; }

    public string Issuer { get; }

    public string Audience { get; }

    public TimeSpan TokenLifetime { get; }

    public static JwtSettings LoadFromEnvironment()
    {
        string? key = Environment.GetEnvironmentVariable(SigningKeyEnvironmentVariable);

        if (string.IsNullOrWhiteSpace(key) || Encoding.UTF8.GetByteCount(key) < 32)
        {
            throw new InvalidOperationException(
                $"{SigningKeyEnvironmentVariable} must contain at least 32 UTF-8 bytes.");
        }

        string? expirationValue = Environment.GetEnvironmentVariable(
            ExpirationMinutesEnvironmentVariable);
        int expirationMinutes = 60;

        if (expirationValue is not null
            && (!int.TryParse(
                    expirationValue,
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out expirationMinutes)
                || expirationMinutes is < 1 or > 1440))
        {
            throw new InvalidOperationException(
                $"{ExpirationMinutesEnvironmentVariable} must be between 1 and 1440.");
        }

        string issuer = Environment.GetEnvironmentVariable(IssuerEnvironmentVariable) ?? "Nexos";
        string audience = Environment.GetEnvironmentVariable(AudienceEnvironmentVariable)
            ?? "Nexos.Client";

        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience))
        {
            throw new InvalidOperationException("JWT issuer and audience cannot be empty.");
        }

        return new JwtSettings(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            issuer,
            audience,
            TimeSpan.FromMinutes(expirationMinutes));
    }
}
