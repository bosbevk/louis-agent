using LouisAgent.Api.Sessions.Owners;
using LouisAgent.Api.Sessions.Opening;
using LouisAgent.Api.Sessions.Store.Records;
using LouisAgent.Api.Sessions.Streaming;
using LouisAgent.Choices;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Sessions;
using LouisAgent.Core.Usage.Records;
using MongoDB.Bson.Serialization.Attributes;

namespace LouisAgent.Api.Sessions.Store.Mongo;

/// <summary>
/// How a chat opened, as the <c>sessions</c> collection keeps it: the request's fields one by one, a visitor's
/// day tag, who the chat answers to, the pair it runs on and whether it was asked for held to the default among them,
/// the stream's format by its wire name, the system prompt it opened with, and the chat's last activity, which its
/// TTL index reads.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0048-mongo-through-records.md">ADR 0048: MongoDB goes through records</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0046-dates-are-utc.md">ADR 0046: dates are UTC</seealso>
internal sealed record SessionDocument(
    [property: BsonId] string Id,
    [property: BsonElement("toolsets")] List<string>? Toolsets,
    [property: BsonElement("depth")] int Depth,
    [property: BsonElement("role")] string? Role,
    [property: BsonElement("location")] string? Location,
    [property: BsonElement("time_zone")] string? TimeZone,
    [property: BsonElement("model")] string? Model,
    [property: BsonElement("effort")] string? Effort,
    [property: BsonElement("tool")] string? Tool,
    [property: BsonElement("format")] string Format,
    [property: BsonElement("task")] string? Task,
    [property: BsonElement("run")] string? Run,
    [property: BsonElement("service")] string? Service,
    [property: BsonElement("parent")] string? Parent,
    [property: BsonElement("visitor")] string? Visitor,
    [property: BsonElement("opener_user")] string? OpenerUser,
    [property: BsonElement("opener_tenant")]
    string? OpenerTenant,
    [property: BsonElement("identity")] string? Identity,
    [property: BsonElement("admitted_as")] string? AdmittedAs,
    [property: BsonElement("visitor_key")] string? VisitorKey,
    [property: BsonElement("owner_user")] string? OwnerUser,
    [property: BsonElement("owner_secret_hash")]
    string? OwnerSecretHash,
    [property: BsonElement("default_pair_only")]
    bool DefaultPairOnly,
    [property: BsonElement("system_prompt")]
    string SystemPrompt,
    [property: BsonElement("opened_at"), BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    DateTime OpenedAt,
    [property: BsonElement("last_activity"), BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    DateTime LastActivity)
{
    /// <summary>The document for a chat as it opens: its last activity is its opening.</summary>
    public static SessionDocument Of(StoredSession session)
    {
        var request = session.Opening;
        var tags = request.Tags ?? UsageTags.None;
        return new SessionDocument(session.Id, request.Toolsets?.ToList(), request.Depth, request.Role,
            request.Place?.Location, request.Place?.TimeZone, request.Pair?.Model, request.Pair?.Effort.Wire(),
            request.Tool, request.Format.Wire(),
            tags.Task, tags.Run, tags.Service, tags.Parent, tags.Visitor, request.Opener?.UserId,
            request.Opener?.TenantId,
            request.Identity, session.AdmittedAs, session.VisitorKey, request.Owner?.UserId, request.Owner?.SecretHash,
            request.DefaultPairOnly, session.SystemPrompt,
            session.OpenedAt.UtcDateTime,
            session.OpenedAt.UtcDateTime);
    }

    /// <summary>
    /// The chat as the store hands it back: its request rebuilt as it was asked for, and the part whose stored words
    /// don't read back, which keeps it from opening again.
    /// </summary>
    public StoredSession ToStored()
    {
        bool formatRead = SettingChoice.TryParse(Format, out StreamFormat? format) && format is not null;
        var place = Location is null && TimeZone is null ? null : new UserPlace(Location, TimeZone);
        var opener = OpenerUser is null ? null : new SessionOpener(OpenerUser, OpenerTenant ?? string.Empty);
        var tags = new UsageTags(Task, Run, Service, Parent, Visitor);
        ModelPair.TryParse(Model, Effort, out var pair);
        // A format that doesn't read only fills the request's place: the chat it names never opens again.
        var request = new SessionRequest(Toolsets, tags, Depth, Role, place, pair, Tool, format ?? StreamFormat.Claude,
            null, opener, Identity, new ChatOwner(OwnerUser, OwnerSecretHash))
        { DefaultPairOnly = DefaultPairOnly };
        return new StoredSession(Id, request, new DateTimeOffset(OpenedAt, TimeSpan.Zero), SystemPrompt, AdmittedAs,
            VisitorKey)
        { Unreadable = UnreadableOf(formatRead) };
    }

    /// <summary>The part whose stored words don't read back, the pair before the format; none when all read.</summary>
    private UnreadableStored? UnreadableOf(bool formatRead)
    {
        // A chat opened on a host that names no profile kept neither pair word, and opens on whatever the host runs.
        bool noPair = string.IsNullOrEmpty(Model) && string.IsNullOrEmpty(Effort);
        if (!noPair && !ModelPair.TryParse(Model, Effort, out _))
            return new UnreadableStored(StoredField.Pair, ModelPair.Say(Model, Effort));
        if (!formatRead) return new UnreadableStored(StoredField.Format, Format);
        return null;
    }
}
