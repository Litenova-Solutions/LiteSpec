# Place Domain Use Case Folders and Rulebooks by Content

Each Domain aggregate groups its code by what the code states, with one folder per use case mirroring Application and WebApi, and each dated rule lives in the one of four rulebook homes that owns it.

## Context

Domain code grouped actions by idea instead of by use case. A concept folder held actions of several use cases, and a flat root file held actions no folder named.

Dated rules lived beside the callers that read them. Each caller kept its own copy of shared rows, so two copies disagreed and no record said which table was current.

## Options

LiteSpec compared 3 options. The table sets each against what it gains and what it costs.

| Option | Gains | Costs |
|:---|:---|:---|
| Group Domain parts by kind with verb-named use-case folders and hold dated rules in four rulebook homes | Each action sits in the folder of its use case, each value sits in the home its readers expect, and the model check reports a folder or table outside its home. | Each aggregate moves its actions into use-case folders, and each dated table moves to its owning module or rulebook. |
| Keep shared part folders with concept-grouped actions and one shared rule store | No file moves, and one folder lists every action or rule of one kind. | A concept folder names actions of several use cases, a shared store mixes rules of several owners, and a reader cannot tell which use case owns a change. |
| Split every action and rule into its own service beside its caller | Each caller keeps its logic beside it, and no shared folder needs a rule. | Copies of one rule disagree, and no check sees which copy is current. |

## Decision

Domain/{Aggregates}/ holds the root file, I{Root}Repository.cs, States/, Entities/, Values/, Snapshots/, Policies/, Events/, Exceptions/ and UseCases/, with no other folders. Each folder under UseCases/ takes the exact PascalCase name of one declared use case of that aggregate and holds {Root}.{UseCase}.cs plus the inputs only that use case reads, matching Application/{Aggregates}/{UseCase}/ and WebApi/{Aggregates}/{UseCase}/ one to one. An aggregate of 10 or fewer files may omit UseCases/ and any empty grouping folder. Parts/ and Facts/ are not allowed under a Domain/ aggregate.

Beside the aggregate folders, a module Domain/ holds Rulebooks/ for its own tables and Services/ for a stateless domain service whose calculation spans its aggregates with no owner; a calculator the use cases of one aggregate share stays in that aggregate's Policies/.

In Claimwick Spending, Expenses/ holds Expense.cs beside States/, and UseCases/ApproveExpense/ holds Expense.ApproveExpense.cs with the approval inputs. The Policy aggregate holds the receipt threshold as a runtime-edited aggregate root with its own write use cases.

## Consequences

Dated rules live in four homes. Universal structural primitives, and only those, live in Kernel/Values/ and Kernel/Domain/; a statutory or political rule never does. Runtime-edited policies live as aggregate roots in their owning module. Single-module release tables live in Modules/<Owner>/Domain/Rulebooks/. Cross-module compiled rulebooks live in src/Rulebooks/<Product>.<Area> with variant sets in src/Rulebooks/<Product>.<Area>.<Variant> only when two or more modules read them.

A rulebook model references only the base class library and Kernel. It exposes one narrow interface per capability such as Claimwick ITravelRules, returns structured validation results, and leaves registration, TimeProvider and logging to Platform/Rulebooks/ and Hosts/. Domain/ reads those interfaces directly with no per-aggregate copies. Claimwick Travel carries the per-diem table, and the submit and approve use cases call the one lookup with the travel day and the country.

`litespec model check` reports `code-placement-drift` for a folder outside its closed set, a UseCases/ child that matches no declared use case, a loose root partial carrying a use-case mark once UseCases/ exists, or a table in Domain/Rulebooks/ read by more than its own module.

## Revisit Conditions

Reopen this when an action appears that no use case owns, or when a dated value appears that fits none of the four homes because it changes at a rate no home covers.
