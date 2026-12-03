---
paths:
  - "**/*.cs"
---

# C# locks: a lock guards synchronous work only

Loaded when a `.cs` file is read or edited, beside `csharp.md`, which holds the other rules of the code.

Louis, 2026-12-01, of the run desk's lock: "this must be a rule". A `lock` belongs to the thread that took it, so
it can't be held across an `await`: the thread that carries on after the await may be another one. The compiler
refuses an `await` inside a `lock` body (CS1996), and the .NET `Lock` type isn't allowed in an async method at all.
So the rule keeps every lock where none of that can happen.

- **A `lock` sits only in a synchronous method.** A step of an async method that needs the lock is a small
  synchronous method of its own, called between the awaits: the run desk's `Free(going)`, the sub-sessions'
  `TakeAll()`. A lock inside a synchronous lambda, an event handler that never awaits, is fine.
  `LocksStaySynchronousTests` (core's tests, `Concurrency/`) holds it over every C# file of the repo.
- **Work that must await while it is guarded takes a `SemaphoreSlim(1, 1)`**, entered with `WaitAsync` and let go
  in a `finally`. Never the blocking `Wait()` in async code. `Wait(0)`, a try that never waits, is fine.
- **Hold it short**: the read or the change it guards, and nothing else. Never a call out to the network or a model
  while it is held.

**What the test holds.** `LocksStaySynchronousTests` finds, in an async method, an async local function, an async lambda
or top-level statements that await (an `await`, `await foreach` or `await using`), a `lock` statement, a `Monitor.Enter`
or `Monitor.TryEnter`, `System.Threading.Monitor` spelled out too, and any `Wait` but `Wait(0)`. It reads names, not
types, so a blocking `Task.Wait()` there is found too, which the rule wants gone from async code as much: await it.

## An example

The eval run desk keeps a run's end and frees its slot in one step, so whoever reads the run as ended can start the
next at once. The step is synchronous, a file written and a field cleared, so it is a `lock` in a method of its own,
and the run's async work calls it:

```csharp
private void End(Going going, Action keepTheEnd)
{
    lock (_gate)
    {
        keepTheEnd();
        if (ReferenceEquals(_going, going)) _going = null;
    }
}
```

The session's turn in the API is the other kind: a turn awaits the model for minutes while it holds the chat, so
it is a `SemaphoreSlim(1, 1)`, `_turnLock`, taken with a try that never waits and let go when the turn ends.

## Sources

- Microsoft, [async coordination primitives](https://learn.microsoft.com/dotnet/standard/asynchronous-programming-patterns/async-coordination-primitives-advanced):
  `lock` and `Lock` are thread-affine and can't span an await; `SemaphoreSlim(1, 1)` with `WaitAsync` can.
- Microsoft, [CS1996](https://learn.microsoft.com/dotnet/csharp/language-reference/compiler-messages/cs1996): no
  await in a lock body; keep the lock around the synchronous work.
- Microsoft, [the Lock object](https://learn.microsoft.com/dotnet/csharp/language-reference/proposals/csharp-13.0/lock-object):
  a lock on a `Lock` in an async method is an error; the workaround is a separate non-async method.
