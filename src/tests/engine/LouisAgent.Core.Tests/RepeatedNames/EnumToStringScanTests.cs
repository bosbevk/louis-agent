using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using LouisAgent.Core.Tests.RepeatedNames.CaughtCases;
using LouisAgent.Core.Tests.RepeatedNames.Scanning;

namespace LouisAgent.Core.Tests.RepeatedNames;

/// <summary>
/// The enum scan, given core's tests' own assembly, finds each way the caught cases turn an enum of ours into text
/// and lets pass each that isn't one.
/// </summary>
public sealed class EnumToStringScanTests
{
    /// <summary>An instruction .NET doesn't name: the byte after unbox.any is no opcode.</summary>
    private const byte UnknownInstruction = 0xA6;

    /// <summary>A plain ToString on an enum, which the compiler writes as a constrained call, is found.</summary>
    [Test]
    public void AConstrainedToString_IsFound()
    {
        var calls = FindCaughtCalls(typeof(ConstrainedToString));

        Assert.That(calls.Select(Describe),
            Is.EqualTo(new[] { $"{typeof(ConstrainedToString).FullName}::NameOf ({typeof(Shade).FullName})" }));
    }

    /// <summary>A ToString on an enum boxed into an object is found, naming the enum.</summary>
    [Test]
    public void ABoxedToString_IsFound()
    {
        var calls = FindCaughtCalls(typeof(BoxedToString));

        Assert.That(calls.Select(Describe),
            Is.EqualTo(new[] { $"{typeof(BoxedToString).FullName}::NameOf ({typeof(Shade).FullName})" }));
    }

    /// <summary>A ToString on an enum declared in a generic type, named through a generic instance, is found.</summary>
    [Test]
    public void AConstrainedToStringInAGeneric_IsFound()
    {
        var generic = typeof(ConstrainedInAGeneric<>);
        string tint = $"{generic.FullName}+{nameof(ConstrainedInAGeneric<>.Tint)}";

        var calls = FindCaughtCalls(generic);

        Assert.That(calls.Select(Describe), Is.EqualTo(new[] { $"{generic.FullName}::NameOf ({tint})" }));
    }

    /// <summary>
    /// A method named ToString on a type other than Object or Enum passes, though the enum is boxed for it.
    /// </summary>
    [Test]
    public void AToStringOfAnotherType_Passes()
    {
        var calls = FindCaughtCalls(typeof(BoxedToString))
            .Where(call => call.Method.EndsWith($"::{nameof(BoxedToString.Converted)}", StringComparison.Ordinal));

        Assert.That(calls, Is.Empty);
    }

    /// <summary>A ToString on .NET's own enum or on a number is not ours, and passes.</summary>
    [Test]
    public void AFrameworkEnumsToString_Passes()
    {
        var calls = FindCaughtCalls(typeof(FrameworkEnumToString));

        Assert.That(calls, Is.Empty);
    }

    /// <summary>A record's own text writes its enum for a person, and passes.</summary>
    [Test]
    public void ARecordsOwnText_Passes()
    {
        var calls = FindCaughtCalls(typeof(RecordWithAShade));

        Assert.That(calls, Is.Empty);
    }

    /// <summary>
    /// A body with an instruction the scan doesn't know fails the scan rather than passing it unread.
    /// </summary>
    [Test]
    public void AnUnknownInstruction_FailsTheScan()
    {
        using var file = new PEReader(File.OpenRead(typeof(EnumToStringScanTests).Assembly.Location));
        var reader = file.GetMetadataReader();

        Assert.That(() => EnumToStringScan.FindEnumsTurnedToText(reader, [UnknownInstruction]),
            Throws.InvalidOperationException.With.Message.Contains("doesn't know"));
    }

    /// <summary>The calls the scan finds in core's tests' own assembly, in the methods of one caught case.</summary>
    private static List<EnumToStringScan.EnumToStringCall> FindCaughtCalls(Type caughtCase)
    {
        var calls = EnumToStringScan.Find([typeof(EnumToStringScanTests).Assembly.Location]);

        return calls.Where(call => call.Method.StartsWith($"{caughtCase.FullName}::", StringComparison.Ordinal))
            .ToList();
    }

    /// <summary>A call as a reader finds it: the method, then the enum in brackets.</summary>
    private static string Describe(EnumToStringScan.EnumToStringCall call) => $"{call.Method} ({call.Enum})";
}
