# Engineering Insights Platform

A small working MVP for one slice of the problem: **repository inventory, ownership and maintenance
status**.

It answers three questions for every repository in an Azure DevOps organisation, and shows the
evidence behind each answer:

- **Is it actively maintained?** Active, Dormant, or Unknown.
- **Who owns it?** Inferred from the team of the most frequent pull-request approvers, resolved
  through an imported user-to-team mapping and correctable by a human.
- **Does it reach production?** From the environments its pipelines deploy to.

## Running it

```bash
dotnet run --project src/EngineeringInsights.Host
```

Then open the URL it prints. Nothing else is needed — no credentials, no database setup, no
container. The first run sweeps the mock organisation and creates a local SQLite file.

- `/` — the dashboard
- `/scalar/v1` — the API reference, where every endpoint can be called directly
- `/health` — liveness, and whether the data is mocked

The API behind it:

- `GET /api/estate` — every repository with its status, owner and the evidence for both
- `GET /api/repositories/{id}` — one repository, its corrections and what past runs saw
- `POST /api/repositories/{id}/owner` — correct the inferred owner
- `GET /api/runs` / `POST /api/runs` — the sweep history, and sweep now
- `GET /api/team-mapping` / `POST /api/team-mapping` — who is mapped, and upload a new file

```bash
dotnet test
```

## Mocked data

**Everything runs against mocked Azure DevOps responses by default, and nothing talks to a live
platform.** The dashboard says so on every page, and `isMockData` sits in the provenance of every
response that carries a verdict.

The mock is an `HttpMessageHandler`, not a stub of the client interface. That means the real client
code — URL building, JSON deserialisation and paging — runs in mock mode exactly as it would
against a real organisation. Stubbing one level higher would have skipped precisely the parts most
likely to break first. The mock pages two records at a time, so the paging loop is genuinely
exercised by thirteen repositories rather than only by an organisation large enough to have a
second page.

There is only one platform to fake, because team membership comes from a file rather than from a
directory. See below.

To point it at a real organisation, set `Collection:DataSource` to `AzureDevOps` and supply
`AzureDevOps:Organization` and a read-only PAT. The host refuses to start if either is missing,
rather than discovering it halfway through the first scheduled sweep.

## Who belongs to which team

Team membership is **imported from a CSV**, not read from Entra ID. Entra is grouped for access
control and commonly stops at the domain level, while the teams this tool is about sit inside a
domain — so reading it would not leave gaps, it would give confident answers at the wrong level.

```csv
email,name,team
ana.silva@example-bank.test,Ana Silva,Payments Platform
```

`src/EngineeringInsights.Host/seed/team-mapping.csv` is imported on startup when the `Users` and
`Teams` tables are empty, so a clone-and-run shows owners without anybody uploading anything. It
goes in **through the same importer as an upload** rather than straight into the database, so the
demo exercises the parsing, the validation and the upsert — and the seed file doubles as the
documentation of the format.

- `GET /api/team-mapping` — who is mapped, and which import it came from.
- `POST /api/team-mapping` — upload a replacement (multipart, field `file`), or use the form on
  the dashboard. Ownership is decided at sweep time, so the dashboard posts to `/api/runs` straight
  after an upload; an API caller does that themselves to see the new owners.

Three decisions worth knowing:

- **An import updates the people it names and leaves everybody else alone.** Partial exports are
  the normal case; replacing the table would mean one department's file deleted every other.
- **A file with any bad row is rejected whole.** A half-applied mapping is worse than no new
  mapping, because the rows that failed look exactly like people who have left. One person under
  two teams is a bad row, and every problem in the file is reported at once.
- **Every answer says which file it rests on.** The run records the import it used, the evidence
  panel names it, and the seed deliberately leaves two approvers unmapped so that the "approver
  nobody has mapped" case is visible on the page rather than only in a test.

The cost of a file over a directory is staleness, and it is real: Entra is maintained because being
wrong there has security consequences, where a CSV is only as current as the last export. Naming
the import next to the owner is a mitigation, not a fix.

## The shape of it

| Project | Holds | Depends on |
|---|---|---|
| `Model` | The three rules, the statuses, the evidence types | nothing |
| `Contracts` | The published API shapes | nothing |
| `Application` | Collection, queries, overrides, the mapping import — and the ports in `Interfaces/` | `Model` |
| `Proxy` | The Azure DevOps client, the mock transport, the fixture | `Model`, `Application` |
| `Data` | EF Core snapshot and mapping storage | `Model`, `Application` |
| `Presentation` | Controllers, domain-to-contract mapping | `Application`, `Contracts` |
| `Host` | Composition, the schedule, the dashboard | all |

The arrows point inwards. `Application` declares what it needs and `Data` and `Proxy` implement
it:

```
Application/Interfaces/
  Proxy/         IAzureDevOpsClient, PlatformUnavailableException  -> implemented by Proxy
  Repositories/  ICollectionRunRepository, IRepositorySnapshotRepository,
                 IOwnershipOverrideRepository, ITeamMappingRepository
                                                                   -> implemented by Data
  Services/      ICollectionService, IEstateQueryService, IOwnershipOverrideService,
                 ITeamMappingImporter, ITeamMappingDirectory       -> consumed by Presentation, Host
```

So `Application` depends on the domain and nothing else — no EF, no `DbContext`, no
`SaveChangesAsync`, and no `System.Net.Http`. Two consequences worth pointing at:

- **The platform port is stated in the application's own types.** `IAzureDevOpsClient` returns
  commits, approvals and environments, not Azure DevOps JSON shapes. The wire types, the vote
  threshold that counts as an approval and the result string that counts as a deployment all stop
  inside the adapter. Failures stop there too: it throws `PlatformUnavailableException`, so a
  platform outage is contained by code that does not know the platform speaks HTTP — while a
  cancellation the caller asked for is passed through untouched, because shutting down is not an
  outage.
- **A repository is handed whole operations rather than a transaction to manage.**
  `CompleteAsync(run, snapshots)` writes a sweep and its results together, because a half-written
  run read as current would look like an estate that had mostly stopped being maintained.

Each project registers its own types in a `ServiceCollectionExtensions`, so the composition root
is four lines — `AddApplication`, `AddStorage`, `AddAzureDevOps`, `AddApi` — and adding a service
cannot be forgotten in a host that does not own it. What stays in `Program.cs` is what a reader
needs to see in one place: the configuration binding, the guards that refuse to start without a
token, whether this run is against mocks, and the order of the startup seeding.

`Model` references no infrastructure at all, which is why the whole of the reasoning can be tested
without a database, an HTTP client or a web host. `Architecture/ReferenceGraphTests` enforces the
table above — project references are transitive, so without a test the layering is a convention
rather than a rule.

## Decisions worth knowing about

**Scheduled collection, not event-driven.** Ownership and maintenance status move over weeks. A
daily sweep is ample, costs a fraction of the API traffic, and has far fewer moving parts than
reacting to every push and pull-request event. In production the schedule belongs outside the web
host so that collection survives an API restart and two instances cannot sweep at once.

**Ownership reads a longer history than maintenance.** Ownership uses the last 20 approvals
regardless of age; dormancy uses a 90-day commit window. If both used 90 days then every dormant
repository would have no approvals in range and so no owner — and the tool would fail on exactly
the repositories it is most useful for.

**Absence of data is never a verdict.** A repository whose history cannot be read is `Unknown`, not
`Dormant`. One whose pipelines show no environment is `NoEnvironmentFound`, not "does not reach
production". Telling a team their critical service is abandoned because something timed out is the
fastest way to lose their trust in the whole tool.

**Team membership is imported, not integrated.** See above: Entra's grouping stops above the level
teams actually work at, so the MVP takes the mapping from a file and says on every screen which
file and when. Swapping the source touched the composition and nothing in the rules, which is the
point of the layering — the resolver consumes a `TeamDirectory` either way.

**A human correction wins.** `POST /api/repositories/{id}/owner` records who said so and why, and
overrides the inference on the next sweep. There is deliberately no "dismiss" button: a correction
improves the next answer where dismissing would hide the symptom. It is also the only real
measurement of how good the inference is — if people keep correcting the same team in the same
direction, the rule is wrong in a pattern rather than noisy.

**No score.** Every repository gets a status and the evidence that produced it, never a number. A
score gets averaged per team and ranked, and this is meant to be a tool teams use rather than one
used on them. A test asserts that nothing resembling a score appears anywhere in the API response.

The full write-up — interpretation, scope, architecture, alternatives, known weaknesses and how this
would evolve — is in the submission document that accompanies this repository.
