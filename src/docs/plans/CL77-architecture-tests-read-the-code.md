# CL77 The architecture tests read the code

![The architecture tests read the code: two readers turn a C# file and a project file into one list of dependencies, and the rules ask that list](diagrams/CL77-architecture-tests-read-the-code-overview.svg)

> **Plan, approved by Louis on 2026-11-30** ("finish unattended and merge without review"). A cleanup of six steps on one branch,
> `refactor/CL77-architecture-tests-read-the-code`, with one pull request to `main`. It changes only core's test
> project and the docs that describe its tests.

## Context

**What Louis asked.** His review of `main` at 36fb4c8, on 2026-11-30, found the architecture tests reading the code
with regular expressions: `^using\s+LouisAgent\.Core\.(\w+)` and its kin. A rule held by a pattern holds only the
shapes the pattern knows. His card pick the same day was "Roslyn and XML parsing", and on the depth of the code
reader he picked "Usings and names", with this refinement: "Parse every C# file with Roslyn syntax trees. Capture
normal, global, alias and static usings. Capture namespace declarations and top-level type declarations. Capture
qualified names beginning with LouisAgent. anywhere in code, including type references without usings. Ignore
string literals and comments. Include MSBuild `<Using Include>` entries. Keep project-file analysis in a separate
XDocument reader. Make the architecture rules consume a common representation, rather than having rules know about
Roslyn or XML." And: "add fixtures for each bypass, particularly aliases, global using, using static, fully
qualified names, and a string literal containing LouisAgent.* that must not trigger a dependency." The limit he
accepted: "The limitation around inferred types through var is acceptable."

**What the tests do today.** `Layout/ArchitectureTests.cs` reads core's files with seven generated regexes: a
file's namespace, its top-level types (a declaration at column 0), the core folder a using reaches, the Prompting
subfolder a using reaches, a using of a pack or an identity, an assignment to `Arguments`, and a csproj's
`<ProjectReference Include="…">`. Three more rules read a project file as plain text: `PointsOutsideTheFramework`
looks for `<ProjectReference` and `/packs/` on one line, `NoTestProject_LeansOnCoresTests` and
`APack_ReferencesTheContracts_NotTheEngine` look for a file name anywhere in the text, a comment included.
`Projects/ChoicesProjectTests.cs` has its own regex for references. `Boundaries/SiteBoundaryTests.cs` and
`Boundaries/PackWebBoundaryTests.cs` already read references with `XDocument`, each with its own copy of the code.

**What slips past them.** Measured on 2026-11-30 against the repo's source: 103 usings are an alias
(`using X = LouisAgent…`) or `using static`, and none of the regexes sees them, since each wants `using` followed
straight by the name. A `global using` is missed the same way, and so is a project's `<Using Include="…" />`,
which the SDK turns into a global using in `obj/`. A type written out in full, `LouisAgent.Packs.Web.Foo x`, needs
no using at all. A reference with single quotes, or with an attribute before `Include`, is missed by the reference
regex, and a reference inside an XML comment is counted by it. The written-out `LouisAgent.Packs…` names in the
source today are all inside string literals, such as the framework's examples page, which a grep would count and a
syntax tree knows are not code.

**What was read.**
- **The using's parts.** Roslyn's `UsingDirectiveSyntax` has a `GlobalKeyword`, a `StaticKeyword`, an `Alias` and
  the name, and Roslyn's own comparer tells the four kinds apart by those tokens
  ([the source](https://source.dot.net/Roslyn.Diagnostics.CSharp.Analyzers/src/Workspaces/SharedUtilitiesAndExtensions/Compiler/CSharp/Utilities/UsingsAndExternAliasesDirectiveComparer.cs.html),
  [the name property](https://learn.microsoft.com/en-us/dotnet/api/microsoft.codeanalysis.csharp.syntax.usingdirectivesyntax.name)).
  The XML docs shipped with version 5.9.0 list only `Name`, so step 2's test, compiled against the package, proves
  the other members are there.
- **Syntax trees.** Microsoft's
  [Get started with syntax analysis](https://learn.microsoft.com/en-us/dotnet/csharp/roslyn-sdk/get-started/syntax-analysis):
  `CSharpSyntaxTree.ParseText` needs no compilation and no references.
- **The `Using` item.** The .NET SDK's
  [project SDK overview](https://learn.microsoft.com/dotnet/core/project-sdk/overview): a `<Using Include>` item
  becomes a global using, generated into `obj/`. JetBrains' post on
  [global usings](https://blog.jetbrains.com/dotnet/2021/11/18/global-usings-in-csharp-10/) shows one placed in
  `Directory.Build.props`, which reaches every project under it. The repo's `Directory.Build.props` and
  `Directory.Build.targets` hold none today. The SDK change that brought aliases and static usings to the item is in
  [Elskom/Sdk PR #251](https://github.com/Elskom/Sdk/pull/251).
- **The repo's own pattern.** `Hosting/Builder/BuilderNamesTests` and `RepeatedNames/Scanning/NameScan` already parse
  source with Roslyn's syntax trees in this test project, so `Microsoft.CodeAnalysis.CSharp` 5.9.0 is referenced
  and no package is added. `RepeatedNames/Scanning/SourceTree` lists the source files with `bin/` and `obj/` left
  out, and the readers use it.

## Design

### Two readers and one record

The rules stop reading text. Each asks a reader for what a file depends on, and both readers answer with the same
record, so a rule knows nothing of Roslyn or XML. That is a Gateway in Fowler's sense: one object that wraps access
to an outside shape and hands back the program's own types
([PoEAA, Gateway](https://martinfowler.com/eaaCatalog/gateway.html)).

`Dependency` is the record: `Target` is the name reached, `Kind` says how, and `Where` is the file and line, for the
failure message. A project reference's target is the referenced project's file name without `.csproj`, which is
its namespace (ADR 0129), so a rule asks a using and a reference the same question. Two members answer what the
rules ask, so no rule works it out where it stands (ADR 0123). `Reaches(prefix)` says whether the target is that
namespace or one under it, on a dot boundary, so `LouisAgent.Packs` reaches `LouisAgent.Packs.Web` and not
`LouisAgent.PacksExtra`. `FolderUnder(root)` gives the first name after the root, `Prompting` for
`LouisAgent.Core.Prompting.Roles` under `LouisAgent.Core`, or none.

`DependencyKind` names the eight ways in: `Using`, `GlobalUsing`, `AliasUsing`, `StaticUsing`, `QualifiedName`,
`ProjectUsing`, `ProjectReference` and `PackageReference`. A failure says which, so a reader sees how the rule
was broken.

`ProjectFile.Parse(xml, where)` reads a project file with `XDocument`: every `ProjectReference` and
`PackageReference` by its `Include`, whatever its quotes or the order of its attributes, and every `Using` item, an
alias or a static one too. An item that only updates (`Update=`) or removes (`Remove=`) is not a dependency, and a
comment is not an element, so it never counts. `ProjectFile.For(csproj)` reads the project and every
`Directory.Build.props` and `Directory.Build.targets` from its folder up to the repo's root, since a `Using` there
reaches the project too.

`CodeFile.Parse(source, where)` reads a C# file with `CSharpSyntaxTree.ParseText`: every using directive by its
kind, the file-scoped or block namespace, the top-level types (a type declared in a namespace or the compilation
unit, never one nested in another), and every qualified name in code whose leftmost part is `LouisAgent`. A
qualified name inside a using directive or the namespace declaration is that directive's, not a second dependency.
String literals, comments and doc comments are not names in the tree it walks, so they never count. It also says
whether the file assigns a property named `Arguments`, the one code shape the rules read besides dependencies.

### Where a name written out in full can mislead

From syntax alone a reader can't tell where a written-out name's namespace ends and its type begins:
`LouisAgent.Core.Prompting.SkillFile` is a type at Prompting's top, and `LouisAgent.Core.Prompting.Roles` is a
folder. So a rule that asks for a folder counts a part only when it is a folder on disk: the layer rule already
ignores a name that is not in its table, and the Prompting rule will ask the disk. A type reached only through
`var`, from a method of another type, has no name in the file. Louis accepted that limit: the project reference
or the using that made the call possible is held elsewhere.

### What the rules become

The rules keep their names, their messages and their ratchets. Each reads the readers instead of a regex:

| Rule | Reads today | Reads after |
|---|---|---|
| Core's namespace is its folder, one type per file | `Namespace()`, `TopLevelType()` | `CodeFile.Namespace`, `CodeFile.TopLevelTypes` |
| Core's layers, one way | `CoreUsing()` | every dependency's `FolderUnder("LouisAgent.Core")`, the project's usings added |
| Inside Prompting, the top uses nothing below | `PromptingUsing()` | `FolderUnder("LouisAgent.Core.Prompting")`, a folder on disk |
| Core names no pack or identity | `OutsideCoreUsing()` and the reference regex | `Reaches("LouisAgent.Packs")` or `Reaches("LouisAgent.Identities")`, code and project |
| No command line built as one string | `ArgumentsString()` | `CodeFile.AssignsArguments` |
| A pack references no pack, identity or evals; the catalogue no evals; the composition no pack | `ProjectReference()` | `ProjectFile` references |
| A framework project references no demo or pack; no test project leans on core's tests; a pack takes the contracts | a line or the whole text, `Contains` | `ProjectFile` references |
| The choices project, the site's and the packs' web boundaries | their own regex or `XDocument` | `ProjectFile` |

The text rules stay as they are: core's source naming no product (`ProductName()`), the product words in what the
model reads (`DescriptionText()`), and the shape checks in `EngineAsksItsTypesTests`, `PagesHoldNoHtmlTests` and
`DiagramsProjectTests`, which look for code shapes and markup, not dependencies.

### The interface design

![CL77 the architecture tests read the code: the interface design](diagrams/CL77-architecture-tests-read-the-code-interface-design.svg)

### The architecture

![CL77 the architecture tests read the code: the architecture](diagrams/CL77-architecture-tests-read-the-code-architecture.svg)

### Communication: a layer is checked

![CL77 the architecture tests read the code: a layer is checked](diagrams/CL77-architecture-tests-read-the-code-communication-a-layer-is-checked.svg)

### Objects in memory: a layer check

![CL77 the architecture tests read the code: a layer check in memory](diagrams/CL77-architecture-tests-read-the-code-objects-a-layer-is-checked.svg)

### Namespace map

Everything is in `src/tests/engine/LouisAgent.Core.Tests/`, so each namespace is `LouisAgent.Core.Tests.` and its
folder.

| Type | Folder | Step |
|---|---|---|
| `Dependency` (record), `DependencyKind` (enum) | `Layout/Reading/` | 1 |
| `ProjectFile` (record) and `ProjectFileTests` | `Layout/Reading/` | 1 |
| `CodeFile` (record), its usings and namespace, and `CodeFileTests` | `Layout/Reading/` | 2 |
| `CodeFile`'s written-out names and `AssignsArguments`, with their tests | `Layout/Reading/` | 3 |
| `ArchitectureTests`: core's layout, layers, Prompting, no pack in core, Arguments | `Layout/` | 4 |
| `ArchitectureTests`' reference rules, `ChoicesProjectTests`, `SiteBoundaryTests`, `PackWebBoundaryTests` | `Layout/`, `Projects/`, `Boundaries/` | 5 |

`Layout/Reading/` holds six files at its fullest, the readers' four and their two test files, within
`FolderSizeTests`' six.

### What is reused

Roslyn's `CSharpSyntaxTree`, from `Microsoft.CodeAnalysis.CSharp` 5.9.0, already referenced by this project.
`System.Xml.Linq`'s `XDocument`, part of .NET. `SourceTree.Files()` and `TestPaths` for where the files are. No
package is added.

## Steps

Each step is one commit, its test written first and seen failing, and a stop for Louis's review after it.

1. **The project reader.** `Dependency`, `DependencyKind` and `ProjectFile`. Its tests come first, each a project
   file as a raw string in the test, never a loose `.csproj` the build would pick up. They cover a reference in
   double quotes and in single quotes, one with an attribute before `Include`, a reference inside an XML comment
   that must not count, an `Update` item that must not count, a `PackageReference`, a `Using` (plain, alias and
   static), and a `Directory.Build.props` above the project whose `Using` reaches it. `Reaches` and `FolderUnder`
   get their own cases, the dot boundary among them.
2. **The code reader: usings and namespace.** `CodeFile.Parse` for the usings, the namespace and the top-level
   types. Its fixtures: a plain using, a `global using`, an alias, a `using static`, a file-scoped and a block
   namespace, two top-level types and a nested one, and a string literal and a comment that each hold
   `using LouisAgent.Packs.Web;` and must not count.
3. **The code reader: names in code.** The qualified names and `AssignsArguments`. Its fixtures: a field of type
   `LouisAgent.Packs.Web.Foo`, a `new` of one, a `typeof`, an attribute, a generic argument, a string literal and a
   doc comment's `cref` that each name `LouisAgent.Packs.Web` and must not count, and an `Arguments =` beside an
   `Arguments ==` that must not count.
4. **Core's rules read the code.** The layout, the layers, Prompting, no pack or identity in core, and the
   `Arguments` rule move onto `CodeFile` and `ProjectFile`, and their regexes go. Each rule gets one planted case,
   a bypass run through the rule itself: a `global using LouisAgent.Core.Hosting;` in a `Config/` file breaks the
   layers, a written-out `LouisAgent.Packs.Web.Foo` in core breaks the pack rule. The whole of `ArchitectureTests`
   passes on the repo as it is. A real violation the deeper read finds is put to Louis as a finding, never added
   to a ratchet list.
5. **The reference rules read the project.** The six rules in `ArchitectureTests` that read a project file,
   `ChoicesProjectTests`, `SiteBoundaryTests` and `PackWebBoundaryTests` move onto `ProjectFile`, and their regexes,
   `Contains` checks and own `XDocument` copies go. A planted case: a pack's reference in single quotes to another
   pack fails the pack rule.
6. **The docs and the close.** The tests' project doc (`src/docs/projects/tests.md`) and the guide's table in
   `src/docs/guides/write-tests.md` say how the architecture tests read the code; the tests' pictures are checked
   against it. The work-log row, the write-up in testing's write-up, and this plan folded and deleted
   (`/finish-a-feature`).

## Verification

**The tests.** Each reader's fixtures, written first. Every rule's planted bypass, which fails on the regex the
step removes and passes on the reader. The whole of `LouisAgent.Core.Tests` after steps 4 and 5, on the repo as it
is. The full suite of unit tests before the pull request, with `main` merged in.

**By hand, free.** Before step 4 is shown, a count of what the new readers find that the regexes missed, by kind,
so the gain is measured, not assumed. No paid run: nothing here calls a model.

**Done when:**
- No test in `LouisAgent.Core.Tests` reads a using, a namespace, a type declaration or a project reference with a
  regular expression or `Contains`.
- Every rule that reads a dependency asks `Dependency`, and none names Roslyn or `XDocument`.
- Each bypass Louis named has its fixture: an alias, a `global using`, a `using static`, a name written out in
  full, a project's `Using` item, and a string literal naming `LouisAgent.*` that does not count.
- The tests' docs say how the rules read the code, and the write-up is in.

## Concepts

The architecture tests are fitness functions: checks that keep a design's shape from drifting as the code grows
(Ford, Parsons and Kua, *Building Evolutionary Architectures*). A fitness function is only as good as what it
sees. A regex sees text, so a rule held by one holds only the spellings it knows. A syntax tree sees what the
compiler sees, so strings and comments fall away and every form of a using is one node. Skill 18, testing and
shipping: a rule test that can't be bypassed by spelling.

## Approved during the build

Nothing yet.

---
[Docs index](../README.md) · Related: [Plans](README.md) · [Tests](../projects/tests.md)
