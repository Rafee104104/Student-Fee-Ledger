static class Journal
{
    public static void Map(WebApplication app)
    {
        app.MapPost("/students/{studentId:int}/payments", Pay);
        app.MapPost("/payments/{paymentId:long}/reversal", Reverse);
    }

    private static async Task<IResult> Pay(
        int studentId,
        PaymentInput input,
        HttpRequest request,
        Database database)
    {
        if (input.Amount is null or <= 0)
        {
            throw new RuleError(422, "Enter a positive whole-taka amount.");
        }

        var amount = input.Amount.Value;
        var receivedAt = PaymentTime.ParseUtc(input.ReceivedAt);
        var requestId = ReadRequestId(request);

        // A blank time stays blank in the signature, even when the client retries later.
        var signature = FormattableString.Invariant(
            $"{input.BranchId}|{amount}|{receivedAt?.Ticks}");

        await using var session = await database.OpenAsync();
        await session.BeginAsync();
        await LockStudent(session, studentId);

        // Check for a retry before enforcing the new, possibly lower, balance.
        var previous = await FindPreviousPayment(session, studentId, requestId, signature);
        if (previous is not null)
        {
            await session.CommitAsync();
            return JsonResponse.FromSql(previous);
        }

        var now = await session.RequiredAsync<DateTime>("SELECT clock_timestamp()");
        if (receivedAt.HasValue && receivedAt.Value > now)
        {
            throw new RuleError(422, "Payment time cannot be in the future.");
        }

        var due = await session.RequiredAsync<long>(
            "SELECT due FROM balances WHERE id = @id",
            ("id", studentId));

        if (amount > due)
        {
            throw new RuleError(422, $"Amount exceeds the remaining due of {due} taka.");
        }

        var receipt = await AllocateReceipt(session, input.BranchId);
        var payment = await session.RequiredAsync<string>(
            """
            INSERT INTO payments (
                student_id, branch_id, receipt, amount, received_at, request_id, request_signature
            )
            VALUES (@student, @branch, @receipt, @amount, @time, @request, @signature)
            RETURNING json_build_object(
                'id', id,
                'receipt', receipt,
                'amount', amount,
                'receivedAt', received_at
            )::text
            """,
            ("student", studentId),
            ("branch", input.BranchId),
            ("receipt", receipt),
            ("amount", amount),
            ("time", receivedAt ?? now),
            ("request", requestId),
            ("signature", signature));

        await session.CommitAsync();
        return JsonResponse.FromSql(payment, 201);
    }

    private static async Task<IResult> Reverse(
        long paymentId,
        ReversalInput input,
        Database database)
    {
        var reason = Input.Text(input.Reason, "a reversal reason", 500);

        await using var session = await database.OpenAsync();
        await session.BeginAsync();

        var owner = await session.ScalarAsync(
            "SELECT student_id FROM payments WHERE id = @id",
            ("id", paymentId));

        if (owner is not int studentId)
        {
            throw new RuleError(404, "Payment not found.");
        }

        await LockStudent(session, studentId);

        var reversal = await session.ScalarAsync(
            """
            INSERT INTO reversals (payment_id, reason)
            VALUES (@payment, @reason)
            ON CONFLICT (payment_id) DO NOTHING
            RETURNING json_build_object(
                'paymentId', payment_id,
                'reason', reason,
                'reversedAt', reversed_at
            )::text
            """,
            ("payment", paymentId),
            ("reason", reason));

        if (reversal is null)
        {
            throw new RuleError(409, "This payment was already reversed.");
        }

        await session.CommitAsync();
        return JsonResponse.FromSql((string)reversal, 201);
    }

    private static async Task LockStudent(Session session, int studentId)
    {
        // Both operations take this lock. Read the balance in a later statement
        // so READ COMMITTED sees the last cashier's completed transaction.
        var lockedId = await session.ScalarAsync(
            "SELECT id FROM students WHERE id = @id FOR UPDATE",
            ("id", studentId));

        if (lockedId is null)
        {
            throw new RuleError(404, "Student not found.");
        }
    }

    private static Guid ReadRequestId(HttpRequest request)
    {
        if (!request.Headers.TryGetValue("Idempotency-Key", out var header))
        {
            return Guid.NewGuid();
        }

        if (!Guid.TryParse(header.ToString(), out var key))
        {
            throw new RuleError(422, "Idempotency-Key must be a UUID.");
        }

        return key;
    }

    private static async Task<string?> FindPreviousPayment(
        Session session,
        int studentId,
        Guid requestId,
        string signature)
    {
        var previousSignature = await session.ScalarAsync(
            """
            SELECT request_signature
            FROM payments
            WHERE student_id = @student AND request_id = @request
            """,
            ("student", studentId),
            ("request", requestId));

        if (previousSignature is null)
        {
            return null;
        }

        if ((string)previousSignature != signature)
        {
            throw new RuleError(
                409, "This request ID was already used with different payment details.");
        }

        return await session.RequiredAsync<string>(
            """
            SELECT json_build_object(
                'id', id,
                'receipt', receipt,
                'amount', amount,
                'receivedAt', received_at
            )::text
            FROM payments
            WHERE student_id = @student AND request_id = @request
            """,
            ("student", studentId),
            ("request", requestId));
    }

    private static async Task<string> AllocateReceipt(Session session, int branchId)
    {
        // The branch counter rolls back with the payment if insertion fails.
        var receipt = await session.ScalarAsync(
            """
            UPDATE branches
            SET last_receipt = last_receipt + 1
            WHERE id = @id AND last_receipt < 9999999
            RETURNING lpad(id::text, 3, '0') || lpad(last_receipt::text, 7, '0')
            """,
            ("id", branchId));

        if (receipt is string number)
        {
            return number;
        }

        var branch = await session.ScalarAsync(
            "SELECT id FROM branches WHERE id = @id",
            ("id", branchId));

        if (branch is null)
        {
            throw new RuleError(404, "Collection branch not found.");
        }

        throw new RuleError(409, "This branch has used its last 10-digit receipt.");
    }
}
