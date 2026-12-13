# LouisAgent.Packs.Calculator

> **Explanation.** What the calculator pack does and why it's built this way. **Elsewhere:** the rule behind it in
> [ADR 0080](../../../src/docs/adr/0080-a-tool-when-it-improves-the-prompt.md); building a pack in
> [Build a pack](../../../src/docs/guides/build-a-pack.md).
> **Kind:** library (`net11.0`) · **Path:** `packs/tools/LouisAgent.Packs.Calculator/`
> **Also shows:** `component`

![The calculator: many sums in one call, a bad sum alone, four decimals](diagrams/LouisAgent.Packs.Calculator.svg)

A model's mental arithmetic slips. Puls's cook wrote 1 teaspoon × ⅔ as 2⅔ teaspoons, and no prompt rule could promise that
wouldn't happen again. This pack gives a model one tool, so it hands the sum to code. It needs no setting and no network,
so it loads wherever it's named.

## The tool

`Calculate(sums)` takes a list of sums and answers one line per sum, each result beside its sum:

```
500*3/2 = 750
1*2/3 = 0.6667
```

Many sums, one call: every call is one more request to the model, so the guide asks for all the sums at once. A call
holds at most 60.

A bad sum doesn't cost the others: it says why it can't be worked out, and the rest still answer.

Four decimals, finer than anyone cooks or shops by, in plain digits with a point.

## How it works

One sum, step by step.

![One sum: refused unless it is only arithmetic, every whole number made a decimal, then .NET's evaluator](diagrams/LouisAgent.Packs.Calculator-flow.svg)

`Sums/Arithmetic.cs` uses .NET's own expression evaluator (`DataTable.Compute`), so there's no package and no parser of our
own ([ADR 0030](../../../src/docs/adr/0030-build-or-adopt.md)). Two things keep that safe and correct:

### 1. Only arithmetic gets in

The evaluator also does strings, comparisons and functions, so a sum may hold only digits, a point, `+ - * / ( )` and
spaces, at most 200 characters. Anything else is refused before the evaluator sees it. It runs no code and no shell
([ADR 0004](../../../src/docs/adr/0004-arguments-as-data.md)).

### 2. Every number is a decimal

The evaluator reads a whole number as an int, and `100000*100000` outgrows one, so each whole number gets a point
first.

![The calculator pack: one tool over plain arithmetic](diagrams/LouisAgent.Packs.Calculator-diagrams.svg)

![Two sums, one bad: the good one is worked out, the bad one is refused with its reason, and both come back on their own lines](diagrams/LouisAgent.Packs.Calculator-diagrams-2.svg)

![The types: one toolset, one tool, and the sums worked out in plain C#](diagrams/LouisAgent.Packs.Calculator-interface.svg)

## What it does to the world

Nothing. `Calculate` works out sums in memory and changes no state, so its `[ToolEffect]` says read-only, idempotent
and closed-world: a policy runs it without asking, and the MCP server says the same to a client.

## What the audit keeps readable

Nothing. The audit record keeps each argument of a call as a keyed hash unless the tool marks it
`[ReadableInAudit]`, and a list such as `sums` can't be marked at all. The sums are a person's own figures, too, so
they stay a hash ([Build a pack](../../../src/docs/guides/build-a-pack.md#say-what-the-audit-may-keep-readable)).

## Who uses it

Puls's cook, for scaling a recipe's amounts: its role file asks for the `calculator` toolset, and Puls names the pack. The
shopping list's prices and totals aren't sums for this tool, since the `shop-prices` pack's tool works those out itself.

## Tests

`packs/tests/LouisAgent.Packs.Calculator.Tests`: the sums and what's refused, the tool's lines, the pack's shape, and a golden
of its texts (`CalculatorToolMessageSnapshot.json`).

---
[Packs' docs](../README.md) · Related: [Build a pack](../../../src/docs/guides/build-a-pack.md) · [ADR 0080](../../../src/docs/adr/0080-a-tool-when-it-improves-the-prompt.md)
