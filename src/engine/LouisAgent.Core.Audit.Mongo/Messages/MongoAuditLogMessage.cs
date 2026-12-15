using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Mongo.Messages.Holes.Rights;

namespace LouisAgent.Core.Audit.Mongo.Messages;

/// <summary>
/// Log lines of the audit record kept in MongoDB: what its start says of the rights its address's user holds, never
/// naming the user.
/// </summary>
public enum MongoAuditLogMessage
{
    [Description("""
        Audit record at {Where}: the address's user may also {Actions} there, beyond finding and inserting lines, so whoever holds this address can do the same to the record; the user the setup makes may do no more
        """)]
    [Holes(typeof(RightsBeyondTheStoreHoles))]
    RightsBeyondTheStore,

    [Description("""
        Audit record at {Where}: the address's user's rights couldn't be read, so whether it may do more than find and insert lines is unknown
        """)]
    [Holes(typeof(RightsUnreadHoles))]
    RightsUnread
}
