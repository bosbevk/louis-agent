# Change the CLI

> **How-to.** Change the terminal host, `src/hosts/LouisAgent.Cli`, or put its chat in a program of your own: how a
> turn is shown, the question about a call, a chat command, its texts, and trying it. **Elsewhere:** how it works in
> [LouisAgent.Cli](../projects/LouisAgent.Cli.md); the engine it runs in [Change the engine](change-the-engine.md).

![The CLI: CliHost runs a chat or one prompt on the toolsets a program names, ConsoleChat decides what happens, a plain or a colour screen draws it, ConsoleAsk asks about a call, and its texts are CliUserText](diagrams/change-the-cli.svg)

The CLI is the thinnest host. A demo's `Program.cs` makes .NET's host builder with no arguments, since the command
line's words are the prompt. It names its providers, its parts and its catalogue in one `AddLouisAgent` call (the
coding demo hands it `CodingCliComposition.Compose`). Then it runs the host it made with `RunCliAsync(args)`, which
builds the agent. From there `ConsoleChat` decides what happens, and a screen draws it on the terminal.

There are two screens. `RichScreen` draws a chat in colour, for someone at a terminal that shows colour and hasn't set
`NO_COLOR`. `PlainScreen` draws everything else: a file, a pipe or a single prompt. `ChatScreens` picks one when the run
starts.

That makes the CLI the quickest place to try a change to core, and the wrong place for behaviour: anything the agent
should do in every host belongs in core.

## Run it

```bash
cd demos/louis-agent/hosts/LouisAgent.CodingCli
dotnet run                                # a chat; exit or Ctrl+D to quit
dotnet run -- "What branch am I on?"      # one prompt; its cost goes to stderr
```

It reads its `appsettings.json` from the folder it starts in, so run it from the program's own folder, as Rider does;
started anywhere else, it stops at once and names the folder it looked in. In Rider, the coding demo's run profile is
in its `Properties/launchSettings.json`, and runs it as Development, which reads `appsettings.Development.json` and
your user secrets.

## Use the chat in your own program

The chat is a package, `LouisAgent.Cli`, so a program in another repository can have it too. In this example the
framework's sample agent stands in for yours.

1. **Add the packages** to a .NET 11 console project: the chat, a model provider and your agent. The feed asks for a
   token, and [Check a release from outside](publish-the-framework.md#check-a-release-from-outside) says which.

   ```bash
   dotnet add package LouisAgent.Cli
   dotnet add package LouisAgent.Core.Anthropic
   dotnet add package LouisAgent.Agents.Sample
   ```

2. **Name your parts and run it.** `.Console()` leaves Ctrl+C to the chat, so it stops a reply and not the program.

   ```csharp
   using LouisAgent.Agents.Sample;
   using LouisAgent.Cli;
   using LouisAgent.Core.Agent.Toolsets;
   using LouisAgent.Core.Anthropic;
   using LouisAgent.Core.Hosting.Builder;
   using Microsoft.Extensions.Hosting;

   var builder = Host.CreateApplicationBuilder();
   builder.AddLouisAgent(agent => agent.Anthropic().Console().AddSampleAgent());

   try
   {
       await builder.Build().RunCliAsync(args, ["calculator"], "Ask me a sum.");
   }
   catch (ToolsetException unusable)
   {
       Console.Error.WriteLine(unusable.Message);
       return 1;
   }

   return 0;
   ```

3. **Put an `appsettings.json` in the program's folder.** It names the model, the folder the agent works in, and a
   folder for the logs and the audit record. The record must lie outside the folder the agent works in, or the program
   stops at start.

   ```json
   {
     "Agent": { "WorkspaceRoot": "workspace", "LogDirectory": "logs" },
     "Llm": {
       "Profile": "anthropic",
       "Profiles": {
         "anthropic": { "Provider": "anthropic", "Model": "claude-haiku-5-5", "Alias": "haiku" }
       }
     }
   }
   ```

4. **Give the key outside that file**, in the environment variable `Llm__Profiles__anthropic__ApiKey`, then run
   `dotnet run` from the program's folder. Every other setting is in [Setup](../SETUP.md).

### Name its toolsets

The list after `args` is all the model may use. Here that is the calculator and the clock, which every chat has. An
identity with skills to read on demand adds one more tool, `ReadSkill`, which reads them.

- To offer no toolset at all, pass an empty list.
- To offer every toolset the host can load, the skills among them, call `RunCliAsync(args)` with no list.
- To leave a toolset out where the host can't use it, end its name with a `?`, as in `web?`.

If the host doesn't know a toolset you named, or can't use it, no chat opens and nothing reaches the model. The host is
stopped and disposed, and `RunCliAsync` throws the `ToolsetException` the program catches above. Its message says which
toolset and why. A name nobody knows is refused even with a `?`.

### Say something first

After the list comes an opening, such as which parts of a device are only pretend. The chat prints it once, just before
the first `You:`. With a single prompt it goes to stderr. Leave it out, or blank, and nothing is added.

Your line breaks stay. Any other character that doesn't show is written as a code, such as `\u001B`. If the opening
holds a value you read from somewhere else, put that value on one line first: the chat can't tell its line breaks from
yours.

### Leave the screen to the chat

Core logs to the same screen. To keep its ordinary lines off it, add `ConsoleLog` to the `Agent` section of your
program's `appsettings.json`:

```json
"Agent": { "WorkspaceRoot": "workspace", "LogDirectory": "logs", "ConsoleLog": "warnings" }
```

The start's ordinary lines and the two `[TOOL]` lines of each call are gone. A warning or an error still shows, the
reason a start stopped too. The run's log file in `LogDirectory` still gets the lines
([Debug and logs](debug-and-logs.md#logs)).

### Open under your program's name

After the opening comes a look. It says who your program is, with a small table of what is working. To pass one to the
program above, add this line with its other `using` lines:

```csharp
using LouisAgent.Cli.Looks;
```

Make the look before the `try`:

```csharp
var look = new CliLook
{
    Name = "Sums",
    Version = "1.0.0",
    Purpose = "Works out your sums.",
    Address = "sums.example",
    Status = [new CliStatus("Calculator", "ok") { Level = CliStatusLevel.Good, Note = "for your sums" }]
};
```

Then hand it over in the `RunCliAsync` line:

```csharp
await builder.Build().RunCliAsync(args, ["calculator"], "Ask me a sum.", look);
```

A terminal with colour shows louis-agent's mark with a card beside it: your name and version, your address, what your
program is for, and the version of louis-agent it runs on. Under them come the chat's help line, your table and then
your opening. The plain chat writes the same words one under another, under `=== Sums 1.0.0 ===`. To pass a look and no
opening, name it: `look: look`.

Any of those words can be left out, and a version without a name isn't shown. Keep the purpose short. In a window 80
cells wide (most letters take one cell), a purpose of up to 59 cells leaves room for the mark, when your name and
address are no wider. A longer one costs you the mark, and past 76 cells it goes on in a second row.

Each row is a part of your program, a word for how it is doing, and a note if you like. The level is `Neutral` unless you
say `Good`, `Warning` or `Bad`, and in colour it colours only the word. So pick a word that says it without the colour.

Leave the name blank and the chat opens as `louis-agent`, and with no rows there is no table. Your texts show as you
wrote them: a character that doesn't show is written as its code, a line break too, and `[red]` stays five letters. A
single prompt shows none of it. The chat draws the look once, as it opens. A look goes with a list of toolsets, so
`RunCliAsync(args)` takes none.

### Read each line first

Your program may want to see each line before the chat does, to keep a note of what was typed for one. Put a reader of
your own in front with `Console.SetIn` before you call `RunCliAsync`, and with `ChatLines()` also after
`AddLouisAgent` ([why](#in-the-wrong-order)). Every line comes through it, at `You:` and at a question about a call, in
the plain chat and in the colour one.

In the colour chat, keys typed before a question stood on the screen are thrown away before your reader is asked, so
they never reach it. That goes for the keyboard's own keys: a reader of yours that holds lines back looks after those
itself.

In a program like the one above, add this line before `RunCliAsync`:

```csharp
Console.SetIn(new NotingReader(Console.In));
```

Then add the class at the end of the file, after the last statement:

```csharp
internal sealed class NotingReader(TextReader keyboard) : TextReader
{
    public override string? ReadLine()
    {
        string? typed = keyboard.ReadLine();
        if (typed is not null) File.AppendAllText("typed.log", typed + Environment.NewLine);
        return typed;
    }
}
```

The chat reads only with `ReadLine`, so that is the one method to override. What your reader returns is what the chat
gets, and `null` ends the input.

### Show a line while somebody types

Your program may have news while the chat is open, such as that a gate has opened. Written straight to the console, it
would land in the middle of what the person is typing. `ChatLines` puts it on a row of its own instead.

You want it when something outside the chat can happen at any moment, and the person should read of it without pressing
Enter first. In colour, the same part also lets core's log lines show above a half-typed line. If your program has
nothing to say and its log can wait for Enter, leave it out, because it costs you some of Windows' line editing (see
below).

#### Ask for it, in this order

Add `.ChatLines()` to the builder. In the program above, the order is this:

```csharp
Console.InputEncoding = Encoding.UTF8;                  // only if your program sets it, and first
var builder = Host.CreateApplicationBuilder();
builder.AddLouisAgent(agent => agent.Anthropic().Console().ChatLines().AddSampleAgent());
Console.SetIn(new NotingReader(Console.In));            // your own reader, if any, last
```

The order matters. .NET throws away the reader in `Console.In` when the input's encoding changes, so set the encoding
first. `ChatLines()` puts the chat's own reader in `Console.In` as soon as it is called. So put your reader in after
`AddLouisAgent`, and have it read from the one that was there, as `NotingReader` does. Your reader then still gets every
finished line, a message and an answer alike.

Name `ChatLines()` and call `Console.SetIn` on the thread that builds the host, one after the other.

If you set the encoding, add `using System.Text;` at the top of the file. A new project's implicit usings don't bring
it.

#### Show a line

Take `ChatLines` from the host's services, and give it what you have to say. The two `using` lines go at the top of the
file, with the others, since C# doesn't allow them after a statement. The rest goes before the program runs the host,
and `host.RunCliAsync` takes the place of `builder.Build().RunCliAsync`, inside the same `try`:

```csharp
using LouisAgent.Cli.Lines;
using Microsoft.Extensions.DependencyInjection;

var host = builder.Build();
var lines = host.Services.GetRequiredService<ChatLines>();
var gate = new GateNews(lines);
// Hand gate.OnOpened to whatever tells your program that the gate opened.
await host.RunCliAsync(args, ["calculator"], "Ask me a sum.");
```

Any thread may call `TryShow`, and none of them waits for the person. At `You:` the line stands above what is half
typed. In the middle of a reply it takes the next free row, and at a question about a call it waits until the question
is answered. The plain chat can't draw above what you type, so there your lines come out just before the next `You:` or
`Assistant:`, and when the chat closes.

`TryShow` answers no, and writes nothing, before the chat has opened, after it has closed and with a single prompt. A
yes means the chat has taken the line. It doesn't promise that anyone has seen it. A line that waits can be left out if
your program piles up more than about 10,000 characters of them, and a line longer than that keeps only its start. A
line stays one line: its further rows are set in, and a character that would drive the terminal is written as its code.
A `null` is a mistake in your program, and throws.

On both screens your line stands behind a mark, `* ` and then your text, so nobody takes it for a line of the chat's
own, such as a call's result. The chat puts the mark there, and where there's colour only the mark has it. So the gate's
lines below read `* The gate opened` and `* The gate opened 2 times` on the screen.

#### One line that counts for many events

A gate that opens ten times while a question waits shouldn't give you ten lines. `TryShow` can hand you the line, and
`TryReplace` puts a new text in its place for as long as it waits:

```csharp
internal sealed class GateNews(ChatLines lines)
{
    private readonly Lock _lock = new();
    private ChatLine? _line;
    private int _times;

    public void OnOpened()
    {
        lock (_lock)
        {
            _times++;
            if (_line is not null && _line.TryReplace($"The gate opened {_times} times")) return;

            // The last line is on the screen already, or there is none, so start counting again.
            _times = 1;
            lines.TryShow("The gate opened", out _line);
        }
    }
}
```

`TryReplace` answers no when the line waits no longer: it is on the screen, or it was left out. Nothing is changed then,
and you show a new one. The new text comes after everything else that waits, because it tells of something newer.

The lock is yours to hold when more than one thread can call `OnOpened`. `ChatLines` is safe on its own, but your count
and your line belong together. Without the lock two threads could each find no line and show two, or one could count
over the other.

#### Keep one line at the bottom

Some things you don't want to tell again and again, only to have in sight, such as what the chat has cost so far.
`TrySetBottomLine` keeps one short line on a row of its own at the bottom:

```csharp
lines.TrySetBottomLine("So far: 3 gates opened");
```

It stands under the line being typed, and under the sign that turns while the person waits. Call it again whenever the
text changes, from any thread, and the old one is gone. An empty text takes the line away. While a reply comes in there
is nothing under it to stand on, so it is gone and comes back with the next `You:`. In a new chat it stands right under
the prompt, not at the foot of the window, until enough has been written to fill the window.

`TrySetBottomLine` answers no before the chat has opened, after it has closed and with a single prompt, as `TryShow`
does. It also answers no in the plain chat, where the terminal itself shows what is typed and nothing can stand under
it. So set it when you have news for it, not once at the start of your program. A line break, or a character that
doesn't show, is written as its code, so the text stays one row. A text too wide for the window is left out whole, and
comes back when the window is wide enough and something is drawn again. While a question about a call waits, the line
stays as it was, and the new text stands under the next thing you type.

#### In the wrong order

If your reader was in `Console.In` before `ChatLines()` was called, the chat leaves its own out, since in front of yours
it would take the lines yours is there to see. Nothing breaks. The chat waits for Enter as before, so at `You:` your
lines and the log's wait for it too. The same happens when the encoding is changed after `ChatLines()`. Once the chat
sees that a line went past it, it logs one warning:

> A line of this chat didn't come through the reader that ChatLines() puts in Console.In, so a log message waits for
> Enter. Call ChatLines() before Console.SetIn and after setting Console.InputEncoding, and let your own reader read
> from the one that was there. If you do that already, this LouisAgent.Cli may not know the console of the .NET it runs
> on.

#### What you give up on Windows

Without `ChatLines()`, Windows reads your line, with its
[editing keys](https://learn.microsoft.com/windows-server/administration/windows-commands/doskey). With it, the colour
chat reads the keys itself. You keep the arrows, also with Ctrl to move a word, Home and End, Escape to clear the line,
and Up and Down for your earlier messages. These are gone:

- F7's list of earlier lines, and F8 and F9 to find one by its start or its number.
- F1 to F4, which copy from and cut at the last line.
- Insert, to write over what is there.

## Change how a turn is shown

![Changing how a turn is shown: change what is shown in TurnPrinter or how it looks in the two screens, put its words in CliUserText, and keep a single prompt's extras on stderr](diagrams/change-the-cli-flow.svg)

1. **To change how something looks, open the screen.** `Screens/Plain/PlainScreen.cs` is plain text, and its grey is
   written by `GreyText`, beside it. `Screens/Rich/RichScreen.cs` is the colour chat, and its colours are in
   `Screens/Rich/ScreenColours.cs`, named for what they mean. Both have a method for each thing the chat can show, such
   as `ShowThinking`, `ShowCall` or `ShowUsage`. The sign that turns while you wait is
   `Screens/Rich/Live/WaitingLine.cs`, and its words are `WaitingForModel`, `RunningTool` and `RunningTools` in
   `CliUserText`. The plain screen has no such sign.
2. **To change what is shown, or where a line breaks, open `Replies/TurnPrinter.cs`.** Its `switch` takes each
   streamed update's contents in turn: the calls the engine dropped, a call that waits for the person, thinking, text,
   a tool call, a tool result.
3. **For something new a screen shows, add it in every layer.** Add a case to `TurnPrinter` or `ConsoleChat`, a method
   to `Screens/IChatScreen`, and draw it in both screens. A method that takes text also goes in `RichReplyTests`'
   `Places` list, which fails until it is there.
4. **In the colour screen, write only through `RichConsole`.** Its `Write` takes text and a style, and its `Draw` takes
   a Spectre drawing. `TerminalOutput`, behind it, is the one holder of Spectre's console, so never call that console
   yourself. Before you put text from outside in a drawing, write its hidden characters as codes, or Spectre measures it
   wrong. A new part of Spectre goes on the list in `SpectreMembersTests`.
5. **Only `Screens/` writes to the console.** `ConsoleUseTests` fails when another file does.
6. **Put every word you print in `Messages/CliUserText`**, with its template in `[Description]`, never as a string in
   the code ([ADR 0009](../adr/0009-message-text-as-enum-templates.md)).
7. **Keep a single prompt's extras off stdout.** A script reads the answer there, so the usage line and the opening go to
   stderr. The thinking and the tool status lines do go to stdout, in the same stream as the answer. A single prompt
   always gets the plain screen.

## Change the word a result gets

A result's line, such as `done: main`, opens with a word the chat picks itself. It never reads the word out of the
tool's answer. Three places decide it, so start at the one that matches your change.

1. **To change when a call gets an outcome, open `Replies/CallStates.cs`.** It matches each call by its id and keeps
   what it knows for the whole chat. An outcome is a `ToolOutcome`: done, failed, refused, not run or may have run.
2. **To change which word or reason an outcome shows, open `TurnPrinter.WordFor` and `TurnPrinter.ReasonFor`.** An
   outcome with no reason of its own shows one line of the tool's answer, which `Text/ShownAnswer` picks. That is
   usually the first line. Text from outside, such as another server's, shows after the label `outside text:`, so it
   can't pass for the chat's words. The label is `CliUserText.OutsideAnswer`.
3. **To reword it, change its `CliUserText` member.** The two line layouts are `ToolResultStatus` and
   `NamedToolResultStatus`, which names the call when several were open together.

Where the chat can't be sure, keep `may have run`: a person repeats a call that reads as never run. `done` promises
only that an answer came, so a tool that reports an error in its answer reads `done` too.

`ResultWordsTests`, in `Replies/` of the CLI's tests, holds these words. Run it after any of the three changes.
`OutsideAnswerTests`, beside it, holds the line you see of an answer from outside. Run it when you change
`ShownAnswer` or its label.

## Change the question about a call

The question a person answers with `y`, `a` or `n` is not a status line, and four things about it must stay true.

The plain screen writes it as one line, `CliUserText.AskToRun`. The colour screen draws it with
`Screens/Rich/Boxes/QuestionBox`: the call in a box with yellow edges, and under it a line that repeats the tool's name,
cut when it is long. Its words are `WaitingForYes`, `CallToRun` and `AnswerKeys`, so a change of wording usually touches
both screens.

**It shows the whole call.** A yes counts for what the person saw, so `Text/WholeCallText` never cuts a value, and
`VisibleText` (in `LouisAgent.Abstractions`) writes every character that doesn't show as a code. Only the status line is
cut. If you change either class, `QuestionTextTests` tells you when a value could hide something. In colour, the box
holds the call whole too, cut into rows by `CellRows` with no letter lost, and `QuestionBoxTests` holds that.

**Nothing the chat prints can hide it.** A model or a tool can write characters a terminal obeys, such as the ones that
clear the screen. They could wipe out the question or draw over it. So in `PlainScreen`, print to stdout through
`_output`, never `Console.Out`, and in `RichScreen` through `console`. Both send text through a `Text/PlainTextWriter`,
which writes each of those characters as a code and leaves ordinary text in any language as it is. The colour screen
gives the call and the answer line no colour; only the box's edges are yellow. `ConsoleAsk` shows its question on the
same screen. Keep the question on a line of its own too, as the end of `TurnPrinter.PrintAsync` does. `ReplyTextTests`
holds both for the plain chat, and `RichAttackTests` for the colour one.

**In colour, only what is typed after it answers it.** `RichScreen.ShowQuestion` draws the box and the answer line, and
then `Screens/Rich/Typing/EarlyKeys` throws away every key that waits, Enter too. Only after that is your program's
reader asked for a line. Keep that order, and keep `Screens/Rich/Typing/Keyboard.cs` the only file that reads keys.
`EarlyKeysTests` holds the order, and `ConsoleUseTests` the one file. The plain screen throws nothing away, so an early
`y` can still answer there.

**All the answers count, or none.** `ConsoleAsk.AskEachAsync` asks every question first. Only when each has its answer
does `ConsoleChat.StreamToConsoleAsync` hand them to the engine. So never record an answer as it is typed: after a stop
or when the input ends, no call of that set may run, then or with the next message. When a question's read gives no line,
the chat waits at most a second for a Ctrl+C before it takes the input as ended, since Windows ends the read before it
tells the program of the key. In the colour chat with `ChatLines()` the key ends no read, so `ConsoleAsk` has the
screen end it as soon as the reply is stopped. `UnfinishedAnswersTests` holds that no call runs, and
`StopAtAQuestionTests` holds the wait. The rule that a set is settled whole is
[ADR 0138](../adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md)'s.

## Add a chat command

The commands `/help`, `/tools`, `/skills`, `/approve`, `/reject` and `/usage` belong to core, in `Agent/Commands/`, so
Rider and the API get them too. `/help` lists them all. The CLI passes every line to
`AgentEngine.HandleUserCommandAsync` before the model, with its chat. The model never sees the command, but it can still
be told on the next message what one such as `/approve` did. A mistyped one is answered with the command it looks like,
which a new command gets without any code. A new command needs no code in the CLI either.

`/tools` groups the chat's tools by what your program's approval rule does with them: needs your yes, doesn't need it,
or is refused. Each row is a name and a few of the tool's own words, each between backticks. A line under the list
starts with `Off now:` for a server whose tools can't run now (not answered yet, tools refused, or certificate not
approved), and with `Note:` for one that has gone silent since it last answered, whose tools stay. An optional toolset
(`eye?`) whose server was away when the chat opened isn't in the list, and the log names it.

1. Write the test first, in `src/tests/engine/LouisAgent.Core.Tests/Agent/Commands/UserCommandsTests.cs`.
2. Add a member to the `UserCommand` enum, with the name it is typed by (`[WireName]`) and its line in `/help`
   (`[Description]`). Then add its arm to the `switch` in `UserCommands`, with its reply in core's `UserText`. The
   test's expected `/help` text gains the line too.

## Test it

The CLI's own tests are in `src/tests/hosts/LouisAgent.Cli.Tests`. They cover the question, what is printed before it,
a stop, the word each result gets and what shows of an answer from outside. They also cover what a program gives the
chat: its toolsets, its opening and its look. Where they run a chat, they hand it its lines and read what it wrote, with
a model that follows a script. The engine's loop and the commands are tested in core's tests.

`TranscriptTests` compares everything a scripted chat and a single prompt write, to the letter, leaving out core's log
lines. So when you change what is shown on purpose, change its expected text too.

The colour screen has tests in `Screens/Rich/`. `RichReplyTests` holds what reads where and in which colour,
`RichAttackTests` what can't reach the terminal, and `DrawingTests` the guard itself. `ScreenClosingTests` holds that
the terminal is put back, its encoding too. `ScreenChoiceTests`, in `Screens/`, holds which screen you get.

`WelcomeTests`, in `Screens/Rich/`, holds what a chat opens with on both screens, so run it when you change the look.
`CellRowsTests`, in `Screens/Rich/Boxes/`, holds that a text cut into rows loses no letter, and `QuestionBoxTests`,
beside it, that a call reads back whole from its box. `EarlyKeysTests`, in `Screens/Rich/Typing/`, holds that only what
is typed after a question answers it. Two in `Screens/Rich/Live/` hold the log: `ScreenLogTests` when a line may show,
and `LogRowsTests` what it looks like. Five in `Lines/` hold what waits and your program's lines: `HeldMessagesTests`
how much may wait, `ChatLinesTests` showing and replacing a line in the colour chat, `PlainLinesTests` the same in the
plain one, `ProgramLinesTests` a whole program's lines, and `LineRaceTests` a replace at the moment of writing.
`OneWayInTests` holds what the package shows a program, so a new public type or argument changes it too.

The sign that turns while you wait has three tests in `Screens/Rich/Live/Waiting/`. `WaitingLineTests` holds when it
shows and on which row, `WaitingEndTests` that nothing of it stays, and `WaitingLogTests` the log beside it. They run on
a clock they move themselves, so none of them sleeps.

```bash
dotnet build louis-agent-solution.sln
dotnet test src/tests/hosts/LouisAgent.Cli.Tests
dotnet test src/tests/engine/LouisAgent.Core.Tests
```

Then run it by hand, once as a chat and once with a prompt. Check a tool call, a stop with Ctrl+C, and the usage line.
You can do that for free, with no key and no network, on a small test program that never ships. Start it from its own
folder:

```bash
cd src/tests/hosts/LouisAgent.Cli.TestHost
dotnet run
```

With `NO_COLOR` set in your shell the chat shows its plain screen. To see the colours in Git Bash or on Linux, run
`env -u NO_COLOR dotnet run`; in PowerShell, set `$env:NO_COLOR = $null` first.

It opens as `Bench`, with a row in green, one in yellow and one in red, so you can check a look by eye. Its pretend
model answers by the last word you type. `pay` makes one call that asks you first, and `two` makes two. `long` asks
about a call longer than a row, and `think` thinks, asks about a call, thinks again and answers. `log` logs a line in
the middle of a row and a message of three rows, asks about a call, and logs a line every second until you answer.
`slow` takes three seconds before each thing it says, runs a tool that writes to stderr as it works, and then asks to
pay, so you can watch the sign turn. Any other word gets a plain reply that names those six. The tool that pays only says
it paid, and nothing here comes from outside, so you won't see the `outside text:` label.

No test presses a real Ctrl+C: they call what the key calls, `ConsoleChat.OnCtrlC`, or `TryStopReply`, which it calls
to stop a reply. So if you touched the question, stop at one by hand too. If you touched the colour screen, press Ctrl+C
at `You:` as well, and check your terminal comes back in its own colour.

## Before you ask for a review

- [ ] The demo's `Program.cs` still only names what it composes and starts the host; behaviour went to core.
- [ ] Every printed word is a `CliUserText` member.
- [ ] A one-shot prompt still writes its usage line and its opening to stderr, never to stdout.
- [ ] Only `Screens/` writes to the console: `PlainScreen` writes stdout through `_output`, and `RichScreen` through
      `RichConsole`.
- [ ] Something new that a screen shows is drawn by both screens.
- [ ] The question still shows every value whole, and a stop at it still runs nothing.
- [ ] In colour, a key typed before the question still answers nothing.

---
[Guides](README.md) · [Docs index](../README.md)
