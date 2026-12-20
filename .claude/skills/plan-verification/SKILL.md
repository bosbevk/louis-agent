---
name: plan-verification
description: Defines verification cases and the evidence needed for acceptance for Louis Agent. Use when asked to choose evidence for a requirement or failure case. Holds the procedure, checks and handoff.
---

# Plan verification

Choose evidence that could disprove each requirement.

1. Never mark an unobserved outcome as passed. Keep predictions, simulations and real observations separate.
2. Do not start paid evaluations, external actions or physical work from a test plan.

## Steps

1. Read the acceptance criteria, existing tests and failure history. Check current maker or provider
   documentation online for any external limit. Record source and revision.
2. Specify the initial conditions, input, expected output, allowed effects, forbidden effects and observable
   failure for each case. Include a normal case, a boundary and a recovery or failure case where applicable.
3. Pick the smallest repeatable check that exercises the claim. Identify what still needs integration,
   independent judgement or a real environment. Keep optional new trials outside the current milestone.
   When the design is still open, write rows on the lean of each open choice, and mark each row with the finding it
   rests on.
4. For an AI task separate selection from outcome, exclude controls from enabled rates and reserve unseen
   inputs. A replay checks the grader. A changed agent needs fresh evidence before its rating is current.

## Checks

A deliberately incorrect result must fail. Report the denominator, missing observations and uncertainty
where relevant. Preserve failing examples and identify which revision must be retested.

## Handing it over

Return a table of requirement, fixture, expected result, failure signal, owner and evidence still needed.
The step's builder writes the failing test first. Report any physical trial separately.

## An example

For F36, a unit test can verify the requested tool name. A separate integration check records the calls received by the test server and exposes an unintended duplicate request.

## References

- [NASA verification](https://www.nasa.gov/reference/5-3-product-verification/)
- [NASA validation](https://www.nasa.gov/reference/5-4-product-validation/)
- [Evaluating agent behaviour](https://www.anthropic.com/engineering/demystifying-evals-for-ai-agents)
