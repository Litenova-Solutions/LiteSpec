# Keep Dated Rule Provenance and Explanations with Rule Table Rows

Each dated rule-table row carries its own provenance and localized explanation, and the explanation covers every language the reading screen's entry point declares.

## Context

Products that explain calculated values need the authority, the effective date and the wording of the explanation to move together.

Text held in frontend locale catalogs stayed behind when a new dated row took effect, and a language model asked to explain a calculation changed the rule it described. LiteSpec rule-table rows carried a `source` but had no home for a statutory citation, an official URL or localized explanation text tied to the effective date.

## Options

LiteSpec compared 3 options. The table sets each against what it gains and what it costs.

| Option | Gains | Costs |
|:---|:---|:---|
| Hold provenance and dated explanations on each rule-table row and check every declared language | The citation, the URL and the explanation change with the dated row, and the check finds a row missing a declared language before release. | Row authors write explanation text, and each declared entry-point language adds text to every explained row. |
| Keep explanations in frontend locale catalogs and the citation in the rulebook model | Translators keep all user-facing text in one place, and rulebook models carry no display strings. | A new dated row leaves the old explanation on screen, and no check links the text to the row. |
| Let a language model produce the explanation from the rule and the citation | No explanation text is authored per row or per language. | Generated wording changes the stated rule and the notice, and no dated row records what the product showed. |

## Decision

LiteSpec holds `citation`, `sourceUrl` and `explanations` on the dated rule-table row. Pure UI chrome copy such as buttons, page titles and form labels stays in frontend locale catalogs. In Claimwick, the travel per-diem row effective from one date carries the reference and URL behind that figure and an English and Dutch explanation, while the expense list page label stays in the locale catalog.

## Consequences

A product that explains a calculation serves the dated explanation, the arithmetic breakdown and the citation from the rulebook instead of asking a language model to state the rules. A statutory explanation carries an informational notice that says the text summarizes rules rather than giving individualized professional advice.

`litespec/core/rulebooks#localize-explained-rule-table-rows` requires every explained row read by a screen to carry text for each language that screen's entry point declares. `litespec model check` reports `rule-table-explanation-language-missing` (level G) when a row leaves one out.

The need is general, and the rule fits products unlike the one that raised it. Claimwick's travel per-diem breakdown follows one dated row in two languages. The library product's loan-limit breakdown follows its dated row. A single-user app with no organization still reads one dated explanation in its one language. A client-only app ships the rulebook with the client, and the same fields travel with the row. A product with no statutory calculation writes no notice.

## Revisit Conditions

Reopen this when a rule explanation needs to change without a new dated row, or when an entry point declares a language no author can write.
