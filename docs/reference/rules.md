# Executable Rules

This index is generated directly from C# rule definitions (`litespec-maintain rules`): 95 compile-time Roslyn rules and 404 cross-repository CLI checks.

## Reference

### Roslyn Analyzer Rules

| ID | Category | Severity | CodeFix | Title |
|:---|:---|:---|:---|:---|
| `LS1001` | `LiteSpec.Domain` | Error | no | Domain references an outer-layer concern |
| `LS1002` | `LiteSpec.Domain` | Error | no | Domain declares an enum |
| `LS1003` | `LiteSpec.Domain` | Error | no | Aggregate has no State record |
| `LS1004` | `LiteSpec.Domain` | Error | yes | State case is not sealed |
| `LS1005` | `LiteSpec.Domain` | Error | no | Domain throws a non-Domain exception |
| `LS1006` | `LiteSpec.Domain` | Error | no | Domain exception is open, lacks Code, is nested, or is outside the flat Exceptions folder |
| `LS1007` | `LiteSpec.Domain` | Error | no | Domain event is not an immutable sealed class |
| `LS1008` | `LiteSpec.Domain` | Error | yes | Domain uses binary floating point |
| `LS1009` | `LiteSpec.Domain` | Error | no | Domain reads a nondeterministic value |
| `LS1010` | `LiteSpec.Domain` | Error | no | Repository exposes a query surface |
| `LS1011` | `LiteSpec.Domain` | Error | yes | Domain contract is undocumented |
| `LS1012` | `LiteSpec.Domain` | Error | no | Identifier is not a strongly typed value |
| `LS1013` | `LiteSpec.Domain` | Error | yes | Switch leaves a sealed case to its discard arm |
| `LS1014` | `LiteSpec.Domain` | Error | no | Aggregate part constructed outside its Domain folder |
| `LS1015` | `LiteSpec.Domain` | Error | no | Aggregate or value object exposes public mutation |
| `LS1016` | `LiteSpec.Domain` | Error | no | Aggregate references another aggregate by object |
| `LS1018` | `LiteSpec.Domain` | Error | no | Static helper class in Domain |
| `LS1019` | `LiteSpec.Domain` | Error | no | Asynchronous method in Domain |
| `LS1022` | `LiteSpec.Domain` | Error | no | Domain aggregate type lacks its aggregate root prefix |
| `LS1023` | `LiteSpec.Domain` | Error | no | Domain service name or placement is wrong |
| `LS1024` | `LiteSpec.Domain` | Error | no | Domain exception lacks DomainException suffix |
| `LS1025` | `LiteSpec.Domain` | Error | no | Closed-set record lacks Code or FromCode contract |
| `LS1026` | `LiteSpec.Domain` | Error | no | Shared Domain contract declared outside Kernel |
| `LS1028` | `LiteSpec.Domain` | Error | no | Aggregate root exceeds cohesion budget |
| `LS2001` | `LiteSpec.Layers` | Error | yes | Implementation type is not internal sealed |
| `LS2003` | `LiteSpec.Layers` | Error | no | WebApi uses an MVC controller |
| `LS2004` | `LiteSpec.Layers` | Error | no | Command handler writes through a document session or database context |
| `LS2005` | `LiteSpec.Layers` | Error | no | Handler name lacks its command or query suffix |
| `LS2006` | `LiteSpec.Layers` | Error | no | Endpoint name lacks its suffix |
| `LS2007` | `LiteSpec.Layers` | Error | no | Reaction or job name hides its kind |
| `LS2009` | `LiteSpec.Layers` | Error | no | Message part not named after its owner |
| `LS2012` | `LiteSpec.Layers` | Error | no | Handler authorizes itself |
| `LS2016` | `LiteSpec.Layers` | Error | no | Handler takes a pipeline-owned collaborator |
| `LS2018` | `LiteSpec.Layers` | Error | no | File names a type outside its layer |
| `LS2019` | `LiteSpec.Layers` | Error | no | Use case names a type of another use case |
| `LS2020` | `LiteSpec.Layers` | Error | no | Module names a type outside another module's Contracts |
| `LS2021` | `LiteSpec.Layers` | Error | no | Message Sent Outside an Entry Point |
| `LS2022` | `LiteSpec.Layers` | Error | no | Event Published by User Code |
| `LS2027` | `LiteSpec.Layers` | Error | no | Application does infrastructure work |
| `LS2028` | `LiteSpec.Layers` | Error | yes | Module exposes a public type outside its allowed public surface |
| `LS2029` | `LiteSpec.Layers` | Error | no | File names a contract type outside its layer |
| `LS2030` | `LiteSpec.Layers` | Error | no | Contracts project declares an interface |
| `LS2031` | `LiteSpec.Layers` | Error | no | Event name lacks its kind suffix |
| `LS2035` | `LiteSpec.Layers` | Error | no | Unknown record thrown as a generic exception |
| `LS2036` | `LiteSpec.Layers` | Error | no | Production code reads the clock directly |
| `LS2038` | `LiteSpec.Layers` | Error | no | Module references a variant set |
| `LS2039` | `LiteSpec.Layers` | Error | no | Variant set declares logic |
| `LS2040` | `LiteSpec.Layers` | Error | no | Rulebook key built from a string literal |
| `LS2042` | `LiteSpec.Layers` | Error | no | Result not named after its use case and message kind |
| `LS2043` | `LiteSpec.Layers` | Error | no | Handler exceeds constructor dependency budget |
| `LS2045` | `LiteSpec.Layers` | Error | no | Procedural static class in Application |
| `LS2052` | `LiteSpec.Layers` | Error | no | Repository crosses its aggregate root boundary |
| `LS2053` | `LiteSpec.Layers` | Error | no | Unfiltered full-table load |
| `LS2055` | `LiteSpec.Layers` | Error | no | Platform names a module |
| `LS2056` | `LiteSpec.Layers` | Error | no | MCP tool adapter in WebApi |
| `LS2061` | `LiteSpec.Layers` | Error | no | Architectural suffix placed in the wrong folder |
| `LS2062` | `LiteSpec.Layers` | Error | yes | Handler or repository commits directly |
| `LS2064` | `LiteSpec.Layers` | Error | no | Input validator is impure or empty |
| `LS2066` | `LiteSpec.Layers` | Error | no | Aggregate persistence map disables or omits optimistic concurrency |
| `LS2067` | `LiteSpec.Layers` | Error | no | Commit called outside the single Platform commit post-handler |
| `LS2068` | `LiteSpec.Layers` | Error | no | HTTP client lacks explicit timeout and resilience policy |
| `LS2076` | `LiteSpec.Layers` | Error | yes | Imperative leak in Application |
| `LS2080` | `LiteSpec.Domain` | Error | no | Domain code references a clock port or reads system time |
| `LS2083` | `LiteSpec.Domain` | Error | no | Domain type models a history or audit entry |
| `LS2084` | `LiteSpec.Domain` | Error | no | Domain type leaks persistence revision or version conflict |
| `LS2086` | `LiteSpec.Layers` | Error | no | Handler injects pipeline-owned authorization or audit collaborator |
| `LS2089` | `LiteSpec.Layers` | Error | no | Integration event exposes a Domain type or personal data field |
| `LS2090` | `LiteSpec.Layers` | Error | no | Raw storage access outside sanctioned Persistence slot |
| `LS2093` | `LiteSpec.Layers` | Error | no | Hand-written hosted background loop in module project |
| `LS2095` | `LiteSpec.Domain` | Error | no | Serialization or persistence attribute in Domain |
| `LS2098` | `LiteSpec.Layers` | Error | no | File-scoped type smuggled into Application or Domain |
| `LS2099` | `LiteSpec.Layers` | Error | no | Nested type declared inside a handler or repository |
| `LS2100` | `LiteSpec.Layers` | Error | no | Handler exceeds thin orchestration budget |
| `LS2101` | `LiteSpec.Layers` | Error | no | Query handler injects a write-side repository |
| `LS2102` | `LiteSpec.Layers` | Error | no | Retired ContextLoader or IMessageContext pattern used |
| `LS2103` | `LiteSpec.Layers` | Error | no | Type placed in a retired technical bucket folder |
| `LS2104` | `LiteSpec.Layers` | Error | yes | Module options class violates the Options contract |
| `LS2105` | `LiteSpec.Layers` | Error | no | Payment processor vendor leaked into Domain or Application |
| `LS3001` | `LiteSpec.Style` | Error | yes | Asynchronous method name lacks Async |
| `LS3002` | `LiteSpec.Style` | Error | yes | CancellationToken is not the last parameter |
| `LS3003` | `LiteSpec.Style` | Error | yes | File does not match its primary type |
| `LS3004` | `LiteSpec.Style` | Error | yes | Concrete class is not sealed |
| `LS3005` | `LiteSpec.Style` | Error | no | Class or struct declares a primary constructor |
| `LS3006` | `LiteSpec.Style` | Error | no | Member or record exceeds parameter budget |
| `LS3007` | `LiteSpec.Style` | Error | no | Member exceeds nullable parameter budget |
| `LS3008` | `LiteSpec.Style` | Error | no | Member declares boolean trap parameters |
| `LS3010` | `LiteSpec.Style` | Error | no | Production type or folder uses a banned vague name |
| `LS3011` | `LiteSpec.Style` | Error | no | Comment-only code file declares no types |
| `LS4001` | `LiteSpec.Tests` | Error | no | Test contains no assertion |
| `LS4007` | `LiteSpec.Tests` | Error | no | Test contains a tautological or negated refusal assertion |
| `LS5009` | `LiteSpec.Traceability` | Error | no | Permission constant collision |
| `LS5011` | `LiteSpec.Traceability` | Error | no | Message maps to two use cases |
| `LS5012` | `LiteSpec.Traceability` | Error | no | Permission grants an undeclared role |
| `LS5015` | `LiteSpec.Traceability` | Error | no | Source file could not be classified to an architecture layer |
| `LS5017` | `LiteSpec.Traceability` | Error | no | Application type has no recognized role |

### Cross-Repository CLI Checks

| Code | Level | Category | Meaning |
|:---|:---|:---|:---|
| `record-invalid` | `G` | `LiteSpec.Cli.Any` | A record file cannot be parsed, or a record or field in it does not match the shape its type declares. |
| `identifier-invalid` | `G` | `LiteSpec.Cli.Any` | An identifier does not match the form its record type requires, or a requirement names a feature other than the feature whose folder holds it. |
| `identifier-duplicate` | `G` | `LiteSpec.Cli.Any` | Two records share one identifier. |
| `identifier-title-invalid` | `G` | `LiteSpec.Cli.Any` | A page record's identifier name is not a word subsequence of its title (words from the title, in title order), a flow step's act is not a word subsequence of its title, or a page record's file is named for neither its identifier name nor the fixed file name of its type. |
| `record-key-duplicate` | `G` | `LiteSpec.Cli.Any` | Two entries in one record, two records in the product, or two decisions use the same key, name, or number. |
| `term-meaning-invalid` | `R` | `LiteSpec.Cli.Any` | A glossary term's meaning is longer than 25 words. |
| `toolchain-drift` | `G` | `LiteSpec.Cli.Any` | The `litespec` tool the project's tool manifest pins, the LiteSpec.Analyzers package its build references, and the CLI running the check name different LiteSpec builds. |
| `term-verb-duplicate` | `G` | `LiteSpec.Cli.Any` | A glossary verb term repeats a verb that the use-case verb table already defines. |
| `reference-unknown` | `G` | `LiteSpec.Cli.Any` | A reference names no record, key, or provision that exists in its scope. |
| `link-unknown` | `G` | `LiteSpec.Cli.Any` | A Markdown link in an explanation file or a document points to no file that exists. |
| `product-count-invalid` | `G` | `LiteSpec.Cli.Any` | The project does not hold exactly one product record. |
| `size-type-missing` | `G` | `LiteSpec.Cli.Any` | The project's size requires a record type that the project does not hold. |
| `requirement-fulfillment-missing` | `G` | `LiteSpec.Cli.Behavior` | No rule, use case, reaction, job, notification, or setting fulfills a requirement. A quality requirement can also be fulfilled by a technical decision that names it in `basedOn`. |
| `requirement-measure-missing` | `G` | `LiteSpec.Cli.Proof` | A measured requirement names no check, or its check has no passing run. |
| `statement-measure-missing` | `R` | `LiteSpec.Cli.Proof` | A requirement statement names a number without a `measure` field. |
| `requirement-cites-missing` | `G` | `LiteSpec.Cli.Any` | A requirement cites no goal, problem, feature, constraint, research, or decision. |
| `constraint-unreached` | `G` | `LiteSpec.Cli.Any` | A constraint marked `applies: true` is cited by no requirement. |
| `intent-unreached` | `G` | `LiteSpec.Cli.Behavior` | An Intent record other than a direction reaches no Behavior record. |
| `decision-decides-missing` | `G` | `LiteSpec.Cli.Any` | No rule or requirement names a product decision in `basedOn`. |
| `use-case-flow-missing` | `G` | `LiteSpec.Cli.Any` | A public use case sits in no flow, and no reaction, job, process, or other use case runs it. This check runs at large size only. |
| `state-unreached` | `G` | `LiteSpec.Cli.Any` | No transition reaches a state. |
| `use-case-success-missing` | `G` | `LiteSpec.Cli.Any` | A use case declares no success result. |
| `use-case-verb-unknown` | `G` | `LiteSpec.Cli.Any` | A use-case name opens with a verb that neither the use-case verb table nor the project glossary declares. |
| `use-case-verb-invalid` | `G` | `LiteSpec.Cli.Any` | A use case opens with a verb of the wrong kind: a query opens with a command verb, or a command opens with a query verb. |
| `calculation-table-missing` | `G` | `LiteSpec.Cli.Any` | A calculation rule declares no scenario examples. |
| `rule-name-invalid` | `R` | `LiteSpec.Cli.Any` | A rule statement contains a negation that its name does not repeat. |
| `rule-statement-wide` | `R` | `LiteSpec.Cli.Any` | A rule statement is longer than 600 characters. |
| `waiver-expired` | `G` | `LiteSpec.Cli.Any` | A waiver is still in force past its `expiresOn` date. |
| `waiver-invalid` | `G` | `LiteSpec.Cli.Any` | A waiver holds more than one `waives` item, names a provision or page or a finding code no check emits instead of one concrete finding code, names a code the model needs in order to load, names a glob path or a folder path in `paths`, or spans more than 30 days as a gap waiver. |
| `waiver-duplicate` | `G` | `LiteSpec.Cli.Any` | Two live waivers cover the same one concrete finding code on the same explicit subject record or the same exact file path. |
| `job-name-invalid` | `G` | `LiteSpec.Cli.Any` | A job name does not start with the verb of a use case it runs. |
| `template-key-invalid` | `G` | `LiteSpec.Cli.Any` | A notification template key ends with no entry from its `audience` list. |
| `setting-unit-missing` | `G` | `LiteSpec.Cli.Any` | A setting whose value is a number or a duration declares no `unit`. |
| `integration-event-name-invalid` | `G` | `LiteSpec.Cli.Any` | An outbound integration event name uses an internal word such as `staged`, `dispatch`, or `outbox`. |
| `read-model-erasure-missing` | `G` | `LiteSpec.Cli.Behavior` | A personal or sensitive read model field names no `erasedBy` event. |
| `read-model-unused` | `G` | `LiteSpec.Cli.Behavior` | No use case names the read model in `reads`. |
| `read-model-key-invalid` | `G` | `LiteSpec.Cli.Behavior` | A read model's `keyedBy` names an invalid aggregate identifier or malformed composite key. |
| `read-model-source-foreign` | `G` | `LiteSpec.Cli.Behavior` | A read model `from`, `erasedBy` or `removedBy` names a domain event of another module. |
| `rule-table-period-invalid` | `G` | `LiteSpec.Cli.Behavior` | Two rows of one rule table overlap in time, or a row ends no later than it starts. |
| `rule-table-pack-missing` | `G` | `LiteSpec.Cli.Behavior` | A rule table names an external pack file that does not exist. |
| `erasure-undeclared` | `G` | `LiteSpec.Cli.Any` | A personal or sensitive field has no declared erasure position. |
| `erasure-participant-missing` | `G` | `LiteSpec.Cli.Behavior` | A domain module erases tenant data and no tenant-erasure process lists it as a participant, or the project holds two or more such modules and no tenant-erasure process. |
| `record-link-missing` | `G` | `LiteSpec.Cli.Any` | A use case, reaction, job, notification, or setting names neither `serves` nor `fulfills`. |
| `record-placement-invalid` | `G` | `LiteSpec.Cli.Any` | A record, folder, module, or identifier is placed where its type, home, or folder does not allow, or a record names no parent its type requires. |
| `role-unused` | `G` | `LiteSpec.Cli.Any` | No actor holds a role, or no permission names the role. |
| `permission-unused` | `G` | `LiteSpec.Cli.Any` | No role grants a permission. |
| `scope-term-missing` | `G` | `LiteSpec.Cli.Any` | A role names a scope that has no glossary term titled with the level and Scope, such as Platform Scope. |
| `permission-verb-unknown` | `G` | `LiteSpec.Cli.Any` | A permission name opens with no verb from the use-case verb table, no glossary verb of kind command or either, and not with manage. |
| `problem-sufferer-invalid` | `G` | `LiteSpec.Cli.Any` | A problem names a sufferer that is not one of the declared actors. |
| `problem-evidence-missing` | `G` | `LiteSpec.Cli.Any` | A problem cites no evidence for its claim. |
| `actor-unused` | `G` | `LiteSpec.Cli.Any` | No flow, problem, access position, or external system names an actor. |
| `goal-mover-missing` | `G` | `LiteSpec.Cli.Behavior` | No use case or process moves the goal measure. |
| `term-missing` | `R` | `LiteSpec.Cli.Any` | A glossary term appears in no record summary or statement. |
| `cast-identity-unreserved` | `G` | `LiteSpec.Cli.Any` | A cast person's email sits on a domain that no reserved test domain covers: example.com, example.net, example.org, or a name under .example, .test, .invalid, or .localhost. |
| `cast-entry-unused` | `R` | `LiteSpec.Cli.Any` | A cast entry is cited by no record field or seeds mark, and no person or party is named in one by its exact name. |
| `result-scenario-missing` | `G` | `LiteSpec.Cli.Any` | A written result is shown by no scenario. This check runs at large size only. |
| `guard-race-scenario-missing` | `G` | `LiteSpec.Cli.Any` | A command whose consistency guards an aggregate has no scenario that runs it against a competing command. This check runs at large size only. |
| `step-use-case-missing` | `G` | `LiteSpec.Cli.Behavior` | A flow step is served by no use case, reaction, or job. Its pair, `step-screen-missing`, reports a step that a browser or device use case serves but no screen serves. |
| `step-unreached` | `G` | `LiteSpec.Cli.Any` | A flow step is reached by no path: it is not the first step, no earlier step falls through to it, and no branch continues to it. |
| `process-step-invalid` | `G` | `LiteSpec.Cli.Behavior` | A process step waits for a step the process does not hold, the step order holds a cycle, a step runs a record that is no command use case of a participant module, or a run command names no process module in `via`. |
| `effect-loop-invalid` | `G` | `LiteSpec.Cli.Any` | The effect graph contains a cycle that does not pass through a domain event with a stated end condition. |
| `module-dependency-invalid` | `G` | `LiteSpec.Cli.Any` | Module dependencies form a cycle, through `dependsOn` links, Contracts project references, `queries` or `commands` edges, or reaction triggers; a process module misses a participant in its `dependsOn`; another module depends on a process or composition module; or a process or composition module owns a Contracts project. |
| `link-locality-invalid` | `G` | `LiteSpec.Cli.Any` | Within one layer, a record in one module is linked from another module without a declared `dependsOn` link, a module event or an integration event. |
| `module-reference-undeclared` | `G` | `LiteSpec.Cli.Any` | An input, output, or steps entry of a use case names a record of another module that the use case's module does not list in `dependsOn`; or a module project references another module's Contracts project or module project that the referencing module does not list in `dependsOn`. A field held opaque still reports when the use case also reads or writes the named record, or when a step cites it. |
| `link-direction-invalid` | `G` | `LiteSpec.Cli.Any` | A link points from a record to a record on a lower layer. |
| `event-publisher-invalid` | `G` | `LiteSpec.Cli.Any` | A module event or integration event has more than one publishing module. |
| `consistency-cites-missing` | `G` | `LiteSpec.Cli.Any` | An atomic use case that changes more than one aggregate names no rule in `cites`. |
| `use-case-writes-invalid` | `G` | `LiteSpec.Cli.Behavior` | A command writes more than one aggregate without a `boundBy` rule that governs the use case and names a decision in `basedOn`. |
| `query-output-missing` | `G` | `LiteSpec.Cli.Any` | A query declares no `output`. |
| `paging-undeclared` | `G` | `LiteSpec.Cli.Any` | A collection query declares no `paging`. |
| `widening-cites-missing` | `G` | `LiteSpec.Cli.Any` | A query group that is visible beyond its `reads` names no requirement in `cites`. |
| `retention-enforcement-missing` | `G` | `LiteSpec.Cli.Any` | A data class names no enforcement in `enforcedBy`. |
| `setting-requirement-missing` | `G` | `LiteSpec.Cli.Any` | A setting whose default is commercial, legal, or tenant-varying fulfills no requirement. |
| `reservation-release-missing` | `G` | `LiteSpec.Cli.Any` | A reservation rule names no `releasedBy`, or names never without a reason. |
| `notification-effect-missing` | `G` | `LiteSpec.Cli.Any` | A notification is sent by no reaction, job, or use case. |
| `except-fallback-missing` | `G` | `LiteSpec.Cli.Any` | An `except` names no fallback requirement, or the fallback carries its own `except`. |
| `schedule-invalid` | `G` | `LiteSpec.Cli.Any` | A job schedule is neither an `every` duration nor a `cron` expression. |
| `atomicity-drift` | `G` | `LiteSpec.Cli.Any` | An atomic use case's `changes` list differs from its atomicity rule's `binds` list. |
| `atomicity-invalid` | `G` | `LiteSpec.Cli.Any` | An atomic group binds more than 4 aggregates, unless a step of the tenant-erasure process runs the committing use case. |
| `behavior-unrecorded` | `S` | `LiteSpec.Cli.Implementation` | Code exists that no record names: a refusal code in a declaring position, a screen call to no endpoint, or, in the frontend case, a route with no screen mark or with a mark that names no screen. |
| `use-case-unrecorded` | `G` | `LiteSpec.Cli.Implementation` | A use-case folder in code holds a command or query message and its handler, but no use case record states the behavior. |
| `reaction-unrecorded` | `G` | `LiteSpec.Cli.Implementation` | An event handler in code answers an event, but no reaction record states the work. |
| `job-unrecorded` | `G` | `LiteSpec.Cli.Implementation` | A job host in code runs scheduled work, but no job record states the work. |
| `mark-missing` | `S` | `LiteSpec.Cli.Implementation` | A code element that the marks table names carries no mark. |
| `mark-unknown` | `S` | `LiteSpec.Cli.Implementation` | A mark names no record, names a record of a type its code element does not take, or sits on an element that takes no mark. A `follows` mark can also fail by naming no provision of the carried release, no decision, waiver, or project convention, or a provision on a page that the project's stacks do not apply. |
| `decision-unimplemented` | `S` | `LiteSpec.Cli.Implementation` | A technical decision under `.litespec/implementation/decisions/` is followed by no code element. |
| `decision-basis-missing` | `G` | `LiteSpec.Cli.Any` | A technical decision names no constraint or requirement in `basedOn`. |
| `decision-kind-missing` | `G` | `LiteSpec.Cli.Any` | A technical decision states no `kind`. |
| `decision-scope-invalid` | `S` | `LiteSpec.Cli.Implementation` | A technical decision is followed only from one module, and each follower already carries an `implements` mark. |
| `decision-home-drift` | `S` | `LiteSpec.Cli.Implementation` | A module-level technical decision is followed from more than one module, or a product-level technical decision is followed only from one module. |
| `convention-folder-invalid` | `G` | `LiteSpec.Cli.Any` | A Markdown file under `.litespec/` but outside `governance/conventions/` carries an `**ID:**` line in the convention form, so the `rules` command never returns it. |
| `convention-scope-invalid` | `G` | `LiteSpec.Cli.Any` | A convention's `Applies to` line is neither a path glob nor the scope vocabulary that provisions use, so the `rules` command never returns it. |
| `convention-unreached` | `G` | `LiteSpec.Cli.Any` | A project convention's `Applies to` matches no file in the project tree and no record, so the `rules` command never returns it. |
| `agent-protocol-missing` | `G` | `LiteSpec.Cli.Any` | The project's `AGENTS.md` file exists but holds no `litespec` generated region. A project with no `AGENTS.md` is not reported. |
| `agent-protocol-drift` | `G` | `LiteSpec.Cli.Any` | The `litespec` region in `AGENTS.md` differs from what `litespec sync` writes for the carried release and the project file. |
| `agent-context-oversized` | `G` | `LiteSpec.Cli.Any` | The project's `AGENTS.md` exceeds 120 total lines, bloating every coding-agent turn. |
| `skill-drift` | `G` | `LiteSpec.Cli.Any` | A project-scope copy of the LiteSpec skill carrying the generated marker differs from what the carried release generates. |
| `part-parent-missing` | `S` | `LiteSpec.Cli.Implementation` | An unmarked Domain type sits in a folder that holds no aggregate root, under no aggregate folder, and outside the Kernel. |
| `mark-count-invalid` | `S` | `LiteSpec.Cli.Implementation` | A code element carries more or fewer marks than its kind takes in the marks table, or names one record twice. |
| `mark-style-invalid` | `S` | `LiteSpec.Cli.Implementation` | A C# mark is written in a style that the project did not declare. |
| `mark-folder-drift` | `S` | `LiteSpec.Cli.Implementation` | A handler, endpoint, event handler, job host, or aggregate root marks a use case, reaction, job, or aggregate outside the module folder it sits in, or a handler or endpoint marks a use case outside the use-case folder it sits in. |
| `code-placement-drift` | `S` | `LiteSpec.Cli.Implementation` | A code element, test, or folder sits outside the code folder its record's placement names, a reaction or job sits outside the folder its effects name, a read model sits outside its top-level ReadModels folder, a use case file sits in the wrong layer folder, a folder names a record that is not declared, a folder breaks its closed grouping set, a Domain type sits directly in Domain/ though it belongs to an aggregate, or a Contracts project holds an interface, a message outside its use case folder, a Platform reference, or a command or query of a use case that is not public. |
| `test-project-dependency-drift` | `S` | `LiteSpec.Cli.Implementation` | A test project references a production or host assembly outside the allowed set for its plane. |
| `test-package-unauthorized` | `S` | `LiteSpec.Cli.Implementation` | A test project references a banned test framework, mocking, assertion, or snapshot package. |
| `folder-ungrouped` | `S` | `LiteSpec.Cli.Implementation` | A folder holds more than 12 files directly, counting loose files beside its grouping folders. |
| `shared-type-unused` | `S` | `LiteSpec.Cli.Implementation` | A type in a module's Domain/Services/ folder has no consumer. |
| `shared-type-placement-wide` | `S` | `LiteSpec.Cli.Implementation` | A type in a module's Domain/Services/ folder is consumed by only one use case, directly or through another service, and names the types of one aggregate at most. |
| `runtime-value-drift` | `S` | `LiteSpec.Cli.Implementation` | A hand-written event `Classification` or exception `Code` differs from what its record states. |
| `act-event-undeclared` | `S` | `LiteSpec.Cli.Implementation` | A root method marked with a use case raises an event that the use case does not list in `raises`. |
| `act-event-unimplemented` | `S` | `LiteSpec.Cli.Implementation` | A use case lists an event in `raises` that no root method marked with the use case raises. |
| `use-case-act-missing` | `S` | `LiteSpec.Cli.Implementation` | A command handler that changes an entity aggregate calls no root method marked with its use case, unless a step of the tenant-erasure process runs the use case, whose handler erases through the repository. |
| `aggregate-unimplemented` | `S` | `LiteSpec.Cli.Implementation` | No aggregate root in code carries the mark of an entity aggregate. |
| `repository-unimplemented` | `S` | `LiteSpec.Cli.Implementation` | An aggregate that a use case changes has no Infrastructure repository implementing its domain repository. |
| `reaction-unimplemented` | `S` | `LiteSpec.Cli.Implementation` | No event handler carries the reaction mark. |
| `reaction-subscription-drift` | `S` | `LiteSpec.Cli.Implementation` | An event handler marked with a reaction subscribes to an event that the reaction does not name in `triggeredBy`. |
| `reaction-trigger-unhandled` | `S` | `LiteSpec.Cli.Implementation` | A reaction names an event in `triggeredBy` that no event handler marked with the reaction subscribes to. |
| `event-producer-missing` | `S` | `LiteSpec.Cli.Implementation` | An event handler subscribes to a module or outbound integration event that no code produces. |
| `reaction-handler-duplicate` | `S` | `LiteSpec.Cli.Implementation` | Two or more concrete event handlers for one reaction subscribe to the same event type. |
| `reaction-dispatch-duplicate` | `R` | `LiteSpec.Cli.Implementation` | Event handlers under distinct reactions share one handler name, subscribed event type, and dispatched command. |
| `job-unimplemented` | `S` | `LiteSpec.Cli.Implementation` | No job host carries the job mark. |
| `external-system-unimplemented` | `S` | `LiteSpec.Cli.Implementation` | No port carries the external system mark. |
| `use-case-endpoint-missing` | `S` | `LiteSpec.Cli.Implementation` | A use case reached through a `browser` or `api` entry point has no endpoint, and no request pipeline handler in `Infrastructure/Pipeline/`, carrying its mark. |
| `effect-unimplemented` | `S` | `LiteSpec.Cli.Implementation` | No code takes a declared effect edge. |
| `use-case-unreached` | `S` | `LiteSpec.Cli.Implementation` | A use case reached through a browser or device entry point is offered by no screen of that entry point and run by no request pipeline handler, so no person can reach it. |
| `screen-unimplemented` | `S` | `LiteSpec.Cli.Implementation` | No route carries the screen's mark. |
| `screen-offers-drift` | `S` | `LiteSpec.Cli.Implementation` | A screen's `offers` names a use case its route reaches by no call, navigation, layout or link to a screen offering it, or omits a use case its route's own files call; a layout read obliges no screen to offer it. |
| `screen-serves-drift` | `G` | `LiteSpec.Cli.Implementation` | A screen serves a flow step that no use case it offers serves. |
| `step-screen-missing` | `G` | `LiteSpec.Cli.Implementation` | A flow step that a browser or device use case serves is served by no screen. Its pair, `step-use-case-missing`, reports a step that no use case serves. |
| `step-implementation-missing` | `S` | `LiteSpec.Cli.Implementation` | A flow step is served by use cases, reactions, or jobs that no code implements. |
| `refusal-sentence-missing` | `G` | `LiteSpec.Cli.Behavior` | A written refusal result has no sentence that a person reads. |
| `reader-missing` | `S` | `LiteSpec.Cli.Implementation` | A reader could not read what it was given: a frontend reader could not run (Node is absent, its handshake names another protocol, or it failed), a .NET reader could not read or parse a backend, test, or screen file, a declared stack root resolved to no folder, a `server` project selected no backend reader, or a configured bill of materials was missing, was not JSON, was not SPDX or CycloneDX, or yielded no packages. The finding names the cause and the file or path. A frontend's S findings report instead of blocking. |
| `use-case-unimplemented` | `S` | `LiteSpec.Cli.Implementation` | No code implements the use case, and no waiver covers it. |
| `refusal-unimplemented` | `S` | `LiteSpec.Cli.Implementation` | A refusal result names a code that the code never throws, or a code matching a `refusals.composed` template whose key no code declares. |
| `refusal-module-foreign` | `S` | `LiteSpec.Cli.Implementation` | Code in one module carries a refusal code that the refusal set of another module declares. |
| `refusal-code-duplicate` | `S` | `LiteSpec.Cli.Implementation` | Two exception types carry the same refusal code. |
| `proves-duplicate` | `S` | `LiteSpec.Cli.Proof` | A scenario is marked `proves` on more than one test. |
| `proves-unreached` | `S` | `LiteSpec.Cli.Proof` | No proving step of a claimed scenario reaches its use case, no assertion matches its refusal by code, client alias, or HTTP status, and no integration fact drives its use case or rule. In the frontend case, either no browser test reaches a screen offering the scenario's use case through a `page.goto` literal or template matching the screen's `address`, or no assertion in the same test holds the refusal code or the success result's declared text or code. A step reaches a use case when it belongs to the use case's steps class, calls its generated-client operation, requests its endpoint route through its own helpers, or looks its argument up in a probe table of routes in its steps class. A scenario proves the use case that a when step reaches; the use case that a given step reaches, when a later when step and then step observe it; or a use case that a when step sets off through a declared producer, whose effects run it or whose event a reaction running it reacts to, with an effect asserted. Codes and statuses asserted inside a then step's method count as the scenario's own. |
| `use-case-scenario-missing` | `S` | `LiteSpec.Cli.Any` | A use case declares no scenario. This check runs at large size only. |
| `use-case-unverified` | `S` | `LiteSpec.Cli.Proof` | A use case holds scenarios that have no passing proof. |
| `test-results-missing` | `S` | `LiteSpec.Cli.Proof` | The test results folder holds no test result files, so no proof run stands. |
| `proof-invalid` | `S` | `LiteSpec.Cli.Proof` | A test both passed and failed within the runs read. |
| `proof-hash-drift` | `S` | `LiteSpec.Cli.Proof` | A scenario's proving test method changed since the `--since` base, while the scenario itself did not change. This check runs on `check --since` only. |
| `write-undeclared` | `S` | `LiteSpec.Cli.Implementation` | The code writes an aggregate that the use case does not declare in `changes`. |
| `result-undeclared` | `S` | `LiteSpec.Cli.Implementation` | The code returns an outcome that no result declares. |
| `effect-undeclared` | `S` | `LiteSpec.Cli.Implementation` | The code takes an edge that no record declares. The finding names a one-hop helper as `via 'Type.Method'`. |
| `definition-drift` | `S` | `LiteSpec.Cli.Implementation` | A message definition disagrees with its use case record: the authorization policy, audit position, or idempotency differs from what the record states. |
| `hold-key-drift` | `S` | `LiteSpec.Cli.Implementation` | A hand-written hold definition's key template differs from the use case record's consistency.holdKey. |
| `input-field-drift` | `S` | `LiteSpec.Cli.Implementation` | A use case's command or query type carries a public property that the use case's `input` neither names nor implies through idempotency, paging, or tenant scope, or lacks a property that the `input` names. |
| `output-field-drift` | `S` | `LiteSpec.Cli.Implementation` | A use case's result type carries a public property that the use case's `output` neither names nor implies through paging, or lacks a field that the `output` names. |
| `refusal-undeclared` | `S` | `LiteSpec.Cli.Implementation` | A handler, or a root method or one-hop helper it calls, throws a refusal whose code its use case declares in no result, and no derived generic result covers it. |
| `refusal-catalog-drift` | `S` | `LiteSpec.Cli.Implementation` | A module's refusal catalog differs from the refusal codes its code throws. |
| `logic-duplicate` | `S` | `LiteSpec.Cli.Implementation` | Two slices carry the same method body of at least the threshold size, so one rule has two homes. The finding names both places. |
| `sync-drift` | `S` | `LiteSpec.Cli.Implementation` | A file that `litespec sync` writes is missing, differs from what the records render now, or is replaced by a file `litespec sync` writes and is still present. |
| `sync-suppressed` | `S` | `LiteSpec.Cli.Implementation` | A hand-written non-partial file suppresses a file `litespec sync` can generate cleanly from the records, so the generated file never renders. |
| `generated-partial-unauthorized` | `S` | `LiteSpec.Cli.Implementation` | A hand-written partial companion stands beside a generated file outside the four sanctioned partial hook slots, so a sealed generated type gains a hand-written part. |
| `probe-failed` | `S` | `LiteSpec.Cli.Proof` | A scenario probe sent its request to the running product and the response differs from what the probe expects: the status, the refusal code, or a field. |
| `probe-unreachable` | `S` | `LiteSpec.Cli.Proof` | A scenario probe could not reach the running product, or its cast person could not sign in. |
| `probe-cleanup-failed` | `S` | `LiteSpec.Cli.Proof` | The optional `verify.cleanup` command exited non-zero after running scenario probes. |
| `access-limit-failed` | `S` | `LiteSpec.Cli.Proof` | A probe that expects success as a signed-in cast person also succeeds with no session. |
| `idempotency-failed` | `S` | `LiteSpec.Cli.Proof` | Five identical requests of an idempotent command sent at once produced a server error or two successes with different bodies. |
| `input-handling-failed` | `S` | `LiteSpec.Cli.Proof` | A probe request with one property of the wrong JSON type or an oversized string produced a server error. |
| `input-validation-failed` | `S` | `LiteSpec.Cli.Proof` | A probe request with one property of the wrong JSON type succeeded. |
| `snapshot-read-failed` | `S` | `LiteSpec.Cli.Proof` | A stored persistence snapshot of an earlier release no longer reads through the current serializer. |
| `snapshot-missing` | `S` | `LiteSpec.Cli.Proof` | A persistence snapshot release folder holds no snapshot, so the check proves nothing for that release. |
| `production-readiness-failed` | `S` | `LiteSpec.Cli.Proof` | The production containers did not answer their readiness path with success within 120 seconds. |
| `path-failed` | `S` | `LiteSpec.Cli.Proof` | A path of the production smoke answered a server error or no answer behind the forwarded https scheme. |
| `stub-adapter-shown` | `S` | `LiteSpec.Cli.Proof` | The production readiness answer lists a stub adapter, so a stand-in serves production traffic. |
| `code-unimplemented` | `S` | `LiteSpec.Cli.Proof` | A changed source line outside the tests holds a not-implemented throw or a TODO. |
| `withheld-proof-missing` | `S` | `LiteSpec.Cli.Proof` | A calculation or refusal rule on a money-risk operation has no held-back proof citing it under .litespec/proof/withheld/. |
| `withheld-execution-missing` | `S` | `LiteSpec.Cli.Proof` | A project with money-risk calculation or refusal rules lacks a configured withheld proof command or structured withheld cases. |
| `probe-verb-drift` | `S` | `LiteSpec.Cli.Proof` | A scenario probe uses an HTTP method that disagrees with its use case's declared HTTP method. |
| `probe-path-unknown` | `S` | `LiteSpec.Cli.Proof` | A scenario probe targets a path that matches no declared endpoint route of its use case. |
| `then-assertion-vague` | `S` | `LiteSpec.Cli.Proof` | A success scenario test asserts only an HTTP status code or a trivial check without asserting a result field, query state, or staged outbox event. |
| `scenario-expectation-drift` | `S` | `LiteSpec.Cli.Proof` | A scenario's expectations changed in the same diff as implementation code with no accompanying Intent or decision record change. |
| `client-drift` | `S` | `LiteSpec.Cli.Implementation` | A frontend's generated API client was not generated from the contract document the backend currently states: the hash the client records differs from the document's hash. |
| `definition-missing` | `S` | `LiteSpec.Cli.Implementation` | A message has no definition class for a pipeline position its use case record declares. |
| `prose-missing` | `R` | `LiteSpec.Cli.Any` | A record other than a requirement, rule, domain event, setting, or direction holds no `summary` field, or a goal, direction, problem, requirement, or rule holds no `statement` field. |
| `constraint-obligation-source-unknown` | `G` | `LiteSpec.Cli.Any` | A constraint obligations item names a source name the constraint's sources list does not hold. |
| `research-finding-source-unknown` | `G` | `LiteSpec.Cli.Any` | A research findings item names a source name the record's sources list does not hold. |
| `template-value-unchanged` | `G` | `LiteSpec.Cli.Any` | A record scaffolded by `litespec new` keeps a text or number that its template copied from the example, such as a period or a statement. |
| `format-drift` | `G` | `LiteSpec.Cli.Any` | A record file differs from its canonical form. |
| `atomicity-duplicate` | `G` | `LiteSpec.Cli.Any` | One command saves more than one atomic write group. |
| `operation-id-duplicate` | `S` | `LiteSpec.Cli.Implementation` | Two endpoints declare the same operation id, which the API document and every generated client refuse. |
| `operation-use-case-drift` | `S` | `LiteSpec.Cli.Implementation` | An operation in the committed contract that `paths.contract` names carries no `x-litespec-use-case`, or names a different use case than its endpoint's mark. An unreadable contract reports once. |
| `contract-break` | `S` | `LiteSpec.Cli.Implementation` | A result or refusal code that the `--since` base held no longer exists, or an integration event changed since the base. This check runs on `check --since` only. |
| `policy-undeclared` | `S` | `LiteSpec.Cli.Implementation` | Code enforces an authorization policy that no record declares. |
| `frontend-refusal-unknown` | `S` | `LiteSpec.Cli.Implementation` | A frontend names a refusal code that no use case refusal declares. |
| `frontend-permission-unknown` | `S` | `LiteSpec.Cli.Implementation` | A frontend names a permission that no permission record declares. |
| `openapi-contract-drift` | `S` | `LiteSpec.Cli.Implementation` | The committed contract document differs from the contract the backend states. |
| `analyzer-lowering-unrecorded` | `S` | `LiteSpec.Cli.Implementation` | A LiteSpec analyzer rule is lowered or switched off in `.editorconfig`, `.globalconfig`, `<NoWarn>`, `#pragma warning disable`, or `[SuppressMessage]`, a size budget is raised in `.editorconfig` or `.globalconfig`, or a `LiteSpecImplementation`, `LiteSpecProof`, or `LiteSpecLayer` property is set in a `.csproj` file, while no live waiver names the exact lowered analyzer rule identifier or MSBuild property name on the exact file path that states the lowering, budget raise, or property. |
| `alert-link-missing` | `S` | `LiteSpec.Cli.Any` | An alert rule in `paths.alerts` has no `requirement` label naming a quality requirement, or no `runbook` label naming a runbook. |
| `alert-threshold-drift` | `G` | `LiteSpec.Cli.Any` | An alert rule's own text carries none of the decimal numbers that its requirement's `measure` names. |
| `quality-alert-missing` | `G` | `LiteSpec.Cli.Any` | A quality requirement is named by no alert, its `check` matches no measured-check or check result, and no open waiver covers it. |
| `runbook-unused` | `G` | `LiteSpec.Cli.Any` | A runbook is named by no alert, job, or use case. |
| `setting-key-missing` | `G` | `LiteSpec.Cli.Any` | A setting with `setBy: operator` names no `configurationPath`. |
| `tenant-setting-change-missing` | `G` | `LiteSpec.Cli.Behavior` | A setting with `setBy: tenant` is changed by no `change-*` use case. |
| `setting-unimplemented` | `S` | `LiteSpec.Cli.Implementation` | A setting with a `configurationPath` is marked by no options class in code. |
| `setting-key-drift` | `S` | `LiteSpec.Cli.Implementation` | A marked options class's `SectionName` and property do not spell the setting's `configurationPath`. |
| `template-unimplemented` | `S` | `LiteSpec.Cli.Implementation` | A notification declares a `template` key that the template store does not hold. |
| `template-unrecorded` | `S` | `LiteSpec.Cli.Implementation` | The template store holds a key that no notification declares. |
| `template-param-drift` | `S` | `LiteSpec.Cli.Implementation` | A notification declares a parameter that none of its template's texts uses as a placeholder. |
| `dependency-undeclared` | `S` | `LiteSpec.Cli.Implementation` | A direct package in the bill of materials has no manifest entry pinning it and no decision admitting it. |
| `dependency-version-drift` | `S` | `LiteSpec.Cli.Implementation` | A direct package ships at a version other than the version its manifest entry pins. |
| `dependency-license-unknown` | `S` | `LiteSpec.Cli.Implementation` | A direct package's license is not listed in `dependencies.licenses`, and no `admits` entry names the package. |
| `rulebook-reference-invalid` | `S` | `LiteSpec.Cli.Implementation` | A project reference crosses the rulebook boundary: a module project references a variant set, a variant set references a project other than its model and the Kernel, or a rulebook model references a module. |
| `admission-invalid` | `G` | `LiteSpec.Cli.Any` | An `admits` entry is missing its layer, license, location, account owner, failure behavior, or operating cost. |
| `name-reason-missing` | `S` | `LiteSpec.Cli.Implementation` | A production type, folder or project is named `Shared`, `Common`, `Util`, `Utils`, `Helpers`, `Misc` or `Manager`, a project or folder is named `Providers`, or a Domain type is named `*Queries`. |
| `collaborator-repository-invalid` | `S` | `LiteSpec.Cli.Implementation` | A class built with `new` takes a repository in its own constructor. |
| `repository-read-invalid` | `S` | `LiteSpec.Cli.Implementation` | A repository read sits inside a `for`, `foreach`, or `while` body. |
| `query-filter-invalid` | `S` | `LiteSpec.Cli.Implementation` | A query handler filters a repository list with LINQ in memory. |
| `effect-timing-invalid` | `S` | `LiteSpec.Cli.Any` | A command use case declares a `sends` or `calls` effect with `inline` timing. |
| `effect-compensation-missing` | `S` | `LiteSpec.Cli.Behavior` | A command use case declares a `sends` or `calls` effect with `inline` timing and no `compensation`. |
| `on-failure-placement-invalid` | `G` | `LiteSpec.Cli.Behavior` | A reaction or job states `onFailure` in an effect entry instead of on the record. |
| `partial-missing` | `S` | `LiteSpec.Cli.Implementation` | A marked domain event or rule exception is not declared `partial`, so the generator cannot add its runtime value. |
| `project-invalid` | `G` | `LiteSpec.Cli.Any` | The project file breaks the project schema, holds an unfilled template placeholder, or names a release other than the release of the installed tool. |
| `release-drift` | `G` | `LiteSpec.Cli.Any` | The project file names no reviewed LiteSpec release, or names a release other than the release of the installed tool. |
| `project-path-invalid` | `G` | `LiteSpec.Cli.Any` | A configured path is not a valid path, names no file that exists, or leads the page scan to no record or Markdown file. |
| `stack-invalid` | `G` | `LiteSpec.Cli.Any` | A named stack ships in no pinned release, a client-only project names a backend stack, the project does not name exactly one backend, a stack requirement is unnamed, or a frontend stack pairs with the wrong backend. |
| `extension-invalid` | `G` | `LiteSpec.Cli.Any` | A selected extension ships in no pinned release, or it supports a stack that the project does not name. |
| `page-invalid` | `G` | `LiteSpec.Cli.Any` | A record file holds a document type, or a Markdown file with no record file beside it carries no document frontmatter block. |
| `page-section-missing` | `R` | `LiteSpec.Cli.Any` | A document lacks a required H2 section of its page style. |
| `page-heading-invalid` | `R` | `LiteSpec.Cli.Any` | A page title or section heading does not follow Title Case. |
| `page-example-invalid` | `R` | `LiteSpec.Cli.Any` | An Example section runs past the bound of 120 words. |
| `glossary-invalid` | `G` | `LiteSpec.Cli.Any` | The glossary is not valid YAML or breaks the glossary schema. |
| `frontend-invalid` | `G` | `LiteSpec.Cli.Any` | A declared frontend path names no file that exists, or the controlled UI run fails. |
| `ui-frontend-invalid` | `G` | `LiteSpec.Cli.Implementation` | A controlled frontend lacks its `ui` block, names a density profile outside the three valid profiles, or points at a missing path or stylesheet. |
| `ui-import-invalid` | `G` | `LiteSpec.Cli.Implementation` | Application code reaches a primitive library, an internal package path, or a table library directly. |
| `ui-dependency-invalid` | `G` | `LiteSpec.Cli.Implementation` | The project has a second general-purpose visual dependency that no waiver covers. |
| `ui-route-suite-missing` | `G` | `LiteSpec.Cli.Proof` | A route has no route suite proving it in a browser. |
| `ui-i18n-locale-missing` | `G` | `LiteSpec.Cli.Implementation` | An entry point declares a language that has no matching locale dictionary. |
| `ui-i18n-key-missing` | `G` | `LiteSpec.Cli.Implementation` | A locale dictionary is missing a translation key present in another declared locale. |
| `ui-i18n-key-duplicate` | `G` | `LiteSpec.Cli.Implementation` | A locale dictionary declares the same translation key more than once. |
| `ui-i18n-key-unknown` | `G` | `LiteSpec.Cli.Implementation` | A translation call site or words lookup references a key that no dictionary declares. |
| `ui-i18n-key-wide` | `G` | `LiteSpec.Cli.Implementation` | A frontend i18n helper widens translation keys with a generic template literal type. |
| `reaction-trigger-foreign` | `G` | `LiteSpec.Cli.Behavior` | A reaction is triggered by another module's domain event. |
| `scenario-rule-unexercised` | `G` | `LiteSpec.Cli.Behavior` | A refusal scenario's result carries a rule that the scenario's `exercises` do not name, or an input rule is exercised by no scenario of the use case. |
| `event-field-uncarried` | `G` | `LiteSpec.Cli.Behavior` | A module event or integration event publishes a payload field that the domain event it translates does not carry. |
| `guard-undeclared` | `G` | `LiteSpec.Cli.Behavior` | A command's boundBy rule governs an aggregate the command reads but does not write, and its consistency guards do not name that aggregate. |
| `verb-distinction-missing` | `R` | `LiteSpec.Cli.Behavior` | A glossary verb term that a project declares in place of a retired baseline synonym does not name, in its definition, the baseline verb it differs from. |
| `refusal-generic-written` | `G` | `LiteSpec.Cli.Behavior` | A result is written with a generic refusal code (forbidden, invalid-input, not-found, conflict, unauthenticated, sign-in-too-old, or rule-not-stated), which the model derives. |
| `statement-word-vague` | `R` | `LiteSpec.Cli.Behavior` | A Behavior statement uses a word from the vague-word list. |
| `statement-phrase-vague` | `R` | `LiteSpec.Cli.Any` | A machine-read field carries a banned marketing or LiteSpec-ese phrase. |
| `example-keys-drift` | `G` | `LiteSpec.Cli.Behavior` | The example rows of one scenario have differing keys. |
| `external-system-placement-wide` | `G` | `LiteSpec.Cli.Behavior` | A product-level external system is called from one module only. |
| `rule-governs-drift` | `G` | `LiteSpec.Cli.Behavior` | A rule's `governs` disagrees with the links that name the rule. |
| `rule-binds-missing` | `G` | `LiteSpec.Cli.Behavior` | A rule whose `governs` names more than one aggregate names none or not all of them in `binds`. |
| `classification-drift` | `G` | `LiteSpec.Cli.Behavior` | A field's classification differs from the classification of its data class. |
| `data-class-fields-drift` | `G` | `LiteSpec.Cli.Behavior` | A data class's fields list differs from the fields that name the class in `dataClass`. |
| `setting-unused` | `G` | `LiteSpec.Cli.Behavior` | No record reads the setting. |
| `input-claim-unverified` | `G` | `LiteSpec.Cli.Behavior` | A claim-shaped input (subject, verified email, or tenant) takes origin caller on an entry point that authenticates through a provider. |
| `tenant-reason-missing` | `G` | `LiteSpec.Cli.Behavior` | A use case with tenant none or cross states no tenant reason. |
| `idempotency-replay-missing` | `G` | `LiteSpec.Cli.Behavior` | A command's idempotency states no replay, or idempotency of mode state names no `recognizedBy`. |
| `audit-missing` | `G` | `LiteSpec.Cli.Behavior` | A use case declares no audit position. |
| `audit-target-missing` | `G` | `LiteSpec.Cli.Behavior` | An audited use case that changes a record states no audit target. |
| `audit-target-unknown` | `G` | `LiteSpec.Cli.Behavior` | An audit target names no input of the use case, an input carrying no `identifies`, or no output field of the use case. |
| `audit-target-kind-drift` | `G` | `LiteSpec.Cli.Behavior` | An audit `targetKind` differs from the `identifies` of its single `target` input. |
| `focus-visible-missing` | `G` | `LiteSpec.Cli.Implementation` | A keyboard-focusable element shows no outline, ring or shadow change while focused. |
| `page-accessibility-failed` | `G` | `LiteSpec.Cli.Implementation` | The axe-core ruleset reports a critical or serious violation on the rendered page. |
| `heading-missing` | `G` | `LiteSpec.Cli.Implementation` | A rendered page shows no visible h1 heading. |
| `heading-duplicate` | `G` | `LiteSpec.Cli.Implementation` | A rendered page shows more than one visible h1 heading. |
| `card-nesting-invalid` | `G` | `LiteSpec.Cli.Implementation` | A rendered page nests one card surface inside another card surface. |
| `frame-left-edge-drift` | `G` | `LiteSpec.Cli.Implementation` | A top-level region of a rendered page starts away from the left content edge of the page. |
| `text-too-small` | `G` | `LiteSpec.Cli.Implementation` | A rendered page shows visible text under 12 px. |
| `target-too-small` | `G` | `LiteSpec.Cli.Implementation` | A rendered page holds an interactive element under 24 px, or under 44 px below 40 rem. |
| `command-missing` | `G` | `LiteSpec.Cli.Implementation` | A command the screen record offers has no visible control marked with its use case on the rendered page. |
| `state-missing` | `G` | `LiteSpec.Cli.Implementation` | A state the screen record declares is not drawn when the page is visited with that state. |
| `spacing-off-scale` | `G` | `LiteSpec.Cli.Implementation` | A rendered page holds a gap between the children of a region that is not a spacing role. |
| `chrome-doubled` | `G` | `LiteSpec.Cli.Implementation` | A rendered page frames one region inside another framed region. |
| `fact-repeated` | `G` | `LiteSpec.Cli.Implementation` | A rendered page shows the same figure in two regions of one state. |
| `primary-action-count` | `G` | `LiteSpec.Cli.Implementation` | A rendered page, or one dialog, holds more than one primary button. |
| `command-zone` | `G` | `LiteSpec.Cli.Implementation` | A rendered page offers its commands in more than one region. |
| `card-row-height` | `G` | `LiteSpec.Cli.Implementation` | A rendered page shows cards of different heights in one grid row. |
| `page-exception-unhandled` | `G` | `LiteSpec.Cli.Implementation` | A rendered page throws an exception it never catches. |
| `page-request-failed` | `G` | `LiteSpec.Cli.Implementation` | A request the rendered page made answers with a 5xx status or fails at the network level. |
| `screen-unreachable` | `G` | `LiteSpec.Cli.Behavior` | A screen is reached from no other screen and is not its entry point's start. |
| `screen-dead-end` | `G` | `LiteSpec.Cli.Behavior` | A screen leads to no next screen and offers no use case. |
| `screen-command-limit` | `G` | `LiteSpec.Cli.Behavior` | A screen offers more commands than the screen command limit allows. |
| `detail-level-unknown` | `G` | `LiteSpec.Cli.Behavior` | A navigation group, item or screen state names a detail level its entry point does not declare. |
| `step-default-screen-missing` | `G` | `LiteSpec.Cli.Behavior` | A flow step's actor cannot reach any screen serving the step at the actor's default detail level. |
| `term-specialist-shown` | `G` | `LiteSpec.Cli.Behavior` | A screen at the default level of a non-specialist audience shows a glossary term by its specialist wording. |
| `term-plain-label-missing` | `G` | `LiteSpec.Cli.Behavior` | A glossary term used at the default level of a non-specialist audience declares no plain labels. |
| `wording-alias` | `G` | `LiteSpec.Cli.Behavior` | A result sentence or glossary label uses a glossary alias where the term exists. |
| `sentence-language-missing` | `G` | `LiteSpec.Cli.Behavior` | A written refusal result has no sentence for a language its use case's entry points declare. |
| `freshness-decider-invalid` | `G` | `LiteSpec.Cli.Behavior` | A freshness `decidedBy` names a query, or a use case or aggregate outside the module that owns the figure's source. |
| `compensation-target-invalid` | `G` | `LiteSpec.Cli.Behavior` | A reaction's `compensates` names a use case that is not a command, the same use case the reaction runs, or a record that is not a use case. |
| `compensation-trigger-invalid` | `G` | `LiteSpec.Cli.Behavior` | A compensating reaction answers an event that the compensated use case itself raises. |
| `rule-sibling-uncited` | `R` | `LiteSpec.Cli.Behavior` | A command writes an aggregate without citing an invariant rule that most commands writing the same aggregate cite. |
| `exercises-uncited` | `G` | `LiteSpec.Cli.Behavior` | A scenario exercises a rule that its use case cites nowhere in its steps, inputs, or results. |
| `refusal-next-step-unknown` | `G` | `LiteSpec.Cli.Behavior` | A refusal sentence names a record id that nothing holds, or promises another way out with instead, alternatively, you can also, or or you can. |
| `refusal-code-shown` | `R` | `LiteSpec.Cli.Behavior` | A refusal message or one of its translations names its own refusal code, another declared refusal code, or a token spelling a declared code. |
| `guard-module-foreign` | `G` | `LiteSpec.Cli.Behavior` | A command guards on an aggregate of another module, whose rule cannot hold when the command commits. |
| `query-target-invalid` | `G` | `LiteSpec.Cli.Behavior` | A `queries` edge names a use case that is not a query, or a query whose `reachedThrough` does not name the calling module. |
| `query-consumer-missing` | `G` | `LiteSpec.Cli.Behavior` | A use case names a module in `reachedThrough` that queries it from no record. |
| `command-target-invalid` | `G` | `LiteSpec.Cli.Behavior` | A `commands` edge names a use case that is not a command, or a command whose `reachedThrough` does not name the sending module. |
| `command-consumer-missing` | `G` | `LiteSpec.Cli.Behavior` | A use case names a module in `reachedThrough` that commands it from no record. |
| `command-edge-invalid` | `G` | `LiteSpec.Cli.Behavior` | A use case declares a `commands` edge, which only a reaction or a job declares. |
| `idempotency-key-uncarried` | `G` | `LiteSpec.Cli.Behavior` | An idempotency or deduplication key template names a placeholder that no input of the record or field of its triggering event carries. |
| `module-event-unused` | `G` | `LiteSpec.Cli.Behavior` | A module event is named by no reaction, read model projection, process trigger or other consumer that answers or copies it. |
| `enforcement-job-unreached` | `G` | `LiteSpec.Cli.Behavior` | A data class names in `enforcedBy` a job that runs or sends no use case writing the aggregate holding the data class. |
| `scenario-result-unknown` | `G` | `LiteSpec.Cli.Behavior` | A scenario ends in a result id that its use case declares neither as a written result nor as a derived refusal. |
| `caller-identifier-unreachable` | `G` | `LiteSpec.Cli.Behavior` | A required caller-supplied identifier on a use case an entry point reaches is returned by no query through the same entry point. |
| `module-identifier-unreachable` | `G` | `LiteSpec.Cli.Behavior` | A required caller-supplied identifier on a use case no entry point reaches is returned by no query of its module. |
| `idempotency-replay-drift` | `S` | `LiteSpec.Cli.Implementation` | A keyed command's idempotency declaration in code replays the first result differently than its record's replay states. |
| `system-access-missing` | `G` | `LiteSpec.Cli.Behavior` | A reaction or job runs, commands, or queries a use case whose access admits no system identity. |
| `async-pending-missing` | `G` | `LiteSpec.Cli.Behavior` | A reaction or job names settles whose aggregate the run does not write, whose pending or done names no state of it or one state twice, or whose pending state no earlier transition reaches. |
| `async-refused-unrecorded` | `G` | `LiteSpec.Cli.Behavior` | A reaction or job runs a use case writing an aggregate with no refused state and no declared retry, or names a refused state the aggregate does not hold or one that repeats the pending or done state. |
| `domain-event-outcome-missing` | `G` | `LiteSpec.Cli.Behavior` | A domain event is consumed by no reaction, translating event or read model, and states no `ignored`. |
| `domain-event-outcome-drift` | `G` | `LiteSpec.Cli.Behavior` | A domain event states `ignored: true` but is consumed by a reaction, a translating event or a read model. |
| `outbox-decision-drift` | `S` | `LiteSpec.Cli.Implementation` | A domain event type is staged or translated in code while its record states `ignored: true`, or is ignored in code while a reaction, a translation or a read model consumes it. |
| `outbox-decision-missing` | `S` | `LiteSpec.Cli.Implementation` | A domain event type carries no outbox decision in code. |
| `mcp-tool-unmounted` | `S` | `LiteSpec.Cli.Implementation` | A use case declares an MCP tool that no mounted MCP server exposes. |
| `rule-table-value-invalid` | `G` | `LiteSpec.Cli.Behavior` | A rule-table row holds a value outside the closed set its table lists in `choices`. |
| `rule-table-key-unknown` | `G` | `LiteSpec.Cli.Behavior` | A rule-table row refers to a key no row of the named table holds. |
| `rule-table-role-missing` | `G` | `LiteSpec.Cli.Behavior` | A rule table requires a role no row plays. |
| `rule-table-coverage-missing` | `G` | `LiteSpec.Cli.Behavior` | Two rows of one rule table leave dates with no row in force, or no row covers the cast's `today`. |
| `rule-table-explanation-language-missing` | `G` | `LiteSpec.Cli.Behavior` | A rule-table row carries explanations that leave out a language an entry point declares for a screen reading the table. |
| `variant-set-missing` | `G` | `LiteSpec.Cli.Behavior` | A variant a rulebook names holds no rows in a rule table that varies by the area's dimension. |
| `rulebook-variation-undeclared` | `G` | `LiteSpec.Cli.Behavior` | A rule table holds rows naming a variant while the table states no `variation` dimension. |
| `amount-sign-drift` | `G` | `LiteSpec.Cli.Behavior` | Two use cases computing one value through the same calculation rule state differing sign conventions, or one states none. |
| `repository-method-limit` | `R` | `LiteSpec.Cli.Implementation` | An aggregate repository interface declares more than 12 methods. |
| `effects-queries-limit` | `R` | `LiteSpec.Cli.Behavior` | A use case declares more than 3 inline `effects.queries`. |
| `handler-size-limit` | `S` | `LiteSpec.Cli.Implementation` | A handler exceeds 100 lines, declares a method over 45 lines, or has cognitive complexity over 10. |
| `class-size-limit` | `R` | `LiteSpec.Cli.Implementation` | A production class other than a handler exceeds 100 lines. |
| `test-class-oversized` | `R` | `LiteSpec.Cli.Proof` | A non-generated test file exceeds 500 lines or proves more than one trigger or use case outside Flows and Seams. |
| `test-project-oversized` | `R` | `LiteSpec.Cli.Implementation` | A monolithic IntegrationTests or AcceptanceTests project has reached 400 or more C# files. |
| `flat-state-wide` | `R` | `LiteSpec.Cli.Implementation` | A class or record declares more than 4 flat nullable properties. |
| `helper-duplicate` | `S` | `LiteSpec.Cli.Implementation` | A private helper method with the same shape is repeated across 2 or more handlers in the same module, under one name or several. |
| `aggregate-state-drift` | `S` | `LiteSpec.Cli.Implementation` | The states declared in an aggregate record do not match the sealed C# state record subclasses implemented for that aggregate. |
| `http-contract-missing` | `G` | `LiteSpec.Cli.Behavior` | A use case reached through an api or browser entry point declares no http method and route, or pairs a query with a non-GET verb or a command with GET. |
| `http-route-param-drift` | `G` | `LiteSpec.Cli.Behavior` | A route parameter placeholder in http.route or http.created disagrees with the use case's declared inputs or outputs. |
| `setting-flag-expired` | `G` | `LiteSpec.Cli.Behavior` | A feature-flag setting has passed its expiresOn date with no active waiver. |
| `aggregate-part-drift` | `S` | `LiteSpec.Cli.Implementation` | The aggregate.parts declared in YAML diverge from the Entities and Values types under the aggregate's Domain folder. |
| `domain-event-field-drift` | `S` | `LiteSpec.Cli.Implementation` | A marked DomainEvent record's properties diverge from its YAML domain-event fields list. |
| `aggregate-transition-drift` | `S` | `LiteSpec.Cli.Implementation` | A declared aggregate.transitions entry has no marked root method transitioning State to the target state and raising its declared event. |
| `rule-table-code-drift` | `S` | `LiteSpec.Cli.Implementation` | A rulebook variant-set C# file diverges from its YAML rule-table rows, keys, roles, effective dates, or values. |
| `route-duplicate` | `S` | `LiteSpec.Cli.Implementation` | Two endpoints map the same HTTP method and normalized route template. |
| `transport-field-drift` | `S` | `LiteSpec.Cli.Implementation` | A WebApi Request, QueryString, Route, or Response type omits or renames fields declared on its use case record. |
| `refusal-status-drift` | `S` | `LiteSpec.Cli.Implementation` | A module refusal catalog omits a declared refusal code or maps an HTTP status that disagrees with the refusal category. |
| `paging-envelope-missing` | `S` | `LiteSpec.Cli.Implementation` | A paged list query's Response lacks the standard paging envelope or its QueryString omits bounded limit and cursor inputs. |
| `uniqueness-index-missing` | `S` | `LiteSpec.Cli.Implementation` | A uniqueness rule has no matching unique index configuration in Marten or EF Core. |
| `conflict-map-drift` | `S` | `LiteSpec.Cli.Implementation` | A declared unique index has no matching entry in the platform unique-constraint-to-refusal-code map. |
| `migration-destructive-unwaived` | `S` | `LiteSpec.Cli.Implementation` | A database migration drops a table or column or narrows a column without a linked migration record or active waiver. |
| `outbox-harvest-missing` | `S` | `LiteSpec.Cli.Implementation` | An event-raising aggregate is not registered in module event harvesting or Platform outbox delivery wiring. |
| `di-registration-missing` | `S` | `LiteSpec.Cli.Implementation` | A repository implementation, port adapter, read-model reader, domain service, or marked options class has no DI registration. |
| `options-validation-missing` | `S` | `LiteSpec.Cli.Implementation` | A marked options class DI registration omits ValidateOnStart(). |
| `notification-via-drift` | `S` | `LiteSpec.Cli.Implementation` | A notification dispatch does not call the port linked to the notification's declared via external system. |
| `runbook-section-missing` | `G` | `LiteSpec.Cli.Implementation` | A runbook Markdown file omits one or more required sections (Trigger, Procedure, Verification, Recovery). |
| `tsconfig-strictness-drift` | `S` | `LiteSpec.Cli.Implementation` | A declared frontend tsconfig.json omits required strict compiler flags. |
| `cache-invalidation-missing` | `S` | `LiteSpec.Cli.Implementation` | A frontend command slice does not invalidate a query named in its generated invalidates list. |
| `prefetch-uncaught` | `S` | `LiteSpec.Cli.Implementation` | A frontend +page.ts prefetchQuery call omits rejection handling. |
| `frontend-hooks-disabled` | `S` | `LiteSpec.Cli.Implementation` | A Svelte frontend declares an OpenAPI client contract while the svelte-use-case-hooks sync target is disabled. |
| `probe-assertion-vague` | `S` | `LiteSpec.Cli.Proof` | A success HTTP probe for a use case with declared output fields asserts only HTTP status with zero field assertions. |
| `event-resolution-unknown` | `S` | `LiteSpec.Cli.Implementation` | An event handler or producer references an event type that cannot be resolved to a declared domain, module, or integration event. |
| `webhook-event-unproduced` | `S` | `LiteSpec.Cli.Implementation` | A published webhook event catalog advertises an event name that resolves to no concrete integration event with a reachable producer. |
| `placeholder-probe-mismatch` | `S` | `LiteSpec.Cli.Proof` | A scenario probe expects a refusal or status that contradicts the refusal declared on the scenario's result. |
| `frontend-refusal-unhandled` | `S` | `LiteSpec.Cli.Implementation` | A frontend refusal handler omits one or more refusal codes declared by the screen or use case it serves. |
| `process-step-unreachable` | `G` | `LiteSpec.Cli.Behavior` | A process step is unreachable from the process trigger or disconnected from the completesWith predecessor graph. |
| `process-step-duplicate` | `G` | `LiteSpec.Cli.Behavior` | A process declares two steps with the same step id. |
| `process-correlation-unscoped` | `G` | `LiteSpec.Cli.Behavior` | A process correlation key does not name a field of its trigger event, or omits correlationIncludesTenant when coordinating tenant-scoped or cross-module steps. |
| `compensation-missing` | `G` | `LiteSpec.Cli.Behavior` | A committed inline or after-commit effect or reversible process step lacks a compensating action or compensatedBy command. |
| `dead-letter-incomplete` | `G` | `LiteSpec.Cli.Behavior` | An onFailure block with mode retry lacks deadLetter or names neither surfacesIn nor runbook. |
| `contract-event-type-drift` | `G` | `LiteSpec.Cli.Behavior` | A module event or integration event field type or identifies target disagrees with the translated domain event field. |
| `integration-event-pii-undeclared` | `G` | `LiteSpec.Cli.Behavior` | An outbound integration event publishes a personal or sensitive field whose data class the target external system does not declare in processes. |
| `integration-event-unused` | `G` | `LiteSpec.Cli.Behavior` | An inbound integration event with direction receive is consumed by no reaction, process trigger, or read model. |
| `aggregate-data-type-missing` | `G` | `LiteSpec.Cli.Behavior` | An aggregate data entry omits type or identifies while the project claims litespec implementation. |
| `aggregate-oversized` | `G` | `LiteSpec.Cli.Behavior` | An aggregate exceeds single-responsibility breadth limits (data fields, parts, root identities, or creation transitions). |
| `aggregate-part-orphaned` | `G` | `LiteSpec.Cli.Behavior` | An aggregate parts entry is referenced by no data entry, rule, or use case. |
| `aggregate-transition-incomplete` | `G` | `LiteSpec.Cli.Behavior` | An aggregate transition omits movedBy, duplicates an existing (from, to, movedBy) edge, or a writing command has no matching transition. |
| `transition-guard-missing` | `R` | `LiteSpec.Cli.Behavior` | A non-creation aggregate transition omits guardedBy. |
| `command-output-missing` | `G` | `LiteSpec.Cli.Behavior` | A command omits outputs completely instead of declaring returned fields or outputs: none. |
| `command-inputs-wide` | `G` | `LiteSpec.Cli.Behavior` | A command declares too many flat top-level inputs or computedBy rules for one single-responsibility decision. |
| `command-target-unresolved` | `G` | `LiteSpec.Cli.Behavior` | A non-creation command has zero or multiple identifying inputs matching its written aggregate without role: target. |
| `hold-key-unscoped` | `G` | `LiteSpec.Cli.Behavior` | A command declaring consistency.guards resolves no input-derived hold key and would create a global lock. |
| `use-case-payload-foreign` | `R` | `LiteSpec.Cli.Behavior` | An internal cross-module command carries file or unrelated payload inputs across module boundaries instead of using a process. |
| `feature-exclusion-invalid` | `G` | `LiteSpec.Cli.Intent` | Features form a circular excludes delegation cycle, or technical infrastructure is modeled as a business actor. |
| `screen-custom-bare` | `G` | `LiteSpec.Cli.Behavior` | A screen opts into custom shell, archetype, or forms without a matching *Because justification. |
| `screen-offers-wide` | `G` | `LiteSpec.Cli.Behavior` | A non-workbench, non-home screen offers too many use cases or omits declared error/empty/loading states. |
| `sync-target-unproduced` | `R` | `LiteSpec.Cli.Behavior` | A configured sync target cannot render a record due to missing specification fields or an unsupported shape. |
| `event-visibility-mismatch` | `G` | `LiteSpec.Cli.Behavior` | An event record declares a visibility that contradicts its event type, or a reaction triggers on an event whose visibility does not match the reaction boundary. |
| `integration-event-value-invalid` | `G` | `LiteSpec.Cli.Behavior` | An integration event field uses a domain-only value object such as money instead of primitive wire fields. |
| `hold-duration-invalid` | `G` | `LiteSpec.Cli.Behavior` | A command declares a consistency hold patience or holdDuration that parses to zero or a negative duration. |
| `job-kind-invalid` | `G` | `LiteSpec.Cli.Behavior` | A job declares recurring-command or fan-out-worker with a schedule or effects configuration that contradicts its kind. |
| `shared-refusal-invalid` | `G` | `LiteSpec.Cli.Behavior` | A shared kernel refusal is declared inside a module refusal file instead of the shared refusal catalog, or collides with a module refusal code. |
| `workspace-entry-undeclared` | `G` | `LiteSpec.Cli.Any` | A file or folder at the repository root, under .litespec/, or under packages/ is not in the built-in root set, is not named by a declared root in the project file, and is not declared in workspace.entries. |
| `solution-file-undeclared` | `G` | `LiteSpec.Cli.Any` | A solution file at the repository root is not the solution stackConfig.dotnet.solution declares. |
| `solution-project-unrecorded` | `G` | `LiteSpec.Cli.Any` | A project file in the declared solution is not recorded by any declared project root or module. |
| `solution-entry-missing` | `G` | `LiteSpec.Cli.Any` | The solution stackConfig.dotnet.solution declares does not exist, or a project the solution lists does not exist on disk. |
| `generated-orphaned` | `S` | `LiteSpec.Cli.Implementation` | A generated file stands in the source tree with no record or sync target that generates it. |
| `route-undeclared` | `S` | `LiteSpec.Cli.Implementation` | Code declares a route that no screen or endpoint record declares. |
| `extension-unused` | `S` | `LiteSpec.Cli.Implementation` | A structure.extensions entry names a folder that does not exist on disk, so the extension admits nothing. |
| `folder-unreachable` | `G` | `LiteSpec.Cli.Any` | A folder the workspace walk must read cannot be read, so its children were not checked. |
| `comment-only-file` | `S` | `LiteSpec.Cli.Implementation` | A non-generated C# source file in a claimed layer declares zero types and is not an assembly-attribute or global-using file. |
| `domain-exception-drift` | `S` | `LiteSpec.Cli.Implementation` | A declared refusal of an aggregate has no matching DomainException type in its Exceptions folder, or a DomainException type there names no declared refusal. |
| `domain-event-drift` | `S` | `LiteSpec.Cli.Implementation` | A declared domain event of an aggregate has no matching DomainEvent type in its Events folder, or a DomainEvent type there names no declared domain event. |
| `domain-policy-drift` | `S` | `LiteSpec.Cli.Implementation` | A declared rule of an aggregate has no matching Policy type in its Policies folder, or a Policy type there names no declared rule. |
| `storage-access-foreign` | `S` | `LiteSpec.Cli.Implementation` | Production code references raw storage tables (mt_doc_) or executes raw SQL outside sanctioned Persistence slots. |
| `cross-module-reader-duplicate` | `S` | `LiteSpec.Cli.Implementation` | A consumer module defines its own reader port or duplicate read-model DTO for an aggregate or read model whose owner module exposes a generated Contracts reader. |
| `custom-handler-unreasoned` | `G` | `LiteSpec.Cli.Behavior` | A use case sets customHandler: true without a closed customHandlerReason, or a hand-written handler exists for a use case that omits customHandler: true. |
| `external-client-undeclared` | `S` | `LiteSpec.Cli.Implementation` | Production code constructs or injects HttpClient/IHttpClientFactory outside declared external-system adapters, or registers a duplicate named HttpClient. |
| `hooks-not-activated` | `G` | `LiteSpec.Cli.Any` | The repository ships .githooks/ enforcement hooks, but git config core.hooksPath is not set to .githooks. |
| `semantic-read-degraded` | `G` | `LiteSpec.Cli.Implementation` | Backend inspection degraded from Roslyn semantic analysis to syntax-only fallback or a stale model bridge. |
| `sync-suppression-wide` | `S` | `LiteSpec.Cli.Implementation` | A hand-written file suppresses a generated sync output outside sanctioned partial hooks or declared customHandler slots. |
| `reader-registration-missing` | `S` | `LiteSpec.Cli.Implementation` | A generated cross-module reader interface declared in the synced model is not registered in DI by its owning module or host composition. |
| `endpoint-contract-drift` | `S` | `LiteSpec.Cli.Implementation` | An HTTP endpoint's route, verb, authorization metadata, or problem responses diverge from its declared use-case record. |
