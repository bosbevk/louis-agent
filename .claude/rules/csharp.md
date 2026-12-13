---
paths:
  - "**/*.cs"
---

# C#: the how of every rule

Loaded when a `.cs` file is read or edited. How a summary is written is in `csharp-summaries.md`, and how a lock
is held in `csharp-locks.md`; both load beside this file. The ADRs named below are in `src/docs/adr/`.

The rules come in this order: what "fix as you touch" covers, a choice between outcomes, an endpoint, regular
expressions, values and what is stored or sent, choices and texts, asking the type, names, size and
shape, layout, and how a file is changed.

## What "fix as you touch" covers

Several rules below say that existing code changes as it is touched. That means only the files in the step's own
commit (`git diff --name-only`). Each is fixed whole, the parts the step didn't change too. A file the step only
read waits. It is never a big refactor of its own.

## A choice between outcomes

- **More than two outcomes are never nested.** Not `a ? x : b ? y : z`, and not `if`s inside `if`s.
- **Use a switch expression on the shape**, one arm per case, read like a table:
  `c switch { { Total: 1, Agreed: 1 } => …, { Agreed: 0 } => …, _ => … }`.
- **Or use guard clauses**, one `if (…) return …;` per case from the top.
- One plain `a ? x : y` stays.
- Neither form is named in a `<remarks>`: it is how all code is written, not a design pattern.

*Decided in:* ADR 0051.

## An endpoint

- **`MapGet`, `MapPost` and the rest point at a named method**, as in
  `admin.MapGet("/imports", ImportHandlers.GetImports)`. Never a lambda that holds the work.
- **An endpoint file's methods live on one handler class** that holds what they share, as `ImportHandlers` does.
- **Inside a method the checks come first, as guard clauses**, each stopping early with its error. The happy path
  comes last. One condition tests one thing. Never `is { } x && … is { } y ? … : …`.
- **It returns `TypedResults`, with its answers declared**:
  `Results<JsonHttpResult<OverviewReply>, JsonHttpResult<ApiError>>`, named once with a `using` alias. An error is the
  `ApiError` record.
- **The records and each wire's options object live in `LouisAgent.Api.Contracts`.** So a client reads
  `OverviewReply`, never a `JsonElement` picked apart by name.

*Decided in:* ADR 0051, ADR 0045.

## A regular expression is the last option

Plain string methods, a small reader or a typed parser come first. When nothing plainer does it, use a named
`[GeneratedRegex]`, with one matching and one non-matching example in its summary, and `NonBacktracking` on outside
input. An existing one is replaced as the code is touched, never in a sweep.

*Decided in:* [ADR 0057](../../src/docs/adr/0057-regex-is-the-last-option.md).

## Values, and what is stored or sent

- **Records for values, classes for things.** A request, an answer, a key or a line of a file is a record. What
  owns a lock, a client or a file, or changes over time, is a class. A record holds no resource. Both are sealed.
- **Required for existence, optional for configuration.** The constructor takes what a type can't be without; an
  option is an init property with a default, never `required` in a constructor's place; an options type is all
  defaulted and parameterless. A limits object is required: a part takes it and reads it where used, never `= null`,
  `?? new XLimits()`, `new XLimits().Value` or a copied value; a clock's fallback isn't one (`LimitsAreGivenTests`).
- **JSON goes through records.** A known shape is a record the serializer writes and reads, with one options
  object per wire, never changed for one caller. `JsonObject` is only for a shape decided at run time,
  `JsonElement` for input we don't own (a string read with `GetString()`, never `GetRawText()`), and
  `Utf8JsonWriter` only when the bytes are the contract. Never an anonymous object for anything serialized, such as
  `Results.Json(new { … })`: a reply, a body, a stored document or a message's holes is a named record.
- **A record built from another type has a static `Of`** (`ToolsetRow.Of(toolset, context)`), never inline in a lambda.
- **MongoDB goes through records.** A collection of a known shape is a typed `IMongoCollection<T>` over a document
  record beside its store. Stored names are `[BsonElement]`, enums are stored by wire name, and dates as UTC BSON
  dates. Filters, sorts and indexes are typed. `BsonDocument` is only for a shape decided at run time.
- **Dates are UTC**, stored, logged and sent as ISO 8601 (`2026-10-28T13:02:21Z`); "now" is `GetUtcNow()`, never
  `DateTime.Now`; a screen converts for the reader; a golden holds UTC; a future event keeps local time and zone.
- **Nothing is backward compatible before a sale.** No alias, lenient reader or second parser for what we store
  or send between our own parts.

*Decided in:* ADR 0040, 0041, 0048, 0046, 0049, 0119.

## Choices, texts and named types

- **A page's words are a dictionary factory** (ADR 0132), never a list of string literals: `PartWords<TPart,
  TValue>.Of(part => part switch { … })`, keyed by an enum of the parts in a `Parts/` folder beside the content, each
  switch ending `_ => throw new ArgumentOutOfRangeException(…)`. A touched page converts.
- **A choice is an enum.** A value from a fixed set is an enum. It is parsed once, where it enters, with
  `SettingChoice.TryParse` (`LouisAgent.Choices`: case ignored, aliases, never a number). It is written with
  `.Wire()`, the text on `[WireName]`, never `ToString()`, which `WireTextTests` finds in the compiled code. Code
  switches on the enum, and the "supported" list comes from it.
- **A name that repeats is an enum too**: a toolset, a role, a mode. Each pluggable project (pack, identity, eval
  set) keeps its own copy, and the rest share one. Wire names stay as they are.
- **No message text inline.** Exceptions, log lines, tool results and user text are message enum members with a
  `[Description]` template, filled by name (`MessageText.Format`).
- **Logs go through `ILogger` to stderr**, since stdout is a protocol for the ACP and MCP servers.
- **A text the model reads holds no name and no date of who decided it**: a tool's `[Description]`, a tool's
  message. The rule and its reason are in `prompts.md`.
- **Named types, declared, then passed.** No anonymous types and no `dynamic`, unless one is plainly the best
  option, with a `//` line saying why.
  - A message's holes are a record named `{Member}Holes`, in a `Holes/` folder beside its enum. The member names
    it: `[Holes(typeof(EndWithToolHoles))]`. `MessageHolesTests` holds its properties equal to the template's holes.
  - An object built for a call (holes, an initializer) is first a local named for what it is, then passed:
    `var owedTool = new EndWithToolHoles(owed);` then `MessageText.Format(AgentToolMessage.EndWithTool, owedTool)`.
    It is never built inside the call's parentheses.
  - Existing code changes as it is touched.

*Decided in:* ADR 0024, 0043, 0009, 0119.

## Ask the type

What is known about a thing lives on a named type for it, and code asks that type: a sum, a measure, a format, a
parse, a default, a check. Nothing is worked out where it stands that a type could answer. At review, ask of any
line: could a type answer this? These shapes say none was asked.

| What you see | Its name | The cure |
|---|---|---|
| A bare number or string passed around for a small idea: a width, a price, a range | Primitive Obsession | A value type for the idea, a record (ADR 0040), with what it can work out as its members |
| A method that works on another type's data more than on its own | Feature Envy | Move the working-out to that type. Where its record stays plain data, to a type beside what uses it |
| The same sum, measure, format or check written out in two places | Duplicate Code | One member on the type that owns it, and both places call it |
| One change that needs small edits in many classes | Shotgun Surgery | Move what changes together into one type |
| A number with a meaning, written as a digit | Magic number | A named constant on the type that owns the meaning. A plain 0 or 1, or a loop's step, needs none |

- **A Strategy is no breach.** Its behaviour stands apart from the data on purpose, so it can be swapped.
- **No type for knowledge no code asks for** (ADR 0055).
- **A touched file is always fixed.** Every `.cs` file in a step's commit leaves it with none of these shapes,
  the parts the step didn't change too (*What "fix as you touch" covers*, above). It is never left for later.
- A file no step touches waits, or is fixed in a sweep a plan names. Where a breach can be counted, a rule test
  holds it as a ratchet.

*Decided in:* ADR 0123.

## Names

| Kind | Name | Example |
|---|---|---|
| An action | A verb or verb phrase | `Read`, `Take`, `FindLastWordEnd` |
| An answer to an event | `On` and what happened | `OnPointerCame`, `OnCaptionLeft` |
| Awaited or streamed (`Task`, `ValueTask`, `IAsyncEnumerable`) | Ends in `Async` | `StreamPromptAsync` |
| A stream operator | An extension named for what it gives back, no `Async` | `turn.Paced(clock)` |
| A record from another of our types | `Of` | `ToolsetRow.Of(toolset, context)` |
| From an outside shape (JSON, settings, a file) | `From` | `ReplayStore.From(options)` |
| Chosen for a key | `For` | `RatesMappers.For(format)` |
| A class that holds something | `Create`, `Build` | `ChatPipeline.Build(…)` |
| From text | `Parse`, `TryParse` | `SettingChoice.TryParse` |
| An attempt that may miss | `Try…`, a Boolean, the result in `out` | `TryRead(out var update)` |
| A test's data builder | Named for what it builds | `Text("…")`, `Turn([…])` |

- A property or field is a noun or adjective; a yes or no reads affirmative.
- An extension method only as a stream operator on an interface, or where an instance method would break a
  dependency rule; its class is named for its idea, never `…Extensions`.
- No `Get` on what should be a property, no abbreviation, no `Ex` or `2` suffix.
- A type is a noun for what it is, no prefix, no empty word (`Manager`, `Helper`, `Utils`, `Data`, `Info`, `Service`,
  `Base`); .NET's endings (`…Exception`, `…Attribute`, `…EventArgs`) and ours (`…Holes`, `…Request`, `…Reply`,
  `…Handlers`, `…Options`, `…Tests`); an interface `I…`; an enum singular, plural if `[Flags]`; generics `T…`.
- A touched file leaves with every method and type named this way; a rename goes through Rider, a type with its file.

*Decided in:* ADR 0126.

## Size and shape

- **A file holds at most 200 lines of code**, and a test file 400. Blank and comment lines don't count.
  `FileSizeTests` holds it.
- **A folder with two kinds of thing, or more than six source files, gets subfolders by concern.**
  `FolderSizeTests` holds the count.
- **Split a bigger class by responsibility.** Group its methods by the fields they use and the reason they would
  change. Give each group its own class, named for what it does, as `GitRunner` and `BranchPrinter` are. The
  original keeps the flow. Pure logic gets its own tests. I/O stays at the edge.
- **Nothing that hides the size instead of splitting it**: a `partial` class (other than a code-behind, or one
  `[GeneratedRegex]` requires), a `#region`, or a `Helpers`/`Utils`/`Manager` grab-bag.
- **Namespace = folder path, and dependencies run one way.** `ArchitectureTests` holds it.

*Decided in:* ADR 0010, 0034, 0044.

## Layout

The layout rules are the root `.editorconfig`:

- four spaces, a 120-character line, and one file-scoped namespace line with the usings above it
- each brace on its own line, and no trailing spaces
- an initializer (`new { … }`, `new Foo { … }`) with two or more properties puts each on its own line, one on one

A line long only for a web address, such as a `<seealso href>`, may run past 120. A long `[Description]`, a
message template or a page's words is a raw string (`"""`), never `+` joins: C# keeps LF (`.gitattributes`), so the
model reads one text everywhere. An old `+` the model reads or a golden pins waits for its recordings. Any other
string is built with `$"{…}"`, a `const` too, never `+`.

## How a file is changed

- **Code and comments change only by editing the file.** Never a script that rewrites source files. A pure move
  may copy whole line ranges, proved byte-identical (ADR 0054).
- **Layout changes only through the formatter**: Rider's *Reformat Code*, and then
  `dotnet format louis-agent-solution.sln --include <the commit's .cs files>`, which has the last word, since CI
  checks with it.
- **A `//` or `///` line over 120 is wrapped by hand.** Rider never wraps a comment. Where no Rider runs, every
  long line is wrapped by hand.
- **A rename goes through Rider's rename refactoring**, never search and replace.
- **In Rider, Rider's tools come first** for any job they cover. The order and the tool-to-job table are in the
  [finish-a-step](../skills/finish-a-step/SKILL.md) skill.
- **Test first.** A step that changes behaviour starts with its test, run and seen failing for the expected
  reason, then the code, in one commit with both. Tests run on Linux too
  ([Write and run tests](../../src/docs/guides/write-tests.md)). The how is in `/do-a-step`.

*Decided in:* ADR 0052, 0054, 0014.
