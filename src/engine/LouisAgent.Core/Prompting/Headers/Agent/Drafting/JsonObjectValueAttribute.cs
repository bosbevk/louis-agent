namespace LouisAgent.Core.Prompting.Headers.Agent.Drafting;

/// <summary>
/// Marks a record's JSON value as a JSON object, so the schema the model reads says so where it would say nothing.
/// The value still takes whatever the model sends, so text in its place can be answered as its own problem.
/// </summary>
/// <seealso href="https://learn.microsoft.com/dotnet/api/microsoft.extensions.ai.aijsonschemacreatecontext">AIJsonSchemaCreateContext: what the schema hook sees</seealso>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class JsonObjectValueAttribute : Attribute;
