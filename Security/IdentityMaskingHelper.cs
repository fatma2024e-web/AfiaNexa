using System.Text.RegularExpressions;

namespace MediLink.Security;

public static partial class IdentityMaskingHelper
{
    public static string Mask(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "غير مسجل";
        }

        var trimmed = value.Trim();
        var dashIndex = trimmed.IndexOf('-');
        if (dashIndex > 0 && dashIndex < trimmed.Length - 2)
        {
            var prefix = trimmed[..(dashIndex + 1)];
            var suffix = trimmed[(dashIndex + 1)..];
            if (suffix.Length <= 4)
            {
                return $"{prefix}{new string('*', Math.Max(2, suffix.Length - 2))}{suffix[^2..]}";
            }

            return $"{prefix}****-{suffix[^4..]}";
        }

        if (trimmed.Length <= 4)
        {
            return new string('*', trimmed.Length);
        }

        return $"{new string('*', trimmed.Length - 4)}{trimmed[^4..]}";
    }

    public static bool LooksLikeNationalId(string? rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue)) return false;
        var trimmed = rawValue.Trim();
        return DigitsFourteenRegex().IsMatch(trimmed) || EmbeddedFourteenDigitsRegex().IsMatch(trimmed);
    }

    public static bool TryNormalizeSyntheticId(string? rawValue, out string normalized, out string? error)
    {
        normalized = string.Empty;
        error = null;

        if (string.IsNullOrWhiteSpace(rawValue))
        {
            error = "الرمز التعريفي التجريبي مطلوب (مثال: SJ-1001 أو HV-2001).";
            return false;
        }

        var candidate = rawValue.Trim().ToUpperInvariant();

        if (DigitsFourteenRegex().IsMatch(candidate) || EmbeddedFourteenDigitsRegex().IsMatch(candidate))
        {
            error = "ممنوع إدخال أرقام قومية حقيقية (14 رقماً). استخدم رمزاً تعريفياً تجريبياً فقط مثل SJ-1001 أو HV-2001.";
            return false;
        }

        if (!SyntheticPatternRegex().IsMatch(candidate))
        {
            error = "استخدم صيغة رمز تعريفي تجريبي واضحة مثل SJ-1001 أو HV-2001 (حروف ثم شرطة ثم أرقام/حروف).";
            return false;
        }

        normalized = candidate;
        return true;
    }

    [GeneratedRegex(@"^\d{14}$")]
    private static partial Regex DigitsFourteenRegex();

    [GeneratedRegex(@"\d{14}")]
    private static partial Regex EmbeddedFourteenDigitsRegex();

    [GeneratedRegex(@"^[A-Z]{2,5}-[A-Z0-9-]{3,24}$")]
    private static partial Regex SyntheticPatternRegex();
}
