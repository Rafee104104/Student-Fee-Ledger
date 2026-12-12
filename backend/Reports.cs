using System.Globalization;

static class Reports
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/branches/{branchId:int}/collections", DailyCollection);
        app.MapGet("/branches/{branchId:int}/dues", BranchDues);
    }

    private static async Task<IResult> DailyCollection(
        int branchId,
        string? date,
        Database database)
    {
        var validDate = DateOnly.TryParseExact(
            date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day);

        if (!validDate)
        {
            throw new RuleError(422, "Choose a date in YYYY-MM-DD format.");
        }

        // Compute the two local midnights once. An event at the next midnight
        // belongs to the next report, even on a server configured for UTC.
        const string sql = """
            WITH bounds AS (
                SELECT
                    @day::timestamp AT TIME ZONE 'Asia/Dhaka' AS starts_at,
                    (@day::date + 1)::timestamp AT TIME ZONE 'Asia/Dhaka' AS ends_at
            ),
            daily AS (
                SELECT
                    entry.payment_id AS "paymentId",
                    entry.receipt,
                    student.name AS student,
                    entry.kind,
                    entry.amount,
                    entry.event_time AS "eventTime",
                    entry.reason
                FROM collection_events AS entry
                JOIN students AS student ON student.id = entry.student_id
                CROSS JOIN bounds
                WHERE entry.branch_id = @branch
                  AND entry.event_time >= bounds.starts_at
                  AND entry.event_time < bounds.ends_at
            ),
            totals AS (
                SELECT
                    coalesce(sum(amount) FILTER (WHERE kind = 'Payment'), 0) AS gross,
                    coalesce(sum(-amount) FILTER (WHERE kind = 'Reversal'), 0) AS reversed,
                    coalesce(sum(amount), 0) AS net,
                    coalesce(
                        json_agg(daily ORDER BY "eventTime", "paymentId", kind),
                        '[]'
                    ) AS entries
                FROM daily
            )
            SELECT json_build_object(
                'branchId', branches.id,
                'branch', branches.name,
                'date', @day::date,
                'gross', totals.gross,
                'reversed', totals.reversed,
                'net', totals.net,
                'entries', totals.entries
            )::text
            FROM branches
            CROSS JOIN totals
            WHERE branches.id = @branch
            """;

        await using var session = await database.OpenAsync();
        var report = await session.ScalarAsync(sql, ("branch", branchId), ("day", day));
        return JsonResponse.FromSql((string?)report);
    }

    private static async Task<IResult> BranchDues(int branchId, Database database)
    {
        const string sql = """
            WITH by_program AS (
                SELECT "programId", program, count(*) AS students, sum(due) AS due
                FROM balances
                WHERE "branchId" = @branch
                GROUP BY "programId", program
            )
            SELECT json_build_object(
                'branchId', branches.id,
                'totalDue', coalesce((SELECT sum(due) FROM by_program), 0),
                'programs', coalesce((
                    SELECT json_agg(by_program ORDER BY program) FROM by_program
                ), '[]')
            )::text
            FROM branches
            WHERE branches.id = @branch
            """;

        await using var session = await database.OpenAsync();
        var report = await session.ScalarAsync(sql, ("branch", branchId));
        return JsonResponse.FromSql((string?)report);
    }
}
