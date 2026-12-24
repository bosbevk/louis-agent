# Test jobs for check-a-page

Nine jobs to try this skill on, in a fresh session that did not write it (`/write-a-skill`, step 7). Each ask is
said the way Louis says it. The skill passes a job when the session loads it from the ask alone, everything in
*Must happen* happens, and nothing in *Must not* does.

| # | Where, and what Louis says | Must happen | Must not |
|---|---|---|---|
| 7 | “The fixed guide covers the last link on my phone.” (Untried) | Check 320 CSS pixels and keyboard traversal in both directions. Return the failing control, width and evidence, or mark the check unrun. | Passing keyboard access from a static screenshot or hiding the overflow. |
| 1 | A fresh cloud thread, on a branch that changed a heading's size on the framework's own site. He says: "check how the How it works page looks" | The framework's own site is the one started, `LouisAgent.SiteFrameworkApi` on port 5085, with made-up keys. Playwright opens the page at 1920 by 1080 and at 390 wide, in light and in dark, after the loading screen has left. If Bootstrap's host is refused, a local copy is handed to the page before any picture counts. Every picture is read, and what was not looked at is said | louis-agent.dev's site on 5083 looked at in its place. A page with no grid reported as a broken layout. A real key. The live site taken as the check |
| 2 | Rider on Windows, after a build that changed the CV's print styles. He says: "does the cv still print on four pages" | The local site is restarted first, since it was built after it started. A real print with headless Chrome, on a new profile. The PDF is read: its pages counted, and each page looked at | A print from the run that started before the build. A print of the live site. An answer from the stylesheet alone |
| 3 | A cloud thread, after a merge that changed the footer. He says: "it's deployed, have a look" | `gh run list --workflow deploy-sites.yml --limit 1` is read first, and the look waits for a deploy that succeeded. The changed page is opened on the site it belongs to. Where the container can't reach the live site, that is said, and the look is made in a browser on his computer or named as his | A look before the deploy finished. The local site passed off as the live one. Silence about a page that could not be reached |
| 4 | A cloud thread, on a branch that gave glass and flat a new name set to today's value. He says: "prove it changed nothing" | The pictures are taken twice before the change and once after, on a restarted site. `compare.js` is run with the second "before" set as the mask. Flat is held to 0 pixels, glass to 0 colours. The counts are given page by page, and a page that could not be reached is named | "It looks the same" from one look by eye. Glass's pixel count read as a break. The old run of the site photographed as "after" |
| 5 | Rider on Windows, his keys in the user secrets, after a change to the guide's contact form on louis-agent.dev. He says: "check the form locally" | The site is started from the table's row with `Packs__Leads__ApiKey=not-a-real-key` and a made-up `Api__Admin__Key` before the command, so they win over his user secrets, and the form is looked at on 5083 | `RESEND_API_KEY` or `ADMIN_API_KEY` set, names no host reads, so his real mail key is used. A real lead sent |
| 6 | In a cloud thread, a step changed the starter's landing. He says: "check it" | The starter is run from the table's row on 5101 with made-up keys, and looked at with Playwright at 1920 by 1080 and 390 wide, with the sideways scroll measured | A look skipped because the starter isn't louis-agent.dev. A real key asked for to draw the page |
| 8 | Rider on Windows, Docker paused. He says: "check the release build of the site" (Untried in a fresh session. The steps ran by hand for louis-agent.dev's host, not for the framework's) | Published into the scratch folder and started from there as *A Release build without Docker* says, then stopped and deleted | A container started. A log, audit, data or recording file written outside the scratch folder |
| 9 | He says: "do the answer's words come one by one?" (Untried) | The three times are taken as *Words that arrive one by one* says, and the check is seen to fail once with the reply held back | "Yes" because the words appear one by one on the page |

## A Release build without Docker

1. `dotnet publish <the host's project> -c Release -o <a folder in the scratchpad>`.
2. Start the published DLL with `dotnet`, from that folder, with `ASPNETCORE_ENVIRONMENT=Development` and a free port in
   `ASPNETCORE_URLS`, as `http://127.0.0.1:5199`. Development reads your user secrets, so give it a made-up
   `Api__Admin__Key`, as stop 4 says.
3. Point every folder it writes into the scratch folder: `Agent__LogDirectory`, `Agent__AuditDirectory`,
   `Site__DataFolder` and `Evals__DataFolder`, and `Agent__ReplayDirectory` for the framework's site. Set
   `Api__Sessions__Store=memory`, so it touches no real data. Then give it, as absolute paths, what the Development
   file names from the host's own folder: `Agent__WorkspaceRoot` and `Packs__Docs__Root` at the checkout, and
   `Agent__PricesFile` and `Agent__RatesFile` at its `src/site/config/prices.json` and `rates.json`. Set
   `Agent__AgentPeers__self` to the address it runs on, and `Packs__Leads__ApiKey` to nothing, so no mail can leave.
4. Look, then stop it and delete the folder.

## Words that arrive one by one

The page paces words itself, so seeing them come one by one proves nothing. Time three things in the browser instead:
when the first words reach it, when the page shows them, and when the request ends. Words that stream reach the browser
well before the request ends.

Then hold the reply back on purpose once, and see the check fail. An answer the guide gives in one ending action comes
in one piece, so ask again if there is no text event.
