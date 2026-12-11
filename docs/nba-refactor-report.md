# WealthFlow next-best actions implementation report

## Behavior

A complete analysis uses one Gemini request per model attempt, down from two. The request carries redacted conversation turns, their speakers and the latest customer message. Gemini supplies the existing summary, sentiment and draft reply plus a primary issue and optional secondary issue, resolution report, clarification flag and requested duration. The application validates these values. A missing or invalid intent uses local guidance while valid text fields remain available. The standalone NBA endpoint uses one request per attempt.

C# selects up to three distinct recommendations, orders them by `TicketPriority` and attaches a reason, policy key and source. Application and KYC lookups use the ticket owner's records. A unique match is required. Each recommendation is presented to the support agent for review.

| Representative case | Recommendation | Priority |
| --- | --- | --- |
| Stuck transfer with an explicit 24-hour demand | Obtain the reference through official support and investigate debit and recipient status. Record the requested duration as the customer's request. | High |
| Routine refund enquiry | Verify the original payment and reversal through payments support. | Medium |
| Reported unauthorized transaction | Refer suspected misuse to the official security channel. | Critical |
| Unreadable address proof on a filed application | Identify the rejected proof and consult the reviewing admin about a clearer copy. | Medium |
| Two plausible owned applications | Ask for the reference from My Applications. | Low |
| Customer confirms resolution | Confirm whether further help is needed. | Low |

## Services inventory and integration changes

Physical line counts include comments and blank lines. Rows with a positive final count are the complete final AISupport Services folder.

| File | Before | After | Purpose |
| --- | ---: | ---: | --- |
| `GeminiAIService.cs` | 150 | 147 | Extends the existing combined JSON request with an intent object. The standalone NBA endpoint requests intent only. |
| `IAIService.cs` | 14 | 14 | Existing public contract. |
| `NextBestActionService.cs` | 0 | 158 | New. Validates the intent and selects up to three policy-grounded actions using verified facts and ticket priority values. |
| `TicketContext.cs` | 0 | 162 | New. Merges safe conversation preparation and owner-scoped product, application and document lookups. |
| `SavedAnalysis.cs` | 110 | 101 | Stores validated intent with existing version metadata. Rechecks facts before saving and rebuilds current actions when reopening a ticket. |
| `SupportPolicy.cs` | 115 | 78 | Retains the shared privacy filter, text-output safeguards and verified facts used by Gemini. Removes ranking and obsolete reply helpers. Loads current synthetic policies with file-change support. |
| `FallbackAIService.cs` | 30 | 30 | Uses the new local recommendations behind the existing controller fallback contract for all six assistant endpoints. |
| `ITicketService.cs` | 16 | 16 | Existing ticket management contract. |
| `TicketService.cs` | 120 | 120 | Existing ticket creation and messaging. |
| `TicketService.Queries.cs` | 130 | 130 | Two integration lines load the new context and await restoration of staff-only analysis in ticket detail. |
| `TicketService.Status.cs` | 117 | 117 | Existing assignment and status transitions. |
| `TicketAdvice.cs` | 147 | 0 | Removed. Decision rules are in NextBestActionService. |
| `TicketFacts.cs` | 116 | 0 | Removed. Owner-scoped retrieval is in TicketContext. |
| `TicketConversation.cs` | 149 | 0 | Removed. TicketContext retains privacy-aware chronology and speaker attribution. The legacy NBA vocabulary and spelling corrections were deleted. |

The Services folder went from 12 files and 1,214 lines to 11 files and 1,073 lines. This removes 141 lines (11.6%). The AI-related subset went from eight files and 831 lines to seven files and 690 lines (17.0% fewer lines). TicketContext has 162 lines to keep safe chronological conversation preparation and scoped EF queries together. NextBestActionService has 158 lines covering intent validation, prioritization and the application/document branches. The fallback and policy files continue serving the existing controller and three completed text features.

## Other affected files

| File | Before | After | Reason |
| --- | ---: | ---: | --- |
| `tests/WealthFlow.Tests/TicketAdviceTests.cs` | 81 | 64 | Checks application stages, contradiction handling, document requirements and catalog terms. |
| `tests/WealthFlow.Tests/TicketAdviceTests.Ranking.cs` | 110 | 70 | Replaces tie-ranking tests with intent, priority, deadline, clarification, injection and multi-issue cases. |
| `tests/WealthFlow.Tests/TicketAdviceTests.Api.cs` | 162 | 191 | Exercises existing API contracts, access control, ambiguous matches, invalid intent, provider failure, concurrent saves and inferred KYC lookup after reopening. |
| `tests/WealthFlow.Tests/TicketAdviceTests.Setup.cs` | 126 | 118 | Updates the synthetic provider fixture to return intent in the combined payload. |
| `tests/WealthFlow.Tests/TicketConversationTests.cs` | 150 | 177 | Checks request count, privacy, saved IDs, policy revision handling, legacy rows and new messages. |
| `tests/WealthFlow.Tests/LiveGeminiTests.cs` | 82 | 97 | Checks six existing sentiment and text scenarios and adds standalone refund and fraud classification. |
| `README.md` | 68 | 68 | Updates the reviewer description and request count. |
| `PROJECT_GUIDE.md` | 100 | 100 | Updates the service walkthrough and live test description. |
| `docs/architecture.md` | 1286 | 1270 | Updates the rule codes, persistence behavior and reviewer steps. |
| `docs/nba-refactor-report.md` | 0 | 73 | Supplies the requested implementation report. |

## Compatibility and persistence

The existing API routes, DTOs, enum values, dependency registrations, PostgreSQL schema and Scalar API contracts remain compatible. The change uses the existing summary and action tables. Concurrent generations acquire a per-ticket PostgreSQL row lock only for the save transaction, after the provider call. The transaction rechecks the conversation and banking facts and uses the configured EF retry strategy.

Reopening a ticket recomputes actions from the saved intent and current records. The API preserves the identity of matching saved actions. A policy revision prompts review of the updated demo policy. A conversation change marks the analysis outdated. A verified fact change refreshes the actions and withholds an obsolete reply while retaining the saved summary and sentiment. Existing rows with conversation and fact versions but without intent metadata use conservative local recommendations.

## Verification

| Check | Observed result |
| --- | --- |
| Baseline backend Release build and PostgreSQL suite | Zero warnings or errors. 40 passed. The opt-in live test was skipped. |
| Full suite with configured live Gemini | 41 passed, zero failures and zero skips. The live test exercised six combined conversations and two standalone NBA requests. |
| Final offline suite after adding the inferred-KYC reopening assertion | 40 passed, one opt-in live test skipped. Release build had zero warnings or errors. |
| Frontend | Production Vite build, TypeScript compilation and unused-symbol checks passed. Vite printed dependency directive and config-loader warnings. |
| Request count | The provider fixture observed one request for a complete successful analysis. |
| Freshness and access | Integration checks covered simultaneous first saves, changes during generation, policy revisions, legacy rows, staff-only results and isolation from another customer's applications. |

The verification used synthetic data and disposable PostgreSQL databases. The application has no transaction or refund ledger, so payments guidance directs staff to investigate through the approved channel. Generated intent and reply wording can vary across model runs. Browser interaction and deployment were outside this verification.
