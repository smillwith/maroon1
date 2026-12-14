using System.Text.RegularExpressions;

namespace Maroon1.Functions.Auth;

public static partial class PhoneNumbers
{
    [GeneratedRegex(@"^\+[1-9]\d{7,14}$")]
    private static partial Regex E164();

    public static bool TryNormalize(string? value, out string phone)
    {
        phone = "";
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var compact = value.Trim().Replace(" ", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal);
        if (!E164().IsMatch(compact))
        {
            return false;
        }

        phone = compact;
        return true;
    }
}
