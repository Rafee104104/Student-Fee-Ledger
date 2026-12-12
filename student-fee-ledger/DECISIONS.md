# Design decisions

## Accounting

One student ID represents one admission into one program at one branch. Multiple courses must come from that program. Names and phone numbers can repeat because family members may share a number. Search uses literal substrings. An omitted discount means 0%. Course fees can be zero. A 100% discount creates a fully paid-up admission with zero cash received.

All ledger amounts use whole taka. The enrollment query reads the chosen catalog fees in one PostgreSQL statement and stores a copy of each course name, fee and allocated discount. The decimal percentage applies to the aggregate fee. PostgreSQL rounds its nonnegative numeric result half-up. For each line, floor the exact discount, rank by fractional remainder, then distribute the spare taka to the highest remainders, with smaller course ID winning ties. For two fees of 350 at 0.1%, the total rounds from 0.7 to 1. The first course gets 1 and the second gets 0. Adding the displayed lines always reproduces the total.

A program accepts up to 100 courses, each at most 10,000,000 taka. This bounds one admission at 1,000,000,000 taka. Database sums use bigint or numeric. The combination also fits the browser's exact integer range at the admission level. Very large aggregate reports should use decimal strings and formatted integer rendering in production.

## Locking, receipts and retries

PostgreSQL is authoritative for balances and receipt counters. Both writers start a READ COMMITTED transaction and acquire the same student row with SELECT FOR UPDATE. They read due or reversal state in a subsequent statement, after the lock is acquired. If two cashiers try to collect the same remaining amount, the second sees the first committed payment. All API replicas share those locks.

A successful payment updates one branch counter, derives the 10-character receipt and inserts the payment before committing. A rollback returns the counter to its prior value. The receipt format uses a permanent three-digit branch prefix followed by a seven-digit sequence, starting at 0000001. For branch 001, the first two receipts are 0010000001 and 0010000002. A reversal retains the original receipt. Internal payment IDs use a normal identity sequence and may have gaps. Branch creation serializes prefix allocation separately. The limits are 999 branches and 9,999,999 receipts per branch. Exhaustion returns HTTP 409. A format expansion would require a planned migration.

The lock order for payment is student then counter. Different branches and different students can post independently. Posting for a single branch serializes briefly on its counter. This is the throughput cost of a gapless sequence. A unique receipt constraint catches accidental reuse. Due derives from snapshot payable minus the sum of payments with no reversal. A reversal row uses payment ID as its primary key. The second reversal gets HTTP 409. Database triggers reject updates and deletes on journal rows.

The UI holds an immediate in-memory submission guard. Each payment attempt also carries a UUID. If the same form is retried after a lost response, the server uses the same student, key and payload to return the original receipt. A changed payload with the same key is HTTP 409. A caller omitting the key starts a new attempt. Closing the browser discards its pending attempt key. Use the receipt history to reconcile a lost response after reopening. Reversal retries use the one-per-payment uniqueness rule.

## Time and reports

A blank received time uses the database clock. The API accepts ISO timestamps with offsets and interprets a timezone-free form value in Asia/Dhaka. An invalid or ambiguous wall time requires an explicit offset. Future received times are rejected. PostgreSQL stores instants in timestamptz. Reversals always use the database clock.

A collection report selects the half-open interval from local midnight to the next local midnight in Asia/Dhaka. Each payment contributes a positive event at receivedAt. Each reversal contributes a negative event at reversedAt in the original collection branch. A later reversal leaves the original day's gross intact. Explicitly backdated payments can add to an earlier day because the requirement groups by receivedAt. An empty day returns zero totals. A reversal-only day may have a negative net. The bonus due report follows the branch of admission.

## Query and UI costs

Creating a program validates the course list first. A single PostgreSQL insert pairs the course names and fees by array position. This saves a round trip per course. A failed insert rolls back the parent program. The branch and program index supports grouping students by admission branch.

The student search waits 250 milliseconds after typing and cancels superseded reads. Submitting a payment refreshes that account. Creating a branch refreshes the branch list. This reduces requests at the cost of a short delay before search results update.

## Redis and operations

Only immutable enrollment line details are cached, under a database-specific UUID, student ID and payload version, for six hours. Fee edits require no invalidation. Payments, balances, receipt counters and daily cash totals are read from PostgreSQL. Redis connectivity failures fall back to the snapshot in PostgreSQL. After restoring a database backup onto an existing deployment, rotate its cache namespace or clear its cache before allowing new admissions.

The UI starts without login as requested. Compose binds the published services to loopback for a local demonstration. For production, use audited role and branch permissions, a restricted database role, versioned migrations, TLS and secrets management. Add pagination, targeted search indexes, reconciliation checks, backup restore drills and lock-wait monitoring. Benchmark the hottest branch with a realistic workload before choosing a capacity target. A large database would benefit from indexed balances or date-based summaries reconciled with the immutable journal.
