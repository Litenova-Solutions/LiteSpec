# HTTP API

**Stack:** any
**Concern:** web-api

The WebApi layer is the thin HTTP boundary of a LiteSpec backend. It turns each HTTP request into a message for the Application layer, dispatches that message, and maps the result back to a stable HTTP response. This page is for developers who build endpoints, routes, and the generated OpenAPI contract. A boundary that takes on behavior or invents its own contract drifts from the records, so each rule below keeps the boundary thin and the contract derived from code.

## Concepts

### Endpoints Carry One Operation

An endpoint converts HTTP input to an Application message, dispatches that message through its mediator, and maps the result to the HTTP response. One endpoint class serves one route operation and sits in the `WebApi/{Aggregates}/{UseCase}/` folder of its use case, with a module-level use case under the `Module` segment in `WebApi/Module/{UseCase}/`. Endpoints with no use case live in the host project: protocol endpoints, static assets, and development-only tooling, each carrying the mark naming the record it serves.

The Claimwick submit-expense endpoint shows the shape: it reads the HTTP request, maps it to the submit command, dispatches the command through the command mediator, and maps the result to the response. It holds no business rule, reaches no store, calls no provider, and catches no failure. Behavior lives in the handler, target authorization lives in the application guard, and error responses come from the one global handler. An endpoint constructor takes mediators and HTTP-boundary services such as the actor accessor, while a handler takes no mediator and no HTTP-boundary service.

Endpoint policies check the caller, while the guard decides on the target. An endpoint enforces coarse authenticated, role, or scope policies and applies a stable forbidden-or-not-found policy where revealing that a resource exists leaks information. A use case that a provider callback runs keeps its pipeline handler in the module `Infrastructure/Pipeline/` folder carrying the use case mark as its endpoint, so the use case maps no route and no screen calls it.

### Errors Share One Shape and One Handler

Every error response uses RFC 9457 Problem Details: a standard body carrying a stable application `code`, the current `traceId`, and one `errors` entry per field failure. The stable code lets a client branch on the failure without parsing prose, and the trace identifier ties the response to its diagnostics. One global handler produces every error response from every failure type, so the same failure answers the same status and code from every endpoint.

The Claimwick product shows the consistency: reimbursing an expense that is not approved answers 422 with the code `spending.not-approved`, whatever endpoint received the request. The outcome table below assigns each result its status, and the global handler answers exactly that status. Only an unexpected fault answers 500, so a 500 reading means the server failed.

| Outcome | Status |
|:---|:---:|
| Successful read | 200 |
| Successful command with a response body | 200 |
| Successful creation of a readable resource | 201 with the resource location |
| Successful creation without a read route | 201 |
| Successful command without a response body | 204 |
| Structural validation failure | 400 |
| Missing or invalid authentication | 401 |
| Authenticated but forbidden | 403 |
| Resource unavailable under the disclosure policy | 404 |
| Absent details of a single-resource query | 404 |
| Generic conflict or unstated rule | 409 |
| Written refusal | Its stated status, else the status its category decides |
| Written refusal, category `invalid-input` | 400 |
| Written refusal, category `forbidden` | 403, or the declared 404 disclosure policy |
| Written refusal, category `not-found` | 404 |
| Written refusal, category `precondition` | 422 |
| Written refusal, category `conflict` | 409 |
| Written refusal, category `gone` | 410 |
| Written refusal, category `rate-limited` | 429 |
| Written refusal, category `unavailable` | 503 |
| Upstream refusal | 503 |
| Abuse limit exceeded | 429 with a `Retry-After` header |
| Accepted background operation | 202 with status location |
| Unexpected failure | 500 |

### Routes Name Resources

A route uses lowercase plural resource segments, kebab-case subresources, route parameters for identity, query parameters for filtering, and the body for command data. A route carries the authenticated actor identifier with the actor intentionally addressing another actor as a resource. For a transition past the five verbs, AIP-136 defines the custom-method form.

A command route carries the aggregate plural, and a custom action ends with the use-case verb as its last segment: `POST /api/expenses/{id}/reimburse`. A POST to the collection, a PUT, PATCH, or DELETE on one resource, and a verb the HTTP method already states keep the plain resource route. A partial update travels as PATCH with the `application/merge-patch+json` media type and names the changed members in the body; a PUT replaces the whole resource, and DELETE stays a hard-state transition. Each path parameter names its own resource identity, as in `/api/posts/{postId}`, while a `details` segment takes the aggregate name.

### Collections Page with Cursors

A collection endpoint applies deterministic ordering with the default limit and the maximum limit its use-case record declares, capped at 100. A use case with stricter needs declares its smaller maximum in its record `paging` with the reason on the record. A collection over a proven bounded dataset declares offset paging in its record with the bound that makes it safe, while the public contract stays cursor-shaped.

Paging cursors stay opaque: a malformed cursor, or an unsupported cursor version, answers 400 with code `invalid-cursor`. A cursor carries a version with the last stable sort values, including a unique tie-breaker matching the query order, and no sensitive value in readable form. A request uses `after` as the opaque cursor with `limit` as a positive integer, and the endpoint reads one record past the limit to find the next page. The response uses one shape with `items` and a `page` holding `limit`, `nextCursor`, and `hasMore`.

### The Contract Derives from Code

The OpenAPI document generates during the Release build from the code, with no handwritten copy. Each operation declares a stable `operationId` for client method names, with its authorization, request, success, and Problem Details metadata, plus an explicit summary. Comments on handlers carry no contract documentation. The committed artifact lives at `apps/api/openapi/{ProjectName}.json` when a frontend or external consumer reads the API, or at the path `client.contract` in `.litespec/project.yaml` names, so each contract change shows in review and the gate fails on a document that went unregenerated.

Declared security schemes and per-operation requirements derive from the registered authentication schemes, and an operation with an anonymous grant declares no security requirement. Each schema declares the closed value set, bounds, format, and control headers of its fields, such as `Idempotency-Key` or `If-Match`, with closed sets and result shapes derived from code rather than handwritten copies. Build-time generation boots the host, so a composition that starts with a secret, a certificate, or a reachable dependency behind it generates from a generation environment without hosted dependencies or moves each startup refusal to first use, with the project recording the answer it uses. API exploration and diagnostic endpoints map in Development only.

### Field Shapes Stay Uniform

A transport model mirrors the Domain closed set behind it: a label-only set publishes a string `enum`, while a data-bearing set maps to a polymorphic model with one case per variant, published as `oneOf` with a string discriminator such as `type` or `outcome`. The discriminator strings equal the Domain union stable case codes. Each wire contract is a dedicated transport model in the endpoint folder; the public contract reuses no Domain or Application type, and each layer keeps its own contract type.

Numbers, money, booleans, time, and vocabulary follow the transport conventions stated below: plain numbers, one `Money` object, camel-case condition names, the `At` suffix, and shared words such as `created`, `languageTag`, and `displayName`. A request body names a failure with `code` for the class and `reason` for the explanation, mirroring the response pair. Field names carry no type prefix and no noise word from the `data`, `info`, `item`, `object`, `value`, `thing` list. Transport types take the names the suffix table assigns their boundary roles, so an endpoint request ends in `Request`, an endpoint response ends in `Response`, and a polymorphic case ends in `Model`.

### Compatibility for Independently Deployed Consumers

Some consumers ship on their own schedule: public clients, partner clients, mobile apps, and readers of published events. Each contract change reaching an independently deployed consumer gets a verdict: breaking, compatible, or needs review. The reviewer records the verdict, so the decision reaches consumers announced instead of silent. Removal, rename, tightened input, narrowed value, response, status, or authentication changes count as breaking. A consumer depends on each element of the contract: a field it reads, a status it branches on, or a scheme it implements. Removing, renaming, narrowing, or retyping any of them breaks the consumer depending on it.

Removed query output fields, refusal codes, and integration-event payload fields count as breaking for the same reason. Consumers read output fields, branch on refusal codes, and parse event payloads, so a removed field breaks every consumer relying on it while the route stays green. Added enum values and polymorphic subtypes go through consumer review first, since generated clients switch over every value and reject a valid response with no branch for the new case.

Optional fields, endpoints, and query parameters count as compatible when existing callers send and interpret the same values as before. Stable Problem Details codes stay under the same verdict scheme: removing or reassigning a stable code counts as breaking, since consumers branch on codes the way they branch on statuses. An unclear change counts as breaking with consumer review, because a structural comparison proves less than a person judging consumer impact, and a spare review costs less than a broken consumer. Integration-event changes use the same three verdicts, keeping one shared meaning across HTTP responses and events.

Each release stores its OpenAPI document as a retained baseline artifact. The current document gets compared with the supported baseline both locally and in continuous integration: the local run catches a breaking change while rework stays cheap, and the integration run catches it when the local run was skipped. Continuous integration fails a breaking diff unless a new API version or a recorded consumer decision authorizes it, forcing the compatibility decision while versioning stays possible. Local verification and continuous integration share the same OpenAPI diff tool, giving each change one classification in both places.

A breaking contract ships behind a new route or a documented media-type version, serving both contracts at once while each consumer moves on its own schedule. The previous version stays available for its declared support window. Each planned removal announces itself twice: a documented deprecation signal on the operation itself, such as `Deprecation` and `Sunset` headers, and an entry in the consumer `CHANGELOG.md` where teams plan.

The versioning decision states affected consumers, deadline, and removal condition before anything goes away, and each deprecation decision records the sunset date with the replacement operation. Breaking event changes ship in a new event version beside the retained one, retiring only after the declared support window with a deprecation notice. A breaking Behavior change past production travels as a decision stating consumer impact: which consumers break, what they change, and when the old shape goes away.

Problem Details type, code, field-error codes, and documented statuses are versioned contract elements. Consumer failure paths branch on them with the least test coverage, so changing them outside versioning breaks the path with the thinnest proof. A new error outcome joins the contract only when existing consumers handle an unknown code safely, keeping old clients working against the new contract. Each first-party generated client compiles and exercises its changed operations against the changed document. The client compiler and its exhaustive switches catch breaking changes a structural comparison misses.

## Standards

### Return Stable Problem Details

**ID:** `litespec/core/backend-api#return-stable-problem-details`

**Strength:** required

**Applies to:** artifact: any

**Statement:** An error response MUST use [RFC 9457](https://datatracker.ietf.org/doc/html/rfc9457) Problem Details carrying a stable application `code`, the current `traceId`, and an `errors` entry for each field failure.

**Rationale:** A stable code lets a client branch on the failure without parsing prose, and the trace identifier ties the response to its diagnostics. One entry per field failure reports the whole request in a single answer, and one handler keeps every endpoint consistent.

**Example:** A validation failure returns this body:

```json
{
  "type": "https://example.test/problems/validation",
  "title": "Request validation failed",
  "status": 400,
  "detail": "One or more values are invalid.",
  "instance": "/api/posts",
  "code": "validation-failed",
  "traceId": "4bf92f3577b34da6a3ce929d0e0e4736",
  "errors": [
    {
      "field": "title",
      "code": "required",
      "message": "Title is required."
    }
  ]
}
```

`type` is a stable absolute URI owned by the consumer. `errors` appears with validity findings, carrying their member, code, and message. `code` carries the refusal result stable code, and `detail` carries the free-form prose explanation. WebApi maps Application member names to their public JSON field names. `traceId` carries the trace identifier from the current [W3C Trace Context](https://www.w3.org/TR/trace-context/) `traceparent`, with the request identifier as fallback. The same shape applies to authentication and authorization failures.

The global handler maps validation failures to 400 and missing targets through the operation disclosure policy. It maps forbidden failures to 403 or the declared 404. The derived `invalid-input` refusal answers 400, the derived `forbidden` refusal answers 403 or the declared 404, and the derived `conflict` and `rule-not-stated` refusals answer 409. Each written refusal answers the status its refusal record states, and a refusal that states no status answers the status its canonical category decides: `invalid-input` 400, `forbidden` 403 (or the declared 404 disclosure policy), `not-found` 404, `precondition` 422, `conflict` 409, `gone` 410, `rate-limited` 429, and `unavailable` 503. Unexpected failures answer 500 with code `internal-error`. It maps each known domain failure individually. It reports no cancellation from a disconnected request as an application error.

In the Claimwick product, reimbursing an expense that is not approved ends with `result/reimburse-expense.not-approved`, which carries the code `spending.not-approved` and the status 422. The global handler answers:

```json
{
  "type": "https://example.test/problems/not-approved",
  "title": "Not approved",
  "status": 422,
  "detail": "The expense is not approved.",
  "instance": "/api/expenses",
  "code": "spending.not-approved",
  "traceId": "4bf92f3577b34da6a3ce929d0e0e4736"
}
```

The endpoint catches no failure.

![A domain failure or a validation failure reaches the global handler, which no endpoint preempts. The handler selects the HTTP status and returns a Problem Details body carrying the stable code, the trace identifier, and one entry per field failure.](../assets/diagrams/backend-error-flow.svg)

**Checked by:** `litespec model check` reports `refusal-status-drift` (level S) for a module refusal catalog that omits a declared refusal code or maps a status that disagrees with the refusal category. Whether every error response carries the stable code, the traceId, and one errors entry per field failure is reviewed: look at the error responses at the API boundary.

### Bound Every File Upload

**ID:** `litespec/core/backend-api#bound-every-file-upload`

**Strength:** required

**Applies to:** artifact: endpoint; when: upload

**Statement:** A file upload operation MUST accept no file larger than the size its use-case record declares and no media type outside the media types its use-case record declares.

**Rationale:** A declared size and media-type bound tells the server what to accept before storage, and tells a reviewer the limit beside the use case that owns the file. An upload without both bounds lets one caller send work the server agreed to neither store nor inspect.

**Example:** The Claimwick submit-expense upload declares the size and the image media types a receipt photo carries. The server turns away a larger file or another media type before it stores anything.

**Reviewed for:** Does every upload operation declare its size and media-type bounds, and refuse files outside them? Look at each upload endpoint beside its use-case record.

### Prove Every Upload Type from Its Content

**ID:** `litespec/core/backend-api#prove-every-upload-type-from-its-content`

**Strength:** required

**Applies to:** artifact: endpoint; when: upload

**Statement:** A file upload operation MUST determine the file type from the file content rather than the media type or file name the client claims.

**Rationale:** A claimed media type and a file name are caller input. Either one says image while the bytes carry something else. Reading the type from the content enforces the declared media-type bound on what the server stores rather than on what the caller says it sent.

**Example:** A Claimwick receipt photo named as an image stores as an image with the bytes reading as one of the declared image types. Bytes of another type meet a refusal, even with the name and claimed type agreeing.

**Reviewed for:** Does every upload operation read the file type from the bytes rather than the claimed media type or file name? Look at the type check of each upload endpoint beside the declared media types.

### Store Every Upload Through Infrastructure

**ID:** `litespec/core/backend-api#store-every-upload-through-infrastructure`

**Strength:** required

**Applies to:** artifact: command-handler, endpoint; when: upload

**Statement:** File storage for an upload MUST live in Infrastructure.

**Rationale:** File storage is provider work beside aggregate storage. Infrastructure owns the storage provider, its configuration, and its errors, so a project changes where files live without touching an endpoint or a handler.

**Example:** The Claimwick endpoint for a receipt photo converts the request to its command and dispatches it, the handler stages the expense, and Infrastructure writes the photo bytes to the configured store.

**Reviewed for:** Does any endpoint or handler write file bytes to a storage provider directly? Look at the upload endpoints and handlers beside the Infrastructure storage code.

### Authorize Every File Download Through Its Owning Use Case

**ID:** `litespec/core/backend-api#authorize-every-file-download-through-its-owning-use-case`

**Strength:** required

**Applies to:** artifact: endpoint; when: upload

**Statement:** A caller MUST reach a stored file only through a download use case authorized from the access that use case declares.

**Rationale:** A stored file carries the data of the record it belongs to. A direct storage address serves that data to anyone holding the address, past the owning grant and tenant scope. Routing each download through its owning use case keeps one authorization decision for the file and for its record.

**Example:** A Claimwick receipt photo downloads through the use case that owns the expense, so the declared access decides who reads the photo, and no storage address serves it on its own.

**Reviewed for:** Is every stored file reachable only through a download use case with its declared access? Look at the download endpoints and the storage addresses beside each owning use case.

### Require the Marker Header on Cookie-Authenticated Writes

**ID:** `litespec/core/backend-api#require-the-marker-header-on-cookie-authenticated-writes`

**Strength:** required

**Applies to:** artifact: any

**Statement:** The API MUST enforce the project's marker header strictly on requests authenticated by a browser session cookie, refusing a cookie-authenticated write without it, while passing through non-cookie Bearer-authenticated API and hosted MCP endpoints (`/mcp`), OAuth 2.1 protocol endpoints (`/oauth/token`, `/oauth/register`), and signed webhook endpoints, which carry their own cryptographic authentication and must never accept browser cookies.

**Rationale:** Cookies travel with every request, including ones a malicious page triggers, and a page on another site adds no custom header. A marker missing from a cookie-authenticated write exposes a cross-site forgery, so the check belongs on that authentication path alone. Bearer-authenticated API calls, hosted MCP calls, OAuth 2.1 protocol calls, and signed webhooks carry their own credentials and accept no browser cookies, so the marker adds no protection there and would reject valid protocol traffic.

**Example:** The header takes the form `X-<Project>-Request: 1`, with the exact name set in project configuration. Browser writes to Claimwick's /api/* and /oauth/consent require X-Claimwick-Request: 1, while POST /mcp and POST /oauth/token authenticate via Bearer token or PKCE without cookies and are exempt from the browser marker header. The refused request answers 401, since it arrives unauthenticated.

**Reviewed for:** Does every cookie-authenticated write without the marker header answer 401, and do Bearer, OAuth protocol, MCP, and signed webhook writes pass through without it? Look at the write requests, their authentication schemes, and the marker middleware.

### Bound Collection Queries

**ID:** `litespec/core/backend-api#bound-collection-queries`

**Strength:** required

**Applies to:** artifact: endpoint; when: query

**Statement:** A collection endpoint MUST apply deterministic ordering, its record's declared default limit, and its record's declared maximum limit of 100 or lower.

**Rationale:** One unbounded read causes unbounded database and serialization work. Deterministic ordering keeps pages stable, the declared default limit bounds the common case, and the declared maximum of 100 or lower caps the worst case. The use-case record declares its paging with order, cursor or offset, default limit, and maximum limit, and the endpoint applies exactly that.

**Example:** A request uses `after` as an opaque cursor and `limit` as a positive integer. The implementation fetches one record beyond the requested limit to determine whether another page exists. The response uses one shape:

```json
{
  "items": [],
  "page": {
    "limit": 20,
    "nextCursor": null,
    "hasMore": false
  }
}
```

**Reviewed for:** Does every collection response apply deterministic order with the declared default and maximum limits? Look at the collection responses beside their records.

### Declare Stable Operation Metadata in the Contract

**ID:** `litespec/core/backend-api#declare-stable-operation-metadata-in-the-contract`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** An operation MUST declare a stable `operationId`, its authorization, request, success, and Problem Details metadata, and a summary.

**Rationale:** Generated clients name their methods from `operationId`. An unstable name renames client code on every generation. Authorization metadata cites the enforced policies and Problem Details metadata covers each documented failure status, so the client models security and failure before its first call. Comments on handlers carry no contract documentation, so operations carry explicit summaries.

**Reviewed for:** Does every operation in the generated contract declare its operationId, authorization, request, success, failure, and summary entries? Look at the operations in the generated contract.

### Name the Use Case on Every Published Operation

**ID:** `litespec/core/backend-api#name-the-use-case-on-every-published-operation`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** Every operation in the generated contract MUST carry `x-litespec-use-case` naming the use case its endpoint implements.

**Rationale:** The `operationId` names an operation for client code, cased for method names, so it carries no record identifier. The extension holds the identifier itself, which the OpenAPI specification reserves for this kind of metadata, and takes an integrator from an operation straight to its specification page. The value comes from the generated map of operation names to use cases, so it is written once, in the endpoint mark.

**Example:** The Claimwick operation `SubmitExpense` carries `"x-litespec-use-case": "use-case/spending.submit-expense"`.

**Checked by:** `litespec model check` reports `operation-use-case-drift` (level S) for an operation in the committed contract whose `x-litespec-use-case` is missing or differs from the use case its endpoint's mark names.

### Keep One Name for a Use Case Across Layers

**ID:** `litespec/core/backend-api#keep-one-name-for-a-use-case-across-layers`

**Strength:** required

**Applies to:** artifact: endpoint, use-case

**Statement:** Each use case MUST carry its name unchanged in its message type, operation id, and audit action.

**Rationale:** A use case that reads one way in its record, another in its message type, and a third in its audit action forces every trace across layers through a translation table held by the author alone. The record id is the name; the message type, the endpoint operation id, and the audit action repeat it in their own casing, so a reader follows one name from the page to the wire to the audit log.

**Example:** `use-case/spending.reimburse-expense` travels as `ReimburseExpenseCommand`, operation id `ReimburseExpense`, and audit action `reimburse-expense`; an operation id of `PayExpense` is reported.

**Reviewed for:** Does every message type, operation id, and audit action carry its use case name? Look at each use case's message type, operation id, and audit action beside its record.

### Keep Each Endpoint to One Operation Mapping

**ID:** `litespec/core/backend-api#keep-each-endpoint-to-one-operation-mapping`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** An endpoint MUST map one route operation to one Application message and map the result to the HTTP response with no business rule, store access, provider call, or failure mapping.

**Rationale:** Behavior lives in the handler, target checks live in the guard, and failures flow to the global handler. An endpoint holding one mapping keeps each of those homes visible, so a reviewer finds the rule, the check, and the error shape in one place each.

**Example:** The Claimwick submit endpoint reads its request, maps it to the submit command, dispatches it, and maps the result to the response. It holds no business rule, reaches no store, calls no provider, and catches no failure.

**Reviewed for:** Does every endpoint map one route operation to one Application message with no business rule, store access, provider call, or failure mapping? Look at each endpoint beside its handler, guard, and the global handler.

### Bind Route Identity to Typed Identifiers

**ID:** `litespec/core/backend-api#bind-route-identity-to-typed-identifiers`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** An endpoint MUST bind each route and query identifier directly to its typed identifier with no raw identifier parsing in the endpoint.

**Rationale:** Parsing in the endpoint copies converter logic into every route, so one endpoint accepts a shape another turns away. Typed binding verifies once at the boundary, so the contract shows the identifier shape and a malformed value answers 400 with no handler code.

**Example:** The Claimwick expense route binds `expenseId` to `ExpenseId`. A malformed value answers 400 at binding, and the handler receives only a valid `ExpenseId`.

**Reviewed for:** Does every route and query identifier bind directly to its typed identifier with no parsing in the endpoint? Look at each endpoint signature beside its route template.

### Resolve Session and Workspace Through Shared Binding

**ID:** `litespec/core/backend-api#resolve-session-and-workspace-through-shared-binding`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** An endpoint MUST obtain the verified session and workspace from the shared session binding with no per-endpoint claim extraction.

**Rationale:** A claim read in each endpoint copies authentication logic across the boundary, so one endpoint checks expiry while another misses it. One shared binding verifies once, so every endpoint receives the same verified values.

**Example:** The Claimwick approval endpoint receives the verified session and workspace from the shared binding. The handler checks the approval rule against those values with no claim code in the endpoint.

**Reviewed for:** Does every endpoint receive the verified session and workspace from the shared binding with no claim extraction in the endpoint? Look at each endpoint beside the shared binding.

### Place Agent Tool Adapters Outside WebApi

**ID:** `litespec/core/backend-api#place-agent-tool-adapters-outside-webapi`

**Strength:** required

**Applies to:** artifact: port

**Statement:** An agent or MCP tool adapter MUST live in `Mcp/{Aggregates}/{UseCase}/` or `Mcp/Module/{UseCase}/` beside `WebApi/` with shared plumbing in `Platform/Mcp/`.

**Rationale:** An HTTP endpoint and a tool adapter answer through different models, so one folder holding both forces a reviewer to check two contracts together. A sibling folder keeps each transport beside the use case it serves, so the HTTP contract stays clean.

**Example:** The Claimwick reimburse tool adapter lives in its sibling MCP folder while its HTTP endpoint stays in `WebApi/`. Shared tool plumbing lives in `Platform/Mcp/`.

**Reviewed for:** Does every agent or MCP adapter live in `Mcp/{Aggregates}/{UseCase}/` with shared plumbing in `Platform/Mcp/` and no adapter code in `WebApi/`? Look at each module beside its `WebApi/` folders.

### Publish Each Closed Set as a Contract Enumeration

**ID:** `litespec/core/backend-api#publish-each-closed-set-as-a-contract-enumeration`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** The contract MUST publish each label-only closed set as a string `enum` with only the listed entries allowed.

**Rationale:** A handwritten copy drifts from Domain, so a client sends a value the server drops and review finds two lists. A derived `enum` keeps one list from Domain to the wire, so generators emit the same options the server accepts.

**Example:** The Claimwick review outcome publishes `["approved", "rejected", "needs-receipt"]` as a string `enum`. Only those entries are allowed.

**Reviewed for:** Does every label-only closed set publish a string `enum` with only the listed entries allowed? Look at the closed sets in the contract beside Domain.

### Publish Each Typed Identifier with an Explicit Format

**ID:** `litespec/core/backend-api#publish-each-typed-identifier-with-an-explicit-format`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** The contract MUST publish each typed identifier with an explicit schema format naming its lexical shape.

**Rationale:** A plain string hides the identifier shape, so a client sends a well-formed string the binder drops and codegen emits a generic type. An explicit format shows the shape on the wire, so generators emit the correct wrapper and a malformed value answers 400 at binding.

**Example:** The Claimwick `ExpenseId` publishes a string schema with format `expense-id`. Generated clients emit a typed wrapper for it.

**Reviewed for:** Does every typed identifier publish an explicit schema format? Look at the identifier schemas in the contract.

### Publish Each Decimal with a Strict Schema Type

**ID:** `litespec/core/backend-api#publish-each-decimal-with-a-strict-schema-type`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** The contract MUST publish each decimal field with a strict schema type carrying no string-or-number union.

**Rationale:** A union forces every consumer to coerce, so one client parses a number while another parses a string and precision drifts between them. One strict type keeps a single shape from the serializer to each consumer.

**Example:** The Claimwick expense total publishes its decimal with a strict decimal type and no union. Consumers read one shape for every value.

**Reviewed for:** Does every decimal field publish a strict schema type with no string-or-number union? Look at the decimal fields in the contract.

### Publish Empty Responses as No Content or Concrete Models

**ID:** `litespec/core/backend-api#publish-empty-responses-as-no-content-or-concrete-models`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** Every operation MUST answer either `204 No Content` with no body or a concrete payload model with no open unknown-object schema.

**Rationale:** An open unknown map hides the response shape, so clients branch on undocumented fields and generators emit loose maps. A `204` shows an intentional empty answer, so every other operation shows its concrete shape.

**Example:** The Claimwick approval answers `204 No Content` with no body. The Claimwick read answers its concrete expense model.

**Reviewed for:** Does every operation answer either `204 No Content` or a concrete model with no open unknown-object schema? Look at the response schemas in the contract.

### Classify Each Contract Change by Consumer Impact

**ID:** `litespec/core/backend-api#classify-each-contract-change-by-consumer-impact`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** Each contract change reaching an independently deployed consumer MUST carry a recorded verdict of breaking, compatible, or needs review, with an unclear change counting as breaking.

**Rationale:** Removal, rename, tightened input, narrowed value, response, status, or authentication changes count as breaking, and removed output fields, refusal codes, and integration-event payload fields break the same way. Optional fields, endpoints, and query parameters count as compatible when existing callers send and interpret the same values as before. Added enum values and polymorphic subtypes go through consumer review first, since generated clients switch over every value. An unclear change counts as breaking with consumer review, because a spare review costs less than a broken consumer.

**Example:** Removing the receipt field from the Claimwick expense response is breaking, because clients read it while the route stays green. Adding an optional filter parameter is compatible, because existing callers send the same values as before.

**Reviewed for:** Does every contract change reaching an independently deployed consumer show its recorded verdict, with each unclear change counted as breaking? Check the verdict beside the contract diff.

### Keep Each Release Contract as a Retained Baseline

**ID:** `litespec/core/backend-api#keep-each-release-contract-as-a-retained-baseline`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** Each release MUST retain its OpenAPI document as a baseline artifact.

**Rationale:** A retained baseline gives each comparison a fixed document to compare against. Without it, a breaking change has no earlier contract to break, so the comparison that judges consumer impact has nothing to read.

**Example:** The Claimwick release retains its OpenAPI document beside its contract owner, so the next release compares its contract with that retained document.

**Reviewed for:** Does each release retain its OpenAPI document as a baseline artifact? Check the retained baseline beside each release contract.

### Compare Each Release Contract with the Retained Baseline

**ID:** `litespec/core/backend-api#compare-each-release-contract-with-the-retained-baseline`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** Local verification and continuous integration MUST compare the current document with the supported baseline with one diff tool, failing a breaking diff unless a new API version or a recorded consumer decision authorizes it.

**Rationale:** The local run catches a breaking change while rework stays cheap, and the integration run catches it when the local run was skipped. One diff tool gives each change one classification in both places. Failing the breaking diff forces the compatibility decision while versioning stays possible.

**Example:** A Claimwick change removing a response field fails the integration comparison until a new API version or a recorded consumer decision authorizes it.

**Reviewed for:** Do the local and integration runs compare the current document with the retained baseline and fail an unauthorized breaking diff? Check both comparison runs beside the contract diff.

### Serve Both Contract Versions During a Breaking Transition

**ID:** `litespec/core/backend-api#serve-both-contract-versions-during-a-breaking-transition`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** A breaking contract change MUST ship behind a new route or a documented media-type version serving both contracts at once, with the previous version available for its declared support window and each removal announced by a deprecation signal and a consumer changelog entry before it goes away.

**Rationale:** Independently deployed consumers move on their own schedules, so both contracts stand while each consumer moves. Each planned removal announces itself twice: a documented deprecation signal on the operation itself, such as `Deprecation` and `Sunset` headers, and an entry in the consumer `CHANGELOG.md` where teams plan. The versioning decision states affected consumers, deadline, and removal condition before anything goes away. Breaking event changes ship in a new event version beside the retained one on the same terms.

**Example:** Claimwick serves the previous expense contract beside the new route version for its declared support window. The old operations carry `Deprecation` and `Sunset` headers, and the consumer changelog names the sunset date and the replacement operation.

**Reviewed for:** Does every breaking change serve both contract versions for the declared support window, with deprecation signals and changelog entries before any removal? Check the served versions beside their deprecation notices.

### Keep Numeric Transport Types Precise

**ID:** `litespec/core/backend-api#keep-numeric-transport-types-precise`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** A contract MUST emit a plain numeric schema for an `int32` or `double` field, and reserve a string-or-number union for `int64` values beyond the JSON safe integer range.

**Rationale:** A plain numeric schema lets consumers read `int32` and `double` directly. A broad union on every integer forces each consumer to coerce plain numbers, so the union stays reserved for `int64` values past the safe range.

**Reviewed for:** Does every numeric field publish a plain schema, with the int64 union reserved for values beyond the safe range? Look at the numeric fields in the contract.

### Model a Monetary Value as One Object

**ID:** `litespec/core/backend-api#model-a-monetary-value-as-one-object`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** A monetary value MUST travel as one `Money` object in a response model and in a request where the caller chooses the currency, with `amount` as an invariant decimal string and `currency` as an ISO 4217 code.

**Rationale:** Split sibling fields pair by a server invariant no schema shows, so a report reads the two independently and mismatches them. One `Money` object holding `amount` and an ISO 4217 `currency` mirrors the Domain shape on the wire. The amount travels as a string, not as a JSON number, so no reader parses it as binary floating point.

**Example:** `unitPrice` and `currencyCode` become `price` of type `Money`, traveling as `{ "amount": "12.50", "currency": "EUR" }`. A request that references an account with a fixed currency carries `amount` alone.

**Reviewed for:** Does every monetary value travel as one Money object with a string amount, with currency where the caller chooses it? Look at the monetary fields in the contract.

## Conventions

None.
