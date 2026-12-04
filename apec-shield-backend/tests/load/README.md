# Load sanity test (backend prompt 09 §1)

`exam-load.js` ([k6](https://k6.io), AGPL-3.0, used as a standalone tool — not linked into the product):

* `setup()` logs in as the Admin (password + TOTP), creates a teacher (enrols MFA in the script), **300 students**,
  a group, a module and a published test with 10 questions.
* Each of the 300 virtual users changes the temporary password, starts the attempt, opens the exam hub over
  WebSockets (SignalR JSON protocol), sends a heartbeat **every 5 s**, answers the 10 questions with 3–8 s reading
  time each and submits.
* Thresholds (the run fails otherwise): `p95(answer save) < 200 ms`, > 99 % of saves succeed, no attempt is
  terminated by the server (a lost heartbeat would show up as `hub_errors`).

## Run

Only against a **development or staging** instance: it creates accounts that stay in the database.

1. Start the API with the load profile settings — all 300 students log in from one IP, which the production login
   limit (20/min per IP) would rightly block:
   ```powershell
   $env:RateLimits__LoginPerIp = "1000"
   dotnet run --project src/ApecShield.Api --launch-profile https -c Release
   ```
2. Run k6 (the Admin's TOTP shared key is the one shown when the Admin enrolled MFA):
   ```powershell
   k6 run -e BASE_URL=https://localhost:7266 -e INSECURE_TLS=1 -e ADMIN_USER=admin -e ADMIN_PASSWORD=<password> -e ADMIN_TOTP_SECRET=<base32> tests/load/exam-load.js
   ```
   Fewer users for a quick check: `-e STUDENTS=20`.

Measure with a Release build, the database on the same machine and no debugger attached; p95 on a dev machine is
the acceptance criterion, not a production capacity figure.
