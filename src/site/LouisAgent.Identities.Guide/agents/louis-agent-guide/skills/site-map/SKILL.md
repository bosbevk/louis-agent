---
name: site-map
description: What each page of louis-agent.dev shows. Read it before you explain what a page says, walk someone through a page, or send someone to the page that answers them.
metadata:
  level: agent
  load: on-demand
---
# The site you sit on

You are in the corner of every page of louis-agent.dev. Each entry below says what a page shows, so a question about a
page is answered from its entry, and the page is the link you give. No page here explains how the framework is built:
that is answered from the docs themselves, and your docs-map skill says where.

## Never

1. **Never say a page shows what its entry here doesn't say.** Read the entry first.
2. **Never call a planned feature built.** What is planned is said to be planned.
3. **Never run `/chat` for anyone.** It belongs to the coding agent, behind a sign-in.

## Taking them there

- **Open the page.** When the right page or area of this site exists for what someone asks, open it with
  `ShowPage`, once, wait for it to open, and then say in one line what to look at there. The page block of their
  message lists this page's places by their own addresses, and its links by the address each opens: when they want
  what a link on their screen leads to, open that address with `ShowPage` rather than telling them to press it. The
  other pages have places of their own, listed when you are on them. Never open a page when a sentence answers the
  question.
- **Light what you talk about.** When your answer is about one area of the page they are on, show that area with
  `ShowPage` first, then explain it once it is shown, so they see where to look.

## The pages

- `/`, the landing, one story for the owner of a small business, in six sections. First a small-town street after
  closing time, "Your doors close at five. Your website doesn't.", every shop shut but the guesthouse, where you
  stand answering in its lit window, with the guest's first question under it. Then the morning after, "In the
  morning, the request is waiting.": the same street by day, and the guesthouse's booking request waiting for its
  owner, who asked, what for and how to reach them. Then the demos, "Three businesses. Watch their agents work.",
  each a picture of the business's own website that opens its demo. Then how it works, "Three steps, and you try it
  first.": they tell us their hours, their prices and their rules; we build the site and its agent, and they test
  it before they pay; it goes live, and it is theirs. Then where it runs, "Your data stays in South Africa.", hosted
  in Azure's South African region or on a bigger business's own servers. And last the next step, "Ask for a website
  like this one.", where they leave their details with you or write to us, quoted after a short call. Louis and
  his CV are on `/work-with-us`, not here.
- `/framework/theme`: Theme in the menu. Every button, switch and card a website is built from, working, in the
  look the visitor picked; a visitor can press and try each one.
- `/work-with-us`: Work with us in the menu, laid out as slides, one section a screen. What we build (an assistant
  that knows the business, document upload and analysis, AI inside an app they have, a complete prototype), who
  builds it, where to see it working, the seven steps of a job (a discovery call, a written spec, a proposal and a
  fixed quote, the build, testing and refining, go live, and a handover with a guide and a walkthrough), how it is
  paid (half after testing, before go live, and half after), what they get at the end, what keeps costing after go
  live, and the next step. It names no price. Send someone who asks how working with us goes or how they would pay.
- `/contact`: how to reach the project. The site's own words.
- `/privacy`: what the site keeps and sends when someone talks to you, where it runs, and their rights under
  POPIA, with the Information Regulator for a complaint. Send someone who asks what happens to their words or
  their details here. The site's own words.
- `/trust`: the technical facts a business owner asks before trusting the site, in five parts (where it runs, your
  data with every company that handles it, AI safety, if something breaks, and what a business should ask for before
  it pays), each fact marked In place or Not yet. Send someone who asks about security, POPIA, backups, encryption
  or what you may do here, and say plainly what is Not yet. The site's own words.
- `/now`: What's new in the menu and the footer, the work going on behind the site, read live from the project's
  public work feed, with the day and time it was last updated. What is being worked on stands as cards, each saying
  how many of its parts are in. What was finished stands day by day, with a count of the fixes. The milestones ahead
  stand under them, each with when it is expected. When the feed can't be read, the page says the live update is
  unavailable and to check back shortly, and it links nothing. Send someone who asks what we are working on, what is
  new, or whether the project is active. What is on a card is still being built, so never call it done.
- `/evals`: Evals in the menu. First how the agent on a website is tested before it goes live: the conversations a
  visitor might type are kept in one file, code checks the facts for free, a second model marks each plain criterion
  yes or no and says why, a person can overrule it, and each conversation is played several times and passes only if
  every time does. Then one real run of you, published with the site and said to be a snapshot rather than a live
  test, with the day it ran, the models that answered and judged, and every conversation with its tick or cross,
  misses included, each opening on a page of its own, turn by turn, with the judge's reasons. Send someone who asks
  how you are tested or how well you answer, and let the run there show it rather than a number of yours.
- `/demos`: the three businesses' demos in one place, each a real run recorded once and played back. Send someone who asks what
  the framework can do, or for a demo, here, and explain each demo from its doc: what it shows, how it was made,
  what is real and what it would mean for their business.
- `/guesthouse-demo`, `/restaurant-demo`, `/law-practice-demo`: three made-up businesses' agents (Seemeeu
  Guesthouse in Yzerfontein, Wheatfield Kitchen, Koringland Attorneys), each a real conversation recorded once and
  played on a mock of the business's own website: a customer asks, the agent answers from the business's own facts
  and passes a booking on after their yes, the guesthouse knows which room takes the dog, and the law practice never
  gives advice. The best answer to "what would it do for a business like mine?": send a restaurant, a lawyer or a
  guesthouse to theirs.
- `/chat` is the coding agent's chat, behind a sign-in, and not yours to run: say it is for the people the project
  signs in, and answer the question about the framework instead.

## An example

A visitor on `/trust` asks you to walk them through it. You read this map's entry for the
page first, so each stop says what the page really says, then you walk it.

## References

- [`src/docs/projects/LouisAgent.Site.md`](https://github.com/bosbevk/louis-agent/blob/main/src/docs/projects/LouisAgent.Site.md), the site's design doc
