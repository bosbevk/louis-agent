# FX326 The skill's two JSON fields typed as objects

A plan for a fix, waiting for Louis's approval. Right now `CreateSkill`'s schema tells the model the wrong thing about two
fields. The `example` has no type at all, and the `parameters` are a string whose description says "a JSON Schema
object". So the model sends the example as text and the parameters as an object, and both go wrong. This fix
types both fields as JSON objects in the schema the model reads. If either still arrives as text, the answer
names that field and says exactly what to send instead. Then a real model shows the rounds it saves.

![FX326 at a glance: both fields typed as objects in the schema, a field sent as text answered as its own problem, and the recordings and the trap eval proving it](diagrams/FX326-draft-fields-typed-overview.svg)

## Context

The open row in the work log says it: "CreateSkill's `example` has no type in its schema and `parameters` is text
described as an object, so the model sends the example as text (refused without its own problems) and the
parameters as an object (a binding error)". The F41.3.2 trap eval found it. ADR 0140 names it in its consequences:
"FX326 gives the skill's two JSON fields their type".

An earlier investigation (investigate-a-finding) picked typing both fields, and Louis said to take its pick: "both JSON objects typed in the schema, text
in either answered precisely, then re-record coding and triage and run the trap eval (predicted 4 calls)". Louis,
2026-12-02: "start FX326 after the merge".

### What was looked up

The schema the model reads is pinned in `ModelRequestSnapshot.json`, in the coding catalogue's tests. Its
`example` holds only a description, because Microsoft.Extensions.AI writes a `JsonElement` as a schema that accepts
anything. Its `parameters` is `"type": "string"`. The engine already rewrites every schema node through
`AIJsonSchemaCreateOptions.TransformSchemaNode`, in `ToolFunctionOptions`, to give each description LF line endings.
The hook's context hands over the property being written and `GetCustomAttribute<T>()` (read in
Microsoft.Extensions.AI.Abstractions 11.0.1's own XML docs, and on
[Microsoft Learn](https://learn.microsoft.com/dotnet/api/microsoft.extensions.ai.aijsonschemacreatecontext)). So one
property can be told apart from another while its schema is built.

Today the example is checked by `SkillArguments.Problems`, but only after the files are written and read back, in the
third stage. An example sent as text gets one line there, "The arguments must be a JSON object". By then any problem
in the files has already stopped the draft, so that line never shows beside them. The parameters are written to
`parameters.schema.json` as the string the model sent.

## Design

**Step 1, the schema.** `SkillDraft.Parameters` becomes a `JsonElement`, as `Example` already is, and both carry
`"type": "object"` in the schema the model reads. How the schema gets that type is a choice for Louis, and it's on the
card with this plan (*The choice before step 1*, below). The pictures show the option recommended there. The
parameters are written to their file as JSON, indented, so the file reads as it does today.

**Step 2, text said precisely.** A field that arrives as a string still binds, since a `JsonElement` takes any value.
Before the files are written, a first check of the draft's shape looks at both fields. A field that isn't an object
is a `DraftProblem` with its field (`parameters` or `example`). Its text says what came, text, and what to send: the
object itself, not a string holding it. That problem is listed with the name's problems in the same stage, so the
model fixes everything in one round (Notification, ADR 0140). The old line in the third stage stays for an example
that is an object of the wrong shape.

![FX326 interface design: SkillDraft's two fields become JsonElement objects marked with JsonObjectValueAttribute for the schema hook, and SkillDrafting checks their shape first with a new message](diagrams/FX326-draft-fields-typed-interface-design.svg)

The architecture, communication and objects pictures are left out. No host, service or reference changes, nobody new
calls anybody, and nothing new is held in memory.

### Namespace map

| Type | Folder | Namespace | Step |
|---|---|---|---|
| `SkillDraft` (two fields `JsonElement`, marked) | `src/engine/LouisAgent.Core/Prompting/Headers/Agent/Drafting/` | `LouisAgent.Core.Prompting.Headers.Agent.Drafting` | 1 |
| `JsonObjectValueAttribute`, the marker the schema hook reads | `src/engine/LouisAgent.Core/Prompting/Headers/Agent/Drafting/` | `LouisAgent.Core.Prompting.Headers.Agent.Drafting` | 1 |
| `ToolFunctionOptions` (the type added on a marked node) | `src/engine/LouisAgent.Core/Agent/Tools/` | `LouisAgent.Core.Agent.Tools` | 1 |
| `CreateSkillTests` (both fields are objects; a marked value with no description is too) | `src/tests/engine/LouisAgent.Core.Tests/Agent/EngineTools/Skills/` | the same, `.Tests` | 1 |
| `SkillDrafting` (the shape check first) | `src/engine/LouisAgent.Core/Prompting/Headers/Agent/Drafting/` | as above | 2 |
| `SkillToolMessage.FieldSentAsText` and its holes | `src/engine/LouisAgent.Core/Prompting/Messages/` | `LouisAgent.Core.Prompting.Messages` | 2 |
| `SkillDraftingTests` (each field sent as text) | `src/tests/engine/LouisAgent.Core.Tests/Prompting/Headers/Agent/Drafting/` | the same, `.Tests` | 2 |

### What is reused

The engine's own schema hook, `ToolFunctionOptions`, which every tool already goes through. The draft's
`DraftProblem` and its field names, `SkillDraftField`. No package.

## Steps

1. **The schema says object for both fields.** First, a test that `CreateSkill`'s schema gives `parameters` and
   `example` the type `object`, seen failing. Then the type, `Parameters` as a `JsonElement` written to its file as
   JSON, the drafting's tests updated, and the goldens regenerated (`ModelRequestSnapshot.json`, the tool messages
   if any move). Their diff is the two fields and nothing else.
2. **A field sent as text is its own problem.** First, two tests: an example sent as a string, and parameters sent as
   a string, each answered with its field and the new text, beside a name problem in the same answer. Seen failing.
   Then the shape check and the message.
3. **The docs.** ADR 0140's two lines about FX326 say it's done, Core.md's drafting part, and the
   structured-outputs write-up.
4. **The recordings again, on a real model (paid, on Louis's go).** The coding and triage recordings that replay
   what the model was sent are recorded again, since the schema changed.
5. **The trap eval, on a real model (paid, on Louis's go).** `skill-traps.eval.json` run once. The prediction is
   four calls: what the investigation expects once neither field costs a round. The rounds are counted with
   `count-rounds.ps1`, set beside the runs before this fix.
6. **Fold.** The fix's row in the fixes table, its lesson, the work log, and this plan deleted.

## The choice before step 1

How the schema says `object` for a `JsonElement`. Three options:

- **A. A marker read by the schema hook (recommended).** A small attribute on the two properties. `ToolFunctionOptions`
  already rewrites every node, and adds `"type": "object"` where the property carries it. The fields stay
  `JsonElement`, so text still binds and step 2 can answer it precisely. It costs one small type, and any later tool
  can use it. It follows the hook Microsoft built for this
  ([AIJsonSchemaCreateOptions.TransformSchemaNode](https://learn.microsoft.com/dotnet/api/microsoft.extensions.ai.aijsonschemacreateoptions.transformschemanode)).
- **B. `JsonObject` fields.** `System.Text.Json.Nodes.JsonObject` gets its object type from the schema builder
  itself, with no marker. But a string then fails to bind, as the parameters do today, so the model gets a binding
  error, not its field's problem, and step 2 can't be done as picked. `JsonObject` is also mutable, which a record of
  values shouldn't hold (ADR 0040).
- **C. A record for the parameters.** A typed record for the schema (`type`, `properties`, `required`) gives the model
  every part of it. It's the most typed, but it rebuilds the parameter reader's job in a second shape, and the
  example still needs A or B, since its shape is each skill's own.

## Verification

The tests of steps 1 and 2, seen failing first. Core's tests and the coding catalogue's while it is built, and the full
suite of unit tests before the pull request. Steps 4 and 5 spend real money and wait for Louis's go.

**Done when** the schema the model reads types both fields as objects; a field sent as text gets its own problem in
the first round; the recordings replay; and the trap eval has run once, with its count of calls set beside the
prediction of four.

## Concepts

Step 1 is *structured outputs*, skill 5 in [GOAL.md](../GOAL.md): the schema is the model's contract, so a field the
schema leaves untyped is one the model guesses. Step 2 is *tool design*: a refusal that names the field and the fix
saves a round. Steps 4 and 5 are *evals*: measure before you call it fixed.

## Approved during the build

**2026-12-02, Louis:** "allfixes in one PR, do unattended, if you get an finding pass it to investigate", then
"paind runs approved" and "do FX305 also in this PR". So this plan is built unattended, on one branch with FX305,
FX328 and FX330, and steps 4 and 5 run without a further go; their cost is reported after.

**The choice before step 1, by investigate-a-finding: A.** A marker, `JsonObjectValueAttribute`, internal and
for properties only, read by `ToolFunctionOptions`' schema hook, which also turns the boolean schema `true` into an
object before it types it. Checked on Microsoft.Extensions.AI 11.0.1: the hook sees a `[property:]` attribute on a
record's positional property, a string still binds to a `JsonElement`, and a `JsonObject` field throws a
`JsonException` on a string, so B can't do step 2. The hook doesn't see an attribute on a tool method's own
parameter, so `UseSkill`'s `arguments`, untyped in the same way, is its own finding.

**Where the marker lives, by investigate-a-finding:** beside `SkillDraft` in `Drafting/`. `Agent/Tools/` holds six
files, `FolderSizeTests`' limit, and any home under `Agent/` breaks `ArchitectureTests`' layers, since `SkillDraft`
in `Prompting` may not reach up to `Agent`. Step 1's tests go in `CreateSkillTests`, since the tests' `Agent/Tools/`
is full too.

---
[Docs index](../README.md) · [Plans](README.md) · Related: [ADR 0140](../adr/0140-a-typed-draft-is-one-record-checked-whole.md) · [The work log](../work-log.md)
