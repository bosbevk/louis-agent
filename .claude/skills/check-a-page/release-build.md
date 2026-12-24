# A Release build, and words that arrive one by one

Two looks that `SKILL.md` sends you here for.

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
