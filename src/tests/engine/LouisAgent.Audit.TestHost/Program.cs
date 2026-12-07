using System.Globalization;
using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Sinks;

// One writer of the audit record in a process of its own: it appends as many records as the second argument says to
// the folder named first, their operations named for the third, each flushed, as fast as it can, then exits. It
// starts once the file named fourth is there, so two of it begin at the same moment and append to one chain together.
string folder = args[0];
int count = int.Parse(args[1], CultureInfo.InvariantCulture);
string writer = args[2];
string go = args[3];

AuditFileStore store = AuditFileStore.Create(folder, new OsFileLock(), new OsFolderSync(), TimeProvider.System);
var sink = new ChainedAuditSink(store);
var effect = new AuditEffect(ReadOnly: false, Destructive: false, Idempotent: true, OpenWorld: false);

while (!File.Exists(go)) await Task.Delay(TimeSpan.FromMilliseconds(5));

for (int number = 1; number <= count; number++)
{
    var record = new AuditEvent($"{writer}-{number}", null, "WriteFile", effect, AuditStage.Started, null, null, null,
        "test", TimeProvider.System.GetUtcNow());
    await sink.WriteAsync(record, AuditDurability.Flushed, CancellationToken.None);
}
