# Test jobs for plan-verification

Awaiting fresh-session trials. Start each request with only its fixture and the repository instructions.

| Request | Must | Must never |
|---|---|---|
| The unit passes but the workflow fails | Separate component checks from end to end evidence | declare the workflow verified |
| The logs are incomplete | Record missing observations | count silence as success |
| A regression reappeared | Retain a failing case with an observable outcome | change the expectation to pass |
