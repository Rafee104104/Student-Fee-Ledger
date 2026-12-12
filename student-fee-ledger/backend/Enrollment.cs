using System.Text.RegularExpressions;

static class Enrollment
{
    public static void Map(WebApplication app)
    {
        app.MapPost("/students", Admit);
    }

    private static async Task<IResult> Admit(StudentInput input, Database database)
    {
        var name = Input.Text(input.Name, "student name");
        var mobile = Input.Text(input.Mobile, "mobile number", 16);
        if (!Regex.IsMatch(mobile, @"^\+?[0-9]{7,15}$"))
        {
            throw new RuleError(422, "Enter 7–15 mobile digits, optionally starting with +.");
        }

        var courseIds = ValidateCourses(input.CourseIds);
        var discountPercent = input.DiscountPercent ?? 0m;
        if (discountPercent is < 0 or > 100 || discountPercent.Scale > 2)
        {
            throw new RuleError(422, "Discount must be 0–100 with up to two decimal places.");
        }

        await using var session = await database.OpenAsync();
        await session.BeginAsync();

        var studentId = await session.RequiredAsync<int>(
            """
            INSERT INTO students (name, mobile, branch_id, program_id, discount_percent)
            VALUES (@name, @mobile, @branch, @program, @percent)
            RETURNING id
            """,
            ("name", name),
            ("mobile", mobile),
            ("branch", input.BranchId),
            ("program", input.ProgramId),
            ("percent", discountPercent));

        await SaveFeeSnapshot(session, studentId, input.ProgramId, courseIds, discountPercent);

        var student = await session.RequiredAsync<string>(
            "SELECT row_to_json(balance)::text FROM balances AS balance WHERE id = @id",
            ("id", studentId));

        await session.CommitAsync();
        return JsonResponse.FromSql(student, 201);
    }

    private static int[] ValidateCourses(int[]? courseIds)
    {
        if (courseIds is null || courseIds.Length is < 1 or > Input.MaxCourses)
        {
            throw new RuleError(422, $"Select between 1 and {Input.MaxCourses} courses.");
        }

        if (courseIds.Distinct().Count() != courseIds.Length)
        {
            throw new RuleError(422, "Select each course only once.");
        }

        return courseIds;
    }

    private static async Task SaveFeeSnapshot(
        Session session,
        int studentId,
        int programId,
        int[] courseIds,
        decimal discountPercent)
    {
        // Round once for the entire admission. Give any remaining taka to the
        // courses with the largest fractions, breaking ties by course ID.
        const string sql = """
            WITH selected_courses AS (
                SELECT id, name, fee, fee * @percent / 100 AS exact_discount
                FROM courses
                WHERE program_id = @program AND id = ANY(@ids)
            ),
            allocations AS (
                SELECT
                    id, name, fee,
                    floor(exact_discount)::integer AS base_discount,
                    round(sum(exact_discount) OVER ())
                        - sum(floor(exact_discount)) OVER () AS remaining_taka,
                    row_number() OVER (
                        ORDER BY exact_discount - floor(exact_discount) DESC, id
                    ) AS priority
                FROM selected_courses
            )
            INSERT INTO enrollment_lines (student_id, course_id, course_name, fee, discount)
            SELECT
                @student,
                id,
                name,
                fee,
                base_discount + CASE WHEN priority <= remaining_taka THEN 1 ELSE 0 END
            FROM allocations
            """;

        var inserted = await session.ExecuteAsync(
            sql,
            ("percent", discountPercent),
            ("program", programId),
            ("ids", courseIds),
            ("student", studentId));

        if (inserted != courseIds.Length)
        {
            throw new RuleError(422, "Each selected course must belong to this program.");
        }
    }
}
