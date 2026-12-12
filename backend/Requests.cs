record BranchInput(string? Name);
record CourseInput(string? Name, int? Fee);
record ProgramInput(string? Name, CourseInput?[]? Courses);
record FeeInput(int? Fee);

record StudentInput(
    string? Name,
    string? Mobile,
    int BranchId,
    int ProgramId,
    int[]? CourseIds,
    decimal? DiscountPercent);

record PaymentInput(int BranchId, int? Amount, string? ReceivedAt);
record ReversalInput(string? Reason);

static class Input
{
    public const int MaxCourses = 100;
    private const int MaxFee = 10_000_000;

    public static string Text(string? raw, string field, int limit = 120)
    {
        var value = raw?.Trim();
        if (string.IsNullOrEmpty(value) || value.Length > limit || value.Contains('\0'))
        {
            throw new RuleError(422, $"Enter {field} (1 to {limit} characters).");
        }

        return value;
    }

    public static int Fee(int? fee)
    {
        if (fee is null or < 0 or > MaxFee)
        {
            throw new RuleError(422, "Fee must be a whole number between 0 and 10,000,000.");
        }

        return fee.Value;
    }
}
