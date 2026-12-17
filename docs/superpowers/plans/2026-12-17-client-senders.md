# Client Senders Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let a Hermes client send from any of the addresses its configuration lists, with any display name, and read that list.

**Architecture:** A client gains `SENDERS` beside its default `SENDER`, checked at startup as `SENDER` is. `POST /api/emails` takes optional `sender` (an address from the list) and `senderName`; the handler picks the configured sender and composes `From`. `GET /api/senders` answers the calling client's own list.

**Tech Stack:** .NET 10 minimal API, FluentValidation, xUnit with `[UnitFact]`/`[FunctionalFact]`, Moq; the `ClientSettings` and `HermesApi` test helpers.

**Spec:** `/home/dev/repositories/moneta-docs/docs/superpowers/specs/2026-12-16-one-moneta-journey-design.md` (section "Hermes"), and Hermes' own requirements after Task 1.

## Global Constraints

- One use case = one branch = one issue = one pull request: issue "UC-06: Send from another of the client's senders" on Forgejo, branch `feature/uc-06-client-senders` from `develop`, one PR into `develop` (Development Workflow Document).
- `sender` compares case-insensitively with the address of `SENDER` or of one of `SENDERS`; else 400 "This client may not send from this address."
- `senderName`: trimmed; 1 to 64 characters; no control characters (CR, LF, tab, any `char.IsControl`) and none of `"<>@\`.
- `From` is `"<name>" <address>` when a name applies, else the bare address. Without `senderName`, the display name configured with the chosen address applies, if any.
- Neither `sender` nor `senderName` is logged.
- Startup refuses a `SENDERS` entry that is not one mailbox, or, when Mailgun is configured, not on `MAILGUN_DOMAIN`, naming the client and `SENDERS`.
- `GET /api/senders` answers only the caller's own senders (`SENDER` first), needs the client's key (401 otherwise), and uses no quota.
- Test names: `GivenX_WhenY_ThenZ`, with `// Given` / `// When` / `// Then` comments, as the existing tests.
- Commits authored as the owner through `/tmp/claude-1005/s/165234341519/scratchpad/ygc.sh`; lowercase Conventional Commits.

## Review Focus

1. A `senderName` that would inject a header (`"Moneta\r\nBcc: x@y.z"`) — refused with 400, nothing sent. (Task 3 test `GivenASenderNameWithALineBreak_...`.)
2. `sender` differing only in case from a listed address — accepted, and `From` uses the configured spelling. (Task 4 test.)
3. `sender` equal to the default `SENDER`'s address — accepted (not only `SENDERS`). (Task 4 test.)
4. A configured `SENDERS` value with a display name and a request with `senderName` — the request's name wins. (Task 4 test.)
5. A refused sender uses no quota (the check runs before counting). (Task 4 test.)

---

### Task 1: Specify UC-06 and its requirements

**Files:**
- Modify: `docs/requirements/Use Case Specification Document.md` (new UC-06 after UC-05; §3 traceability; UC-05's text)
- Modify: `docs/requirements/System Requirements Document.md` (new §3.9 "Senders", FR-SN-01…FR-SN-08; FR-CF-02, FR-CF-08, FR-CF-11 amended; §4.2, §4.3 fields; §5.1 endpoint; §7 matrix; §9 traceability)
- Modify: `docs/requirements/Testing Specification Document.md` if it lists cases per use case

- [ ] **Step 1: Write UC-06 "Send from another of the client's senders"**: actor a client; main flow: the client sends with `sender` (and optionally `senderName`), Hermes checks the address against the client's senders, composes `From`, delivers as UC-01. Alternative flows: AF-01 address not listed → 400 "This client may not send from this address.", nothing sent, no quota; AF-02 invalid `senderName` → 400 with the field error; AF-03 `sender` not one valid address → 400; AF-04 `GET /api/senders` without a valid key → 401. Main flow 2: reading the list.
- [ ] **Step 2: Write FR-SN-01…08** (one line each): optional `sender`; must be a listed address (case-insensitive) else 400; optional `senderName` with the rules above; `From` composition; default name from configuration; neither logged; `GET /api/senders` answers the caller's list with display names, `SENDER` first; reading uses no quota. Amend FR-CF-02 (optional `SENDERS`), FR-CF-08 (every `SENDERS` entry too), FR-CF-11 ("…except `GET /api/senders`, which answers a client its own senders and nothing else"). UC-05: Heimdall may send a scope's sender (FR-SN).
- [ ] **Step 3: Check links and traceability**

Run: `grep -c "FR-SN-" docs/requirements/*.md`
Expected: System Requirements ≥ 8 lines, Use Case Specification ≥ 2.

- [ ] **Step 4: Commit** — `docs: specify sending from listed senders`

### Task 2: Read `SENDERS` at startup

**Files:**
- Modify: `src/ArturRios.Hermes.WebApi/Clients/Client.cs`
- Modify: `src/ArturRios.Hermes.WebApi/Clients/ClientConfiguration.cs:105-165`
- Test: `tests/ArturRios.Hermes.WebApi.Tests/Unit/Clients/ClientConfigurationTests.cs`, `tests/ArturRios.Hermes.WebApi.Tests/Functional/StartupRefusalTests.cs`

**Interfaces:**
- Produces: `Client` gains `IReadOnlyList<string> Senders` — every allowed sender string as configured, `Sender` first, then `SENDERS` in index order. `Client.SenderFor(string address) : string?` — the configured sender string whose address equals `address` case-insensitively, else `null`.

- [ ] **Step 1: Write the failing tests**

```csharp
[UnitFact] GivenSendersListed_WhenReadingClients_ThenSendersHoldsTheDefaultFirstThenTheList()
// SENDER "Client <client@mg.example.com>", SENDERS:0 "Moneta <moneta@mg.example.com>", SENDERS:1 "fortuna@mg.example.com"
// Assert.Equal(["Client <client@mg.example.com>", "Moneta <moneta@mg.example.com>", "fortuna@mg.example.com"], client.Senders)
[UnitFact] GivenNoSenders_WhenReadingClients_ThenSendersHoldsOnlyTheDefault()
[UnitFact] GivenASendersEntryThatIsNotOneMailbox_WhenReadingClients_ThenTheProblemNamesTheClientAndSenders()
// SENDERS:0 "a@x.com, b@x.com" → exception message contains "Client 'personal-page'" and "SENDERS"
[UnitFact] GivenMailgunAndASendersEntryOffItsDomain_WhenReadingClients_ThenTheProblemNamesTheDomain()
// contains "SENDERS holds an address not on the Mailgun domain mg.example.com."
[UnitFact] GivenAListedAddressInAnotherCase_WhenFindingItsSender_ThenTheConfiguredSenderIsReturned()
// client.SenderFor("MONETA@mg.example.com") == "Moneta <moneta@mg.example.com>"; SenderFor("other@mg.example.com") is null
[FunctionalFact] GivenASendersEntryOffTheMailgunDomain_WhenStarting_ThenHermesRefusesToStart()   // StartupRefusalTests
```

- [ ] **Step 2: Run them to see them fail**

Run: `dotnet test --filter "FullyQualifiedName~ClientConfigurationTests|FullyQualifiedName~StartupRefusalTests"`
Expected: FAIL — `Client` has no `Senders` / `SenderFor`.

- [ ] **Step 3: Implement** `ReadSenders(section, mailgun, problem) : List<string>` beside `ReadSender`, reusing `Mailbox.AddressOfSender` and the domain check; problems "SENDERS holds a value that is not one e-mail address, optionally with a display name." and "SENDERS holds an address not on the Mailgun domain {domain}.". Build `Senders = [sender, ..senders]`; `SenderFor` on the record.
- [ ] **Step 4: Run the tests**: same command. Expected: PASS.
- [ ] **Step 5: Commit** — `feat: read a client's listed senders`

### Task 3: Accept `sender` and `senderName` on a send request

**Files:**
- Modify: `src/ArturRios.Hermes.WebApi/Emails/SendEmailRequest.cs` (add `string? Sender, string? SenderName`; update the summary: the sender may be chosen among the key's senders, never set freely)
- Modify: `src/ArturRios.Hermes.WebApi/Emails/SendEmailRequestValidator.cs`
- Test: `tests/ArturRios.Hermes.WebApi.Tests/Unit/Emails/SendEmailRequestValidatorTests.cs`

**Interfaces:**
- Produces: `SendEmailRequest(string? To, string? Subject, string? Body, string? ReplyTo, string? Sender = null, string? SenderName = null)`; `SendEmailRequestValidator.MaximumSenderNameLength = 64`.

- [ ] **Step 1: Write the failing tests**

```csharp
[UnitFact] GivenASenderThatIsNotOneAddress_WhenValidating_ThenTheErrorIs("sender must be one valid e-mail address.")
[UnitFact] GivenASenderNameOf65Characters_WhenValidating_ThenTheErrorIs("senderName must be 1 to 64 characters.")
[UnitFact] GivenABlankSenderName_WhenValidating_ThenTheErrorIs("senderName must be 1 to 64 characters.")   // "   "
[UnitFact] GivenASenderNameWithALineBreak_WhenValidating_ThenTheErrorIs("senderName must not hold control characters or any of \" < > @ \\.")
[UnitFact] GivenASenderNameWithAnAngleBracket_WhenValidating_ThenTheSameErrorIsReturned()
[UnitFact] GivenAPlainSenderAndName_WhenValidating_ThenItIsValid()   // "moneta@mg.example.com", "Moneta"
```

- [ ] **Step 2: Run them to see them fail** — `dotnet test --filter FullyQualifiedName~SendEmailRequestValidatorTests`. Expected: FAIL (compile: no `Sender`).
- [ ] **Step 3: Implement** the two fields and rules (length on the trimmed value; each rule `.When(field is not null)`).
- [ ] **Step 4: Run the tests** — same command. Expected: PASS.
- [ ] **Step 5: Commit** — `feat: accept a sender and a sender name`

### Task 4: Send from the chosen sender

**Files:**
- Modify: `src/ArturRios.Hermes.WebApi/Emails/SendEmailHandler.cs`, `SendEmailOutcomes.cs`, `Mailbox.cs`
- Test: `tests/ArturRios.Hermes.WebApi.Tests/Functional/SendEmailTests.cs` (replace `GivenASenderInTheRequest_WhenSending_ThenAnswers400AndSendsNothing` at :311, whose premise no longer holds), `tests/ArturRios.Hermes.WebApi.Tests/Unit/Emails/MailboxTests.cs`, `SendEmailLoggingTests.cs`

**Interfaces:**
- Consumes: `Client.SenderFor`, `Client.Sender` (Task 2); `SendEmailRequest.Sender/SenderName` (Task 3).
- Produces: `SendEmailOutcomes.SenderNotPermitted = "This client may not send from this address."` (unmapped → 400); `Mailbox.WithDisplayName(string sender, string? name) : string` — `"<name>" <address of sender>` when `name` is given, else `sender` unchanged.

- [ ] **Step 1: Write the failing tests** (client "personal-page" with `SENDERS:0` "Moneta <moneta@mg.example.com>"; capture the `EmailMessage` given to `api.Email`)

```csharp
[FunctionalFact] GivenAListedSender_WhenSending_ThenMailgunReceivesItFromThatSender()           // From == "Moneta <moneta@mg.example.com>"
[FunctionalFact] GivenAListedSenderInAnotherCase_WhenSending_ThenTheConfiguredSpellingIsUsed()  // sender "MONETA@MG.EXAMPLE.COM"
[FunctionalFact] GivenTheDefaultSendersAddress_WhenSending_ThenItIsAccepted()                    // sender "client@mg.example.com" → 202
[FunctionalFact] GivenASenderName_WhenSending_ThenItReplacesTheConfiguredName()                  // senderName "Moneta Billing" → "\"Moneta Billing\" <moneta@mg.example.com>"
[FunctionalFact] GivenOnlyASenderName_WhenSending_ThenTheDefaultAddressCarriesIt()               // "\"Moneta\" <client@mg.example.com>"
[FunctionalFact] GivenAnUnlistedSender_WhenSending_ThenAnswers400AndSendsNothing()               // error "This client may not send from this address."; Email never called
[FunctionalFact] GivenAnUnlistedSender_WhenSendingAtTheMinuteLimit_ThenNoQuotaIsUsed()            // limit 1: unlisted then valid → second is 202
[FunctionalFact] GivenASenderAndName_WhenSending_ThenNeitherIsLogged()                            // SendEmailLoggingTests: log text contains neither "moneta@" nor "Moneta Billing"
[UnitFact] GivenASenderWithADisplayName_WhenAddingAName_ThenOnlyTheAddressIsKept()               // Mailbox.WithDisplayName("Moneta <m@x.com>", "New") == "\"New\" <m@x.com>"
```

- [ ] **Step 2: Run them to see them fail** — `dotnet test --filter "FullyQualifiedName~SendEmailTests|FullyQualifiedName~MailboxTests|FullyQualifiedName~SendEmailLoggingTests"`. Expected: FAIL.
- [ ] **Step 3: Implement**: after validation, before the recipient check, resolve `var sender = request.Sender is null ? client.Sender : client.SenderFor(request.Sender)`; `null` → `Failure(SenderNotPermitted)` with a warning naming only the client; `From = Mailbox.WithDisplayName(sender, request.SenderName?.Trim())`.
- [ ] **Step 4: Run the tests** — same command. Expected: PASS.
- [ ] **Step 5: Commit** — `feat: send from a listed sender`

### Task 5: `GET /api/senders`

**Files:**
- Create: `src/ArturRios.Hermes.WebApi/Emails/SendersEndpoint.cs`
- Modify: `src/ArturRios.Hermes.WebApi/Program.cs:58` (map it beside `SendEmailEndpoint`)
- Test: `tests/ArturRios.Hermes.WebApi.Tests/Functional/SendersTests.cs`

**Interfaces:**
- Consumes: `ClientAuthenticator.Authenticate`, `Client.Senders`, `Mailbox.AddressOfSender`.
- Produces: `GET /api/senders` → 200 `DataOutput<IReadOnlyList<SenderView>>` with `record SenderView(string Address, string? Name)`, message "The client's senders."; 401 `SendEmailOutcomes.Unauthorized` without a valid key. Heimdall's plan consumes this shape (`data[].address`, `data[].name`).

- [ ] **Step 1: Write the failing tests**

```csharp
[FunctionalFact] GivenAClientWithSenders_WhenListing_ThenTheDefaultComesFirstWithItsName()   // [{address:"client@mg.example.com",name:"Client"},{address:"moneta@mg.example.com",name:"Moneta"}]
[FunctionalFact] GivenTwoClients_WhenOneLists_ThenItSeesOnlyItsOwn()
[FunctionalFact] GivenNoKey_WhenListing_ThenAnswers401()
[FunctionalFact] GivenTheMinuteLimitReached_WhenListing_ThenAnswers200()                     // reading uses no quota
```

- [ ] **Step 2: Run them to see them fail** — `dotnet test --filter FullyQualifiedName~SendersTests`. Expected: FAIL (404).
- [ ] **Step 3: Implement** the endpoint (display name = the part before `<`, trimmed of quotes and spaces, or `null`).
- [ ] **Step 4: Run the tests** — same command. Expected: PASS.
- [ ] **Step 5: Commit** — `feat: list a client's senders`

### Task 6: Configuration docs, changelog, full check

**Files:**
- Modify: `docker/*.env.example` (a commented `# HERMES_CLIENTS__<n>__SENDERS__0=` line under each `SENDER`, and for Heimdall's client in production the hint "one per application scope that sends as itself")
- Modify: `README.md` ("Configuring a client": `SENDERS`; the endpoint list: `GET /api/senders`)
- Modify: `CHANGELOG.md` under `[Unreleased]`: Added — a client may send from its listed senders, with any display name, and read them at `GET /api/senders`.

- [ ] **Step 1: Edit the files above.**
- [ ] **Step 2: Run the whole check** — `ci/test.sh` (format, build, both suites, 90% coverage).
Expected: exit 0, coverage ≥ 90%.
- [ ] **Step 3: Commit** — `docs: document listed senders`
- [ ] **Step 4: Push, open the PR into develop** referencing the UC-06 issue; wait for Jenkins; merge only per the owner's standing rules.
