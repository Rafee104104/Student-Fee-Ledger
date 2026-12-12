using System.Text.Json.Nodes;

static class Students
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/students", Search);
        app.MapGet("/students/{studentId:int}", Details);
    }

    private static async Task<IResult> Search(string? q, Database database)
    {
        const string sql = """
            SELECT coalesce(json_agg(balance ORDER BY id DESC), '[]')::text
            FROM balances AS balance
            WHERE strpos(lower(name), lower(@query)) > 0
               OR strpos(mobile, @query) > 0
            """;

        await using var session = await database.OpenAsync();
        var students = await session.RequiredAsync<string>(sql, ("query", q?.Trim() ?? ""));
        return JsonResponse.FromSql(students);
    }

    private static async Task<IResult> Details(int studentId, Database database, LineCache cache)
    {
        var key = $"ledger:{database.CacheNamespace}:lines:v1:{studentId}";
        var cachedLines = await cache.ReadAsync(key);

        string ledger;
        string courses;
        await using (var session = await database.OpenAsync())
        {
            ledger = await ReadLedger(session, studentId);
            courses = cachedLines ?? await ReadCourses(session, studentId);
        }

        // Release the PostgreSQL connection before waiting for Redis.
        if (cachedLines is null)
        {
            await cache.WriteAsync(key, courses);
        }

        var student = JsonNode.Parse(ledger)!.AsObject();
        student["courses"] = JsonNode.Parse(courses);
        return Results.Json(student);
    }

    private static async Task<string> ReadLedger(Session session, int studentId)
    {
        // One PostgreSQL statement gives the balance and receipt history the same snapshot.
        const string sql = """
            WITH receipts AS (
                SELECT
                    payment.id,
                    payment.branch_id AS "branchId",
                    branch.name AS branch,
                    payment.receipt,
                    payment.amount,
                    payment.received_at AS "receivedAt",
                    reversal.reversed_at AS "reversedAt",
                    reversal.reason
                FROM payments AS payment
                JOIN branches AS branch ON branch.id = payment.branch_id
                LEFT JOIN reversals AS reversal ON reversal.payment_id = payment.id
                WHERE payment.student_id = @id
            ),
            history AS (
                SELECT jsonb_agg(receipts ORDER BY "receivedAt" DESC, id DESC) AS payments
                FROM receipts
            )
            SELECT (
                to_jsonb(balance)
                || jsonb_build_object('payments', coalesce(history.payments, '[]'))
            )::text
            FROM balances AS balance
            CROSS JOIN history
            WHERE balance.id = @id
            """;

        var ledger = await session.ScalarAsync(sql, ("id", studentId));
        return ledger as string ?? throw new RuleError(404, "Student not found.");
    }

    private static Task<string> ReadCourses(Session session, int studentId)
    {
        const string sql = """
            SELECT coalesce(json_agg(course ORDER BY "courseId"), '[]')::text
            FROM (
                SELECT
                    course_id AS "courseId",
                    course_name AS name,
                    fee,
                    discount,
                    fee - discount AS payable
                FROM enrollment_lines
                WHERE student_id = @id
            ) AS course
            """;

        return session.RequiredAsync<string>(sql, ("id", studentId));
    }
}
