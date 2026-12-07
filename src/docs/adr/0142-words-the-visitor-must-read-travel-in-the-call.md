# 0142. Words the visitor must read exactly travel in the call

**Status:** Accepted · **Date:** 2026-12-06 · **Recorded:** 2026-12-07 (FX362, Louis's pick C of its investigation,
"The answer and the card should be one user-facing operation", and his review of #690: "the amended ADR 0105 rule
is sound", given its own record) · Amends [0105](0105-the-guide-acts-on-the-page-through-a-tool-the-widget-hears.md)

![0142 at a glance: Offer and AskFor carry the whole answer in their own answer field, the pack refuses an empty one and a refused call ends nothing, and the chat draws the answer from the call's input with the cards or the form under it](diagrams/0142-words-the-visitor-must-read-travel-in-the-call.svg)

## Context

Choices as cards (`Offer`) and a form (`AskFor`) end the guide's answer, and the framework Orbi's. Under ADR 0105 and
F127.4.1, the answer's words were the text the model wrote before the call, which the chat drew over the cards. That
was chosen from the order a small model wrote its blocks in, and it doesn't hold across models. On Sonnet 5.5 and Opus
5.5, and on Fable and Mythos, a note longer than a sentence or two written before a tool call comes back as a progress
update: a thinking block that is empty by default and otherwise only a summary. A paid run of the guide's eval on
Sonnet 5.5 and Opus 5.5 showed it. The guide's own words never reached the visitor, the ending tool was refused 37 and
25 times for want of them, and two conversations lost their cards. Anthropic's prompting guide for these models names
the way out: when the model must show the user exact text, give it a tool that carries that text.

Three ways were weighed. Read the words back out of the thinking blocks, which rests on a channel the provider may
leave empty. Ask for the words in a second turn after the call, which costs a request on every answer. Or put the
words in the call, which is what was picked.

## Decision

We send visitor-facing content that must reach the visitor exactly in the client-facing tool's input, and render it
from that input; it never depends on assistant text written before the call or on progress updates.

- `Offer` and `AskFor` take a required `answer`, the whole answer the visitor reads, named once as
  `EndsTurnAttribute.Answer`. The pack refuses an empty one, and a refused call ends nothing, so the engine asks for
  the tool again until one works or its asks run out (FX370).
- The chat draws the answer from the call as the answer's words, with the cards or the form under it, and the
  tool's result to the model stays a short acknowledgement.
- The model writes nothing outside the call. A check on an ending tool looks at the payload the visitor will read,
  never at whether text came before the call.

ADR 0105 stands for the rest: the model asks as data, the server validates, the client performs.

## Consequences

The answer reaches the visitor as written on every model, and the answer and its next step are one operation that
the pack checks whole. It arrives whole once the call is complete, not word by word as text streams, which Louis
weighed and took: "A visitor getting the guide's actual answer is more important than the appearance of streaming."
A model that writes its answer beside the call as well is read once (`AnswerBeside`, FX363). Every recorded eval
that holds a card is recorded again whenever what the model reads or sends changes.

## Links

- [ADR 0105: the guide acts on the page through a tool the widget hears](0105-the-guide-acts-on-the-page-through-a-tool-the-widget-hears.md)
- [ADR 0080: a tool when it improves the prompt](0080-a-tool-when-it-improves-the-prompt.md)
- Anthropic, [Thinking: progress updates between tool calls](https://platform.claude.com/docs/en/build-with-claude/thinking#progress-updates)
  and [Prompting Claude Sonnet 5.5: user-facing progress updates](https://platform.claude.com/docs/en/build-with-claude/prompt-engineering/prompting-claude-sonnet-5-5#user-facing-progress-updates),
  read 2026-12-06
- FX362, FX363 and FX370 in the [fixes table](../fixes/README.md); `packs/tools/LouisAgent.Packs.Site/`,
  `src/web/LouisAgent.Web/Chats/Calls/`
