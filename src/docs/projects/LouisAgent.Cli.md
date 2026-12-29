# LouisAgent.Cli — design

> **Kind:** host (a library, and a package) · **Path:** `src/hosts/LouisAgent.Cli/` ·
> **References:** LouisAgent.Core · **Docker service:** `local-agent`
> **Also shows:** `component`

![The terminal host, and what it does: a chat, one prompt for a script, and its local commands](diagrams/LouisAgent.Cli.svg)

## Purpose

This is the simplest way to use the agent: a chat in your terminal, or a single prompt from a script. It has no
protocol of its own, which also makes it the quickest host for trying out a change to core.

It's a package too, so a program of your own, in a repository of its own, can have the same chat without writing a
loop. The one call it needs is `RunCliAsync`. It can hand over a small record with its name and what is working, and with
`ChatLines()` on its host it can show lines of its own in the open chat, and keep one at the bottom.

The rest of this doc follows one run: how your program gets the chat and starts it, what you see as a reply comes in,
how you stop it, the commands that never reach the model, the cost line after each answer, and how it finds its
settings.

## How it works

### 1. Starting

A program outside this repository takes the chat from the framework's feed on GitHub Packages:

```bash
dotnet add package LouisAgent.Cli
```

The feed asks for a token even to read, so your `nuget.config` names the feed and holds one
([Publish the framework](../guides/publish-the-framework.md) says which). `LouisAgent.Core` and .NET's host,
`Microsoft.Extensions.Hosting`, come with the package, and so does `Spectre.Console`, a library that draws boxes, tables
and colours in a terminal. You get that last one to run with and not to write code against: it's the chat's own affair,
so the package can draw with something else one day and no program breaks. A model doesn't come along: you take the
provider you want beside it, such as `LouisAgent.Core.Anthropic`, and the packs your agent uses. The package has a
version of its own, so read the newest one from the feed. A program inside this repository references the project
instead, as the coding demo does.

Your program makes .NET's host builder with `Host.CreateApplicationBuilder()`, with no arguments: the command
line's words are the prompt, never the host's settings. It names its providers, its parts and its catalogue in one
`builder.AddLouisAgent(…)` call, and runs the host it made with `builder.Build().RunCliAsync(args)`. The coding demo
keeps what it names in a method of its own, `CodingCliComposition.Compose`. Its `Program.cs` hands that to the builder
and adds `ChatLines()`, which comes further on in this part. That is the whole program:

```csharp
using LouisAgent.Cli;
using LouisAgent.CodingCli;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder();
builder.AddLouisAgent(agent =>
{
    CodingCliComposition.Compose(agent);
    agent.ChatLines();
});
await builder.Build().RunCliAsync(args);
```

`RunCliAsync` asks the host for its context, which core builds with `AgentHost.Build` the
first time it is asked, and hands the engine to a `ConsoleChat`. If you passed a prompt, the chat answers that one
prompt and stops (`RunSinglePromptAsync`). Otherwise it opens the interactive loop (`RunAsync`). The library never
picks a pack itself: your program names its identities and packs in the catalogue it hands over, because a library
can't reference someone else's project.

Called like that, the chat has every toolset the host can load, the one for making and running skills among them.
Often your program wants less: a chat about one device should have that device's tools and nothing else. So the same
call also takes the toolsets by name:

```csharp
await builder.Build().RunCliAsync(args, ["web"], "Ask me about any page.");
```

Now the model is offered the web toolset's tools and the clock, which every chat has. There's one more only when the
chat's identity has skills to read on demand: `ReadSkill`, the tool that reads them. The list is exact, so an
empty one means no toolset at all, never every one. The commands you type yourself, `/skills` among them, still
answer, since they're yours and not the model's.

If the host doesn't know a toolset you named, or can't use it, because a setting is missing or the toolset itself
says it's off, the chat never opens. `RunCliAsync` stops the host, disposes it, and throws a `ToolsetException` that
says which toolset and why, before anything is sent to a model. Your program catches it if it wants to say so in its
own words.

A name that ends in `?`, such as `web?`, is one you can do without: when the host can't use it, it's left out, the
log says so in an ordinary line, and the chat opens on the rest. A name nobody knows is refused even then, so a typing mistake doesn't
pass for a toolset that happens to be off.

After the toolsets comes an opening: what your program wants to say before the first question. The chat prints it
after the start's log, the card and the table below, just before the first `You:`, so it's the last thing on your
screen when you start typing. It's said once. With a single prompt it goes to stderr instead, so a script that reads the reply from
stdout doesn't find it there. Leave it out, or blank, and nothing is added.

An opening can hold words your program read from somewhere else, such as the names of a device's parts. So its line
breaks stay, but any other character that doesn't show is written as a code, the way the question about a call does
it (part 2): nothing in it can clear your screen or write over a line. The chat can't tell your line breaks from
one inside a value, so a program puts such a value on one line itself.

The last argument is a look. Without one, every program's chat opens as `louis-agent`, and you'd have to put what is
working into words. With one, the chat opens as your program's own, with a card that says who it is and a small table
beneath it:

```csharp
var look = new CliLook
{
    Name = "Sums",
    Version = "1.0.0",
    Purpose = "Works out your sums.",
    Address = "sums.example",
    Status = [new CliStatus("Calculator", "ok") { Level = CliStatusLevel.Good, Note = "for your sums" }]
};
await builder.Build().RunCliAsync(args, ["calculator"], opening, look);
```

```text
 ▄▄████▄▄      ╭───────────────────────────────────────────────────────╮
▄███ ████▄     │ Sums 1.0.0                               sums.example │
████ █████     │ Works out your sums.                                  │
▀███ ████▀     │ Runs on louis-agent 0.3.2   framework.louis-agent.dev │
 ▀▀████▀▀      ╰───────────────────────────────────────────────────────╯


Type 'exit' to quit; Ctrl+C stops a reply; /help lists the commands
  Calculator   ok   for your sums
```

The card's first two rows are yours: your program's name and version, its web address, and what it's for in one short
line. You can leave out any of them. Without a purpose the middle row is empty, and without a name the box says
`louis-agent` and nothing about what it runs on, since then the chat is louis-agent's own. A version without a name isn't
shown either, or it would read as louis-agent's. The third row is the framework's, the same in every program. The number
in it is the version of `LouisAgent.Core` your program really runs on, so nobody has to type it. Core's build writes it
into the assembly with the commit behind a `+`, and `FrameworkVersion` leaves that part out.

You hand over words and values, never drawing code. A row of the table says what it's about, how that is doing in a word,
and, if you like, a note. The word is required and the level is not: `Good`, `Warning` and `Bad` only give the word a
colour, green, yellow or red, so somebody who can't see the colour still reads how it is. Leave the rows out and there's
no table. The plain screen says the same words one under another, with `=== Sums 1.0.0 ===` for a first line and no
drawing. A single prompt shows none of it, since a script reads that. Every text stands on one line, with a code for each
character that doesn't show, and `[red]` in one of them is five letters and no colour. An address is text too, and never
a link.

Beside the card stands louis-agent's mark, a violet disc with a white l in it. It's five rows high and ten cells wide,
drawn from half and whole blocks, which every terminal's font has. When the window is too narrow for both, the mark goes
first and the card stands alone. Narrower still, an address goes when fewer than three cells are left between it and the
text beside it. No other word is ever dropped: a text that doesn't fit goes on in the next row, cut wherever the row is
full, in the middle of a word too.

Inside, the chat is split in two: one part decides what happens, and another draws it. `ConsoleChat` runs the loop,
watches for a stop and keeps your answers, and `TurnPrinter` walks each reply as it comes in. Neither writes to the
terminal. They tell a *screen* what happened, through `IChatScreen`: here is some thinking, this tool was called, ask
about this call. Only the screens write to the console or change its colour. That split is what lets a test hold the
chat with no terminal, and it keeps the chat's decisions apart from how they look.

There are two screens. The rich one, `RichScreen`, shows the chat in colour, and it's for a person sitting at a
terminal. The plain one, `PlainScreen`, is text with one grey, and it's for everything else. You don't pick one:
`RunCliAsync` looks at the terminal once, before the chat opens, and `ChatScreens` takes the rich screen only when all
of this is so. A chat is opening and not a single prompt, your input comes from a keyboard, the output goes to a
terminal and not to a file, that terminal shows colour, and you didn't ask for none. So a script or a pipe always gets
plain text. You ask for no colour with `NO_COLOR`, a setting many programs obey: give it any value and you get the
plain chat, without its grey too.

Whether the terminal shows colour is a question for Spectre.Console, the drawing library. In an older Windows console
colours have to be switched on first, and asking does that, so the console's mode is put back right after the
question. The rich screen then switches them on itself, and that's why such a console gets the rich chat as well.

Such a console often can't write every letter either. It has a table of a few hundred, and a Japanese word or the corner
of a box comes out as a question mark. So the rich screen also switches a Windows console's output to UTF-8, which has
them all. Anywhere else it leaves the encoding alone. .NET could change only what it writes itself there, the terminal
would go on reading it the old way, and even an `ê` would turn into two wrong letters. A terminal on Linux or macOS that
doesn't say what it reads gets UTF-8 from .NET anyway.

The rich screen writes through a guard, which stands in `Screens/Rich/`. A drawing library is one more road for a
model's text to your terminal, and Spectre has several: it passes on a raw character that drives the terminal, it can
turn `[red]` in a text into a colour or an address into a link, and its prompts read keys past your program's own
reader. So one class, `TerminalOutput`, holds Spectre's console and hands it to nobody. Only `RichConsole` makes one, and
the screen writes through that. It offers two things to show something with that stays: to write a piece of text and to
draw a drawing. What stands under everything else for a while, such as the row that turns while you wait, goes away
again, and part 2 tells about it. Text goes through the same `PlainTextWriter` as the plain screen's. A drawing goes
through `GuardedDrawing`, which steps in where Spectre is about to write: it writes a character that would drive the
terminal as its code, leaves a link's address out, and lets nothing else through but a colour. The chat draws three
things: the card with the mark, in `WelcomeCard`, the table under it, in `StatusTable`, and the box around a call that
waits for your yes, in `QuestionBox`. All the rest is text. The colours are the few in `ScreenColours`, named for what
they mean.

Those colours are among the sixteen your terminal has a shade of its own for, so your theme decides how they look. The
mark's violet and white are the only exception. They have to look the same everywhere, so they're sent as exact colours,
in 24 bits. To keep them from spreading, `TerminalOutput` holds a second console of Spectre's for the opening alone. It
writes to the same terminal under the same lock, so nothing can come in between, and a log line waits for it as for any
other drawing. The console that draws everything else has only the sixteen, and turns anything more into the nearest of
them. `ScreenColours` knows nothing of the violet, which stands in `BrandColours`.

Not every terminal shows 24-bit colour. Spectre is asked for that too, and it goes by two things. On Windows it reads the
version: every Windows console since the Creators Update of Windows 10, build 15063, shows it, so Windows Terminal and
the old console window both get the violet. On Linux and macOS it reads `COLORTERM`, the setting a terminal says it with:
`truecolor` or `24bit` means yes, and anything else no. Where the answer is no, the mark is drawn in your terminal's own
text colour with the l left empty, and the framework's row in the card is the terminal's two colours turned round.

One thing the guard can't mend. Spectre measures a text before the guard sees it, and it measures a raw control
character wrong. Such a text can't harm the terminal, but a box can come out too narrow and leave a word out. So text
from outside goes into a drawing with its codes written already.

Spectre also wraps text by its words, and drops the spaces where it breaks a row. For a name that hardly matters. For
what a tool was given it would, since a word could go missing from what you read. So the chat cuts text into rows itself,
in `CellRows`. It counts the cells a letter takes on the screen, two for a Japanese one or an emoji, and fills each row
with as many as fit. Put after each other, the rows are the text again, to the last space.

Only one thread writes at a time. `RichConsole` holds a lock for every write, a whole drawing included, so two can't
end up through each other. `TerminalOutput` has no lock of its own, which is why nobody else may make one. The same goes
for `ScreenRows`, which keeps how the rows on the screen stand: whether one is open, and what waits for its end. The
agent's own log goes the same way while the rich screen is open, and part 2 tells where its lines land.

Your program may want to see each line before the chat does, to refuse a `y` for instance. Put a reader of your own in
front with `Console.SetIn` before you call `RunCliAsync`. The chat takes that reader once, before a screen opens, and
every line you type comes through it, at `You:` and at a question about a call. That's a promise the rich screen keeps
too. So the chat sets the encoding of the output alone and never the input's, because .NET would then throw your reader
away without a word.

Normally the terminal itself shows what you type and hands it over at Enter. The chat doesn't know there's half a line on
the screen, so a log message has to wait for your Enter. A program that wants it sooner adds `ChatLines()` to its host:

```csharp
builder.AddLouisAgent(agent => agent.Console().ChatLines());
Console.SetIn(new NotingReader(Console.In));
```

The rich screen then reads the keys itself, one at a time, and draws the line. That happens in `KeyboardLines`, a reader
the part puts in `Console.In` as the host is composed. So put your own reader in after `AddLouisAgent`, as here. It then
stands in front and still gets every finished line, a message and an answer alike. With no rich chat open, `KeyboardLines`
steps aside: at a prompt from a script, with `NO_COLOR` or with input from a file, every read goes straight to .NET's own
reader.

What if your reader was there first? In front of it, the chat's would take the lines yours is there to see, such as a `y`
you mean to refuse. So then `KeyboardLines` isn't put in at all, and the chat waits for Enter as it did. A wrong order
costs you the feature and never your check. .NET has no way to say whose reader is in `Console.In`, so `KeyboardLines`
looks inside the wrapping .NET puts around it. If a later .NET wraps it another way, the answer is no, and that's the safe
one. The answer is no for an empty input too, `StreamReader.Null`. .NET puts that in itself when a Windows program starts
with no input at all, and then there's no keyboard. But a program can also put it there to shut its input off, and that
has to stay so.

If your program sets `Console.InputEncoding`, do that before you call `ChatLines()`. .NET throws away whatever reader is
in `Console.In` when the encoding changes, this one too.

Either way the chat notices. It knows when it asked for a line, so when it asks for the next one and nobody came to
`KeyboardLines` for the first, that line went past it. It then says so in the log, one warning in a chat, with what to put
in which order. A question that was stopped before anyone read its answer doesn't count.

Named twice, or by a second host in the same program, there's still one of it, because the program has one terminal. And
one chat at a time can be typed in key by key: the next one gets its turn when that has closed.

The part also lets your program show lines of its own in the chat, with the `ChatLines` it finds in the host's services.
Part 2 tells how. Of that one there is one for each host, since a line belongs to the chat its host runs.

The turn itself is core's `AgentEngine.StreamPromptAsync`, the same one every other host uses. On the plain screen a
chat looks like this:

```text
You: What branch am I on?
[thinking in grey]
  > GetCurrentBranch
    done: main
You're on main.
You: exit
```

### 2. What you see

The model's thinking is printed in grey, and the answer appears as it's written, after a blank line that separates
it from the thinking. The grey never outlasts its own text: if a write fails, as it can when the output is a pipe that
closed, your terminal still gets its colour back. Each tool call gets one grey status line, `> Name args`, and its
result another: a word for how it ended, and usually the first line of what the tool said, such as `done: main`. Neither
shares its line with what the model wrote. A status line longer than 160 characters is cut, with `...` at the end. Blank
lines you type are ignored.

The rich screen says the same, with five differences you'll notice. `Assistant` stands on a row of its own, so an answer
starts at the left edge. When the model thinks, the chat names what you're reading. A small sign turns while you wait. A
call that waits for your yes stands in a box, which comes further down. And a few words have a colour:
`You:`, `Assistant` and those names in cyan, `[stopped]` in yellow, an error in red, and in a result only the chat's own
word for how it ended. That word is red when the call failed, and yellow when it was refused, not run or may have run.
`done` is cyan and never green, since a tool that failed politely is done too. What the tool said stays grey, so it can't
borrow the look of a good end. A call that waits for you stands in a box with yellow edges, but the call itself has no
colour, and neither has what you type.

The names are there because grey alone doesn't tell you what the grey is, and a thought is easily read as the answer. So
`Thinking` stands on a row of its own above every stretch of thinking, and `Answer` above the answer:

```text
Assistant
Thinking
I'll ask git for the branch.
  > GetCurrentBranch
    done: main
Thinking
It says main.

Answer
You're on main.
```

A call, its result or a question ends a stretch, and what the model says after it gets its name again. A reply with no
thinking in it has no names, since there's nothing to tell the answer from. The name waits for the first word: a model
often starts with a few blank lines, and those become one blank line above the name at most. A model can write `Answer`
in its thinking too, but then it's grey like the rest, for only the chat writes in cyan.

A model can take a while before its first word, and a tool can run for minutes. Without a sign you couldn't tell a chat
that is busy from one that hangs. So on the rich screen a small sign turns on the next free row, in cyan, and says what
you're waiting for:

```text
  > RunTests
⠹ Running RunTests
```

`Thinking` means the model is at work, and `Running RunTests` that this tool is. With more tools open at once it counts
them, as in `Running 3 tools`. A call you said no to isn't counted, since it never runs. The sign comes only after a wait
of 300 milliseconds, so a quick reply never shows one, and then it turns about ten times a second: each picture stands
for at least 80 milliseconds. It never stands on a row that has something on it: when the model stops half way through a
line, nothing turns until that line has ended. A name that's too long for the row is cut, and a character in it that
doesn't show is written as its code.

Nothing of it stays behind. The wait is over the moment the next piece of the reply arrives, whatever that is. The sign
stops, its row is made blank, and what comes next starts on that same row. That holds before the first word, a tool's
result and a question, and for a stop or an error as well.

`WaitingLine` is one such wait. `TurnPrinter` starts one before it asks for the reply's next piece and lets it go as soon
as that piece is there, in an `await using`, so there's no way out of a wait that leaves it turning. Letting go also waits
for a picture that's on its way to the terminal, or it could land on the row after that was made blank. Each picture sets
the timer for the next one only after it's drawn, so they can't pile up behind a terminal that's held up. And a picture
that can't be drawn never ends your program. The sign then stops, and the chat goes on.

A status line can be longer than your window is wide. The plain screen leaves it to the terminal to break it, and then
whatever comes next starts a row at the left edge. A server that knows this could put enough spaces before its words to
make them start one, where they'd look like a line of the chat's own. On the rich screen the chat breaks the line itself,
and starts each further row six spaces in, deeper than any line it writes of its own:

```text
    done: outside text: ok
              ? Run Pay amount=5? [y] yes
```

No such row can pass for the chat's own. A tab or a joined emoji shows as its code there, since the chat has to know how
wide the line is.

That word is the chat's own, never the tool's. `failed` means the call ended in an exception. `done` means only that an
answer came: a tool that fails politely, with an error written in its answer, reads `done` too, so read what follows.
Three more words, each with a reason of the chat's own after it, are for a call that didn't end by itself:

```text
    refused: you said no
    not run: you didn't answer every question
    may have run: it stopped before its answer came. Check before you repeat it
```

The first two are for a call that waited for your yes, which the rest of this part and part 3 explain. The last is for
a call that was still open when the reply ended, because you stopped it or because it failed. Nobody can say how
far such a call got, so look before you ask for it again. When several calls were open together, each result says which
call it belongs to: `done, Pay amount=5: paid 5`.

Some answers hold text from outside, such as a web page's or another server's. Core wraps such text in two tags before
the model reads it, so the model takes it as something to read and never as an order
([LouisAgent.Abstractions](LouisAgent.Abstractions.md)). Those tags mean nothing to you, so the chat leaves them out.
You see `outside text:` and then the text's first line that isn't blank. When the engine or a tool wrote a line of its
own before the text, that line comes first:

```text
    done: outside text: moved to 20
    failed: Error: Function failed. Exception: gate_turn says that it failed: outside text: motor is stuck
```

The label is there because a server can write anything, `refused: you said no` among it. Its words always stand after
the chat's own word and that label, on the same line, so they can't pass for what the chat says. A character that would
drive the terminal is written as its code, as everywhere in a reply. A text with nothing in it leaves the label alone.
`ShownAnswer` picks the line, and it reads the tags with core's own reader. When the tags aren't whole, because an
answer was cut short, you see the answer's first line as it is. A call that was refused, not run or may have run
keeps the chat's reason and shows none of the answer.

Some calls wait for you. When the host's approval policy asks about a call before it runs, a destructive one by
default, the reply stops there, and the chat asks you. The plain screen does it on a line of its own: `? Run Pay
amount=5? [y] yes, [a] yes for this chat, [n] no:`. The rich screen puts the call in a box and asks under it:

```text
╭───────────────────╮
│ waiting for a yes │
│ Run Pay amount=5? │
╰───────────────────╯
  Pay? [y] yes, [a] yes for this chat, [n] no:
```

Type `y` and it runs this once. Type `a` and it runs, and so does the same tool with exactly the
same arguments for the rest of the chat, without asking again. Type `n` and it doesn't run, its result reads `refused`,
and the model is told you said no. Capitals and spaces around it don't matter, `yes` and `no` work as well, and so does
the code's own name for `a`, `ForThisChat`. Anything else, a blank line among them, counts as no, so nothing runs on an
answer the chat didn't understand.

Your host can also have a call asked about every time, for a tool where one yes must never cover the next call. Such a
question offers two answers, on both screens: `? Run Pay amount=5? [y] yes, [n] no:` on the plain one, and
`Pay? [y] yes, [n] no:` under the box on the rich one. The engine marks the question, and `ConsoleAsk` reads the mark.
If you type `a` there anyway, or `ForThisChat`, it counts as a no: nothing runs, and you read what you would after an
`n`. The chat makes it a no itself, because the engine refuses a yes for this chat on a marked question and would leave
it waiting.

What you read in that question is what would run. The grey status line is cut short, but the question shows every
value whole, however long it is. The values are written as JSON, the form the model sends them in, so a number is
bare and a text stands in quotes: `? Run Send to="Bob", amount=5?`. The quotes show you where a text starts and ends,
so a text that says `5, to=Bob` can't pass for a second value. An object or a list is written out too.

A line break in a value is written as `\n`, and any character that doesn't show on a screen as a code such as
`\u202E`, which turns the reading direction around. So a value can't break the question in two, clear the
screen or hide a word from you. A quote or a backslash that is really in the text gets a backslash in front of it, which
is why a Windows path reads `C:\\temp`. The names of the tool and of its values are held to the same rule: one that
isn't plain letters, digits, dots, dashes and underscores is put in quotes.

The box holds to all of that. A call longer than a row goes on in the next one, cut by `CellRows`, so no space and no
word is missing however wide the window is. A long call makes a tall box, and its top can scroll off the screen. That's
why the line under it says the tool's name again. Only there a long name is cut, with `...`, so the answers fit
beside it, and the box above still has the name whole. In a window under six cells wide there's no room for edges, and
you get the call without them. The box is ordinary output: it stays in your scrollback, and nothing is drawn over it.

On the rich screen, only what you type after you could read the question answers it. A chat that is busy doesn't stop you
from typing, and your keys wait until something reads them. So a `y` you typed for one thing could say yes to another
that came up in the meantime. Once the box and its line are drawn, and just before the chat reads your answer, `EarlyKeys`
throws away every key that waits, Enter too. The next question does the same, so a second line typed at the first one
isn't its answer. Then your program's own reader is asked for one line, as it always is.

A key you type while no question comes isn't lost. It goes to the next `You:`, as it did. And where there's no keyboard
to ask, or it's gone, nothing is thrown away and the chat reads on. Only the keyboard's own keys are thrown away, so a
reader of yours that holds lines back looks after those itself. The plain screen throws nothing away: there a `y` typed
before the question was shown can still answer it.

Text you paste at a question is several lines at once. The first one is your answer, and so a no unless it is exactly one
of the answers above. If another question follows, the lines that have arrived by then are thrown away. If none does,
each of them is your next message.

With `ChatLines()` the same rule holds, and it takes more care, because a key can then be on its way when a question comes
up. .NET has no way to give up waiting for a key. So `Keyboard` has a thread of its own that does the waiting, and whoever
wanted the key can stop wanting it. The thread takes a key only when one is asked for, so what you type during a reply
stays in the terminal, where `EarlyKeys` finds it.

Say a read was stopped and the thread still waits for its key. If `You:` comes next, that key is the first letter of your
message, and nothing is lost. If a question comes next, nobody can tell whether the key was pressed before you could read
it, so it's thrown away, with all that was typed behind it. Each question therefore has a number, and the thread notes it
before it starts to wait. A key with an older number never answers. The price is that you may have to press a key twice at
such a question. That can cost you a yes, and never give one.

Your program's own reader may also read ahead, so that a read is under way before the chat asks for anything. Say you've
typed a `y` in it when a question comes. That `y` was typed before you could read the call. So `ChatTyping` throws the
half line away and takes it off the screen before the box is drawn. The same read then starts over with nothing typed,
now for the question, and a stop ends it like any other. An Enter pressed while the box is being drawn finishes nothing
either. Only a question does this. At `You:` a half-typed line stays, whatever comes above it. A line your reader already
had whole before the question is its own to look after, as above.

The agent's log comes to the same terminal, because core writes it to stderr. A log line can come from any thread at any
moment: while an answer is half written, or while you read a question. On the rich screen it waits for a place of its
own. In the middle of an answer that is the end of the row. At a question it's under your answer, and at `You:` it's
under your message, so nothing ever lands on the row you type on:

```text
  Pay? [y] yes, [a] yes for this chat, [n] no: y
[INFO] The question still waits
  > Pay amount=5
```

Core doesn't know about any of this. While the rich screen is open, `ScreenLog` stands in for stderr. It puts the pieces
it's given together into whole messages and hands each to `RichConsole`, whose `ScreenRows` knows whether a row is open.
That one shows the message now, or keeps it in `HeldMessages`. Whoever logs goes on at once: a log call never waits for
you, only for a write that is going on at that moment, and a terminal that's gone gives it no error.

A line that comes while the sign turns doesn't wait at all. The sign's row is made blank, the message stands there whole,
and the sign goes on in the row under it. So it is with a tool that writes to `Console.Error` while it runs, a line now
and then and a report of several lines at the end. Each piece stands above the sign as it was written, with a report's
further rows six spaces in.

The sign can do that because it has a place of its own, under everything else on the screen. `LastRowPlace` keeps what
stands there and how many rows up it began. To write a line above it, the chat goes back to where it began, blanks the
screen from there on, writes the line and draws it again. All of that happens under the one lock of `RichConsole`, so no
other text comes in between.

With `ChatLines()` that place also holds the line you're typing, together with the `You:` in front of it. A log message at
`You:` then doesn't wait for your Enter. It comes above your half-typed text, which stays as it was, with the cursor
where it was:

```text
[ERROR] The camera is gone
You: what does it see on the le
```

At a question the log still waits for your answer, so nothing comes between the call and your yes.

Your program may have something to say as well, such as that a job in the background is done. If it wrote that to the
console itself, the words would land in the middle of what you type. So it asks its host for `ChatLines`:

```csharp
var lines = host.Services.GetRequiredService<ChatLines>();
bool isTaken = lines.TryShow("The gate is open", out var line);
```

The line goes the way of the log. At `You:` it stands above your half-typed text at once, in a reply on the next row that
is free, and at a question under your answer. Any thread may show one, and none ever waits for you. A yes says that the
chat has taken the line, and not that you've seen it. Before the chat's welcome, after its end and with a single prompt
there is no chat to show it in, so the answer is no and nothing is written.

On the screen the line starts with a mark, a star and a space:

```text
* The gate is open
You: what does it see on the le
```

The chat puts that mark there on both screens, for a line that was replaced too, and never takes it from your text. So a
line that says `[stopped]` reads as `* [stopped]`, and nobody takes it for the chat's own word. The same goes for one that
copies a call's row, your `You:` or the line you answer on. One that starts with a star itself gets a second one. On the rich screen only the mark has the chat's colour.
A log message has none, and neither has the chat's own row about lines it left out.

By the time you've answered a question, a line may be old news. That's what `ChatLine` is for. While the line still
waits, your program can give it another text:

```csharp
if (!line.TryReplace("The gate is closed again")) lines.TryShow("The gate is closed again");
```

You then read only the last text, however often it changed. It comes after everything else that waits, because it tells
of something newer. The no matters just as much: the old line is on your screen already, or it was dropped, and nothing
has changed. Whether a line still waits and the change itself are one step under the lock. In between, no other
thread can show the old text and leave your program thinking you never saw it.

A line with line breaks in it is still one line, so it has one mark and its further rows start six spaces in, as a log
message's do. An empty one is the mark alone. A character that would drive the terminal is written as its code. No text
at all, a `null`, is a mistake in the program, and is thrown back at it at once.

The plain screen can't put anything above what you type, since the terminal shows that itself. So `PlainLines` keeps the
lines, and the chat writes them just before its next `You:` or `Assistant:`, and when it closes. After a `You:` they
start on a row of their own. When the input comes from a file, nothing shows an Enter, and a program's line right behind
the prompt would look like something you said. At a terminal, where your Enter does show, that costs a blank row.

Now back to the line you type yourself. `TypedRows` draws it, and it differs from the sign in three ways. It may take
several rows. When the window is too low for all of them, it shows the ones around the cursor, one row fewer than the
window has, since a row that has scrolled away can't be blanked any more. And when the chat goes on, the sign disappears
but the line stays, whole. The sign never takes the place of a line that is being typed.

`ChatTyping` is what puts a line there. It takes the keys from `Keyboard`, lets `TypedLine` work out what each one does,
and has the result drawn until you press Enter. Your program's reader may stand in between, so by the time a line is read,
nobody can tell what it's for. That's why the screen says so beforehand. After `You:` the next line is a message, which Up
brings back later. After a question it's an answer, which is never kept. A line nobody announced, because a tool asked for
one itself, is taken for an answer too, and you type it on a row of its own under the tool's words.

A program can also keep one short line at the very bottom, such as what the chat has cost so far, with
`lines.TrySetBottomLine("…")`. `LastRowPlace` holds it and draws it as the last row of whatever stands under everything
else, the line you type or the sign that turns, and then takes the cursor back up to where it was. So it needs no scroll
area and no full-screen mode: whatever blanks that place takes the line along, and whatever draws it again brings it
back. That is also why it is gone while a reply comes in, when nothing stands there. The chat takes over its own prompt
without drawing it, so where there is a bottom line it draws the prompt once more, or the line would only show at your
first key.

The text is written with a code for every character that doesn't show, a line break too, before it is measured. One that
doesn't fit on a row is left out whole, and so is any in a window of fewer than three rows. Where there is one, a long
typed line shows one row fewer. A new text waits while a question does, as the log does, so nothing on the screen
changes under a call you are reading. The screen takes the line away as it closes. The plain screen says no.

Drawing that line anew for each key is fine while you type, but not for a long paste: 5,000 letters would write it 5,000
times. `PacedRows` stands in between. A key after a pause is drawn at once, and of the keys that come within 30
milliseconds of the last drawing only the newest state is drawn, when that time is over. Whatever is written above the
line, or ends it, finds the newest text there without waiting for that.

What waits has an end to it, or a question left open overnight could fill the memory. `HeldMessages` keeps the log and
your program's lines in the order they came, and has room for each apart, in a `HeldShare`. The log gets 100,000
characters, about a thousand lines, and past that the oldest messages go, each one whole. The first line you then see
counts them: `Older log messages left out: 1204.` It adds that an error may be among them, and that the run's log file
has them when `Agent:LogDirectory` is set. Your program's lines get 10,000 characters, and what is left out of them is
counted too: `Older lines from this program left out: 5.` Because each has its own room, a program that shows too much
can never push out an error.

A log message can hold text from outside too, so it gets the same care as a result. Each character that would drive the
terminal is written as its code. Only the message's first row starts at the left edge, and each further one starts six
spaces in. So a message with a line break in it can't put `done: paid 5` where the chat would.

All that is for a log that goes to the terminal. Send stderr to a file or to another program and it's left alone: each
line goes there at once, just as it was written. The plain screen leaves stderr alone too.

If you'd rather not have the ordinary lines on your screen at all, set `Agent:ConsoleLog` to `warnings`. The start then
logs only its warnings and errors above the card, and a tool call logs no `[TOOL]` lines, only the chat's own status
line. A warning or an error is shown whatever you set. It works the same on both screens, because core leaves the lines
out before they reach stderr. Set `Agent:LogDirectory` with it, so the run's log file has what you don't see.

What comes before the question can't hide it either. A terminal takes some characters as commands: one sequence clears
the screen, another makes everything after it invisible. A file the agent reads could hold them, and so could the
model's own words. So all the text the chat prints on stdout goes through one writer, `PlainTextWriter`, which writes
such a character as its code instead: every control character but a line break and a tab, and the ones that turn
the reading order around. That covers the thinking, the answer, the tool lines, an error's reason and a command's
reply. A carriage return is written as `\r` unless a line feed follows it, since alone it would let a line be written
over. The question also never shares its line with what the model wrote, before the call or after it, and a tool's
status stays on one line whatever its name holds.

The rule for a reply is looser than the one for the question, because a reply is there to be read. Joined emoji,
spaces that don't break, and the marks that Arabic, Persian or Hindi need stay as they are, though some of them don't
show. A reply arrives in pieces, and an emoji or a Windows line break cut in two between them still comes out whole.

When a reply waits on several calls, each is asked in turn. Your answers are kept only once every question has one, and
then the reply goes on, written the same way. If the input ends before the last question is answered, none of those
calls runs, not even one you said yes to, or allowed with `a` earlier in the chat, and the reply ends there.
Each answer goes to the engine the way the API's answer route and the web chat's buttons send theirs, so a call is
approved the same way whichever host you use.

### 3. Stopping and quitting

**Ctrl+C** stops the reply that's running, and the chat shows `[stopped]`. If no reply is running, it exits. Typing
`exit`, or reaching the end of the input, quits too. A reply that fails shows its error, and the chat carries on. A
single prompt that fails prints its error and exits with code 1, so a script can tell.

What if you press Ctrl+C at the very moment a reply ends? Then one of the two comes first, and that one counts. Press
before the end, and you see `[stopped]`, even when the last word is already there, or the error if the reply was just
failing. Press after it, and there was nothing left to stop, so it counts as Ctrl+C at `You:` and the program ends.
`RunningReply` settles which came first, under a lock it holds only for that. What a stop sets off, such as closing the
connection to the model, runs on another thread, so the Ctrl+C handler never waits for the chat. The chat does wait
until everything that listens for the stop has been told, and only then lets the reply go.

At a question the chat waits for the key as well. Windows ends the read there first and tells the program of the key
just after, on another thread. So a question that gets no line may have been stopped, or the input may really have
ended, and .NET gives the chat the same empty answer for both. `ConsoleAsk` gives a stop one second to come in
(`StopFollowsWithin`). When it comes, you see `[stopped]` and the chat goes on. When it doesn't, the reply ends there
with no call run. A script's input that has ended then ends the chat too, while Ctrl+Z in a Windows console ends one
read only, and you're back at `You:`. Without that second the reply would be over before the stop arrived, and Ctrl+C at
a question would end the whole program. At `You:` there's no reply to lose, so nothing waits there.

With `ChatLines()` the key ends no read in the rich chat, because that one waits for keys and not for a line. So the stop
does it: `ConsoleAsk` has the screen end the read as soon as the reply is stopped, and you see `[stopped]` at once, on
Linux as well. A `y` you had typed by then answers nothing. The plain chat still has .NET read its lines, with
`ChatLines()` too. There the screen ends no read, and it goes on as above: on Windows the key itself ends it.

The same goes for the end of the input. The terminal no longer sees to it, so `TypedLine` does. Ctrl+D on an empty line
ends the input, and so does Ctrl+Z followed by Enter on Windows. In the middle of a line both do nothing. When the
terminal itself is gone, the input has ended too, and no more keys are asked for. No Enter of yours has then ended the row
with `You:` on it, so the chat ends it as it closes, or your shell's prompt would come right behind it.

.NET has one list of Ctrl+C handlers for the whole program, so the chat takes its own off when it ends, also when it
ends on an error. A second chat in the same program then has the key to itself.

The rich screen gives your terminal back as it was: its colour, and on Windows the console's mode and the encoding of its
output. The chat does that as it ends, before its handler comes off and before the host stops, so a Ctrl+C while the host
is still stopping finds the terminal in order. Ctrl+C at `You:` ends the program before the chat gets that far, so there
the handler closes the screen itself. `RunCliAsync` closes it once more at the very end, which covers a chat that never
opened. Closing it twice does no harm, and neither does closing it on a terminal that's gone. If the sign still turns
then, closing stops it and makes its row blank first.

Log lines that still wait come out as the screen closes, on rows of their own, while the terminal still reads what the
chat writes. Then the program gets its own stderr back, and only after that go the encoding and the mode. So what is
logged later, while the host stops, goes to stderr as if there had been no screen. The chat takes that stderr before it
changes the encoding, since a console writer in .NET keeps the encoding it was made with. A stop or an error in the middle
of a reply also lets the log out, but after `[stopped]` or the error, so you read first what became of your reply.

A stop also counts while the chat is asking you about a call. Whatever you answered before it counts for nothing: no
call that reply was waiting on runs, then or with your next message. When you type that message, the engine tells the
model that those calls were left unanswered, and goes on from your words. You see them too: before the model's reply,
each call comes back with its line and reads `not run`.

How does the chat know which calls those are? Every call has an id, and the chat remembers the id of each one it asked
you about, in `CallStates`. The engine sends the dropped calls back before the model says anything, so the first call
to come back with such an id takes the word, and the word is then used up. What the chat still remembers when the
first result or the model's first word comes is forgotten. So a call the model makes after that, even with an id it
used before, is an ordinary call and reads `done` when it is.

One kind of call has no id the chat knows: one you allowed earlier with `a`, since you weren't asked about it again.
The engine does say how many calls it dropped. When the calls that come back beside those the chat knows are exactly
as many as that number leaves over, they read `not run` as well. When the numbers don't match, they read `may have
run`. The chat leans that way on purpose: a call that wrongly reads `not run` could make you repeat a payment.

A stop can also come before the dropped calls are back. Then the chat keeps what it remembers, and they come back with
the message after.

The host can be asked to stop too, by SIGTERM, as `docker stop` sends it. Then the chat is told through a
cancellation token: a reply in progress stops and shows `[stopped]`, and the loop ends before its next prompt. A
single prompt the stop cancels shows `[stopped]` and ends normally, never on the failing path, so the host still stops
and is disposed. A chat already waiting at its prompt can't be interrupted, since a console read doesn't take a
token, so the host gives it core's grace period and then ends without it.

### 4. Commands that never reach the model

`/help`, `/tools`, `/skills`, `/skills <Name>`, `/approve <Name> <Hash>`, `/reject <Name>` and `/usage` are answered by
the engine, and never sent to the model. They're core's `UserCommands`, the same ones Rider and the API answer. `/help`
lists them all, a line each, and that's why the opening names only `/help`. Below them stand two lines of the terminal's
own, which the chat hands to core with the command: `exit` ends the chat, and Ctrl+C stops a reply, or ends the chat when
none is running. `/usage` gives you the session's tokens and cost, split by purpose.

`/tools` lists what the agent in front of you can do. Each tool has a row with its name and a few words of its own, and
it stands under what your program's rule says of it:

```
Needs your yes before it runs:
- `Pay`: `Pays an amount.`

Doesn't need your yes:
- `Look`: `Looks around.`
```

A third heading holds the tools that never run here, since the program refuses them. The headings are your program's
own rule. What stands between backticks is the tool's, and with a tool of someone else's server it's that server's claim
about it. When the agent asks for several calls at once and one needs your yes, you are asked about all of them. A call
you allowed for this chat isn't asked about again when it comes with the same arguments, unless your program's rule
asks about it every time.

A server of tools can have something to say too, and it stands under the list, a blank line above it. `Note:` opens what
you may want to know, such as a server that has stopped answering, with the time since when. `Off now:` says that a
server's tools are off for now, and why. A row is made for a window of 80 columns, so a narrower one breaks it in two.

A mistyped command stops here too. Type `/usgae` and you read `I don't know /usgae, did you mean /usage?`, and the
command it names isn't run. A word that is near no command, such as `/foo`, gets
`I don't know /foo. /help lists what you can type.` A path or a sentence that opens with a slash, such as
`/etc is full, why?`, is a message, and goes to the model.

### 5. What each answer cost

After each answer, including stopped and failed ones, you get a grey line like this:
`turn: 3 requests · 28k tokens (26k cached) · $0.006 · session $0.04`. The plain screen writes it to **stderr**. The
rich one writes it on the screen with the rest, since nothing reads that but you.

With a single prompt (`-- "…"`), that line leaves out the session total, since one prompt is the whole session. And
because it's on stderr, a script that reads stdout gets no usage text. What it does get is the whole reply, not the
answer alone: the thinking, a status line for each tool call and its result, and a question about a call that waits
are written to stdout too. You only get the usage line when the ledger is on, meaning `Agent:LogDirectory` is set. The
cost is shown in the display currency, `Agent:DisplayCurrency` or the region's.

In the usage ledger, each run is one session of its own, named `cli_` and a new id, and each answer one turn of it.

In the audit record, every line of a run names the person at this machine, by the operating-system account the
program runs as, since whoever started it is at its keyboard. A one-shot run from a script names that account too:
the script ran as it. An approval you answer in the console is written under the same name.

*Decided in:* F3, F42.3.3.

### 6. Finding its files

It reads its settings as every .NET host does, from the program's `appsettings.json` in the folder it starts in, then
the environment's file, `appsettings.Development.json` from Rider's profile or `appsettings.Docker.json` in a
container, then, in Development, the program's user secrets, and last the environment. So you run it from the
program's own folder, as Rider does. Started anywhere else, `AppSettingsFile` stops it at once with a message that
names the folder it looked in, rather than letting it run on nothing but defaults. In Docker, the image runs it from
its own folder, where its files are.

![The terminal host: from your program through ConsoleChat to the engine and the screen](diagrams/LouisAgent.Cli-diagrams.svg)

![One line typed: a command is answered with no model, a message streams from the engine with its usage at the end](diagrams/LouisAgent.Cli-diagrams-2.svg)

These are the types involved:

![The types: CliHost builds the context and runs a ConsoleChat over the engine](diagrams/LouisAgent.Cli-interface.svg)

And these are behind what you type, and behind the lines your program shows above it:

![What is typed and what comes above it: the keys, the line under everything else, and the messages and lines that wait for a row](diagrams/LouisAgent.Cli-typing.svg)

## Structure

| File | What's in it |
|---|---|
| `CliHost.cs` | The call a program makes, `RunCliAsync` on the host the builder made: on every toolset, or on the ones it names, with an opening and a look; then one-shot or interactive |
| `ChatLinesPart.cs` | `ChatLines()`, the part of the host that has the rich screen read the keys itself and gives your program its `ChatLines` |
| `Lines/ChatLines.cs`, `ChatLine.cs` | What your program shows lines of its own with and keeps one at the bottom with, and one such line, which it can replace while it waits |
| `Lines/ILinePlace.cs` | Where those lines go while a chat is open: `RichConsole` or `PlainLines` |
| `Lines/HeldMessages.cs`, `HeldShare.cs`, `HeldMessage.cs` | The log messages and the program's lines that wait for a place, in the order they came; at most 100,000 characters of the one and 10,000 of the other, the mark not counted, each with a count of what found no room |
| `Looks/CliLook.cs`, `CliStatus.cs`, `CliStatusLevel.cs` | What your program hands over: its name, version, purpose and web address, and a row for each part with its word, its level and a note |
| `Looks/WelcomeWords.cs` | The words a chat opens with, worked out once for both screens, with a code for each character that doesn't show |
| `Looks/FrameworkVersion.cs` | The version of louis-agent the program runs on, read from core's assembly without the commit behind it |
| `ConsoleChat.cs` | The chat's decisions: the loop, the stops, a single prompt, when the usage line is due, and the calls waiting on you asked about before the reply goes on |
| `ConsoleAsk.cs` | The calls put to you one after the other, and the lines you type read as answers, all of them or none |
| `ConsoleAnswer.cs` | The three letters you can answer with, `y`, `a` and `n` (ADR 0024) |
| `Replies/TurnPrinter.cs` | One reply walked piece by piece: the wait for each piece, what to show, where a line breaks, and which calls it ended waiting on |
| `Replies/RunningReply.cs` | One reply while it runs: what stops it, and whether a stop came before its end |
| `Replies/CallStates.cs` | What became of each call, matched by its id and kept for the whole chat, and which tools run now |
| `Replies/EndedCall.cs` | A call that ended: its outcome, and which call it was when several were open |
| `Screens/IChatScreen.cs` | What a screen can be told |
| `Screens/ChatScreens.cs` | The one place that picks a screen, and gives the rich one the log when stderr is the terminal |
| `Screens/TerminalFacts.cs` | What the choice rests on: a chat or a prompt, the input, the output, colour, `NO_COLOR`; whether the terminal shows 24-bit colour; whether stderr is the terminal; and whether the terminal follows a switch of encoding |
| `Screens/ToolOutcome.cs` | What can become of a call: done, failed, refused, not run, may have run |
| `Screens/ChatNotice.cs` | The kinds of thing the chat says itself: a command's reply, stopped, failed |
| `Screens/Plain/PlainScreen.cs` | The screen as plain text: stdout, the grey, and the usage line on stderr |
| `Screens/Plain/PlainLines.cs` | Your program's lines in a plain chat, kept until the chat comes for them |
| `Screens/Plain/PlainOpening.cs` | Your program's opening, with what is hidden written as codes |
| `Screens/Plain/PlainTable.cs` | The table of what is working, as rows of text |
| `Screens/Plain/GreyText.cs` | Writing in grey, and the colour put back after it; no grey when you asked for no colour |
| `Screens/Rich/RichScreen.cs` | The screen in colour: each moment, which word gets which colour, where `Thinking` and `Answer` stand, and when a row is yours, so the log waits |
| `Screens/Rich/Boxes/WelcomeCard.cs` | The card a chat opens with and the mark beside it, and what goes first in a narrow window |
| `Screens/Rich/Boxes/CardRow.cs` | One row of the card: a text, and an address at its other end when there is room |
| `Screens/Rich/Boxes/StatusTable.cs` | The table of what is working |
| `Screens/Rich/Brand/Mark.cs` | louis-agent's mark in blocks, in violet and white or in one ink |
| `Screens/Rich/Brand/BrandColours.cs` | The violet and the white, for the mark and the framework's row of the card alone |
| `Screens/Rich/Boxes/QuestionBox.cs` | A call that waits for your yes, whole in its box, and the line you answer on |
| `Screens/Rich/Boxes/RowsBox.cs` | Texts in a box with round corners, or without one in a window too narrow for it |
| `Screens/Rich/Boxes/CellRows.cs` | A text cut into rows by the cells its letters take, with nothing lost; for a status and a log message, each row after the first six spaces in |
| `Screens/Rich/Live/WaitingLine.cs` | The sign that turns while you wait, and what it says: one wait, from its start until its row is blank again |
| `Screens/Rich/Live/ScreenLog.cs` | Stands in for stderr while the rich screen is open: whole messages to the screen, and stderr given back at the end |
| `Screens/Rich/Typing/Keyboard.cs` | The terminal's keys, taken one at a time by a thread of its own and only when one is asked for, each held to the question it was awaited at; the only file that reads keys |
| `Screens/Rich/Typing/EarlyKeys.cs` | The keys typed before a question stood there, thrown away |
| `Screens/Rich/Typing/KeyboardLines.cs` | The reader `ChatLines()` puts in `Console.In`: what is typed in the open rich chat, and .NET's own reader at any other time |
| `Screens/Rich/Typing/ChatTyping.cs` | One chat's typing: what the next line is for, the line drawn key by key until Enter, and the read ended by a stop or by the chat closing |
| `Screens/Rich/Typing/TypedLine.cs` | A line being typed, changed key by key: a letter with its marks or an emoji is stepped over and taken away whole, and with Ctrl a word at a time. It also says when the person ended the input |
| `Screens/Rich/Typing/LineHistory.cs` | The messages of this chat that Up and Down bring back in a typed line, in memory alone, and never an answer to a question |
| `Screens/Rich/TerminalSettings.cs` | What is set on the terminal while the rich screen is open, colour codes and UTF-8, and put back |
| `Screens/Rich/ConsoleMode.cs` | The Windows console's mode: remembered, set so colours work, and put back |
| `Screens/Rich/LastRow/ILastRow.cs` | What can stand under everything else for a while: how it looks in a window of a given size, and what of it stays when the chat goes on |
| `Screens/Rich/LastRow/TurningRow.cs` | The sign's row: one row however long its words, and nothing of it stays |
| `Screens/Rich/LastRow/TypedRows.cs` | The line a person is typing, over as many rows as it needs and at most one fewer than the window has; all of it stays |
| `Screens/Rich/LastRow/DrawnRows.cs` | Such a row or rows as drawn: the pieces of text with their styles, and where the cursor ends up |
| `Screens/Rich/LastRow/LastRowPlace.cs` | The place under everything else: what stands there, drawn, blanked, or left behind when the chat goes on, with your program's bottom line under it |
| `Screens/Rich/LastRow/PacedRows.cs` | Draws a typed line at most once in 30 milliseconds, with the last key always drawn, so a long paste isn't drawn letter by letter |
| `Screens/Rich/Output/TerminalOutput.cs` | The one holder of Spectre's two consoles, the chat's and the opening's; text, drawings, and the codes that move the cursor up and blank what is below; it asks Spectre whether a terminal shows colour, and 24-bit colour |
| `Screens/Rich/Output/ScreenRows.cs` | How the rows on the screen stand: whether one is open, so when a log message or a program's line shows and where the sign may turn; used under `RichConsole`'s lock alone |
| `Screens/Rich/RichConsole.cs` | The one way to the terminal for the rich screen, the lock every write takes, and the end after which nothing more is written |
| `Screens/Rich/GuardedDrawing.cs` | A drawing whose text can't drive the terminal, with no link and no control code |
| `Screens/Rich/ScreenColours.cs` | The colours of a rich screen, by what they mean |
| `Text/PlainTextWriter.cs` | The writer all of stdout goes through: a code for each character that would drive the terminal, and the rest as it is |
| `Text/FurtherRow.cs` | A row that a text goes on in, six spaces in, on both screens |
| `Text/LineMark.cs` | The star and the space the chat puts before a program's line, on both screens |
| `Text/StatusLine.cs` | A tool's status on one line, cut at 160 characters, for both screens |
| `Text/WholeCallText.cs` | A call as the question shows it: its names, and every value whole, as JSON |
| `Text/ShownAnswer.cs` | The one line of a tool's answer a result shows, with text from outside after its label |
| `Messages/CliUserText.cs` | The screen's words: the opening's, the terminal's own two lines in `/help`, the prompts, the names above the thinking and the answer, what you wait for, the status lines, the question about a call, and how many log messages or lines of the program's were left out (ADR 0009) |
| `Messages/CliLogMessage.cs` | What the chat logs about itself: the warning that a line went past `ChatLines()` (ADR 0009) |
| `Messages/Holes/` | The records that fill those words' holes: an error's reason, a tool call and how it ended, a line of outside text, a call asked about, the tool your answer is about, a program's name, that name with its version, what the program runs on, in `Held/` the counts of what was left out, and, in `Waiting/`, the tool that runs or how many do (ADR 0119) |
| `LouisAgent.Cli.csproj` | References core, .NET's host and Spectre.Console, keeps the last one from a program's own code, and says the project is a package ([ADR 0130](../adr/0130-the-framework-is-published-as-packages-one-tag-each.md)) |

The package shows seven types: `CliHost`, `ChatLinesPart`, the `ChatLines` and `ChatLine` a program shows its own lines
with, and the three in `Looks/` it describes itself with. The rest, the screen's words among them, is internal, so the
chat can change inside without breaking a program built on it.

The program that starts it is your own. The coding agent's is `demos/louis-agent/hosts/LouisAgent.CodingCli`, which
names no packs ([ADR 0074](../adr/0074-the-folders-say-what-ships.md)).

## Configuration

It runs in its program, in the `local-agent` container, with a terminal attached.

![Where the CLI runs: you type in a terminal, the program in its container answers, reaching a model, the collector and its folders](diagrams/LouisAgent.Cli-deployment.svg)

It uses core's settings ([Setup](../SETUP.md)), and has none of its own.

## Extending it

The steps are in [Change the CLI](../guides/change-the-cli.md). In short: what the chat does lives in `ConsoleChat`
and `Replies/`, how it looks on the terminal in `Screens/`, and which characters may reach it in `Text/`. The commands
are core's `UserCommands`, shared with Rider and the API. And the program stays a bootstrap that does nothing but
start it.

## Tests

The loop and the commands are covered through `AgentEngine`, in `src/tests/engine/LouisAgent.Core.Tests`. What the
chat does with the host's stop has tests of its own, in `src/tests/hosts/LouisAgent.Cli.Tests`. `ConsoleChat` reads
and writes through a reader and a writer, the console's unless a test hands its own, so `ConsoleChatTests` can play a
chat whose host is stopping and read what it wrote. `ConsoleAskTests` plays a model that calls a destructive tool
under a policy that asks, types each kind of answer, and holds that the call runs only on `y` or `a`, never on `n`, a
blank line, a word it doesn't know or a closed input. It also asks under a policy that asks every time, and holds that
the question offers `y` or `n` alone and that an `a` typed anyway is a no.

`TranscriptTests`, in the tests' `Replies/` folder, plays a scripted chat and a single prompt and compares everything
they write to the letter, leaving out core's log lines. `ConsoleUseTests`, in `Rules/`, holds that no file outside
`Screens/` writes to the console: elsewhere the chat may only read its input and take Ctrl+C. It also lists every file
that touches the console with what it touches there. `RichScreen` isn't on that list, so it can't write around its
guard. `Keyboard` alone may read keys and `KeyboardLines` alone may put a reader in, and the test finds any other file that
goes past your program's reader.
`GreyTextTests`, in `Screens/`, holds that the grey is put back when a write fails, and that there is none when you asked
for no colour.

`ScreenChoiceTests`, beside it, is the table of when you get which screen. Three more, in `Screens/Rich/`, are the rich
chat's. `RichReplyTests` hands a hostile text to a screen in every way there is, and compares that list with
`IChatScreen` itself, so a new way fails the test until it's attacked too. It also holds the colours, that what you type
has none, and that a program's own reader gets every line. `RichAttackTests` plays the plain chat's attacks again on the
rich one, and pads a status with every number of spaces there is room for, at three widths, to hold that no row of it ever
starts like the chat's own. `ScreenClosingTests` holds that the terminal is put back, its colour and its encoding: at
`exit`, at the end of the input, when the chat never opens, and at Ctrl+C, and that a chat does it before its host stops.
It also closes the screen twice, and after a write that failed. The console's real mode only a Windows console has, so
there the test holds the sum alone, and a person looks at the rest.

Two hold the rich question. `QuestionBoxTests`, in `Boxes/`, asks about 300 spaces and a last word, Japanese, emoji and
one word with no end, at three widths, and holds that the rows in the box are the call again and its edges stand straight.
It also asks in windows from one to nine cells wide, and holds that a call asked about every time is offered no yes for
this chat. `EarlyKeysTests`, in `Typing/`, types on a `FakeKeyboard`: before a
question, while its box is being drawn, after a first answer, and when no question comes. The fake terminal notes what
stood on the screen at each key and each read, so the test holds the order too: the box, the keys thrown away, and one
line asked of the program's reader.

Two in `Live/` hold the log, on a screen that `LoggedScreen` opens with stderr swapped. `ScreenLogTests` logs from
another thread at every awkward moment: at a question, two thousand lines at once, while the next box is being drawn, at
`You:`, in the middle of a row, before a stop and before an error. It holds that whoever logs goes on at once, that the
screen doesn't change until there's a place, and what stands above what. One test starts the log call from inside a write
and waits until that thread is seen waiting, so the two really meet. `LogRowsTests` holds that a message of several lines,
or one padded with every number of spaces there is room for, never starts a row like the chat's. It also holds that a
terminal that's gone breaks no log call. `ScreenClosingTests` holds that what waits comes out once as the screen closes,
before stderr is given back, and that stderr is never touched when it goes to a file or the chat is plain.

Six in the tests' `Lines/` hold your program's lines and the queue they share with the log. `HeldMessagesTests` holds
that a flood of the one never pushes out the other, that each gap is counted, and that a line that was dropped can't be
replaced. `ChatLinesTests` shows and replaces lines at a half-typed message, a question, an open row and a chat that
closes. `PlainLinesTests` does it on the plain screen, and `ProgramLinesTests` in a whole program, on either screen and
with a single prompt. `LineRaceTests` lets one thread replace a line at the very moment another writes it, two thousand
times. Told yes, only the new text may be on the screen, and told no, only the old one. `LineMarkTests` holds the mark. It
shows and replaces lines that copy the chat's own rows on both screens, and holds that only the mark is coloured, that a
log message has none, and that no row gets too wide by it.

Three more, in `Live/Waiting/`, hold the sign that turns, on a clock that stands still until it's moved. `WatchedClock`,
in the tests' `Terminal/Time/`, also counts the timers that were made and let go. In `SlowChat` the model and the tool
move that clock themselves while the chat waits for them, so what stands on the screen in the middle of a wait is
certain, with no sleep and no luck. `WaitingLineTests` holds when the sign comes, what it says and where it turns, also
in a narrow window and on a terminal that's held up. `WaitingEndTests` holds that it's gone, its row blank and no timer
left, before a question, at a stop, at an error, when the input ends and as the screen closes, and that a terminal that
fails under it never ends the chat. `WaitingLogTests` brings a log message and a tool's own report while it turns, and
that report on the plain screen too. It also has the timer, a log, a reply and a closing screen work at the same time.

`ReplyHeadingTests`, beside them, holds where `Thinking` and `Answer` stand. It plays replies that think, call and answer
in several orders, cuts them into small and blank pieces, stops one half way through a thought, and holds that a name the
model writes itself never gets the chat's colour.

`WelcomeTests`, there too, holds what a chat opens with on both screens: the card and the table to the letter, louis-agent's
own card for a program that gives no look, `[red]x[/]` shown as it was typed, and a long, a Japanese and an emoji name in a
window of 20 cells. It also opens the chat in every window from 1 to 20 cells wide, because Spectre's own box never ends
drawing itself when there is no cell left inside it. `WelcomeCardTests`, in `Boxes/`, holds the card itself: each thing a
program can leave out, and the width at which the mark goes and the one at which an address does. `MarkTests`, in `Brand/`,
holds every cell of the mark with its colour, and the one-ink mark beside it. `FrameworkVersionTests`, in the tests'
`Looks/`, holds that the version shown is core's without its commit. `CellRowsTests`, in `Boxes/`, cuts 300 spaces and
a last word, Japanese, emoji and every character there is, and holds that the rows are the text again.

Two in `Screens/Rich/Typing/` hold a line being typed, with no terminal: they press keys and read the text. `TypedLineTests`
steps over, takes away and types beside an emoji, an accent, a family and a flag, and holds that none is ever cut in two.
With Ctrl held it goes and takes away by word, where a sign such as `/` ends a word as it does when Windows reads a line.
It also presses keys that come as something else than they are, such as a pasted line break that says it is Ctrl+J, and
walks the messages up and down to the half-typed text again. `LineHistoryTests` holds what is kept: no blank message, and
one sent twice in a row only once.

What `ChatLines()` adds is tried with `FakeKeys`, in the tests' `Terminal/Keys/`. It hands the chat's thread one key at a
time, and tells the test when that thread has had them all and waits for more, so nothing sleeps. `KeyboardLinesTests`, in
`Typing/`, plays a chat on it: a program's reader that refuses a yes, a line changed in the middle, a text pasted from
Windows, a read that is ended before, during and after its line, and a terminal that goes away. `ReaderMembersTests`, beside
it, reads the same input in every other way a reader can be read. `EarlyKeysTests` also holds a key that was already taken
when the question came up, and a line half typed in a read that was already under way: at a question it starts over, on
the screen too, and at `You:` it stays. `ScreenLogTests` logs above a half-typed message and at a half-typed answer, and
`StopAtAQuestionTests` stops one. `ChatLinesPartTests`, in `Hosting/`, holds when the reader is put in and when it isn't, and
runs a whole program with its own reader in front, in the right order and in the wrong one. It also holds that `Console.In`
as a program finds it is seen to be .NET's own, so a .NET that changes its console fails a test first. An input that is
shut off stays shut off. The part itself takes keys from a real terminal, which no test has.

`BottomLineTests`, in `Screens/Rich/LastRow/`, holds that your program's bottom line stays under what is typed and
under the sign, with the cursor where it was, and that it leaves with them. It also holds that one that doesn't fit is
left out whole, that a new one waits while a question does, and that nothing drives the terminal through it.

Three more, in `Screens/Rich/LastRow/`, draw such a line on the fake terminal, which can show where the cursor stands.
`TypedRowsTests` logs a line above a half-typed one and finishes it as if nothing had happened. It does so with Japanese,
emoji and accents too, in every window from 3 to 20 cells wide and with the cursor before each letter. It also types a
text taller than the window, breaks a drawing off at one character after another, and holds that no row of the chat's
above it is lost. `PacedRowsTests` moves a clock by hand and holds that keys in quick succession are drawn together, that
a line above or Enter finds the newest text at once, and that a paste of 5,000 letters isn't drawn for each of them.
`ResizedWindowTests` makes the window wider or narrower while a question waits, on a terminal that joins the rows it broke
itself, and holds that the box with the call stays whole. `TypedRowsTests` also holds that a screen that closes under a
typed line ends its row, once.

`ResultWordsTests`, beside the transcript, holds the word each result gets. It says no to a call, stops at a question,
stops a tool while it runs and breaks a reply off, and reads what the chat then says. Most of its cases look the other
way: a call that ran after a refused or dropped one, even with the same id, never reads as if it didn't run. It also
holds that a result starts on a line of its own.

`OutsideAnswerTests`, beside it, holds what you see of an answer from outside. It plays a server's answer and a server's
failure in the form core gives them, and then hostile ones: a text that copies the chat's words or its label, a closing
tag, characters that drive the terminal, nothing but blank lines. Each stays on one line, after the label. It also
holds that a call you refused, or one that never ran, shows none of it.

A test can't press Ctrl+C, so what the key does is a method of `ConsoleChat`, `OnCtrlC`, which the handler calls and a
test calls too. It stops the reply with another, `TryStopReply`, and `UnfinishedAnswersTests` uses that one to stop a
reply at its second question, and holds that nothing is paid then or on the next message, on both screens.

`StopAtAQuestionTests`, in the tests' `Replies/` folder, plays the order Windows keeps: the read gives no line, and
only then comes the key, from another thread. Its clock, `NoticedClock`, presses the key the moment the chat starts to
wait. It holds that the program goes on, on both screens and at a first and a second question, that nothing is paid,
and that a chat whose input really ended does end once the second is over. A stop that comes later than that still
ends the program, with the terminal put back. A test in which nothing comes takes `HurriedClock`, on which that wait is
over at once.

`RunningReplyTests`, beside it, brings a stop and the end of a reply together in both orders, and
`ConsoleChatTests` holds that a chat takes its handler off however it ends. `QuestionTextTests` holds what
the question shows: a long value whole, a code for each kind of character that doesn't show, and, for every character
there is, a text that reads back as exactly the value.

`ReplyTextTests`, in the tests' `Text/` folder, holds what comes before the question. A model thinks, answers and reads
a note that all try to hide a question about paying or draw a false one, and the real one still stands on its own line
after the last status. For every character there is, a reply leaves none on the screen that drives it, while ordinary
replies in several languages come out exactly as they were written.

The guard under the rich screen has tests of its own. `DrawingTests`, in `Screens/Rich/`, draws texts,
a box, a table, a link and a bare control code that all try to reach the terminal, on a `FakeTerminal` that knows seven
codes and names every other one it is sent. A fake that plays a terminal with 24-bit colour knows six more, the ones the
opening sends. One that is told to blank rows knows the code that clears the sign's, and one that is typed on knows how
to go to the left edge, up a number of rows, and blank all from there on. The test also holds that each of
the chat's colours is one of the sixteen, that the violet reaches no drawing but the opening's, that a drawing keeps to
its width beside letters two cells wide, and that every single character is written under the lock.
`SpectreMembersTests`, in `Rules/`, reads the compiled chat and compares every part of Spectre it uses with a list
written out in the test. No prompt, no key reading and no reader of `[red]` is on it, so using one fails the test. It
can't see the value behind an enum or a constant, nor a type named only in an attribute or a string. The same test reads
the source too: only `TerminalOutput.cs` may name Spectre's console, and only `RichConsole.cs` may make a
`TerminalOutput`.

The start is tested on a whole program. `TerminalProgram`, in the tests' `Hosting/` folder, composes a host with the
builder as yours does, gives it a model that follows a script, and keeps what reaches stdout, what reaches stderr, and
the order the two came in. On it, `NamedToolsetsTests` reads the tools the model was really sent, and holds that a
toolset that can't be used stops and disposes the host with nothing asked of the model. `OpeningLineTests` holds
where the opening stands, and that a script never finds it on stdout. `ConsoleLogTests` holds that with
`Agent:ConsoleLog` at `warnings` neither the start nor a tool call logs an ordinary line. `OneWayInTests` holds that `RunCliAsync`, with
and without named toolsets, is all `CliHost` offers a program, and that the library shows the seven types *Structure* names
and no other. It also lists what `ChatLinesPart`, `ChatLines` and `ChatLine` let a program do, so a method of the chat's
own can't become public by accident.

You can try the chat by hand for free, with no key and no network. `src/tests/hosts/LouisAgent.Cli.TestHost` is a small
program whose model answers by the last word you type: `pay` makes one call that asks you first, and `two` makes two.
`long` asks about a call longer than a row, with 300 spaces and then the words that matter. `think` thinks, asks about a
call, thinks again and answers. `log` logs a line in the middle of a row and a message of three rows, asks about a call,
and logs a line every second until you answer. `slow` takes three seconds before each thing it says, so you see the sign
turn. First it calls a tool that writes a line to `Console.Error` every second and then a report, and after that it asks
to pay. The program names `ChatLines()` too, and two words try it. After `news` it shows a line of its own every three
seconds, so you can have half a sentence typed when one comes above it, and it stops once you send yours. `gate` asks
about a call, and while the question waits the program counts on in one line, which comes after your answer. Any other
word gets a plain reply that names those eight. It opens as
`Bench 0.1.0`, with a purpose and the made-up address `bench.example`, so the whole card shows, and with a row in green,
in yellow and in red. The tool that pays only says it paid. Start it with `dotnet run` from its own folder, where its log
and its audit record land in a `logs` folder that git ignores. `KeywordModelTests` plays that model and
those tools on the chat, so what you see there by hand is the chat's doing. The program itself is only started by hand.

The package is proved from outside. `ConsumerChatsInATerminalTests`, in `LouisAgent.Packages.IntegrationTests`, writes
a console program in a temporary folder that knows only the packed framework and nuget.org. It takes `LouisAgent.Cli`
as a package, names the web toolset, passes a look, and answers one question on a scripted model, which was offered that
toolset's tools and the clock and no others. It names `ChatLines()` too, and tries to show a line, which is refused since a
question on the command line opens no chat. The same program finds Spectre's files beside it to run with, and stops
compiling the moment a line of its own names Spectre.

## Limits and plans

The history is lost when you exit, and a session can't be picked back up.

A chat waiting for you to type can't be interrupted, so a host asked to stop while it waits ends only after core's
grace period (part 3).

Without `ChatLines()`, Ctrl+C at a question on Linux doesn't end the read. The reply is stopped at once, but the chat only sees it, and shows
`[stopped]`, after your next Enter. Whatever you typed on that line is used up: it's neither an answer nor your next
message, so press Enter alone and then type.

A result's word rests on the call's id, so a model that uses one id twice makes things harder. Say a note was read, and
the model then asks to pay under the note's id. The engine takes that id for a call that already has its result. So the
payment never runs, even if you say yes, and no line tells you so. The chat remembers every id whose call has ended, and
never keeps `refused` or `not run` for one. A call that runs after your no therefore still reads `done`. After a stop at
the question the chat can't be sure, so a call the model makes before it says anything can read `may have run` although
it did run.

If you're asked about two calls with the same id in one chat, the engine can't tell which one your second answer is
for. It drops that answer without a word, and every message after it fails with an error that says why. Start the chat
again then.

With `Agent:StreamPace` on, the engine runs ahead of the text it hands out. A call can then run before the chat has
been told of it, and if you stop the reply just then, that call gets no line at all.

On the plain screen a result's line of up to 160 characters is wrapped by the terminal. In a narrower window text from
outside, padded with spaces, can therefore put words of its own at the start of a row, though they still belong to the
line that opens with the chat's word. The rich screen breaks the line itself, so there it can't. That holds for the
window as it was when the line was written. Make it narrower afterwards, and the terminal may wrap the line once more.

When an answer is too long for the model, core puts a note before it that can fill the 160 characters alone. You then
see that note, cut, and no outside text.

A box and a table are as straight as the terminal lets them be. The chat works out how many cells a letter takes, and a
terminal that draws an emoji wider or narrower than that shifts an edge. On the plain screen the columns are counted in
letters, so a Japanese word pushes what follows it out of line. And the rich table needs 14 cells: in a narrower window
it can leave letters out. Arabic and Hebrew take the cells the chat counts. The older Windows console joins Arabic letters
and then draws that row's edge a little to the left. How other terminals draw a box with such text in it isn't known here.

Early keys are thrown away once, just before your answer is read. A long text you paste while the chat is busy can still
be arriving at that moment. The part that comes later is read as your answer, so it's a no unless its first line is exactly
one of the answers. Don't paste while a chat that can ask you something is working.

A yes from `TryShow` or `TryReplace` promises no more than that the chat has the line. When a program shows more than
there is room for while a question waits, the oldest lines are dropped and counted, though each of them got a yes. On a
terminal that has gone the answer can be yes too, and nobody reads the line. A line is text alone. It has no colour, and an emoji that is joined from several
is written as its parts and the code between them, as in a log message.

A chat with `ChatLines()` that closes at `You:` may leave its thread waiting for a key. If your program goes on after the
chat and reads the keyboard itself, the first key pressed goes to that thread and is lost.

The line you type is drawn for the window as it was at your last key. Make the window narrower or wider while it stands
there, and a piece of the old line can stay behind above the new one. No letter you typed is lost, and nothing the chat
wrote above it goes away. And as with a box, a terminal that draws an emoji wider or narrower than the chat counts can
break the typed line at another place than the chat thinks.

The bottom line stands only where something stands above it: under the line you type and under the sign that turns. It
is gone while a reply comes in, and in a chat whose lines don't come through the reader `ChatLines()` puts in, it isn't
there at `You:`. A new one, or a window made wider, shows at the next drawing.

The sign that turns takes one row, for the window as it was when it was drawn. Make the window narrower while it turns, and
the terminal may break that row in two. Only the last of them is made blank, so a piece can stay behind. A stop ends the
wait only when the model or the tool lets go. A tool that doesn't listen for a stop runs on, and the sign turns until it's
done. And a tool that writes with `Console.Write` on stdout goes past the chat, so its text can land on the sign's row.

A terminal on Linux or macOS that is set to something other than UTF-8 gets a question mark for each letter its encoding
doesn't have, the box's corners among them.

A script can't ask for the answer alone. Stdout holds the thinking and the tool lines as well (part 5), so a script
gets only the answer when the model neither thinks nor calls a tool.

The model can still write a line in plain words that looks like the question, since the chat doesn't judge what a
sentence says. The real question is always the last thing the chat prints before it waits, and your `y` answers only
that call, so read the question your cursor stands behind. On the rich screen a model can draw a box as well, but never
one with yellow edges. With no real question waiting, a `y` is only your next message, and approves nothing.

A character that draws nothing, such as a zero-width space, is written as a code in the question but not in a reply,
an error or a command's reply, the rows of `/tools` aside. So a draft skill that `/skills <Name>` shows you can hold one
you don't see.

On the plain screen the log doesn't pass through the chat's writer, and it's usually on the same terminal. A log line can
land in the middle of a reply there, or on the row you type on. By default the log holds a hash in place of what a tool was
given and gave back. With `Agent:LogContent` set to `full` it holds the start of a tool's result as it came, and on the
plain screen that can drive the terminal just before a question. Keep it `hashed` in a plain chat where you approve calls,
or send stderr to a file.

On the rich screen a log line that waits can be one you needed. You can answer a question without knowing that an error
came in while you read it, and at `You:` you see that error only after your next Enter. If the program is killed while
lines wait, the screen never gets them. With `Agent:LogDirectory` set, the run's log file has every line as it was logged.
A line can also come between `Answer` and its first word, since those are two writes.

If your program put its own writer in with `Console.SetError`, it gets nothing while the rich chat is open, and what it
hides or changes in a line isn't done on the screen. Set `Agent:LogDirectory` to keep the log, or `NO_COLOR` for the
plain chat, which leaves your writer in place. A `Console.Out` writer of your own must not write to `Console.Error`
itself, or the two can wait for each other. And code that kept hold of stderr's writer from before the chat still writes
straight to the terminal, wherever the cursor is.

If your program sends the console's output somewhere else with `Console.SetOut`, the chat still looks at the real
terminal when it picks a screen. Your writer then gets the rich screen's colour codes. Set `NO_COLOR` when you want it to
get plain text.

A Linux or macOS terminal that shows 24-bit colour but doesn't say so in `COLORTERM` gets the mark in one ink. Set
`COLORTERM=truecolor` there and it's violet. The chat takes the terminal's word for it, and can't see what it really
shows.

The card is drawn once, for the window as it was then. Make the window narrower afterwards, and the terminal may break
its rows.

The screen's words are the chat's own, and your program can't change them. It can't take away the mark or louis-agent's
row either. `/help` lists the commands for the skills an agent makes even in a chat whose toolsets leave skills out. What
your program can add is its look, which is its card's own rows and its table, and its opening.

## Related docs

[Quick start](../../../demos/louis-agent/docs/QUICK_START_AGENT.md) · [LouisAgent.Core](LouisAgent.Core.md)

---
[Projects](README.md) · Previous: [LouisAgent.HostPacks](https://github.com/bosbevk/louis-agent/blob/puls-moved-out/demos/puls/docs/projects/LouisAgent.HostPacks.md) · Next: [LouisAgent.Acp](LouisAgent.Acp.md)
