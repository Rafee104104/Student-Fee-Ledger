# Student Fee Ledger

প্রশিক্ষণ প্রতিষ্ঠানের cashier এই অ্যাপে student ভর্তি করেন, কিস্তিতে টাকা নেন ও ভুল payment reverse করেন। দিতে হবে কত, জমা হয়েছে কত এবং কোন branch আজ কত টাকা পেয়েছে, সবই UI-তে দেখা যায়। Stack হলো ASP.NET Core 8, PostgreSQL 16, Redis 7 এবং React 18।

## Windows-এ চালানো

1. Docker Desktop চালু করুন। Linux containers mode ও Docker Compose v2 লাগবে। প্রথম build-এ container image, NuGet ও npm package download করার জন্য internet দরকার।
2. ZIP extract করে যে folder-এ `compose.yaml` আছে সেখানে PowerShell খুলুন। Git history দেখতে `git log --oneline` চালাতে পারবেন।
3. প্রথমবার নিচের command দিন। Project update করলে আপনার বর্তমান `.env` রেখে দিন।

```powershell
if (-not (Test-Path .env)) {
    Copy-Item .env.example .env
}
docker compose up --build -d
docker compose ps
```

Frontend খুলুন [http://localhost:5173](http://localhost:5173)। API health দেখুন [http://localhost:8080/health](http://localhost:8080/health)। API প্রস্তুত হলে health response হবে `{"status":"ready"}`। নতুন database হলে প্রথম branch ও program তৈরি করুন।

পরেরবার চালাতে `docker compose up -d`। বন্ধ করতে `docker compose down`। PostgreSQL-এর data named volume-এ থাকে। Build বা startup আটকে গেলে `docker compose logs --tail=100 api postgres web` দেখুন। Port 5173 বা 8080 অন্য local app ব্যবহার করলে সেই app বন্ধ করে আবার চালান।

## নিজে করে দেখুন

| ধাপ | UI-তে কী করবেন | কী দেখা উচিত |
|---|---|---|
| ১ | **Setup** থেকে Dhaka ও Chattogram branch তৈরি করুন। | উপরের cashier dropdown-এ দুটি branch ও তাদের তিন অঙ্কের prefix পাবেন। |
| ২ | **Create program** থেকে Web Development বানান। Frontend ও Backend course-এর fee প্রতিটি 350 দিন। | একটি program-এ দুটি course থাকবে। |
| ৩ | উপরে Dhaka বাছুন। **Admission** থেকে নাম ও mobile লিখুন, দুই course বাছুন, discount দিন 12.5%। | Details-এ fee 700, discount 88, payable 612 এবং due 612। প্রতি course-এ discount 44। |
| ৪ | উপরে Chattogram বাছুন। **Collect payment** থেকে 200 নিন। সময় খালি রাখলে server বর্তমান সময় নেবে। | Paid 200, due 412। Receipt Chattogram-এর prefix দিয়ে শুরু হবে। **Print receipt** দিয়ে কপি ছাপানো যায়। |
| ৫ | আবার 413 নিতে চেষ্টা করুন। | Due 412 হওয়ায় HTTP 422 ও বোঝার মতো error আসবে। পরের সফল receipt ধারাবাহিক থাকবে। |
| ৬ | **Reports**-এ Chattogram ও আজকের তারিখ বাছুন। | এই উদাহরণটিই একমাত্র লেনদেন হলে gross 200, reversals 0, net 200। |
| ৭ | **Students** থেকে নাম/mobile দিয়ে খুঁজে details খুলুন। Receipt-এর পাশে **Reverse** চাপুন, কারণ লিখে confirm করুন। | Paid 0, due 612। Receipt, প্রথম payment-এর সময়, reversal-এর সময় ও কারণ দেখা যাবে। একই দিনে reverse করলে report-এ net 0। |
| ৮ | **Setup → Change course fee** থেকে Frontend-এর fee 500 করুন। | পুরোনো student-এর payable 612 থাকবে। একই discount-এ নতুন admission-এর fee 850, discount 106, payable 744। |

**পরের দিনের reversal দেখতে** নতুন payment-এর optional time ঘরে ঢাকার গতকালের সময় দিন। আজ reverse করুন। দুই তারিখের report দেখুন। গতকাল gross collection থাকবে, আজকের report-এ reversal বাদ যাবে। Branch হিসেবে যে counter টাকা নিয়েছে সেটি বাছুন।

## কোড পড়ার সহজ ক্রম

আগে একটি payment অনুসরণ করুন। ধরুন Dhaka-তে ভর্তি হওয়া student-এর due 612। Chattogram-এর cashier 200 টাকা নিচ্ছেন।

1. [App.jsx](frontend/src/App.jsx) থেকে নির্বাচিত branch ID এবং student ID details screen-এ যায়।
2. [Detail.jsx](frontend/src/Detail.jsx)-এর `collectPayment` form থেকে amount ও optional time নেয়। [hooks.js](frontend/src/hooks.js)-এর `useSubmission` একসঙ্গে দুটি submit আটকায়। [api.js](frontend/src/api.js) request পাঠায়।
3. [Journal.cs](backend/Journal.cs)-এর `Pay` প্রথমে student row lock নেয়। একই request আগেই সফল হলে পুরোনো receipt ফেরায়। নতুন request হলে বর্তমান due দেখে। 200 টাকা নেওয়া সম্ভব, তাই counter বাড়িয়ে payment একই transaction-এ save করে।
4. [Students.cs](backend/Students.cs)-এর `Details` নতুন হিসাব ফেরায়। [schema.sql](backend/schema.sql)-এর `balances` view হিসাব করে `612 − 200 = 412`। [LineCache.cs](backend/LineCache.cs) ভর্তি হওয়ার সময়ের course breakdown Redis-এ রাখে।
5. ভুল payment হলে [ReceiptHistory.jsx](frontend/src/ReceiptHistory.jsx) থেকে কারণ লিখে reverse করুন। `Journal.Reverse` একই student lock নিয়ে reversal যোগ করে। Due আবার 612 হয়।
6. [Reports.cs](backend/Reports.cs)-এর `DailyCollection` Chattogram-এর কোন তারিখে 200 টাকা জমা বা ফেরত দেখাবে তা নির্ধারণ করে। [Reports.jsx](frontend/src/Reports.jsx) সেই হিসাব দেখায়।

| এরপর যেটা বুঝতে চান | কোন ফাইল খুলবেন |
|---|---|
| API startup, database session, request ও error handling | `backend/Program.cs`, `Database.cs`, `Requests.cs`, `ApiErrors.cs` |
| Branch, program ও course fee | `frontend/src/Setup.jsx` এবং `backend/Catalog.cs` |
| Admission ও course-wise discount | `frontend/src/Admission.jsx` এবং `backend/Enrollment.cs`-এর `SaveFeeSnapshot` |
| নাম ও mobile search | `frontend/src/Students.jsx` এবং `backend/Students.cs`-এর `Search` |
| বাংলাদেশ সময় ও টাকা দেখানো | `backend/PaymentTime.cs` এবং `frontend/src/format.js` |
| Table, totals, loading, retry ও error message | `frontend/src/shared.jsx` |
| হিসাবের নিয়ম, design choices ও AI contribution | `DECISIONS.md` ও `AI_USAGE.md` |

## Tests

App চালু রেখে project root থেকে নিচের command দিন। Integration suite **নতুন test branch, program ও student বানায় এবং সেগুলো রেখে দেয়**। Local demo database ব্যবহার করুন। ১০টি test case pass করলে শেষে `OK` পাবেন।

```powershell
docker compose --profile test run --rm tests
```

Host-এ Python 3.11+ থাকলে বিকল্প command `python tests/integration.py`। API-এর default address `http://localhost:8080`। `API_URL` দিয়ে বদলানো যায়। Frontend-এর formatting ও HTTP client tests-এ dependency install করতে হয় না। Node.js 22+ থাকলে চালান।

```powershell
npm --prefix frontend test
```

Integration suite-এ একই student-এর 700 টাকা due-এর বিপরীতে একসঙ্গে 24টি 100 টাকার request পাঠানো হয়। 7টি সফল ও 17টি HTTP 422 হওয়া উচিত। আলাদা পরীক্ষায় পাঁচজন student-এর 30টি payment একই branch-এ যায়। আরও পরীক্ষা আছে একই request retry, একই payment দুইবার reversal, একসঙ্গে payment/reversal, timezone boundary ও পুরোনো receipt-এর দিনের report নিয়ে।

**যাচাইয়ের অবস্থা।** ৮টি Node test পাস করেছে। JSX transpile ও mock data দিয়ে component handler পরীক্ষা হয়েছে। Python-এ ১০টি integration case শনাক্ত হয়েছে। প্রস্তুতির পরিবেশে Docker, .NET SDK ও PostgreSQL server অনুপস্থিত ছিল। পুরো build, browser থেকে বাস্তব API ও database integration suite চালিয়ে যাচাই বাকি।

## Configuration

| নাম | ব্যবহার |
|---|---|
| `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD` | Compose-এর local PostgreSQL database ও API connection-এর default। |
| `PG_CONNECTION` | সম্পূর্ণ Npgsql connection string দিয়ে API-এর PostgreSQL connection override। |
| `REDIS_CONNECTION` | API-এর Redis connection। Compose default `redis:6379`। |
| `VITE_API_BASE_URL` | Browser থেকে API address। Default `http://localhost:8080`। পরিবর্তনের পর `docker compose up -d --build web` চালান। |
| `UI_ORIGIN` | Backend CORS origin। Default `http://localhost:5173`। |
| `ASPNETCORE_URLS` | API listen address। Compose-এ `http://+:8080`। |

## HTTP API

Money fields are whole taka. Receipts are strings to preserve leading zeros. The API returns JSON. On failure the UI displays the server's `error` message.

| Method | Path | Input or result |
|---|---|---|
| POST / GET | `/branches` | Create with `{"name":"Dhaka"}` or list with receipt prefixes. |
| POST / GET | `/programs` | Create with `{"name":"Web","courses":[{"name":"Frontend","fee":350}]}` or list current fees. |
| PATCH | `/courses/{courseId}` | `{"fee":500}` |
| POST | `/students` | `{"name":"Demo","mobile":"01712345678","branchId":1,"programId":1,"courseIds":[1],"discountPercent":12.5}` |
| GET | `/students?q=017` | List students and balances. Search is optional. |
| GET | `/students/{studentId}` | Course snapshots, totals, receipts and reversals. |
| POST | `/students/{studentId}/payments` | `{"branchId":2,"amount":200,"receivedAt":null}`. Optional UUID header `Idempotency-Key`. |
| POST | `/payments/{paymentId}/reversal` | `{"reason":"Wrong student"}` |
| GET | `/branches/{branchId}/collections?date=2026-12-11` | Dhaka-day gross payments, reversals, net and entries. |
| GET | `/branches/{branchId}/dues` | Bonus report grouped by program at the admission branch. |

## GitHub-এ জমা

ZIP-এর source folder-এ Git history আছে। আপনার কাজ বুঝে review করুন, tests চালান, নিজের পরিবর্তনগুলো commit করুন। `AI_USAGE.md`-এ নিজের যাচাই ও correction সত্যভাবে যোগ করুন। নিজের GitHub account-এ খালি **public** repository বানিয়ে root folder থেকে নিচের command চালান। Placeholder-এর জায়গায় নিজের username ও repository name বসান।

```powershell
git log --oneline
git remote add origin https://github.com/YOUR_USERNAME/YOUR_REPO.git
git push -u origin main
```

Public repository-তে শুধু project code, tests ও documentation দিন। নিয়োগের confidential assignment brief ব্যক্তিগত রাখুন। নিয়োগদাতার submission form-এ public repository URL দেওয়ার ধাপটি আলাদা।
