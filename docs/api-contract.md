# API Contract (version 1)

Base address `http://localhost:5171/api/v1`. Requests and responses are UTF-8 JSON. Dates are `YYYY-MM-DD`. Identifiers are values returned by the API. Unknown or protected request fields are rejected. The machine-readable description is [openapi.json](openapi.json).

## Shapes

| Name | Fields |
|---|---|
| Student | `id, studentNumber, fullName, contact, isEligible` |
| Equipment | `id, equipmentCode, name, description, isAvailable` |
| Borrowing | `id, studentId, equipmentId, borrowedDate, expectedReturnDate, returnedDate, status` and, when known, `studentNumber, studentName, equipmentCode, equipmentName` |
| Error | `code, message` |

## Endpoints

| ID | Method and route | Request | Success | Errors |
|---|---|---|---|---|
| API-01 | `GET /equipment` | optional `available=true` or `false` | 200 equipment array | 400, 500 |
| API-02 | `GET /students` | optional `search` (name or number) | 200 student array | 400, 500 |
| API-03 | `GET /students/{id}` | none | 200 student | 404, 500 |
| API-04 | `POST /students` | `{studentNumber, fullName, contact}` | 201 student with `Location` | 400, 409, 500 |
| API-05 | `PUT /students/{id}` | `{studentNumber, fullName, contact}` | 200 student | 400, 404, 409, 500 |
| API-06 | `PATCH /students/{id}/eligibility` | `{isEligible}` | 200 student; same value changes nothing | 400, 404, 500 |
| API-07 | `GET /equipment/{id}` | none | 200 equipment | 404, 500 |
| API-08 | `POST /equipment` | `{equipmentCode, name, description}` | 201 equipment with `Location` | 400, 409, 500 |
| API-09 | `PUT /equipment/{id}` | `{equipmentCode, name, description}` | 200 equipment | 400, 404, 409, 500 |
| API-10 | `POST /borrowings` | `{studentId, equipmentId, expectedReturnDate}` | 201 borrowing with `Location` | 400, 404, 409, 500 |
| API-11 | `POST /checkout-requests` | `{studentId, equipmentIds, expectedReturnDate}` (two or more distinct items) | 201 `{borrowings: [...]}` | 400, 404, 409, 500 |
| API-12 | `POST /borrowings/{id}/return` | `{}` | 200 returned borrowing | 400, 404, 409, 500 |
| API-13 | `GET /borrowings/{id}` | none | 200 borrowing | 404, 500 |
| API-14 | `GET /borrowings` | `search`, `status=Active\|Returned\|All`, `sort=borrowedDate\|expectedReturnDate`, `direction=asc\|desc`; defaults `All`, `borrowedDate`, `asc` | 200 borrowing array | 400, 500 |
| API-15 | `GET /students/{id}/borrowings` | none | 200 active and returned borrowings | 404, 500 |
| API-16 | `GET /equipment/{id}/borrowings` | none | 200 active and returned borrowings | 404, 500 |

## Errors

| Status | `code` | Meaning |
|---|---|---|
| 400 | `invalid_request`, `invalid_query`, `validation_failed` | Bad body, query value or business input |
| 404 | `not_found` | The record or route does not exist |
| 405 | `method_not_allowed` | Unsupported method |
| 409 | `conflict` | Duplicate value, eligibility, limit, availability or already returned |
| 500 | `server_error` | Safe message only; no stack trace or connection details |
| 500 | `outcome_unknown` | The commit result is unknown; check the records before retrying |

A server date is used for checkout and return. Clients cannot set it.
