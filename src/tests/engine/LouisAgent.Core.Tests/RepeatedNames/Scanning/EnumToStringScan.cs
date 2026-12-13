using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace LouisAgent.Core.Tests.RepeatedNames.Scanning;

/// <summary>
/// Finds each method in our compiled assemblies that turns one of their own enums into text with ToString, boxed or
/// as the compiler's constrained call, all but a record's own text, which is for a person. It misses an enum in
/// <c>$"{…}"</c>, one boxed into any object parameter (<c>Convert.ToString</c>, <c>string.Format</c>, a logger's
/// arguments), <c>ToString</c> given a format as in <c>ToString("D")</c>, and <c>ToString</c> inside a generic method
/// on a type parameter, so a review checks those.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public static class EnumToStringScan
{
    /// <summary>The method an offending call names.</summary>
    private const string TextMethod = "ToString";

    /// <summary>The compiler's name for the method that writes a record's members as its text.</summary>
    private const string RecordText = "PrintMembers";

    /// <summary>The type every enum is made from, so its full name marks a type as an enum.</summary>
    private const string EnumType = "System.Enum";

    /// <summary>The first byte of every instruction written in two bytes.</summary>
    private const byte TwoBytePrefix = 0xFE;

    /// <summary>The types whose ToString a boxed or constrained enum reaches.</summary>
    private static readonly string[] TextTypes = ["System.Object", EnumType];

    /// <summary>Every instruction .NET names, by its value, so a method's body can be read one at a time.</summary>
    private static readonly Dictionary<short, OpCode> Codes = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(field => (OpCode)field.GetValue(null)!)
        .ToDictionary(code => code.Value);

    /// <summary>One method that calls ToString on an enum of ours: its assembly, the method, and the enum.</summary>
    public sealed record EnumToStringCall(string Assembly, string Method, string Enum);

    /// <summary>Every method of these assemblies that calls ToString on an enum one of them declares.</summary>
    public static IReadOnlyList<EnumToStringCall> Find(IEnumerable<string> assemblies)
    {
        var files = assemblies.Select(path => (Path: path, Pe: new PEReader(File.OpenRead(path)))).ToList();
        try
        {
            var ours = files.SelectMany(file => FindEnums(file.Pe.GetMetadataReader())).ToHashSet();
            return files.SelectMany(file => FindCallsIn(file.Path, file.Pe, ours)).ToList();
        }
        finally
        {
            foreach (var file in files)
                file.Pe.Dispose();
        }
    }

    /// <summary>The full names of the enums the assembly declares.</summary>
    private static IEnumerable<string> FindEnums(MetadataReader reader) =>
        reader.TypeDefinitions
            .Where(handle => NameTypeOf(reader, reader.GetTypeDefinition(handle).BaseType) == EnumType)
            .Select(handle => NameTypeOf(reader, handle));

    /// <summary>The methods in one assembly whose bodies turn one of our enums into text.</summary>
    private static IEnumerable<EnumToStringCall> FindCallsIn(string path, PEReader pe, HashSet<string> ours)
    {
        var reader = pe.GetMetadataReader();
        string assembly = Path.GetFileNameWithoutExtension(path);
        foreach (var handle in reader.MethodDefinitions)
        {
            // A method with no body, and a record's own text, are not read.
            var method = reader.GetMethodDefinition(handle);
            if (method.RelativeVirtualAddress == 0 || reader.GetString(method.Name) == RecordText)
                continue;

            var body = pe.GetMethodBody(method.RelativeVirtualAddress).GetILBytes()!;
            string name = $"{NameTypeOf(reader, method.GetDeclaringType())}::{reader.GetString(method.Name)}";
            foreach (string enumName in FindEnumsTurnedToText(reader, body).Where(ours.Contains).Distinct())
                yield return new EnumToStringCall(assembly, name, enumName);
        }
    }

    /// <summary>
    /// The types a body boxes or constrains on just before a call of Object's or Enum's ToString; an instruction
    /// .NET doesn't name fails the scan rather than passing the body unread.
    /// </summary>
    internal static List<string> FindEnumsTurnedToText(MetadataReader reader, byte[] body)
    {
        List<string> found = [];
        string? held = null;
        var position = 0;
        while (position < body.Length)
        {
            var code = ReadCode(body, ref position);
            if (held is not null && (code == OpCodes.Call || code == OpCodes.Callvirt) &&
                IsTextCall(reader, ReadToken(body, position)))
                found.Add(held);

            // A box or a constrained prefix names the value's type for the instruction that follows it.
            held = code == OpCodes.Box || code == OpCodes.Constrained
                ? NameTypeOf(reader, ReadToken(body, position))
                : null;
            position += CountOperandBytes(code, body, position);
        }

        return found;
    }

    /// <summary>The instruction starting here, moving past its one or two bytes.</summary>
    private static OpCode ReadCode(byte[] body, ref int position)
    {
        short value = body[position++];
        if (value == TwoBytePrefix)
            value = (short)((TwoBytePrefix << 8) | body[position++]);

        return Codes.TryGetValue(value, out var code)
            ? code
            : throw new InvalidOperationException($"An instruction the scan doesn't know, {value:X4}, at {position}");
    }

    /// <summary>How many bytes follow the instruction, by the kind of its operand.</summary>
    private static int CountOperandBytes(OpCode code, byte[] body, int position) =>
        code.OperandType switch
        {
            OperandType.InlineNone => 0,
            OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
            OperandType.InlineVar => 2,
            OperandType.InlineI8 or OperandType.InlineR => 8,
            OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(body, position),
            _ => 4
        };

    /// <summary>The metadata token an instruction carries as its operand.</summary>
    private static EntityHandle ReadToken(byte[] body, int position) =>
        MetadataTokens.EntityHandle(BitConverter.ToInt32(body, position));

    /// <summary>Whether the call names ToString on Object or Enum, which a boxed or constrained enum reaches.</summary>
    private static bool IsTextCall(MetadataReader reader, EntityHandle handle)
    {
        if (handle.Kind != HandleKind.MemberReference)
            return false;

        var member = reader.GetMemberReference((MemberReferenceHandle)handle);
        return reader.GetString(member.Name) == TextMethod && TextTypes.Contains(NameTypeOf(reader, member.Parent));
    }

    /// <summary>
    /// A type's full name, a nested one after its outer type's with a plus, from its definition, a reference to
    /// another assembly's, or a generic instance, named by its generic type; any other handle has no name here.
    /// </summary>
    private static string? NameTypeOf(MetadataReader reader, EntityHandle handle) =>
        handle switch
        {
            // An interface, or the module's own type, has no base type: an empty handle.
            { IsNil: true } => null,
            { Kind: HandleKind.TypeDefinition } => NameTypeOf(reader, (TypeDefinitionHandle)handle),
            { Kind: HandleKind.TypeReference } => NameTypeOf(reader, (TypeReferenceHandle)handle),
            { Kind: HandleKind.TypeSpecification } => NameGenericTypeOf(reader, (TypeSpecificationHandle)handle),
            _ => null
        };

    /// <summary>The full name of a type this assembly declares.</summary>
    private static string NameTypeOf(MetadataReader reader, TypeDefinitionHandle handle)
    {
        var type = reader.GetTypeDefinition(handle);
        var outer = type.GetDeclaringType();
        return outer.IsNil
            ? $"{reader.GetString(type.Namespace)}.{reader.GetString(type.Name)}"
            : $"{NameTypeOf(reader, outer)}+{reader.GetString(type.Name)}";
    }

    /// <summary>The full name of a type this assembly references in another.</summary>
    private static string NameTypeOf(MetadataReader reader, TypeReferenceHandle handle)
    {
        var type = reader.GetTypeReference(handle);
        return type.ResolutionScope.Kind == HandleKind.TypeReference
            ? $"{NameTypeOf(reader, (TypeReferenceHandle)type.ResolutionScope)}+{reader.GetString(type.Name)}"
            : $"{reader.GetString(type.Namespace)}.{reader.GetString(type.Name)}";
    }

    /// <summary>The generic type a generic instance is made from; any other specification has no name here.</summary>
    private static string? NameGenericTypeOf(MetadataReader reader, TypeSpecificationHandle handle)
    {
        var signature = reader.GetBlobReader(reader.GetTypeSpecification(handle).Signature);
        if (signature.ReadSignatureTypeCode() != SignatureTypeCode.GenericTypeInstance)
            return null;

        // The instance names whether it is a class or a value type, then the generic type itself.
        signature.ReadSignatureTypeCode();
        return NameTypeOf(reader, signature.ReadTypeHandle());
    }
}
