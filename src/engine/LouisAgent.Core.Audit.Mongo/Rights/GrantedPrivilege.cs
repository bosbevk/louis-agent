using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace LouisAgent.Core.Audit.Mongo.Rights;

/// <summary>
/// One privilege the server says the signed-in user holds: the resource it reaches and the actions it allows there.
/// </summary>
/// <param name="Resource">What it reaches: a collection of a database, where an empty name means any, the cluster, or every resource.</param>
/// <param name="Actions">The actions it allows on that resource.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0048-mongo-through-records.md">ADR 0048: MongoDB goes through records</seealso>
[BsonIgnoreExtraElements]
internal sealed record GrantedPrivilege(
    [property: BsonElement("resource")] BsonDocument Resource,
    [property: BsonElement("actions")] string[] Actions)
{
    /// <summary>
    /// Whether it reaches this collection of this database: on the collection, on its database, on any database, on
    /// every resource, or on the cluster.
    /// </summary>
    public bool Reaches(string database, string collection) =>
        Says("anyResource") || Says("cluster") || (Names("db", database) && Names("collection", collection));

    /// <summary>Whether the resource sets this field true.</summary>
    private bool Says(string field) => Resource.GetValue(field, false) is BsonBoolean { Value: true };

    /// <summary>Whether the resource's field names this, or is empty, which names any.</summary>
    private bool Names(string field, string name) =>
        Resource.GetValue(field, BsonNull.Value) is BsonString { Value: var value }
        && (value.Length == 0 || string.Equals(value, name, StringComparison.Ordinal));
}
