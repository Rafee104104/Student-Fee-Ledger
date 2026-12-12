"""Run against a local ledger API. Each run adds isolated demo records."""

import json
import os
import re
import unittest
import uuid
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime, timedelta, timezone
from urllib.error import HTTPError
from urllib.parse import urlencode
from urllib.request import Request, urlopen

API = os.getenv("API_URL", "http://localhost:8080").rstrip("/")
DHAKA = timezone(timedelta(hours=6))


def call(method, path, body=None, key=None):
    headers = {"Content-Type": "application/json"}
    if key:
        headers["Idempotency-Key"] = key

    data = json.dumps(body).encode() if body is not None else None
    request = Request(API + path, data=data, headers=headers, method=method)

    try:
        with urlopen(request, timeout=30) as response:
            return response.status, json.load(response)
    except HTTPError as error:
        return error.code, json.loads(error.read())


def expect(expected_status, method, path, body=None, key=None):
    status, result = call(method, path, body, key)
    if status != expected_status:
        raise AssertionError(
            f"{method} {path} expected {expected_status}, got {status}, {result}"
        )

    return result


def get(path):
    return expect(200, "GET", path)


def parallel(count, action):
    with ThreadPoolExecutor(max_workers=min(24, count)) as pool:
        return list(pool.map(action, range(count)))


def unique_name(prefix):
    return f"{prefix} {uuid.uuid4().hex[:12]}"


def create_branch(name):
    return expect(201, "POST", "/branches", {"name": unique_name(name)})


def create_program():
    body = {
        "name": unique_name("Web"),
        "courses": [
            {"name": "Frontend", "fee": 350},
            {"name": "Backend", "fee": 350},
        ],
    }
    created = expect(201, "POST", "/programs", body)
    return next(program for program in get("/programs") if program["id"] == created["id"])


def payments_path(student):
    return f"/students/{student['id']}/payments"


def details(student):
    return get(f"/students/{student['id']}")


def receipt_numbers(branch, count):
    return [f"{branch['prefix']}{number:07}" for number in range(1, count + 1)]


class LedgerTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.home = create_branch("Admission")
        cls.desk = create_branch("Counter")
        cls.program = create_program()

    def admission_body(self, discount=0, program=None):
        program = program or self.program
        return {
            "name": unique_name("Student"),
            "mobile": "01712345678",
            "programId": program["id"],
            "branchId": self.home["id"],
            "courseIds": [course["id"] for course in program["courses"]],
            "discountPercent": discount,
        }

    def admit(self, discount=0, program=None):
        body = self.admission_body(discount, program)
        return expect(201, "POST", "/students", body)

    def payment(self, amount, branch=None, received_at=None):
        return {
            "branchId": (branch or self.desk)["id"],
            "amount": amount,
            "receivedAt": received_at,
        }

    def test_course_batch_preserves_fees_and_rolls_back_duplicates(self):
        program = {
            "name": unique_name("Batch"),
            "courses": [
                {"name": "One", "fee": 50},
                {"name": "one", "fee": 900},
            ],
        }
        expect(409, "POST", "/programs", program)

        # A failed batch must release the program name for a corrected retry.
        program["courses"][1]["name"] = "Two"
        created = expect(201, "POST", "/programs", program)
        saved = next(item for item in get("/programs") if item["id"] == created["id"])
        pairs = [(course["name"], course["fee"]) for course in saved["courses"]]
        self.assertEqual(pairs, [("One", 50), ("Two", 900)])

    def test_admission_keeps_original_fee_and_discount(self):
        program = create_program()
        student = self.admit(12.5, program)
        before = details(student)

        self.assertEqual(student["totalDiscount"], 88)
        self.assertEqual(student["totalPayable"], 612)
        self.assertEqual([line["discount"] for line in before["courses"]], [44, 44])

        course_id = program["courses"][0]["id"]
        expect(200, "PATCH", f"/courses/{course_id}", {"fee": 1000})
        self.assertEqual(details(student), before)
        self.assertEqual(self.admit(12.5, program)["totalPayable"], 1181)

    def test_discount_tie_and_full_discount(self):
        self.assertEqual(self.admit(100)["due"], 0)
        lines = details(self.admit(0.1))["courses"]
        self.assertEqual([line["discount"] for line in lines], [1, 0])

    def test_invalid_admissions(self):
        body = self.admission_body()
        other_course = create_program()["courses"][0]["id"]
        invalid_fields = [
            {"courseIds": []},
            {"courseIds": [body["courseIds"][0]] * 2},
            {"courseIds": [other_course]},
            {"discountPercent": 12.345},
            {"discountPercent": 101},
        ]

        for fields in invalid_fields:
            with self.subTest(fields=fields):
                expect(422, "POST", "/students", {**body, **fields})

    def test_search_by_name_and_mobile(self):
        student = self.admit()
        for term in [student["name"].lower(), student["mobile"]]:
            with self.subTest(term=term):
                query = urlencode({"q": term})
                students = get(f"/students?{query}")
                self.assertIn(student["id"], [item["id"] for item in students])

    def test_concurrent_cashiers_and_idempotency(self):
        counter = create_branch("Rush")
        student = self.admit()
        path = payments_path(student)
        body = self.payment(100, counter)

        # Seven collections exhaust 700 taka. Rejected attempts consume no numbers.
        results = parallel(24, lambda _: call("POST", path, body))
        self.assertCountEqual([code for code, _ in results], [201] * 7 + [422] * 17)
        payments = [result for code, result in results if code == 201]
        receipts = sorted(payment["receipt"] for payment in payments)
        self.assertEqual(receipts, receipt_numbers(counter, 7))
        self.assertTrue(all(re.fullmatch(r"\d{10}", receipt) for receipt in receipts))
        self.assertEqual(details(student)["due"], 0)

        # Only one cashier can reverse the same payment.
        reversal_path = f"/payments/{payments[0]['id']}/reversal"
        reason = {"reason": "Incorrect entry"}
        attempts = parallel(8, lambda _: call("POST", reversal_path, reason))
        self.assertCountEqual([code for code, _ in attempts], [201] + [409] * 7)

        # A retried request has one receipt even when the first response was lost.
        key = str(uuid.uuid4())
        replays = parallel(10, lambda _: call("POST", path, body, key))
        self.assertCountEqual([code for code, _ in replays], [201] + [200] * 9)
        self.assertEqual(
            {result["receipt"] for _, result in replays},
            {counter["prefix"] + "0000008"},
        )
        expect(409, "POST", path, {**body, "amount": 99}, key)
        self.assertEqual(details(student)["due"], 0)

    def test_concurrent_students_same_branch(self):
        branch = create_branch("Queues")
        students = [self.admit() for _ in range(5)]

        def pay(index):
            student = students[index % len(students)]
            result = expect(201, "POST", payments_path(student), self.payment(10, branch))
            return result["receipt"]

        receipts = parallel(30, pay)
        self.assertEqual(sorted(receipts), receipt_numbers(branch, 30))

    def test_mixed_payment_and_reversal(self):
        student = self.admit()
        path = payments_path(student)
        payment = expect(201, "POST", path, self.payment(700))
        reversal_path = f"/payments/{payment['id']}/reversal"

        def post_entry(index):
            if index == 0:
                return call("POST", reversal_path, {"reason": "Wrong amount"})
            return call("POST", path, self.payment(100))

        reversal, *payments = parallel(12, post_entry)
        self.assertEqual(reversal[0], 201)
        self.assertTrue(all(code in (201, 422) for code, _ in payments))
        paid = sum(100 for code, _ in payments if code == 201)
        current = details(student)
        self.assertEqual(current["due"], 700 - paid)
        self.assertGreaterEqual(current["due"], 0)

    def test_invalid_payment_inputs(self):
        path = payments_path(self.admit())
        future = (datetime.now(timezone.utc) + timedelta(days=1)).isoformat()
        expect(422, "POST", path, self.payment(1, received_at=future))
        expect(422, "POST", path, self.payment(1, received_at="broken"))
        expect(422, "POST", path, self.payment(0))

    def test_received_day_and_later_reversal(self):
        counter = create_branch("Calendar")
        student = self.admit()
        path = payments_path(student)
        report = f"/branches/{counter['id']}/collections?date="

        def collect(amount, timestamp):
            return expect(201, "POST", path, self.payment(amount, counter, timestamp))

        first = collect(100, "2020-02-01T17:59:59Z")
        collect(200, "2020-02-01T18:00:00Z")
        collect(50, "2020-02-02T00:01")

        prior = get(report + "2020-02-01")
        self.assertEqual((prior["gross"], prior["reversed"], prior["net"]), (100, 0, 100))
        self.assertEqual(get(report + "2020-02-02")["gross"], 250)

        reversal_path = f"/payments/{first['id']}/reversal"
        expect(422, "POST", reversal_path, {"reason": "  "})
        reversal = expect(201, "POST", reversal_path, {"reason": "Wrong student"})
        self.assertEqual(get(report + "2020-02-01"), prior)

        instant = datetime.fromisoformat(reversal["reversedAt"])
        day = instant.astimezone(DHAKA).date().isoformat()
        daily = get(report + day)
        self.assertEqual((daily["gross"], daily["reversed"], daily["net"]), (0, 100, -100))
        self.assertEqual(daily["entries"][0]["receipt"], first["receipt"])
        self.assertEqual(details(student)["due"], 450)

        # The counter reports the cash. The admission branch reports the debt.
        self.assertEqual(get(f"/branches/{counter['id']}/dues")["totalDue"], 0)
        home = get(f"/branches/{self.home['id']}/dues")
        self.assertGreaterEqual(home["totalDue"], 450)
        self.assertIn(self.program["id"], [row["programId"] for row in home["programs"]])


if __name__ == "__main__":
    unittest.main(verbosity=2)
