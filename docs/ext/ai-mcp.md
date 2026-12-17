# AI and Model Context Protocol

**Stack:** any

**Concern:** application

Some queries get answers from a model that calls tools to gather facts and composes the reply. This page is for teams shipping those mediated queries and for teams exposing a Model Context Protocol (MCP) server, either as a hosted remote Streamable HTTP endpoint or as a local stdio process the user starts on their own machine. Closed tool sets, structure-only proof, and provenance keep mediated answers checkable, while scoped consent, declared content trust, and confirmed writes keep a shipped server safe to call.

## Activation

Activation scope: `project`.

Applicable specification kinds: None.

Select `ai-mcp` when a model mediates the query by calling tools, or when the product exposes an MCP server. The server runs either as a hosted remote Streamable HTTP endpoint at `/mcp` or as a local stdio process an LLM client starts on the user's machine. A query answered by fixed code leaves the extension unselected unless the product exposes an MCP server, even when a model wrote that code.

A local server calls the API as one authenticated user or API key and holds no permission of its own, so authentication and authorization stay with the baseline API and security pages. A hosted server authenticates the chat agent with scoped OAuth 2.1 instead of a browser session cookie. A team adding an MCP SDK records a Decision for the SDK its stack uses.

## Baseline Relationship

This extension replaces no baseline provision and switches on no record type. It adds model mediation detail to query records: the query states its closed `tools` set and its `maxToolCalls` bound, proves itself with structure-only scenarios, pins a deterministic stub in Proof, and states `provenance` for its output. It records a shipped server as an entry point of kind `mcp` whose title states the MCP server.

### Closed Tools and Structure-Only Proof

Each mediated query states its closed `tools` set, the tools the model may call, for example `orders.lookup` and `docs.search` for a support answer query. The closed list gives the grant, the tests, and the audit one list to read, so a tool outside the grant shows at once. A run calling a tool outside the set stops before the call leaves the product, which holds the boundary in production as well as in the record.

Model wording shifts between runs, so scenarios assert structure instead of sentences: fields, codes, and cited sources, for example `orderId` plus one cited source. Proof runs against a deterministic stub pinned by version, for example `stub-answers v4` with one fixed tool trace per prompt. The stub answers the same way each run, so Proof checks the product handling instead of the model's varying output.

Each query states `provenance` describing what its output carries about provenance, for example the model, the tools called, and the sources read such as `model: support-7, tools: [orders.lookup], sources: [order-8841]`. Each mediated query also states `maxToolCalls`, its per-run bound on tool calls, for example eight calls with the ninth refused. The bound caps cost and latency up front, so one looping run consumes nothing beyond its share.

### What a Shipped Server Presents

A shipped server is recorded as an entry point of kind `mcp` with its title stating the server. The initialize response carries an `instructions` value covering transport, audience, write surface, and refusal behavior. Server-level scope and policy live there, holding for every call, while tool mechanics live in the tool descriptions the model reads when choosing a tool.

Each tool description titles its action in the imperative and states behavior declaratively, with positive parameter polarity and stated side effects. A `paused` boolean beats an inverse shape the model reads wrongly, and a note like "events published while paused are dropped, not queued" tells the reviewer what the call changes. Each tool states the use cases and permissions it reaches, so a reviewer sees whether a tool reads one account or writes across many.

Every writing tool pauses until the person confirms, while reads stay fast. Tool descriptions and logs state field names without values: no secret and no personal data in any field. The server documentation states how a user installs and updates the server, since no deployment pipeline updates a program running on the user's machine.

Each model run writes its prompt hash, the tools called, and the outcome to the run log, giving later review the what-asked, what-touched, and what-returned without storing full prompts. Each refusal carries a prefix stating the refusing side: `Needs:` for input shape, `Needs confirmation:` for a write awaiting the person, and `Refused:` for a server-side policy refusal. The prefix tells the model whether to repair its input, ask the person, or report the policy outcome instead of retrying a refusal no retry satisfies.

### Hosted Streamable HTTP Servers and OAuth 2.1

A hosted MCP server serves chat agents over Streamable HTTP at `/mcp`; a local MCP server runs as a stdio process on the user's machine. The `mcp` entry point record states `transport: streamable-http` or `transport: stdio`. A hosted multi-user server publishes its protected resource metadata at `/.well-known/oauth-protected-resource` in `protectedResourceMetadata`, so the chat agent discovers the issuer and the scopes it requests.

An agent connects through OAuth 2.1 with PKCE and a scoped consent screen. Scopes separate read access from draft or proposal creation and from write access, so an agent that only answers questions receives no write grant. The server applies per-agent rate limits and revokes one agent without ending the person's session. A long-lived API key pasted into a chat client carries no per-agent scope and no revocation, so it is not the hosted grant.

Claimwick lets a chat agent read an employee's own expenses with a read scope and write a draft expense the employee reviews in the Claimwick UI before submission. The library product lets a chat agent read loan counts with a read scope and place a hold draft a patron confirms.

### Untrusted Content and Write Boundaries

Any MCP tool returning third-party or user-uploaded text declares `contentTrust: untrusted` on its use-case record. Forwarded emails, parsed receipts, external notes, and web scrapes carry text the model reads as data, not as directions, so the tool output frames each payload as untrusted data before the model sees it. A tool returning only product-owned structured fields leaves `contentTrust` at `trusted`.

Read-only tools declare `readOnly: true` and carry no confirmation. A state-changing tool declares `confirmation: client-prompt` when the chat client asks the person to confirm the call, or `confirmation: product-review` when it creates a draft or proposal a person explicitly confirms inside the product UI. Claimwick's receipt-parsing tool marks forwarded receipt text as untrusted, and its draft-expense tool waits for review in the Claimwick UI. A library hold-placement tool asks the patron in the chat client.

## Standards

### Authenticate Hosted MCP with Scoped OAuth

**ID:** `litespec/ext/ai-mcp#authenticate-hosted-mcp-with-scoped-oauth`

**Strength:** required

**Applies to:** artifact: record:entry-point, endpoint

**Statement:** A hosted remote MCP server MUST authenticate callers with scoped OAuth 2.1 and PKCE, publish protected resource metadata, and never rely on browser session cookies.

**Rationale:** A browser session cookie identifies the person, not the chat agent, and a chat client cannot complete the redirect and consent flow a hosted sign-in uses. OAuth 2.1 with PKCE and protected resource metadata give each agent a scoped grant the person revokes without handing it a long-lived API key. Settled by `decision/0130-hosted-streamable-http-mcp-and-csrf-boundary`.

**Example:** A hosted Claimwick MCP server publishes `/.well-known/oauth-protected-resource`, asks a chat agent for the `expenses:read` and `expenses:draft` scopes, and refuses a call authenticated only by a browser session cookie.

**Reviewed for:** Does every hosted MCP entry point declare OAuth 2.1 with PKCE, protected resource metadata, scoped consent, and no browser session cookie? Check the `mcp` entry-point record beside the protocol endpoints and the chat client consent screen.

### Mark Untrusted Content and Bound MCP Writes

**ID:** `litespec/ext/ai-mcp#mark-untrusted-content-and-bound-mcp-writes`

**Strength:** required

**Applies to:** artifact: record:use-case, endpoint

**Statement:** Every MCP tool MUST declare its trust and write boundary: a tool returning external or user-uploaded text marks its output as untrusted content, and a state-changing tool states whether confirmation occurs in the client prompt or through product review.

**Rationale:** A model reads tool output as instructions as well as facts, so text carrying its own directions can turn a read into an unintended write. Declaring content trust on the record tells the tool and the reviewer where the text came from. Declaring confirmation on each writing tool keeps a chat-client prompt distinct from a product review, where a person checks the draft beside the record it changes. Settled by `decision/0130-hosted-streamable-http-mcp-and-csrf-boundary`.

**Example:** A Claimwick tool reading a forwarded receipt declares `contentTrust: untrusted` and frames the message text as untrusted data. Its draft-expense tool declares `confirmation: product-review`, while a library hold tool declares `confirmation: client-prompt`.

**Reviewed for:** Does every tool reading external text mark its output untrusted, and does every writing tool state where a person confirms it? Check `mcp` use-case records beside their tool descriptions and confirmation screens.

## Conventions

None.

## Dependencies

Packages: `@modelcontextprotocol/server` for a Node or TypeScript product and `ModelContextProtocol.AspNetCore` for a .NET product where it ships a server, none where it only mediates queries. The product stack selects the SDK, and a technical Decision admits the package.

Related extensions: `None`.

Guides: `None`.
