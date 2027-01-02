# Record Title

Say what this aggregate keeps track of, who depends on it and why it exists as one unit. A reader who has read nothing else should understand the aggregate from this paragraph.

## Invariants

Explains `invariants`. Optional. State each rule the aggregate always enforces and why it cannot be split or bypassed.

## Lifecycle

Explains `states`, `transitions`. Say each state it can hold and what moves it from one state to the next.

## Data and Retention

Explains `dataScope`, `data`, `dataClasses`, `indexes`. Say whose data the aggregate holds, what data it keeps, how sensitive it is and how long it is kept. Name each index the store keeps and, for a unique index, the refusal a repeated write answers.

## Example

Optional. One concrete case from the cast that passes through the states, using only the names, dates and numbers the case needs, each from the cast or a record this one cites.

## Excludes

Explains `excludes`. Optional. Say what the aggregate does not hold, and why.
