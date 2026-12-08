using System.Reflection;
using System.Text.Json;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Audit;
using LouisAgent.Core.Agent.Audit.Arguments;
using LouisAgent.Core.Agent.Catalog;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Audit.Arguments;

/// <summary>
/// What a tool lets the audit keep readable is read when its function is made: a value marked
/// <see cref="ReadableInAuditAttribute"/> that is a plain value, on its property, named for no secret. Any other mark
/// stops the host, naming the tool and the field.
/// </summary>
public class AuditArgumentRulesTests
{
    /// <summary>A marked parameter and a draft record's marked field are readable, by their JSON names.</summary>
    [Test]
    public void AMarkedParameter_AndADraftsMarkedField_AreReadable() =>
        Assert.That(RulesOf(nameof(MarkedTools.Note)).Readable, Is.EquivalentTo(new[] { "branch", "draft.name" }));

    /// <summary>The rules read each value with the very options the built function reads its arguments with.</summary>
    [Test]
    public void TheRulesOptions_AreTheFunctionsOwn()
    {
        AIFunction function = FunctionOf(typeof(MarkedTools), nameof(MarkedTools.Note));

        Assert.That(AuditArgumentRules.Of(function)!.Options, Is.SameAs(function.JsonSerializerOptions));
    }

    /// <summary>A tool that marks nothing keeps nothing readable.</summary>
    [Test]
    public void AToolThatMarksNothing_KeepsNothingReadable() =>
        Assert.That(RulesOf(nameof(MarkedTools.Plain)).Readable, Is.Empty);

    /// <summary>
    /// A mark on something that isn't one plain value, on a record's constructor parameter alone, or on a field
    /// named for a secret, stops the host, naming the tool and the field.
    /// </summary>
    [TestCase(nameof(MisplacedTools.OnArray), "names")]
    [TestCase(nameof(MisplacedTools.OnList), "names")]
    [TestCase(nameof(MisplacedTools.OnDictionary), "headers")]
    [TestCase(nameof(MisplacedTools.OnElement), "payload")]
    [TestCase(nameof(MisplacedTools.OnObject), "payload")]
    [TestCase(nameof(MisplacedTools.OnWholeRecord), "draft")]
    [TestCase(nameof(MisplacedTools.OnConstructorParameterOnly), "note.name")]
    [TestCase(nameof(MisplacedTools.OnASecretsName), "apiKey")]
    [TestCase(nameof(MisplacedTools.OnAFieldNamedKey), "lock.key")]
    [TestCase(nameof(MisplacedTools.OnAnInt), "count")]
    [TestCase(nameof(MisplacedTools.OnANullableLong), "size")]
    [TestCase(nameof(MisplacedTools.OnADouble), "ratio")]
    [TestCase(nameof(MisplacedTools.OnADecimal), "amount")]
    [TestCase(nameof(MisplacedTools.OnADraftsNumber), "note.count")]
    public void AMisplacedMark_StopsTheHost_NamingTheToolAndTheField(string tool, string field) =>
        Assert.That(() => FunctionOf(typeof(MisplacedTools), tool),
            Throws.InvalidOperationException.With.Message.Contains($"'{tool}'")
                .And.Message.Contains($"'{field}'"));

    /// <summary>A name is a secret's when one of its words, or two neighbours joined, is a secret's word.</summary>
    [TestCase("apiKey")]
    [TestCase("githubToken")]
    [TestCase("db_password")]
    [TestCase("passPhrase")]
    [TestCase("connectionString")]
    [TestCase("bearerToken")]
    [TestCase("authHeader")]
    [TestCase("sessionCookie")]
    [TestCase("privateKey")]
    [TestCase("key")]
    [TestCase("X-Api-Key")]
    public void ASecretsName_IsRefused(string name) => Assert.That(AuditSecretNames.IsSecret(name), Is.True);

    /// <summary>A name that only holds a secret's word inside a longer word is not a secret's.</summary>
    [TestCase("keyboardLayout")]
    [TestCase("author")]
    [TestCase("bypassCount")]
    [TestCase("branch")]
    public void ANameThatOnlyHoldsTheLetters_IsAllowed(string name) =>
        Assert.That(AuditSecretNames.IsSecret(name), Is.False);

    /// <summary>The rules a method of the marked tools is made with.</summary>
    private static AuditArgumentRules RulesOf(string tool) =>
        AuditArgumentRules.Of(FunctionOf(typeof(MarkedTools), tool))!;

    /// <summary>The function the catalogue makes of one tool method of this class.</summary>
    private static AIFunction FunctionOf(Type tools, string tool) =>
        AgentCatalog.FunctionOf(tools.GetMethod(tool, BindingFlags.Public | BindingFlags.Instance)!,
            _ => Activator.CreateInstance(tools)!);

    /// <summary>A draft the model proposes, its name readable and its body not.</summary>
    public sealed record DraftNote([property: ReadableInAudit] string Name, string Body);

    /// <summary>A note whose name is marked on its constructor's parameter alone, never on its property.</summary>
    public sealed record ConstructorOnlyNote([ReadableInAudit] string Name);

    /// <summary>A lock whose marked field is named for a secret.</summary>
    public sealed record LockNote([property: ReadableInAudit] string Key);

    /// <summary>A note whose marked field is a number.</summary>
    public sealed record CountNote([property: ReadableInAudit] int Count);

    /// <summary>Tools that mark where a mark belongs, and one that marks nothing.</summary>
    public sealed class MarkedTools
    {
        /// <summary>Keeps a note on a branch.</summary>
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string Note([ReadableInAudit] string branch, string text, DraftNote draft) => branch;

        /// <summary>Takes a value and marks nothing.</summary>
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string Plain(string text) => text;
    }

    /// <summary>Tools that each mark something the audit can't keep readable.</summary>
    public sealed class MisplacedTools
    {
        /// <summary>Marks an array.</summary>
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string OnArray([ReadableInAudit] string[] names) => "";

        /// <summary>Marks a list.</summary>
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string OnList([ReadableInAudit] List<string> names) => "";

        /// <summary>Marks a dictionary.</summary>
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string OnDictionary([ReadableInAudit] Dictionary<string, string> headers) => "";

        /// <summary>Marks a JSON element.</summary>
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string OnElement([ReadableInAudit] JsonElement payload) => "";

        /// <summary>Marks an object.</summary>
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string OnObject([ReadableInAudit] object payload) => "";

        /// <summary>Marks a whole record rather than its fields.</summary>
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string OnWholeRecord([ReadableInAudit] DraftNote draft) => "";

        /// <summary>Takes a record marked on its constructor's parameter alone.</summary>
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string OnConstructorParameterOnly(ConstructorOnlyNote note) => "";

        /// <summary>Marks a parameter named for a secret.</summary>
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string OnASecretsName([ReadableInAudit] string apiKey) => "";

        /// <summary>Takes a record whose marked field is named for a secret.</summary>
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string OnAFieldNamedKey(LockNote @lock) => "";

        /// <summary>Marks a whole number.</summary>
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string OnAnInt([ReadableInAudit] int count) => "";

        /// <summary>Marks a number that may be missing.</summary>
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string OnANullableLong([ReadableInAudit] long? size) => "";

        /// <summary>Marks a fraction.</summary>
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string OnADouble([ReadableInAudit] double ratio) => "";

        /// <summary>Marks an amount of money.</summary>
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string OnADecimal([ReadableInAudit] decimal amount) => "";

        /// <summary>Takes a record whose marked field is a number.</summary>
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string OnADraftsNumber(CountNote note) => "";
    }
}
