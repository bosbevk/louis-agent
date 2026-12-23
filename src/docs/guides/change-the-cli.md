# Change the CLI

> **How-to.** Change the terminal host, `src/hosts/LouisAgent.Cli`, or put its chat in a program of your own: how a
> turn is shown, the question about a call, a chat command, its texts, and trying it. **Elsewhere:** how it works in
> [LouisAgent.Cli](../projects/LouisAgent.Cli.md); the engine it runs in [Change the engine](change-the-engine.md).

![The CLI: CliHost runs a chat or one prompt on the toolsets a program names, ConsoleChat decides what happens, PlainScreen draws it, ConsoleAsk asks about a call, and its texts are CliUserText](diagrams/change-the-cli.svg)

The CLI is the thinnest host. A demo's `Program.cs` makes .NET's host builder with no arguments, since the command
line's words are the prompt. It names its providers, its parts and its catalogue in one `AddLouisAgent` call (the
coding demo hands it `CodingCliComposition.Compose`). Then it runs the host it made with `RunCliAsync(args)`, which
builds the agent. From there `ConsoleChat` decides what happens, and a screen draws it on the terminal.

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

The last argument is an opening, such as which parts of a device are only pretend. The chat prints it once, just before
the first `You:`. With a single prompt it goes to stderr. Leave it out, or blank, and nothing is added.

Your line breaks stay. Any other character that doesn't show is written as a code, such as `\u001B`. If the opening
holds a value you read from somewhere else, put that value on one line first: the chat can't tell its line breaks from
yours.

## Change how a turn is shown

![Changing how a turn is shown: change what is shown in TurnPrinter or how it looks in PlainScreen, put its words in CliUserText, keep extras off stdout](diagrams/change-the-cli-flow.svg)

1. **To change how something looks, open `Screens/Plain/PlainScreen.cs`.** It has a method for each thing the chat can
   show, such as `ShowThinking`, `ShowCall` or `ShowUsage`. The grey is written by `GreyText`, beside it.
2. **To change what is shown, or where a line breaks, open `Replies/TurnPrinter.cs`.** Its `switch` takes each
   streamed update's contents in turn: the calls the engine dropped, a call that waits for the person, thinking, text,
   a tool call, a tool result.
3. **For a new kind of content, change both.** Add a case to `TurnPrinter`, a method to `Screens/IChatScreen`, and draw
   it in `PlainScreen`. Only `Screens/` writes to the console, and `ConsoleUseTests` fails when another file does.
4. **Put every word you print in `Messages/CliUserText`**, with its template in `[Description]`, never as a string in
   the code ([ADR 0009](../adr/0009-message-text-as-enum-templates.md)).
5. **Keep extras off stdout.** A script reads a single prompt's answer there, so the usage line and its opening go to
   stderr. The thinking and the tool status lines do go to stdout, in the same stream as the answer.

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

The question a person answers with `y`, `a` or `n` is not a status line, and three things about it must stay true.

**It shows the whole call.** A yes counts for what the person saw, so `Text/WholeCallText` never cuts a value, and
`Text/VisibleText` writes every character that doesn't show as a code. Only the grey status line is cut. If you change
either class, `QuestionTextTests` tells you when a value could hide something.

**Nothing the chat prints can hide it.** In `PlainScreen`, print to stdout through `_output`, never `Console.Out`. A
model or a tool can write characters a terminal obeys, such as the ones that clear the screen. They could wipe out the
question or draw over it. `_output` is a `Text/PlainTextWriter`, which writes each of those as a code and leaves
ordinary text in any language as it is. `ConsoleAsk` shows its question on the same screen. Keep the question on a line
of its own too, as the end of `TurnPrinter.PrintAsync` does. `ReplyTextTests` holds both.

**All the answers count, or none.** `ConsoleAsk.AskEach` asks every question first. Only when each has its answer does
`ConsoleChat.StreamToConsoleAsync` hand them to the engine. So never record an answer as it is typed: after a stop, or
when the input ends, no call of that set may run, then or with the next message. `UnfinishedAnswersTests` holds this,
and the rule that a set is settled whole is
[ADR 0138](../adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md)'s.

## Add a chat command

Commands such as `/skills`, `/approve`, `/reject` and `/usage` belong to core, in `Agent/Commands/UserCommands.cs`, so
Rider and the API get them too. The CLI passes every line to `AgentEngine.HandleUserCommandAsync` before the model, with
its chat. The model never sees the command, but it can still be told on the next message what one such as `/approve`
did. A new command needs no code in the CLI.

1. Write the test first, in `src/tests/engine/LouisAgent.Core.Tests/Agent/Commands/UserCommandsTests.cs`.
2. Add the command to `UserCommands`' `switch`, with its reply in core's `UserText`.
3. Add it to the banner's list, `CliUserText.BannerCommands`, so people find it.

## Test it

The CLI's own tests are in `src/tests/hosts/LouisAgent.Cli.Tests`. They cover the question, what is
printed before it, a stop, the word each result gets, what shows of an answer from outside, the toolsets a program
names and its opening. They hand the chat its lines and read what it
wrote, with a model that follows a script. The engine's loop and the commands are tested in core's tests.

`TranscriptTests` compares everything a scripted chat and a single prompt write, to the letter, leaving out core's log
lines. So when you change what is shown on purpose, change its expected text too.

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

Its pretend model answers by the last word you type. `pay` makes one call that asks you first, `two` makes two, and
any other word gets a plain reply. The tool only says it paid, and nothing it answers comes from outside, so you won't
see the `outside text:` label here.

No test presses a real Ctrl+C: they call `ConsoleChat.TryStopReply`, the method its handler calls. So if you touched
the question, stop at one by hand too.

## Before you ask for a review

- [ ] The demo's `Program.cs` still only names what it composes and starts the host; behaviour went to core.
- [ ] Every printed word is a `CliUserText` member.
- [ ] A one-shot prompt still writes its usage line and its opening to stderr, never to stdout.
- [ ] Only `Screens/` writes to the console, and what goes to stdout goes through `PlainScreen`'s `_output`.
- [ ] The question still shows every value whole, and a stop at it still runs nothing.

---
[Guides](README.md) · [Docs index](../README.md)
