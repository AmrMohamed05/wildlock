# Wildlock Assignment 3 — Automated Self-Test Report

Generated: `2026-11-28 18:04:22 UTC`

## Summary
- **Overall Result:** **PASS**
- **Dialogues Checked:** 12 (all non-empty with valid speakers)
- **Registered Flags:** 22
- **LVL_1 Narrative Moments:** 6 (>= 3 required)
- **LVL_2 Narrative Moments:** 7 (>= 3 required)
- **LVL_3 Narrative Moments:** 5 (>= 3 required)
- **Branch A (Spare Brass -> Ending):** PASS (18 state transitions)
- **Branch B (Turn In Brass -> Ending):** PASS (18 state transitions)
- **Out-of-Order Exploration (50 random shuffles):** 50/50 PASS

## Validation Errors
None. Zero deadlocks, zero unregistered flags, zero empty dialogues.

> Note: Automated simulation verifies the flag state graph and trigger gating across all branches and random orderings; manual live playtesting inside the Unity Editor Play Mode is still required to confirm interactive feel and video capture.
