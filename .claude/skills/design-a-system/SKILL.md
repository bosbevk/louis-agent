---
name: design-a-system
description: Maps requirements to responsibilities and interfaces for Louis Agent. Use when asked to define boundaries, requirements and ownership. Holds the procedure, checks and handoff.
---

# Design a system

Map an agreed goal to the parts responsible for delivering it.

1. Preserve existing decisions and flag conflicts for the orchestrator.
2. Keep proposals separate from verified behaviour. Do not edit code or approve a design here.

## Steps

1. Read the relevant plan, decisions and implementation. Look up current primary documentation for external
   interfaces. Separate explicit requirements from assumptions.
2. Trace the main path and one failure from input to observed result. Name the owner of each state change,
   the consumers, the contract, permitted actions and evidence for each link.
3. Record constraints, competing options and consequences. Identify where two owners can disagree, a
   dependency can fail, or a retry can repeat an effect. Prefer an existing component when it fits.
4. Match each requirement to a verification case and an observable acceptance condition.

## Checks

Every boundary has an owner, a consumer and a failure outcome. Flag unowned requirements, conflicting
writers and unconfirmed versions. Include the cost and delivery impact of proposed work.

## Handing it over

Return the boundary map, file references, unresolved decisions and verification cases to the orchestrator.
Send implementation questions back through the approved plan.

## An example

For F36, distinguish a remote server’s advertised tools from the host’s authority to expose them. Trace the contract to the consumer and identify how the host reports an unavailable server.

## References

- [NASA logical decomposition](https://www.nasa.gov/reference/4-3-logical-decomposition/)
- [NASA design solution definition](https://www.nasa.gov/reference/4-4-design-solution-definition/)
