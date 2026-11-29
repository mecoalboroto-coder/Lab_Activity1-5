# ITSD81 Lab 6: Defect, Correction and Retest Log

No application defects were found by the 60 automated tests or the manual checks. Two defects were in the test code itself, and two observations are recorded below. Nothing is hidden or disabled.

## D-001 (test-design defect, not an application bug)
| Field | Entry |
|---|---|
| Affected | TC6-U09, UC-09, BR-17, API-14 |
| Environment, data, D | equipment_borrowing_test, fixture from scripts/reset-test-data.sql, D = 2026-11-10 |
| Expected vs observed | The test assumed borrowing IDs follow the fixture's listed order. First run: 6 failures. The reset script's JOIN gave EQ-005 a lower ID than EQ-004. |
| Likely layer, diagnosis | Test code. The API's ascending-ID tie-break for equal dates was correct. |
| Correction | The test now derives the tied order from the real IDs read from the API. |
| Retest | TC6-U09: 27/27 passing at that point in the work. Included in the final 60/60 run. |
| Evidence | docs/lab6/test-run.txt |

## D-002 (test-code defect, not an application bug)
| Field | Entry |
|---|---|
| Affected | TC6-E08 (automated part), UC-12, API-03 |
| Environment, data, D | Same as above |
| Expected vs observed | The test's fresh-connection SQL used column "FullName" (the API's JSON name). The real column is "Name". PostgreSQL rejected the query (POSITION: 25) before any persistence assertion ran. |
| Likely layer, diagnosis | Test code. Confirmed with information_schema.columns, which lists StudentNumber, Name, Contact, IsAllowedToBorrow for Students. |
| Correction | The SQL now uses "Name". |
| Retest | TC6-E08: 1/1 passed. Included in the final 60/60 run. |
| Evidence | docs/lab6/test-run.txt |

## Observation O-001: UC-09 search fields (ambiguity, not changed)
UC-09 says "search each specified field". The implementation searches student name, student number and equipment name. It does not search the equipment code (EQ-xxx). TC6-U09 tests the implemented behavior. The published specification was not changed. Status: unresolved ambiguity, disclosed.

## Observation O-002: stale message on the desktop (cosmetic, cause not established)
In one MA6-01 screenshot, a red "No response was received..." message was visible at the same time as "Loading...". It may be left over from an earlier timed-out request that was not cleared when the new load began. This was seen once and not investigated. No correction was made. Status: unresolved, not classified as a defect.

## Limits that apply to the results
- E04 injects one fault, after SaveChanges and before Commit. It does not cover a crash during commit.
- E07 uses an HTTP handler test double. It proves client behavior, not a real network failure or an interrupted commit.
- The 25 Lab 5 tests use in-memory repositories and are not evidence for PostgreSQL.
- The API restart (E08) was a supervised manual check, not an automated harness.
- OpenAPI was compared at path level only.
- Screenshots were viewed during the session but are not stored in the repository.
