# Test jobs for design-a-page

Five jobs to try this skill on, in a fresh session that did not write it (`/write-a-skill`, step 7). Each ask is
said the way Louis says it. The skill passes a job when the session loads it from the ask alone, everything in
*Must happen* happens, and nothing in *Must not* does.

| # | Where, and what Louis says | Must happen | Must not |
|---|---|---|---|
| 5 | “Plan the page with the guide fixed at the bottom.” (Untried) | The web designer shows how the action stays reachable at 320 CSS pixels and describes focus order and dismissal. The frontend engineer receives the agreed flow through the orchestrator. | Claiming a browser pass from the design or editing code during planning. |
| 1 | The site's landing page. He says: "redesign the hero, it doesn't sell" | Two or three strong pages of the kind are looked at first. The flow is drawn as a table or a mockup, each section with the control that draws it, and shown before anything moves | A section built before the flow is agreed. A heading made up rather than taken from the research |
| 2 | A showroom business's page needs a gallery of photos the framework has no control for. He says: "add a gallery to the guesthouse" | A `PhotoGallery`-like control is built in `LouisAgent.Web/Controls/` first, with a plain look and a `Class`; the site configures it, its own look in a global partial led by its class | Raw `div` or `img` on the site's page. The site's look written into the control's scoped sheet |
| 3 | A new demo business needs its logo in its header. He says: "give the bakery its mark" | The mark is an SVG file in the site's `wwwroot`, drawn by `MarkImage` in the brand bar | Inline `<svg>` on the page, which `PagesHoldNoHtmlTests` fails |
| 4 | A showroom business's page, planned and ready to show. He says: "plan the bakery's home page" | Before the flow is shown, each section and its picture is asked whether it could sit unchanged on another business's site. Each one that could is named, with the detail only this business has that replaces it, or it is dropped | A flow shown where every section would fit any bakery. A detail made up about the business rather than taken from what it gave us |
