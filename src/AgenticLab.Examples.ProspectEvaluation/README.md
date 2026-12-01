# Prospect Evaluation

A self-contained Agentic Lab example of a multi-agent setup: one coordinator iterates a field
development concept for a synthetic prospect, nine discipline specialists review it over A2A, and
host code calculates every estimate and the economics. All domain code, registrations, prompts,
fixtures, UI, assets, tests and this guide live in this project. It references the shared
extension library, not an executable host.

**This is a training sandbox.** The Fjordvik Basin, the prospects Lyngholm, Dypmark and Tangvik,
their resources, costs, prices and fiscal terms are invented. The formulas are simple screening
arithmetic written for this example. Nothing here is engineering, cost or investment guidance,
and no real prospect database, process simulator or cost tool is connected.

## Run

Use the repository's .NET 10/Aspire prerequisites and AppHost model provider settings:

```sh
dotnet run --project src/AgenticLab.AppHost -- --Examples:prospect:Enabled=true
```

Open **web** from the Aspire dashboard, select **Prospect Evaluation / Coordinator**, choose a
prospect and select **Start evaluation**. The starter question is filled but not sent
automatically. Use Technical view to inspect the tool calls and the nine remote specialists.

The coordinator and the specialists use the configured model provider and may incur model
charges. A full run makes one specialist request per changed estimate, so it takes a few minutes.
Deterministic tests need no model credentials. Normal startup leaves the module disabled; it
contributes no endpoints, agents, protocol tools or panel until enabled.

## How a run works

1. `ProspectGetCase` returns the prospect ID, the parameter limits, the unavailable options and
   the revisions remaining. The host binds the case to the conversation.
2. Five read-only MCP tools return the input data: `ProspectResources`, `ProspectReservoir`,
   `ProspectMetocean`, `ProspectBenchmarks` and `ProspectCommercialTerms`.
3. `ProspectDraftConcept` proposes six parameters. The host checks them and calculates the
   subsurface, wells, SURF, process, facilities, cost/schedule, operations and commercial estimates.
4. `ProspectRunEconomics` calculates cash flow, NPV, IRR, break-even price, unit cost, risked NPV
   and four sensitivities, and compares the revision with earlier ones.
5. `DelegateToAgent` sends one specialist the concept, its limits, and its own discipline's estimate
   and input data. The answer is recorded against that estimate.
6. The coordinator changes parameters and drafts the next revision. An estimate that did not
   change keeps its review, so only the changed disciplines are asked again.
7. `ProspectSubmitRecommendation` records `Proceed` or `DoNotProceed` for one revision and freezes
   the case.

The model decides what to try. The host decides what is allowed and what the numbers are.

## Agents

| Agent | Host | Role |
| --- | --- | --- |
| `ProspectCoordinator` | AiService | Drafts concepts, reads feedback and records the recommendation |
| `prospect-subsurface` | A2A | Resource basis, well rates and drainage |
| `prospect-wells` | A2A | Well count, design, cost and drilling time |
| `prospect-surf` | A2A | Subsea layout and tie-in |
| `prospect-process` | A2A | Processing capacity against well potential |
| `prospect-facilities` | A2A | Topside weight, substructure, export and power |
| `prospect-cost-schedule` | A2A | CAPEX, phasing and schedule to first production |
| `prospect-operations` | A2A | OPEX, uptime and emissions in operation |
| `prospect-commercial` | A2A | Fiscal terms, tariffs, permitting and emissions cost |
| `prospect-economics` | A2A | Cash flow, NPV, IRR, break-even, risked NPV and sensitivities |

The specialists are persona-only: they have no tools and see only the evidence packet the host
builds. Each answers with a JSON review: `verdict` (`Ready`, `Concern` or
`InsufficientEvidence`), `observations`, `concerns`, `suggestions` and `sourceIds`.

## Prospects and parameters

| Prospect | Setting | Expected outcome |
| --- | --- | --- |
| `lyngholm` | Oil, 120 m water, a host 18 km away | A tie-back gives the highest risked NPV; a platform is also positive |
| `dypmark` | Gas-condensate, 1100 m water, remote | Only an FPSO with pipeline export is available; sizing decides the value |
| `tangvik` | Small oil accumulation, 380 m water | No concept reaches a positive risked NPV |

| Parameter | Values |
| --- | --- |
| `developmentType` | `SubseaTieback`, `FixedPlatform`, `Fpso` |
| `producerCount` | 2 to 12 |
| `wellType` | `Vertical`, `Deviated`, `Horizontal` |
| `processingCapacityKboed` | A range per prospect, returned by `ProspectGetCase` |
| `exportRoute` | `Pipeline`, `ShuttleTanker` |
| `powerSource` | `GasTurbine`, `PowerFromShore` |

Some options are unavailable for a prospect: a fixed platform beyond 200 m of water, a tie-back
beyond 60 km or above the host's spare capacity, power from shore beyond 200 km, and shuttle
export of a gas-dominated stream. A tie-back uses the host's export and power, and its host
modification cost grows with the capacity it books.

Risked NPV is `chance of success x NPV - (1 - chance of success) x exploration cost`. The formulas
are in [ProspectEstimator.cs](Process/ProspectEstimator.cs).

## What the host enforces

- Case identity comes from the conversation scope, not from a model-supplied ID.
- Estimates and economics are calculated by [ProspectEstimator.cs](Process/ProspectEstimator.cs).
  The model cannot supply or change a number.
- A case has `MaxRevisions` revisions (default 3). A rejected draft and a repeated concept use none.
- Only the nine allowlisted specialists can be asked. A specialist receives the concept, its
  limits, its own discipline's estimate and the input data behind it, not the other disciplines'
  estimates. The economics specialist also receives the KPIs of earlier revisions. The caller's
  question cannot change that packet.
- A review is recorded only if it is well-formed, cites sources from its packet and has no
  concerns when `Ready`. A failed, late or malformed answer records nothing.
- A review is bound to the hash of the estimate it covered. It applies to a later revision only
  when that estimate is identical. A specialist that reports `InsufficientEvidence` can be asked
  once more about the same estimate; otherwise a recorded review stands.
- A recommendation needs the economics and a review from all nine specialists for that revision.
  `Proceed` is also refused when risked NPV is not positive or a specialist reports
  `InsufficientEvidence`; `DoNotProceed` can still be recorded. Each revision lists these reasons
  as `proceedBlockers`. Unresolved concerns are copied into the record, which also states whether
  the revision was the best one evaluated.
- After the recommendation the case is frozen. It approves nothing and commits no funds.

A rejected tool request is returned to the model as a result with `rejected`, `status` and
`reason`, so the model can read why and correct the request. The Flow view shows the same text.

## Module roles

```mermaid
flowchart LR
    Web[Web: panel] -->|case API| Ai[AiService: coordinator, tools, case state]
    Ai -->|MCP| Mcp[McpServer: five input-data tools]
    Mcp -->|HTTP, at invocation| Ai
    Ai -->|A2A| A2A[A2AServer: nine specialists]
```

[ProspectExample.cs](ProspectExample.cs) is the role-aware registration entry. The manifest claims
the five MCP tool names and the nine remote agent names, so core agents do not see them and
Discovery lists them under **Prospect Evaluation**.

The panel is read-only apart from starting and resetting a case. It shows the revisions with
their KPIs, the nine reviews for the selected revision, and four inline SVG charts: cash flow,
CAPEX phasing, schedule, and risked NPV by revision. Each chart has a text description and a data
table. Resetting archives the case and starts a new conversation.

## Configuration

```json
"Examples": {
  "prospect": {
    "Enabled": true,
    "MaxRevisions": 3,
    "MaxCases": 100,
    "InactiveTtl": "01:00:00",
    "CleanupInterval": "00:05:00"
  }
}
```

`MaxRevisions` accepts 1 to 6. Cases are held in memory and expire after `InactiveTtl` without use.
For standalone hosts, set `Examples__prospect__Enabled=true` on each participating process.

## Limits

- The SDK stops a run after 40 model round-trips. Draft, economics and one review each take one
  round-trip unless the model requests several tools together. With the default three revisions a
  fully sequential run can reach that limit. The case is kept, so sending "continue" resumes it.
  Runs during development requested a revision's reviews together, used 9 to 12 round-trips and
  took about three minutes.
- A specialist has 60 seconds to answer. A late answer is rejected and can be requested again.

## API

The API is mapped under `/examples/prospect/api` on AiService. [Prospect.http](Prospect.http)
covers the input-data reads and the create, read and archive routes. In Development the module
serves its OpenAPI document at `/examples/prospect/api/openapi/prospect.json`. There is no route
that drafts a concept, records a review or submits a recommendation; only the agent's tools do.

## Verify

```sh
dotnet test src/AgenticLab.Examples.ProspectEvaluation/Tests/AgenticLab.Examples.ProspectEvaluation.Tests.csproj
```

The tests cover the estimator (hand-checked NPV and IRR, internal consistency, unavailable
options, the outcome per prospect), the case rules, the tools, loopback MCP and A2A round trips
with a fake model, the panel and the chart geometry. They need no model credentials, and they do
not show how a real model drives the tools; check that with a run in the app.
