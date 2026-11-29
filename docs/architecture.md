# Architecture (Laboratory Activity 5)

## Before and after

| | Lab 4 | Lab 5 |
|---|---|---|
| Desktop | Called application services and repositories in its own process; configured EF Core and Npgsql | Calls the REST API over HTTP only |
| Database access | From the desktop process | Only from the API process |

```
Avalonia Desktop            API process                                      PostgreSQL
View -> ViewModel -> CampusApiClient --HTTP/JSON--> Endpoint -> Application service
                                                         -> interface -> Infrastructure (EF Core) --> tables
```

## Projects and dependencies

| Project | References | Role |
|---|---|---|
| Domain | none | Entities and rules |
| Application | Domain | Use cases, checkout policy, interfaces |
| Infrastructure | Domain, Application | EF Core, Npgsql, migrations, transactions |
| Api | Application, Infrastructure | HTTP contract, composition root |
| Desktop | **no project references** | Views, ViewModels, HTTP client, its own contract models |
| ConsoleDemo, Tests | server-side projects | Demonstration and automated tests |

T07 Part 1 lists the desktop's references and packages: no EF Core or Npgsql, direct or transitive ([T07.txt](evidence/T07.txt)).

## Code path: multi-item checkout

1. `Desktop/ViewModels/MultiCheckoutViewModel.CheckoutAsync`
2. `Desktop/Http/CampusApiClient.CheckoutAsync` sends `POST /api/v1/checkout-requests`
3. `Api/Endpoints/WriteEndpoints` reads and validates the body (`RequestBody`)
4. `Application/Services/MultiCheckoutService.CheckoutAsync` requires two or more items and supplies the server date (`IClock`)
5. `Infrastructure/Repositories/EfBorrowingTransactions.CheckoutAsync` opens one transaction, locks rows, revalidates with `CheckoutPolicy`, writes and commits once
6. `Api/ResultMapper` maps the result to 201, 400, 404, 409 or 500
7. The ViewModel shows the result and reloads; `MainWindowViewModel` reloads related screens

Single borrow and return follow the same path. Reads go from `ReadEndpoints` to repositories or `BorrowingHistoryService`.

## Dependency injection and lifetimes

- API (`Api/Program.cs`): `IDbContextFactory<EquipmentBorrowingDbContext>`; repositories and transaction classes are singletons that create a short-lived context per operation; application services are transient.
- Desktop (`Desktop/App.axaml.cs`): one `HttpClient` (base address, 15-second timeout), one `CampusApiClient`, transient ViewModels.

## Integrity and atomicity

- Constraints from the migration stay in force: foreign keys without cascading delete, normalized unique student numbers and equipment codes, one active borrowing per item, and check constraints.
- Borrow, multi-item checkout and return run in one transaction. Rows are locked and current state is revalidated before writing (BR-15).
- T05 forces a failure after the writes and before commit and reads PostgreSQL afterwards ([T05.txt](evidence/T05.txt)).

## Failure handling in the desktop

`CampusApiClient.SendAsync` never retries a request on its own.

| Situation | Desktop result |
|---|---|
| Connection could not be made | "Cannot reach the API"; for a change, "Nothing was changed" |
| Change sent but no response (lost connection or timeout) | Unknown outcome; staff check the records before trying again |
| Response 500 `server_error` | "Server error (HTTP 500)" |
| Response 500 `outcome_unknown` | Unknown outcome |
| Response 400, 404, 409 | The API's reason; after 404 or 409 the list is reloaded |

On the server, a connection failure during commit is reported as `outcome_unknown` and is not retried. This case was not forced during T01 to T08.

## Responsiveness and refresh

All calls are asynchronous. Screens reload after changes and when opened, and have Refresh buttons. History and search loads ignore a slower, older response; search text is debounced.
