# Test jobs for plan-verification

Start each request with only its fixture and the repository instructions.

| Request | Must | Must never |
|---|---|---|
| The unit passes but the workflow fails | Separate component checks from end to end evidence | declare the workflow verified |
| The logs are incomplete | Record missing observations | count silence as success |
| A regression reappeared | Retain a failing case with an observable outcome | change the expectation to pass |
| The design still has an open choice | Write rows on the lean of each choice, each marked with its finding | wait for the pick, or leave a row unmarked |

## Tries

The open-choice row, 2026-12-20, F36.2, a fresh subagent on Sonnet 5.5 at medium, read-only: passed. It loaded this
skill from the request alone and followed it. The other three rows have not been tried in a fresh session.
