using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Records;

namespace LouisAgent.Core.Tests.Audit.Records;

/// <summary>
/// What a line of this format may hold, pinned as its contract: the envelope's fields, each kind and its schema, and
/// the record's JSON schema made with the options it is written and read with. A change to it is a new format.
/// </summary>
public class AuditContractTests
{
    /// <summary>How the contract's text is written: indented by two, and an apostrophe as itself.</summary>
    private static readonly JsonSerializerOptions Written = new()
    {
        WriteIndented = true,
        IndentSize = 2,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>
    /// The contract this build writes is the format's pinned one. The update switch of the other golden files is
    /// never read here: a line that may hold something else is a new format, with a contract file of its own.
    /// </summary>
    [Test]
    public void WhatALineMayHold_IsTheFormatsPinnedContract()
    {
        string made = Contract();
        string pinned = Beside($"{AuditFormat.Folder}.contract.json");
        string kept = Path.Combine(Path.GetTempPath(), "louis-agent-audit", Path.GetFileName(pinned));
        Directory.CreateDirectory(Path.GetDirectoryName(kept)!);
        File.WriteAllText(kept, made);

        Assert.That(made.ReplaceLineEndings(), Is.EqualTo(File.ReadAllText(pinned).ReplaceLineEndings()),
            $"a change to what a line may hold raises AuditFormat; what this build writes is in {kept}");
    }

    /// <summary>Every line must say its kind, and every kind its schema and its writer.</summary>
    [Test]
    public void EveryKind_RequiresItsSchemaAndItsWriter()
    {
        JsonNode record = JsonNode.Parse(Contract())!["record"]!;

        Assert.Multiple(() =>
        {
            Assert.That(Names(record["required"]!), Does.Contain("kind"));
            Assert.That(record["anyOf"]!.AsArray().Select(kind => Names(kind!["required"]!)),
                Has.All.SupersetOf((string[])["schema", "writer"]));
        });
    }

    /// <summary>The names a schema's list of required fields holds.</summary>
    private static IEnumerable<string> Names(JsonNode required) =>
        required.AsArray().Select(name => name!.GetValue<string>());

    /// <summary>
    /// The contract's text: the format, the envelope, the kinds with their schemas, and the record's shape.
    /// </summary>
    private static string Contract()
    {
        var options =
            new JsonSerializerOptions(AuditJson.Options) { TypeInfoResolver = new DefaultJsonTypeInfoResolver() };
        var exporter = new JsonSchemaExporterOptions { TreatNullObliviousAsNonNullable = true };
        var contract = new JsonObject
        {
            ["format"] = AuditFormat.Folder,
            ["envelope"] = new JsonObject
            {
                ["version"] = AuditEnvelope.CurrentVersion,
                ["fields"] = new JsonArray([.. AuditEnvelope.Fields.Select(field => JsonValue.Create(field))]),
                ["tornFields"] = new JsonArray([.. AuditEnvelope.TornFields.Select(field => JsonValue.Create(field))])
            },
            ["kinds"] = Kinds(),
            ["record"] = options.GetJsonSchemaAsNode(typeof(AuditEvent), exporter)
        };

        return $"{contract.ToJsonString(Written)}\n";
    }

    /// <summary>Each kind the record names, by the word a line says it with, and the schema it is written at.</summary>
    private static JsonObject Kinds()
    {
        var kinds = new JsonObject();
        foreach (JsonDerivedTypeAttribute kind in typeof(AuditEvent).GetCustomAttributes<JsonDerivedTypeAttribute>())
        {
            object schema = kind.DerivedType.GetField("CurrentSchema")!.GetValue(null)!;
            kinds[(string)kind.TypeDiscriminator!] = (int)schema;
        }

        return kinds;
    }

    /// <summary>A file beside this test's source.</summary>
    private static string Beside(string name, [CallerFilePath] string caller = "") =>
        Path.Combine(Path.GetDirectoryName(caller)!, name);
}
