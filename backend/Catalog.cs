static class Catalog
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/branches", ListBranches);
        app.MapPost("/branches", CreateBranch);
        app.MapGet("/programs", ListPrograms);
        app.MapPost("/programs", CreateProgram);
        app.MapPatch("/courses/{courseId:int}", ChangeFee);
    }

    private static async Task<IResult> ListBranches(Database database)
    {
        const string sql = """
            SELECT coalesce(json_agg(branch ORDER BY name), '[]')::text
            FROM (
                SELECT id, name, lpad(id::text, 3, '0') AS prefix
                FROM branches
            ) AS branch
            """;

        await using var session = await database.OpenAsync();
        var branches = await session.RequiredAsync<string>(sql);
        return JsonResponse.FromSql(branches);
    }

    private static async Task<IResult> CreateBranch(BranchInput input, Database database)
    {
        var name = Input.Text(input.Name, "branch name");

        await using var session = await database.OpenAsync();
        await session.BeginAsync();

        // Serialize prefix allocation even when two admins create branches at once.
        await session.ExecuteAsync("SELECT pg_advisory_xact_lock(402802)");
        var id = await session.RequiredAsync<int>("SELECT coalesce(max(id), 0) + 1 FROM branches");
        if (id > 999)
        {
            throw new RuleError(409, "All branch receipt prefixes are in use.");
        }

        await session.ExecuteAsync(
            "INSERT INTO branches (id, name) VALUES (@id, @name)",
            ("id", id),
            ("name", name));

        await session.CommitAsync();
        return Results.Json(new { id, name, prefix = id.ToString("D3") }, statusCode: 201);
    }

    private static async Task<IResult> ListPrograms(Database database)
    {
        const string sql = """
            SELECT coalesce(json_agg(program ORDER BY name), '[]')::text
            FROM (
                SELECT
                    programs.id,
                    programs.name,
                    json_agg(
                        json_build_object(
                            'id', courses.id,
                            'name', courses.name,
                            'fee', courses.fee
                        )
                        ORDER BY courses.id
                    ) AS courses
                FROM programs
                JOIN courses ON courses.program_id = programs.id
                GROUP BY programs.id
            ) AS program
            """;

        await using var session = await database.OpenAsync();
        var programs = await session.RequiredAsync<string>(sql);
        return JsonResponse.FromSql(programs);
    }

    private static async Task<IResult> CreateProgram(ProgramInput input, Database database)
    {
        var name = Input.Text(input.Name, "program name");
        var courses = input.Courses;
        if (courses is null || courses.Length is < 1 or > Input.MaxCourses)
        {
            throw new RuleError(422, $"Add 1 to {Input.MaxCourses} courses.");
        }

        var names = courses.Select(course => Input.Text(course?.Name, "course name")).ToArray();
        var fees = courses.Select(course => Input.Fee(course?.Fee)).ToArray();

        await using var session = await database.OpenAsync();
        await session.BeginAsync();

        var id = await session.RequiredAsync<int>(
            "INSERT INTO programs (name) VALUES (@name) RETURNING id",
            ("name", name));

        // Pair names and fees by position and insert the entire course list together.
        await session.ExecuteAsync(
            """
            INSERT INTO courses (program_id, name, fee)
            SELECT @program, name, fee
            FROM unnest(@names::text[], @fees::integer[]) AS course(name, fee)
            """,
            ("program", id),
            ("names", names),
            ("fees", fees));

        await session.CommitAsync();
        return Results.Json(new { id, name }, statusCode: 201);
    }

    private static async Task<IResult> ChangeFee(int courseId, FeeInput input, Database database)
    {
        var fee = Input.Fee(input.Fee);

        await using var session = await database.OpenAsync();
        var updated = await session.ExecuteAsync(
            "UPDATE courses SET fee = @fee WHERE id = @id",
            ("fee", fee),
            ("id", courseId));

        if (updated == 0)
        {
            throw new RuleError(404, "Course not found.");
        }

        return Results.Ok(new { id = courseId, fee });
    }
}
