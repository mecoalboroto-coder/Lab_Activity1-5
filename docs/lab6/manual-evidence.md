# ITSD81 Lab 6: Manual Evidence (E08 restart, MA6-01, MA6-02)

Environment: real API process `EquipmentBorrowing.Api` on http://localhost:5171, database `equipment_borrowing_test`, fixed date D = 2026-11-10.
Windows: A = API, B = checks, plus the Avalonia desktop app. All results below were observed on 2026-11-29 and pasted during the session.

## TC6-E08 restart (supervised manual method)
1. Fixture reset with scripts/reset-test-data.sql (7 items, 4 students).
2. Through the running API: created student 5 (ST-810) and equipment 8 (EQ-810), issued borrowing 5, returned it.
   Output: `student=5 equipment=8 borrowing=5 status=Returned returned=2026-11-10`
3. Window A: Ctrl+C stopped the API. Probe result: `API DOWN: Unable to connect to the remote server`.
4. Window A: API started again, `Now listening on: http://localhost:5171` seen (operator confirmed).
5. After restart over HTTP: `HTTP: borrowing status=Returned returned=2026-11-10 student=ST-810 equipment=EQ-810 available=True history=1`
6. Fresh psql read after restart:
   `ST-810 | equipment 8 | IsAvailable t | borrowing 5 | Returned | DateBorrowed 2026-11-10 | ReturnedAt 2026-11-10`
Result: HTTP and PostgreSQL agree after a real process restart. Passed (supervised manual).
Note: an earlier API instance (process 9948) was found on port 5171, identified as EquipmentBorrowing.Api, and stopped before this check so the restart ran against the test database.

## MA6-02 Independent API and synchronization
- API ran with no desktop process. `/swagger/v1/swagger.json` listed 11 paths: borrowings, borrowings/{id}, borrowings/{id}/return, checkout-requests, equipment, equipment/{id}, equipment/{id}/borrowings, students, students/{id}, students/{id}/borrowings, students/{id}/eligibility. These match the Lab 5 routes (path level only; methods, bodies and response codes were not compared).
- Independent client: POST /students created id 6, ST-820 "Independent Client", isEligible true. After Refresh the desktop listed it (screenshot viewed during the session; not stored in the repository). Operator confirmed clicking Refresh.
- Dependency inspection: no ProjectReference, Npgsql or EntityFramework in the Desktop csproj, and no .cs/.axaml file mentions Npgsql, DbContext or the Domain/Application/Infrastructure/Api namespaces. The desktop's CampusApiClient.cs, ApiResult.cs and Models/ApiModels.cs also compile inside the test project with no Avalonia or database types.
Result: Passed (manual).

## MA6-01 Desktop responsiveness
- Unreachable API: API stopped by the operator (Ctrl+C). Desktop showed "Cannot reach the API at http://localhost:5171. No HTTP response was received... The data shown may be out of date." with the old list kept. After the API was restarted and Refresh clicked, the message cleared and the list reloaded, including ST-820.
- Delayed response: PostgreSQL held an ACCESS EXCLUSIVE lock on "Borrowings" for 30 s and then 60 s (BEGIN, LOCK TABLE, pg_sleep, COMMIT; nothing written). Desktop showed "Loading..." with Refresh disabled; clicking Students switched screens right away. A red message "No response was received from the API at http://localhost:5171. Press Refresh to try again. The data shown may be out of date." appeared; the desktop's HttpClient timeout is 15 s (App.axaml.cs line 55). After COMMIT and Refresh the message cleared and Camera, Microphone and Tablet loaded.
- Distinct handling: the unreachable message ("Cannot reach... No HTTP response") differs from the timeout message ("No response was received...").
Limits: a stale red message was visible next to "Loading..." in one screenshot (cosmetic, cause not established). The moment the timeout message first appeared was not captured separately. Window A log lines near the lock were not checked.
Result: Passed (manual).

