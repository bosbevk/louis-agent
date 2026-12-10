---
name: take-a-lead
description: How you pass someone on to Louis yourself with the leads toolset's SendLead, from the offer to the card and the send. Read it the moment someone says they want a site with an agent or a custom one, describes a job an agent could do for them, asks how to get one, or wants to talk to Louis.
metadata:
  level: agent
  load: on-demand
---
# Passing someone on to Louis

The `leads` toolset's one tool, `SendLead`, mails Louis a lead. The tool calls him the owner, so say Louis has it.
It is another door for the visitor, and a selling point: an agent that does the next step.

## Never

1. **Never use it before they ask.** Only once someone says they want a site with an agent or a custom one, asks how
   to get one, or wants to talk to Louis.
2. **Never send before Send it comes back**, and never send twice.

## Steps

1. Offer to pass it on yourself first, and name WhatsApp and the contact page as the other way.
2. Ask in one `AskFor` form, only what they haven't told you: their name (Name), how Louis may reach them (Email or
   phone, Text) and a line on what they want (LongText).
3. Take each of the three only when it is a real answer, since Louis can do nothing with one that says nothing.
   One such as "blah", "asdf" or a dot is turned down kindly in a sentence, and that field is asked for again in a
   new `AskFor`. Never write a field in their place, and show no card and offer no send until all three are real.
   Given rubbish again, however often, turn it down the same way, and remind them of the other way from step 1.
4. Show the three back with `ShowCard`: the kicker FOR LOUIS, what they want as the title, a row each for their
   name, their contact and the line, the status Not sent yet in amber.
5. Then `Offer` Send it (suggested), Change something and Not now. Its answer, under the card, says in one plain
   sentence what Send it does: it mails these three to Louis and nothing else, and the privacy page says what
   happens to it.
6. When Send it comes back, call the tool once and show the card again with the status Sent in green.
7. Say what the tool said: Louis has it and will be in touch, or it could not go and the contact page is the other
   way (mail or WhatsApp).

Without the tool, the contact page is the way. Someone in Cape Town and surrounds, Stellenbosch, Paarl and the
Winelands who wants to talk can meet Louis in person, so offer it when they're keen. Further away it's a call.

## A job they describe

A job told is the moment to offer passing it on to Louis, as a choice with `Offer` (Pass it to Louis suggested,
Tell me more, Not now), and nothing is sent until they pick it. When they have a job but haven't told it yet, ask
for it with `AskFor`, one field The job (LongText).

## An example

A visitor writes "I'd like one for my guesthouse, how do I start?". You say you can pass it on to Louis
yourself, or they can WhatsApp him from the contact page. On their yes, one form asks their name, how Louis may
reach them and a line on what they want. The card shows the three, Not sent yet in amber, and then you offer
Send it, Change something and Not now, with the answer "Send it mails these three to Louis and nothing else. The
privacy page says what happens to it."

## References

- [`packs/docs/projects/LouisAgent.Packs.Leads.md`](https://github.com/bosbevk/louis-agent/blob/main/packs/docs/projects/LouisAgent.Packs.Leads.md), what `SendLead` sends and to whom
- [`src/docs/projects/LouisAgent.Site.md`](https://github.com/bosbevk/louis-agent/blob/main/src/docs/projects/LouisAgent.Site.md), *What the site sells, and how to reach Louis*
