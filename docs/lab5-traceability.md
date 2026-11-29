# Lab 5 Traceability Matrix

Use cases are specified in the Lab 4 suite ([use-case-catalog-and-suite.md](use-case-catalog-and-suite.md)). Routes for each API ID are in [api-contract.md](api-contract.md). Results are in [test-results.md](test-results.md). Class names refer to files under `src/`. All client calls go through `Desktop/Http/CampusApiClient.cs`.

| Use case | Rules (BR) | Endpoint | Test | Implementation | Evidence |
|---|---|---|---|---|---|
| UC-01 View catalog | 05–07, 10, 18–19 | API-01 | T01, T07 | `EquipmentViewModel.LoadAsync`; `ReadEndpoints` (ListEquipment); `EfEquipmentRepository` | [T01](evidence/T01.txt), [screen](evidence/screenshots/T07-06-borrow-success.png) |
| UC-02 Find available | 10, 18–19 | API-01 | T01, T07 | `MultiCheckoutViewModel.LoadAsync` (`available=true`); `GetAvailableAsync` | [T01](evidence/T01.txt), [screen](evidence/screenshots/T07-08-multi-checkout.png) |
| UC-03 Borrow | 08–11, 14–16, 18–19 | API-10, 13 | T04, T07 | `EquipmentViewModel.BorrowAsync`; `BorrowEquipmentService`; `EfBorrowingTransactions.CheckoutAsync`; `CheckoutPolicy` | [T04](evidence/T04.txt), [refused](evidence/screenshots/T07-05-restricted-borrow-refused.png), [success](evidence/screenshots/T07-06-borrow-success.png) |
| UC-04 Active borrowings | 14, 18–19 | API-14 | T01, T06, T07 | `BorrowingsViewModel.LoadAsync`; `EfBorrowingQueries.SearchAsync` | [T06](evidence/T06.txt), [screen](evidence/screenshots/T07-07-return-success.png) |
| UC-05 Return | 10, 13–16, 18–19 | API-12, 13 | T04, T07 | `BorrowingsViewModel.ReturnAsync`; `ReturnEquipmentService`; `EfBorrowingTransactions.ReturnAsync` | [T04](evidence/T04.txt), [screen](evidence/screenshots/T07-07-return-success.png) |
| UC-06 Multi checkout | 08–12, 14–16, 18–19 | API-11 | T05, T07 | `MultiCheckoutViewModel.CheckoutAsync`; `MultiCheckoutService`; `EfBorrowingTransactions.CheckoutAsync` | [T05](evidence/T05.txt), [screen](evidence/screenshots/T07-08-multi-checkout.png) |
| UC-07 Student history | 14, 18–19 | API-02, 03, 15 | T01, T06, T07 | `StudentHistoryViewModel`; `BorrowingHistoryService.ForStudentAsync` | [T06](evidence/T06.txt), [screen](evidence/screenshots/T07-09-student-history.png) |
| UC-08 Equipment history | 14, 18–19 | API-01, 07, 16 | T01, T06, T07 | `EquipmentHistoryViewModel`; `BorrowingHistoryService.ForEquipmentAsync` | [T06](evidence/T06.txt), [screen](evidence/screenshots/T07-10-equipment-history.png) |
| UC-09 Search, filter, sort | 17–19 | API-14 | T06, T07 | `BorrowingSearchViewModel`; `ReadEndpoints` (ListBorrowings); `EfBorrowingQueries.SearchAsync` | [T06](evidence/T06.txt), [screen](evidence/screenshots/T07-11-search.png) |
| UC-12 Register student | 01–02, 16, 18–19 | API-04 | T02, T07 | `StudentsViewModel.RegisterAsync`; `StudentManagementService.RegisterAsync` | [T02](evidence/T02.txt), [screen](evidence/screenshots/T07-01-student-registered.png) |
| UC-13 Update student | 01–03, 14, 16, 18–19 | API-02, 03, 05 | T02, T07 | `StudentsViewModel.SaveAsync`; `StudentManagementService.UpdateAsync` | [T02](evidence/T02.txt), [screen](evidence/screenshots/T07-02-student-updated.png) |
| UC-14 Eligibility | 04, 08, 13–14, 18–19 | API-02, 03, 06 | T02, T07 | `StudentsViewModel` (Permit, Restrict); `StudentManagementService.SetEligibilityAsync` | [T02](evidence/T02.txt), [restricted borrow refused](evidence/screenshots/T07-05-restricted-borrow-refused.png) |
| UC-15 Register equipment | 05–06, 10, 16, 18–19 | API-08 | T03, T07 | `EquipmentManagementViewModel.RegisterAsync`; `EquipmentManagementService.RegisterAsync` | [T03](evidence/T03.txt), [screen](evidence/screenshots/T07-03-equipment-registered.png) |
| UC-16 Update equipment | 05–07, 10, 14, 16, 18–19 | API-01, 07, 09 | T03, T07 | `EquipmentManagementViewModel.SaveAsync`; `EquipmentManagementService.UpdateAsync` | [T03](evidence/T03.txt), [screen](evidence/screenshots/T07-04-equipment-updated.png) |

## Failure and recovery (all use cases)

| Rules | Test | Implementation | Evidence |
|---|---|---|---|
| BR-18, 19 | T08 | `CampusApiClient`; `Api/ApiErrors`; `Api/ResultMapper` | [T08](evidence/T08.txt), [API log](evidence/T08-api-log.txt), [stopped](evidence/screenshots/T08-01-api-stopped.png), [500](evidence/screenshots/T08-02-database-error-500.png), [recovered](evidence/screenshots/T08-03-recovered.png) |

## Notes

- The desktop uses the records returned by the list endpoints, so it does not call API-03, API-07 or API-13. Those are verified directly in the API tests.
- The T07 search screenshot shows text search; filtering and both sort orders are verified through the API in T06.
