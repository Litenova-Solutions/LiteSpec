# Specify the UI as a Blueprint

A product brand, its audience voice, its refusal sentences, and its languages change for different reasons than its screens. This decision states those four in the records and leaves the look and the build to the implementation, with a checked binding between the two.

## Context

The `product` record carried no brand, so a project claiming only Intent and Behavior had nowhere to write down what every screen keeps: the reader, the accountability, the two word lists, and the rules every screen keeps.

The `entry-point` record carried no density and no voice, so the audience weight and address of each screen lived outside what the records govern. Each refusal carried no sentence a person reads: the wording a person met lived in a frontend dictionary file, with one sentence per language beside it nowhere.

The `entry-point` record named no languages and no money and moment forms, so each screen rendered them with its own separators and symbols instead of the locale data of the reader language.

## Options

| Option | Gains | Costs |
|:---|:---|:---|
| Blueprint and limits in the records, values and build in the implementation, binding checked | Intent-and-Behavior projects specify screens; readability is checked; the book shows each screen before code. | New fields, a token format, six checks, three book views; the contract shrinks. |
| Keep the UI in the implementation only | Nothing changes. | No screen blueprint; readable palettes need waivers; limits live in scripts. |
| Specify the full design in the records | One place holds everything. | The specification drifts with every restyle. |
| Link out to a design tool | Designers keep their own tool. | Not readable offline, not versioned, not bound to use cases. |

## Decision

The specification states the brand each screen keeps, the voice each audience hears, what each refusal says, and the languages and forms each entry point serves. The implementation states how they look and what they are built with. A small binding connects the two, and `model check` verifies it.

The `product` record carries the brand: the reader, the one thing the product is accountable for on every screen, three words it is and three it is not, and the rules every screen keeps. The `entry-point` record carries the audience's density and voice. Each refusal result carries the sentence a person reads, with one sentence per language beside it.

Money and moment forms come from the entry-point record. `languages` names the languages the entry point serves, with the first as the default. `formats` names the money and moment options. Each screen renders them with the locale data of the reader's language and the currency and country the record carries, with no format string, separator, or symbol in code.

## Consequences

No new record type is added. The brand belongs to the product, density and voice belong to the audience an entry point models, and the sentence belongs to the refusal result. A refusal a person never meets needs no sentence.

`model check` reports `refusal-sentence-missing` for a refusal a screen reaches with no sentence, and `sentence-language-missing` for a written refusal result with no sentence for a declared language.

Page types, screen slots, the screen `why`, the packages, generated routes, and the audit follow `decision/0133-page-types-and-screen-slots`.

## Evidence

The faint baseline borders, the empty `rules` output for a design contract outside the claimed layers, and the 2:1 input borders found by a hand-run script were read from one consumer's records and mockups with high confidence. The W3C Design Tokens Community Group published the first stable Design Tokens specification, version 2025.10, on 2025-10-28, as a Final Community Group Report. The navigation map follows breadboarding, which draws an interface as places, affordances, and connections before visual design, as Shape Up chapter 4 describes it.

## Revisit Conditions

This decision reopens when a consumer product cannot state its brand, its audience voice, its refusal sentences, or its languages in the kept fields.
