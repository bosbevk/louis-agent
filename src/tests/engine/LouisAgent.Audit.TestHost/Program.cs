using System.Globalization;
using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Limits;

// One writer of the audit record in a process of its own: it appends as many records as the second argument says to
// the folder named first, their operations named for the third, each flushed, as fast as it can, then exits. It
// starts once the file named fourth is there, so two of it begin at the same moment and append to one chain together.
// Given "hold" fifth, it says "written" once its records are on the disk and then waits, its writer's lock held,
// until it is killed, as a process that dies with a call still running would.
string folder = args[0];
int count = int.Parse(args[1], CultureInfo.InvariantCulture);
string writer = args[2];
string go = args[3];
bool holds = args is [_, _, _, _, "hold"];

AuditFileStore store =
    AuditFileStore.Create(folder, new OsFileLock(), new OsFolderSync(), TimeProvider.System, new HostLimits());
var sink = new ChainedAuditSink(store);
var effect = new AuditEffect(ReadOnly: false, Destructive: false, Idempotent: true, OpenWorld: false,
    Source: EffectSource.Declared);

while (!File.Exists(go)) await Task.Delay(TimeSpan.FromMilliseconds(5));

for (int number = 1; number <= count; number++)
{
    var record = new AuditEvent.ToolCall($"{writer}-{number}", null, "WriteFile", effect, Arguments: [],
        AuditHashKey.Process.Id, AuditStage.Started,
        Outcome: null, Session: null, Turn: null, "test", AuditAttribution.Ungated, TimeProvider.System.GetUtcNow());
    await sink.WriteAsync(record, CancellationToken.None);
}

if (holds)
{
    Console.WriteLine("written");
    await Task.Delay(Timeout.Infinite);
}
