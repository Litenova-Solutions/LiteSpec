# Process Record and Module Kinds

A process spanning modules is a process record run by one driver, and each module names its kind as domain, composition, or process.

## Context

A reaction answers one event by running one command, and a job runs one command per selected item, under [decision/0015-automations-and-sagas](decision/0015-automations-and-sagas). That decision states that coordination across aggregates is not a record kind, and that a reaction undoing a committed step names the step in `compensates`. States, reactions, and timed transitions carry a long-running lifecycle inside one module.

A module reaches another module only through the provider Contracts and the mediator, with commands and queries flowing upstream and facts flowing downstream, under [decision/0109-module-contracts-publish-data](decision/0109-module-contracts-publish-data). That decision names two drivers for a spanning process: the most downstream participant, or a process module depending on every participant, through the participants' public commands. It does not define the process module, and it keeps no process record.

Module dependencies form a directed acyclic graph over Contracts references, `queries` edges, `commands` edges, and reactions to facts, under [decision/0110-module-dependencies-form-a-dag](decision/0110-module-dependencies-form-a-dag). Choreography, with each participant answering the others' facts, stays allowed only where it creates no cycle.

Closing one company account erases that company's data in both spending and reporting, and no participant owns the closure. Run from reactions answering each other's facts, the closure depends both ways and closes a cycle. Run from the most downstream participant, it puts closure ownership in a module that only reports on spending data. The closure needs a driver that owns the sequence and no participant data.

## Options

LiteSpec compared 3 options for spanning processes. The table sets each option against the same two points: what it gains and what it costs.

| Option | Gains | Costs |
|:---|:---|:---|
| Record each spanning process as a process record with module kinds | One record names the steps and the driver, each module names its kind, and the graph stays acyclic with process and composition modules as leaves | The process record type, the module kind field, the process module shape, and the checks all change in one change with no compatibility path |
| Keep choreography with reactions and compensating reactions | No new record type and no new module kind | Each participant answers the others' facts, ten such pairs already depend both ways, and the closure has no record naming its steps |
| Run every spanning process from its most downstream participant | One driver with no new module kind | The closure lives in a reporting module that owns no spending data, and a closure no participant can own has no driver |

## Decision

A spanning process is a process record. The record names the driver and one step per participant's public command, each step running in its own transaction. A step names only a public command of a participant, and the driver follows the participants' facts.

A module names its kind in `kind`: `domain`, `composition`, or `process`. A domain module owns aggregates and their behavior. A composition module reads through public queries and read models and writes nothing outside itself. A process module runs one process record through participant's public commands, holds no Contracts, and depends on every participant.

A process module stays a leaf: no module depends on it, and it publishes no Contracts. A composition module stays a leaf: no module depends on it. A module erases its own tenant data in one idempotent command that takes the tenant, ordering its own aggregates itself instead of chaining one reaction per aggregate. Every module that erases tenant data takes part in the tenant-erasure process.

This decision supersedes `decision/0015-automations-and-sagas` for coordination: where that decision states that coordination is not a record kind, this one records a spanning process as a process record with its driver and steps. It amends `decision/0109-module-contracts-publish-data` on the process module point: the process module it names is a leaf module of kind `process` with no Contracts, running each participant's public command in its own transaction. It amends `decision/0110-module-dependencies-form-a-dag` on the leaf point: process and composition modules stay leaves, so no edge points into them.

## Consequences

The process record holds the steps the driver runs, one step per participant's public command, each in its own transaction. The module kind tells each reader what the module owns: aggregates and behavior, read-only composition, or process driving. The provisions `litespec/core/backend-architecture#run-every-spanning-process-from-its-most-downstream-participant`, `litespec/core/backend-architecture#keep-process-modules-as-leaves`, `litespec/core/backend-architecture#keep-composition-modules-as-leaves`, `litespec/core/privacy#erase-tenant-data-inside-each-module`, and `litespec/core/privacy#name-every-erasing-module-in-the-tenant-erasure-process` carry the driver, the leaves, the module-internal teardown, and the tenant-erasure participation. The provision `litespec/core/backend-application#confirm-downstream-completion-through-an-upstream-command` stays only as the fallback where no downstream driver and no process module can exist.

The Claimwick account-closure process erases one company's data across the spending and reporting modules. A process module depends on spending and reporting, holds no Contracts, and runs the spending erase-company-data command and the reporting erase-company-data command, each in its own transaction. Each module erases its own aggregates in its own command, and the process raises completion only after both report done.

## Revisit Conditions

This decision reopens when a spanning process appears that no driver with one transaction per public command can carry, or when a module kind appears outside domain, composition, and process that products need.
