# Claimwick App

Claimwick App is the browser app where people use the spending features of Claimwick. Every spending use case in these records is reached through it, so it is the only entry point into the module. The app decides who can come in and how they sign in before any use case runs.

## Audience

Employees, managers and finance staff reach spending through this app. The record names them as `actor/employee`, `actor/manager` and `actor/finance`. Employees submit expenses and attach receipts. Managers approve or refuse expenses and set the receipt threshold. Finance exports approved expenses, reimburses them and erases personal data.

## Authentication

The app signs each person in with a session. The records do not say how a session starts, how long it lasts or which system issues it. A session alone allows no action: each use case checks its own permission, such as `permission/approve-expense` for a decision, before it runs.

## Navigation

The sidebar opens on the everyday level with one group, Expenses, which opens the expense list and the new expense form. One expense and its decision screen open from the list, so they hold no navigation item.

Finance audit is the second group and shows at the finance level, which finance staff keep with their person. It opens the personal data erasure screen, a job only finance does. Turning the finance level off hides the link and leaves a saved erasure address working.
