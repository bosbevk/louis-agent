using System.Text.Json.Serialization;
using LouisAgent.SessionStream.Wire.Requests.Windows;

namespace LouisAgent.SessionStream.Wire.Requests;

/// <summary>
/// A message for a session to answer, with the files that go with it and, from the browser, the page the visitor is
/// reading (F115) and the pages of the agents' windows on their screen (FX134). A message that carries on past a budget
/// the chat may now go past (F7.3) needs no words: the API asks the model to carry on from where it stopped.
/// </summary>
/// <param name="CarryOn">
/// Whether this message carries the answer on after the chat was let past its ask budget; left out when it doesn't.
/// </param>
/// <param name="Cause">
/// Why the host sent this message: an opaque tag the audit record and the ledger keep for the turn; left out when the
/// host names none. A visitor's message never carries one.
/// </param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0041-json-through-records-by-hand-only-for-bytes.md">ADR 0041: JSON through records</seealso>
public sealed record SendMessageRequest(
    string? Message,
    List<AttachmentRequest>? Attachments,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    PageRequest? Page = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    List<WindowPageRequest>? Windows = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    bool CarryOn = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Cause = null);
