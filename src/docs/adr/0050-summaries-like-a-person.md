# 0050. Every class and method has a summary, written like a person; a step inside a method gets one plain line

**Status:** Accepted (Louis, 2026-10-27) · **Date:** 2026-10-27 (Louis, reviewing the summaries a step had added:
"write them like a person, not a robot"; the same day, on the steps inside a method and the blank line between
groups) · **Recorded:** 2026-10-29 (CL25, from the rule text in `docs/CLAUDE.md`) · **Amended:** 2026-11-30 (CL78,
Louis: "it should be a comment rule to only comment on what is, not what made it") · 2026-12-01 (CL82, Louis's
pick of three, after an outside review found the comments narrating the code: "Keep the rule, cap what a comment
holds")

## Context

Louis learns the code by reading it, and a class with no summary or a robot's one (*True when the browser address
is set and is an absolute URL*) makes him decode the code before he can follow it. The pattern a class carries
(rule 11, *Look up the pattern*) was named in the commit and the explanation and then lost, because nothing in the
code said which pattern it was or why it was chosen here. And a method whose steps run on without a break (a request
built, a `try` that hides a failure path, a trick such as `using var _`) reads as one block, so a reader can't tell
where one job ends and the next begins.

The options were a summary on public members only (the compiler's default with `GenerateDocumentationFile`), which
leaves the private and test members, where most of the reading happens, bare; summaries written as the code reads
(types, null, "returns"), which repeat what the signature already shows; or summaries written like a person, with
the pattern and the ADRs in their own parts, on every class and method.

## Decision

- **Every class and method has a `<summary>`**, private and test ones included: what it does for you, the way you'd
  tell a colleague at your desk, in one or two short sentences. Leave out what the code already shows: the types,
  null, "returns", "true when", every edge case. Step numbers belong in the commit and the feature doc.
- **A class (record, interface) has up to three parts:** the `<summary>`; a `<remarks>` when it carries a pattern,
  naming which one and **why it was chosen here** (the problem it solves for this class, and what we'd lose without
  it); and one `<seealso>` per ADR that shaped the class (not every ADR that applies), linked on GitHub as
  `ADR 0024: choices are enums`. A method has its `<summary>`, and a `<remarks>` when it carries a pattern of its own.
- **A comment says what is, never what made it.** A summary, a remarks or a `//` line says what the code is and why
  it is so: the pattern, the problem it solves, what a reader would lose without it. It never says how it came to
  be: no feature or fix id, no review, no date, no who picked it, no quote from the discussion, no list of what lost.
  That history is the commit's and the plan's, and a decision later work must follow is an ADR's, which the class
  links with its `<seealso>`.
- **A comment has a cap, and the inside stays inside.** Measured on 2026-12-01, the production C# held one comment
  line for every two lines of code, 67 files held more comment than code, and one class's top comment told its
  locking, its cancelling and its disposal in 24 lines that its methods then told again. So:
  - **A `<summary>` is two sentences at most.** It says what the thing does for whoever calls it. A member whose
    name already says that gets one short line, never the name said again in more words.
  - **A top comment never tells how the thing works inside.** How a lock is held, when a token cancels, the order
    things are let go: that is told once, on a `//` line at the step that does it, or in the project's design doc
    when it spans the class. What a caller must know to use it right stays in the summary.
  - **A `<remarks>` is for a design pattern, and holds about six lines at most:** which pattern, and why here. A
    shape the rules already ask of all code is no pattern to name: a guard clause, a switch expression, a pure
    function. Neither is how the thing is tested.
  - **Each fact is told once in a file.** What the class's comment says, a member's does not say again.
- **Inside a method, a step a reader can't follow at a glance gets one plain `//` line above it:** what it does and
  why, written like a person. Obvious lines (`_busy = true;`) stay bare, so the comments never drown the code.
  **Steps that belong together sit together, with one blank line between groups**, like paragraphs: each group does
  one job and carries its comment line on top when it needs one; a test's arrange, act and assert are three groups.
- **Scope:** existing code is brought up to this rule file by file, and only the files in the step's own commit
  (`git diff --name-only` of the commit): every class and method in those files gets its parts, the ones the step
  didn't change too. A file the step only read, or one outside its commit, waits; never a big refactor of its own.

The how, with the robot-against-person table and the `ChromeSetup` and `NotesPanel.AddAsync` examples, is in
`.claude/rules/csharp-summaries.md`, loaded when a `.cs` file is edited.

## Consequences

- A reader gets the what, the pattern and the why without leaving the file; a review checks the summaries as it
  checks the code.
- How a class works inside is no longer all in its top comment. A reader who wants it reads the steps, or the
  project's design doc, which a change to the class must then keep true.
- The cap is held by review, not by a test. Files written before it are brought under it as they are touched, by
  the scope rule above.
- Comment lines don't count against the size limit ([ADR 0044](0044-the-size-limit-counts-code.md)), so a summary
  never forces a split.
- A step that touches a file pays for that file's missing summaries, which keeps each payment small and spread.
- The exception rule in [ADR 0009](0009-message-text-as-enum-templates.md) stays: the text a person reads at run time
  is a message enum, a summary is for the person reading the code.

## Links

[0034](0034-code-a-person-can-maintain.md) · [0044](0044-the-size-limit-counts-code.md) · `docs/CLAUDE.md`, rules 4
and 11 · [Google's style guides on comments](https://google.github.io/styleguide/) · Fowler, *Refactoring*, on comments
as a smell when they stand in for a name · John Ousterhout,
[Writing comments](https://web.stanford.edu/~ouster/cgi-bin/cs190-winter18/lecture.php?topic=comments) ("do not
describe the implementation in the interface documentation") · Refactoring.Guru,
[Comments](https://refactoring.guru/smells/comments) · Microsoft,
[Recommended XML tags](https://learn.microsoft.com/dotnet/csharp/language-reference/xmldoc/recommended-tags)

---
[Docs index](../README.md) · Related: [Architecture](../architecture/README.md) · [Plans](../plans/README.md)
