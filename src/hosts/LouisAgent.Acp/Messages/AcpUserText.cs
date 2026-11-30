using System.ComponentModel;
using LouisAgent.Acp.Messages.Holes.Log.Failures;
using LouisAgent.Acp.Messages.Holes.UserText;
using LouisAgent.Composition.Messages;

namespace LouisAgent.Acp.Messages;

/// <summary>Texts the ACP server sends to Rider: protocol errors, and the choices of a permission request.</summary>
public enum AcpUserText
{
    [Description("Parse error: {Reason}")]
    [Holes(typeof(ParseErrorHoles))]
    ParseError,

    [Description("Invalid request: a message is a JSON object with a method that is a string")]
    InvalidRequest,

    [Description("Method not found: {Method}")]
    [Holes(typeof(MethodNotFoundHoles))]
    MethodNotFound,

    [Description("Unsupported ACP protocol version: {Version}")]
    [Holes(typeof(UnsupportedProtocolHoles))]
    UnsupportedProtocol,

    [Description("Unknown session: {Session}")]
    [Holes(typeof(UnknownSessionHoles))]
    UnknownSession,

    [Description("Missing required property '{Property}'.")]
    [Holes(typeof(MissingPropertyHoles))]
    MissingProperty,

    [Description("{ErrorType}: {Reason}")]
    [Holes(typeof(FailureHoles))]
    PromptFailed,

    [Description("Allow once")]
    AllowOnce,

    [Description("Allow this call in this chat")]
    AllowForThisChat,

    [Description("Reject")]
    RejectOnce,
}
