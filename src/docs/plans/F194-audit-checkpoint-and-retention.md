# F194 audit checkpoints and monthly retention

Audit recovery currently scans every segment under `append.lock`. ADR 0144 leaves checkpointing for this work. A valid checkpoint will carry the segment, offset, sequence and hash of the oldest unresolved start, or the last complete record when all starts are resolved.

1. Read and write versioned checkpoints while holding the append lock. Verify the named line before using it. A missing or incompatible checkpoint reads from the beginning of the retained record.
2. Write a separate versioned retention anchor. Under the same lock, find a month prefix older than the configured age and strictly before the recovery cursor's month. Check the first kept record against the prefix's last intact line. Flush and atomically replace the anchor and sync its directory before deleting that prefix. A restart resumes deletion using the durable anchor.
3. Verify the retained files starting with the anchor's sequence and hash. Report that earlier records were retained away. Leave retention disabled by default, and preserve the newest month and any month recovery still needs.

Test unresolved starts across a restart, checkpoints that fail or are interrupted, retention interrupted before and after publishing the anchor, and verification of retained lines. Demonstrate that a valid checkpoint skips a historical segment. Inspect the exact grouped PR head in a boundary review before merging.
