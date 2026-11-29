# Lab 5 Baseline Record

- **Authentic Lab 4 submission:** commit `3e9e946` on `main`, dated 2026-11-21 17:33 (+0800), "Link evidence screenshots in the traceability matrix and set honest statuses".
- **Basis:** the Lab 4 link was submitted after the final Lab 4 commit was pushed; no commits followed it before submission.
- **Lab 4 state:** Avalonia desktop with EF Core and PostgreSQL accessed directly, 25 unit tests, evidence in `docs/evidence`.
- **Tag:** `lab4-submitted` points at this commit.
- **Completed Lab 5 revision:** the commit tagged `lab5-submitted` (`git rev-list -n 1 lab5-submitted` shows its hash).
- **Refactoring disclosed:** Lab 5 adds an ASP.NET Core API, failure kinds in application results and an injectable clock. The Desktop no longer references Domain, Application or Infrastructure.

- **Baseline limitations:** some Lab 4 acceptance captures were partial; see the status column in `traceability-and-evidence.md`.
- **Before:** the desktop reached PostgreSQL in its own process through Application and Infrastructure.
- **After:** the desktop uses `Http/CampusApiClient` only; the API hosts the application and persistence layers.
- **Migrations and data:** Lab 5 added no schema migration; the Lab 4 migration and its relationships and constraints are unchanged.
- **Reproduction:** see the README for setup, the API address, data reset and evidence locations.
