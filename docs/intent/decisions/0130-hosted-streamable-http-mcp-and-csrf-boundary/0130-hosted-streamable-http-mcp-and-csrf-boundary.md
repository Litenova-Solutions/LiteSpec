# Authenticate Hosted MCP with Scoped OAuth and Require the Marker Header Only on Cookie Writes

A hosted MCP server gives each chat agent scoped consent instead of a browser session. The cookie marker header applies only to writes a browser authenticates with a cookie, so Bearer and protocol calls keep their own authentication.

## Context

Products that expose a model-driven API need chat agents to call tools without giving them a browser session, while browser writes stay protected against cross-site forgery. A hosted multi-user MCP server needs scoped consent, rate limits, and per-agent revocation. A local stdio process runs in the user's own session.

Applying one authentication rule to every write forced cookie checks onto Bearer and protocol endpoints that carry their own authentication. Treating external tool text as trusted left indirect prompt injection unrecorded.

## Options

LiteSpec compared 3 options. The table sets each against what it gains and what it costs.

| Option | Gains | Costs |
|:---|:---|:---|
| Authenticate hosted MCP with scoped OAuth 2.1 and PKCE, and require the marker header only on browser cookie writes | Each agent receives a scoped grant the person can revoke, while browser writes keep one cross-site forgery check and non-cookie protocols keep their own authentication. | A hosted server needs consent screens, protected resource metadata, per-agent limits, and an explicit confirmation choice on each writing tool. |
| Authenticate hosted MCP calls with browser cookies and require the marker header on every write | One session mechanism and one write check cover the browser and the chat agent with no consent flow. | A chat client holds browser cookies it never obtained through a sign-in, the marker header has no meaning for Bearer calls, and a token or signed webhook cannot be refused without a cookie. |
| Expose tools only through a local stdio process and leave the API's write checks unchanged | No hosted grant, consent flow, or remote endpoint is needed, and the marker header stays as it is. | Only users with the installed process can call tools, remote agents cannot connect, and external text returned by tools still has no declared trust boundary. |

## Decision

LiteSpec selects scoped OAuth 2.1 with PKCE for a hosted MCP server and keeps the marker header on browser cookie writes only.

A hosted `mcp` entry point declares `transport: streamable-http`, serves `/mcp`, publishes protected resource metadata at `/.well-known/oauth-protected-resource`, and grants scopes for read, draft or proposal, and write. A chat agent connects with scoped consent, carries a per-agent rate limit, and can be revoked without ending the person's session. A local `mcp` entry point declares `transport: stdio` and calls the API in the user's own session.

A tool returning third-party or user-uploaded text declares `contentTrust: untrusted` and frames the payload as untrusted data before the model reads it. A read-only tool declares `readOnly: true` with no confirmation. A writing tool declares `confirmation: client-prompt` when the chat client asks the person, or `confirmation: product-review` when a draft or proposal waits for review in the product UI.

The marker header `X-<Project>-Request: 1` is enforced only on writes authenticated by a browser session cookie. Bearer-authenticated API and hosted MCP endpoints (`/mcp`), OAuth 2.1 protocol endpoints (`/oauth/token`, `/oauth/register`), and signed webhook endpoints pass through without it because they carry their own authentication and accept no browser cookies.

## Consequences

The general need is one authentication mechanism per caller kind and one written trust boundary per tool result. In Claimwick, a chat agent reads an employee's expenses with a read scope and writes a draft expense the employee reviews in the product UI. In the library product, an agent reads loan counts with a read scope and places a hold draft the patron confirms. A single-user consumer app with no organization runs a local stdio server in its own session and needs no hosted consent. A client-only app has no hosted MCP endpoint, so the marker-header rule applies to no write, while the untrusted-content and confirmation rules still hold for tools the client calls.

The MCP SDK follows the product stack: `@modelcontextprotocol/server` for Node and TypeScript, `ModelContextProtocol.AspNetCore` for .NET, admitted by a technical Decision.

`litespec model check` reports `record-invalid` when a hosted `mcp` entry point lists session authentication without an interactive consent screen or when a `readOnly: true` tool declares `confirmation`.

## Revisit Conditions

Reopen this when a hosted MCP server needs a grant that cannot carry scoped consent, when a protocol endpoint accepts browser cookies, or when a tool returns text no declared content-trust value describes.
