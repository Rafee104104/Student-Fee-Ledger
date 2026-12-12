# Codex prompt · Student Fee Ledger

Existing Student Fee Ledger repository খুলে সরাসরি code refactor করো। Junior developer যেন UI থেকে API, validation, SQL ও response পর্যন্ত flow সহজে অনুসরণ করতে পারে। আগে git status, README.md, DECISIONS.md, AI_USAGE.md, compose.yaml এবং প্রাসঙ্গিক source ও test পড়ো। দেওয়া assignment brief ও screenshot দিয়ে requirements মিলিয়ে নাও। ব্যক্তিগত brief, screenshot ও .env public repo-র বাইরে রাখো।

## Readability

- Dense JSX, CSS, C#, SQL ও tests খুলে লেখো। এক লাইনে একটি statement রাখো। JSX-এ nested elements ও দীর্ঘ props আলাদা লাইনে দাও। CSS-এ প্রতি লাইনে একটি declaration রাখো। সাধারণত ১০০ অক্ষরের মধ্যে লাইন শেষ করো।
- student, branchId, receivedAt, discountPercent, requestId-এর মতো domain অনুযায়ী নাম দাও। Nested ternary ও বড় inline callback ভেঙে named handler, guard clause ও ছোট function ব্যবহার করো।
- App-এ navigation ও branch selection রাখো। Setup, Admission, Students, Student details, Receipts এবং Reports-এর দায়িত্ব স্পষ্ট করো। HTTP request, loading/error/retry, duplicate-submit guard, table, totals ও Dhaka time formatting-এর common logic reuse করো।
- Backend-এ route mapping, input validation, admission, student queries, payment, reversal ও reports আলাদা করে পড়া সহজ করো। Transaction শুরু, row lock, due যাচাই, receipt allocation ও commit-এর ক্রম পরিষ্কার রাখো। SQL-এ অর্থপূর্ণ alias এবং parameterized query ব্যবহার করো।
- প্রমাণিত duplication বা অপ্রয়োজনীয় database/network call কমাও। ছোট সমাধান আগে বাছো। নতুন dependency বা abstraction আনলে কারণ লেখো। Formula, lock order, retry ও timezone-এর মতো জটিল সিদ্ধান্তের কারণ সংক্ষেপে comment করো।

## যেসব আচরণ যাচাই করবে

- ASP.NET Core 8, React 18, PostgreSQL, Redis, Docker Compose, backend/ ও frontend/ রাখো। Backend http://localhost:8080 এবং frontend http://localhost:5173। PG_CONNECTION, REDIS_CONNECTION, UI_ORIGIN, VITE_API_BASE_URL দিয়ে configuration চালু রাখো।
- বর্তমান ১১টি assignment endpoint, health check ও bonus branch dues endpoint-এর method, path, JSON fields ও status code মিলিয়ে দেখো। পুরোনো database-এর data ও receipt history সংরক্ষণ করো।
- Login ছাড়াই উপরের dropdown থেকে cashier branch বাছা যাবে। Branch ও program তৈরি, course fee edit, multi-course admission, নাম বা mobile search, student ledger, payment, receipt print, কারণসহ reversal ও date-wise reports UI থেকে চালাও।
- টাকা পূর্ণসংখ্যা। Discount ০–১০০%, সর্বোচ্চ দুই decimal place। মোট discount একবার half-up round করো। দুই course-এর fee 350 করে হলে 12.5% discount 88, payable 612। Course-wise discount যোগফল 88 হবে। পরের fee edit পুরোনো admission snapshot-এ প্রভাব ফেলবে না।
- একই student-এর payment ও reversal সব API instance-এ একই PostgreSQL row lock নেবে। Overpayment 422। প্রতি branch-এ ১০ অঙ্কের ধারাবাহিক unique receipt রাখো। Counter ও payment একই transaction-এ লিখো। Rollback-এ gap হবে না। Retry-তে একই Idempotency-Key ও payload হলে প্রথম receipt ফেরত দাও।
- Payment history append-only। দ্বিতীয় reversal 409। Future receivedAt প্রত্যাখ্যান করো। Payment তার receivedAt-এর দিনে, reversal তার নিজের দিনে original collection branch-এ দেখাও। Calendar ও UI-তে Asia/Dhaka ব্যবহার করো। Redis বন্ধ থাকলেও live balance ও collection PostgreSQL থেকে সঠিক আসতে হবে।

## কাজ শেষ করার আগে

১. Git diff review করো। User-এর চলমান edits ও আগের commit history সংরক্ষণ করো। অর্থপূর্ণ ছোট commit করো। নিজে push বা submit কোরো না।
২. Project root থেকে প্রযোজ্য checks চালাও। Docker integration suite demo data তৈরি করে, তাই local test database ব্যবহার করো।

```powershell
git diff --check
npm --prefix frontend test
docker compose up --build -d
docker compose ps
docker compose --profile test run --rm tests
```

৩. Browser-এ rapid double-click, lost-response retry, server offline, branch change, fee snapshot ও Dhaka midnight পরীক্ষা করো। 700 টাকা due-তে একসঙ্গে 24টি 100 টাকার payment পাঠালে 7টি সফল, 17টি HTTP 422, due 0 হবে।
৪. সমস্যা পেলে fix করে আবার test চালাও। README.md-তে বাংলা code map ও run steps, DECISIONS.md-তে trade-offs, AI_USAGE.md-তে প্রকৃত AI contribution ও ধরা পড়া ভুল লেখো। শেষে বাংলায় বলো কোন file কেন বদলেছে, কোন tests পাস করেছে এবং কোন checks কী কারণে বাকি।
