using System.Globalization;
using System.Text.RegularExpressions;

static class PaymentTime
{
    private static readonly TimeZoneInfo Dhaka = TimeZoneInfo.FindSystemTimeZoneById("Asia/Dhaka");
    private const string TimestampPattern =
        @"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(:\d{2}(\.\d{1,7})?)?(?<offset>Z|[+-]\d{2}:\d{2})?$";

    public static DateTime? ParseUtc(string? receivedAt)
    {
        if (receivedAt is null)
        {
            return null;
        }

        var timestamp = Regex.Match(receivedAt, TimestampPattern);
        if (!timestamp.Success)
        {
            throw new RuleError(422, "Use a date and time such as 2026-12-10T14:30:00+06:00.");
        }

        var culture = CultureInfo.InvariantCulture;
        if (timestamp.Groups["offset"].Success)
        {
            if (DateTimeOffset.TryParse(receivedAt, culture, DateTimeStyles.None, out var instant))
            {
                return instant.UtcDateTime;
            }

            throw new RuleError(422, "Invalid payment date, time or UTC offset.");
        }

        // The cashier's datetime-local field represents Dhaka time on every device.
        if (!DateTime.TryParse(receivedAt, culture, DateTimeStyles.None, out var localTime)
            || Dhaka.IsInvalidTime(localTime)
            || Dhaka.IsAmbiguousTime(localTime))
        {
            throw new RuleError(
                422, "Invalid or ambiguous Dhaka time. Check the date and UTC offset.");
        }

        return TimeZoneInfo.ConvertTimeToUtc(localTime, Dhaka);
    }
}
