# ITSD81 Lab 6: Traceability

## Implementation baseline record
| Field | Entry |
|---|---|
| Lab 5 baseline | Tag `lab5-submitted` = commit 6ab5e53 (existing tag, not created for Lab 6) |
| How verified | The 25 original Lab 5 tests passed on that commit. Those tests use in-memory repositories, so they are not evidence for PostgreSQL behavior. |
| Final Lab 6 commit and tag | Tag `lab6-submitted` on the final commit of branch lab6-work (see `git rev-parse lab6-submitted`). Last verified run: 60 passed, 0 failed. |
| Test project | tests/EquipmentBorrowing.IntegrationTests (xUnit, Mvc.Testing, Npgsql) |
| PostgreSQL setup | Database `equipment_borrowing_test`; env var LAB6_TEST_DB (refuses any other database); fixture/reset = scripts/reset-test-data.sql before every test; D = 2026-11-10 |
| Reproduce | See README test section |

## Requirements traceability matrix
Results are from docs/lab6/test-run.txt (60 passed, 0 failed). Manual rows are in docs/lab6/manual-evidence.md.

| UC | BR | API | TC6 | Actual tests (class) | Result | Evidence |
|---|---|---|---|---|---|---|
| UC-01 | BR-05-07,10,19 | API-01 | U01 (E07 listed in suite, see note) | TC6_U01 (2 tests). E07 is listed in the suite for UC-01 but exercises client error handling (a students read), not the equipment catalog, so it is not counted as catalog evidence | Passed | test-run.txt |
| UC-02 | BR-10,19 | API-01 | U02 | TC6_U02 (2) | Passed | test-run.txt |
| UC-03 | BR-08-11,14-16,19 | API-10,13 | U03,E02,E03,E05,E07,E08 | TC6_U03 (1), TC6_E02 (4), TC6_E03 (7), TC6_E05 (3), TC6_E07 (4), TC6_E08 (1) + manual restart | Passed | test-run.txt, manual-evidence.md |
| UC-04 | BR-14,19 | API-14 | U04,U09 | TC6_U04 (1), TC6_U09 (10) | Passed | test-run.txt |
| UC-05 | BR-10,13-14,19 | API-12,13 | U05,U14,E08 | TC6_U05 (1), TC6_U14 (1), TC6_E08 (1) + manual restart | Passed | test-run.txt, manual-evidence.md |
| UC-06 | BR-08-12,14-16,19 | API-11 | U06,E02-E05,E07 | TC6_U06 (1), TC6_E02 (4), TC6_E03 (7), TC6_E04 (2), TC6_E05 (3), TC6_E07 (4) | Passed | test-run.txt |
| UC-07 | BR-14,19 | API-03,15 | U07 | TC6_U07 (4) | Passed | test-run.txt |
| UC-08 | BR-14,19 | API-07,16 | U08,U16 | TC6_U08 (5), TC6_U16 (1) | Passed | test-run.txt |
| UC-09 | BR-17,19 | API-14 | U09,E03 | TC6_U09 (10), TC6_E03 (7) | Passed | test-run.txt |
| UC-12 | BR-01-02,16,19 | API-03,04 | U12,E01,E08 | TC6_U12 (1), TC6_E01 (4), TC6_E08 (1) | Passed | test-run.txt |
| UC-13 | BR-01-03,14,16,19 | API-02,03,05,15 | U13,E01,E06 | TC6_U13 (1), TC6_E01 (4), TC6_E06 (3) | Passed | test-run.txt |
| UC-14 | BR-04,08,13-14,19 | API-06,10,12 | U14 | TC6_U14 (1) | Passed | test-run.txt |
| UC-15 | BR-05-06,10,16,19 | API-07,08 | U15,E01,E08 | TC6_U15 (1), TC6_E01 (4), TC6_E08 (1) | Passed | test-run.txt |
| UC-16 | BR-05-07,10,14,16,19 | API-07,09,16 | U16,E01,E06 | TC6_U16 (1), TC6_E01 (4), TC6_E06 (3) | Passed | test-run.txt |

## API coverage check (real HTTP pipeline)
| API | Automated scenarios | Result |
|---|---|---|
| API-01 | U01, U02 | Passed |
| API-02 | U13 | Passed |
| API-03 | U07, U12, U13 | Passed |
| API-04 | U12, E01 | Passed |
| API-05 | U13, E01, E06 | Passed |
| API-06 | U14 | Passed |
| API-07 | U08, U15, U16 | Passed |
| API-08 | U15, E01 | Passed |
| API-09 | U16, E01, E06 | Passed |
| API-10 | U03, U14, E02, E03, E05, E07, E08 | Passed |
| API-11 | U06, E02-E05, E07 | Passed |
| API-12 | U05, U14, E08 | Passed |
| API-13 | U03, U05, E08 | Passed |
| API-14 | U04, U09, E03 | Passed |
| API-15 | U07, U13 | Passed |
| API-16 | U08, U16 | Passed |

Manual: MA6-01 (desktop responsiveness) and MA6-02 (independent API, OpenAPI path list, cross-client refresh, dependency inspection) are in docs/lab6/manual-evidence.md.
OpenAPI consistency is evidenced at path level only (11 paths).


