using System.Text.Json;
using LouisAgent.Choices;
using LouisAgent.SessionStream;
using LouisAgent.Web.Chats.Approvals;
using LouisAgent.Web.Chats.Approvals.Skills;
using LouisAgent.Web.Text;
using LouisAgent.Web.Usage;

namespace LouisAgent.Web.Chats;

/// <summary>
/// Folds LouisAgent.Api's streamed events (Claude's shape, read by the session-stream reader) into a
/// <see cref="Turn"/>, for every chat page.
/// </summary>
public static class TurnStream
{
    /// <summary>Folds one event of the stream into the turn.</summary>
    public static void Apply(Turn turn, SessionEvent streamEvent)
    {
        switch (streamEvent)
        {
            case MessageStarted started:
                // What the session loaded, which an ask never names: the asked agent's own file decides it.
                if (started.Toolsets.Count > 0) turn.Toolsets = [.. started.Toolsets];
                // Its role, which an ask never names either, so the work line knows what the child is doing.
                if (started.Role is not null) turn.Role = started.Role;
                break;

            case ContentBlockStarted start:
                StartBlock(turn, start.Data.GetProperty("content_block"));
                break;

            case ContentBlockDelta delta:
                var change = delta.Data.GetProperty("delta");
                if (turn.Blocks.LastOrDefault() is not { } current) break;
                if (change.TryGetProperty("thinking", out var thinking)) current.Text += thinking.GetString();
                else if (change.TryGetProperty("text", out var text)) current.Text += text.GetString();
                break;

            case ContentBlockStopped:
                if (turn.Blocks.LastOrDefault() is { Kind: BlockKind.Thinking, ThinkingSeconds: null } finished)
                    finished.ThinkingSeconds = (DateTimeOffset.Now - finished.StartedAt).TotalSeconds;
                break;

            case MessageDelta messageDelta:
                turn.StopReason = messageDelta.Data.GetProperty("delta").GetProperty("stop_reason").GetString();
                // Only on turns that called the model, and only from an API that records usage.
                if (messageDelta.Data.TryGetProperty("usage", out var usage) && usage.ValueKind == JsonValueKind.Object)
                    turn.Usage = ReadUsage(usage);
                break;

            case SubSessionStreamed sub:
                ApplySubSession(turn, sub);
                break;

            case ApprovalRequested { RequestId: { } requestId } asked:
                // A call that waits for the person's yes or no, which the card asks for.
                var waiting = new PendingApproval(requestId, asked.Name ?? "")
                {
                    Input = asked.Input.ValueKind == JsonValueKind.Object ? FormatInput(asked.Input) : null
                };
                turn.Approvals.Add(waiting);
                break;

            case SkillDrafted { Name: { } skill } drafted:
                // A skill the agent made, which waits for the person's decision on its card.
                var made = new DraftedSkill(skill)
                {
                    Description = drafted.Description,
                    Hash = drafted.Hash
                };
                turn.DraftedSkills.Add(made);
                break;

            case BudgetWarned warned:
                // The newest warning takes the older one's place; the answer's blocks go on around it.
                turn.Warning = warned.Message ?? turn.Warning;
                break;

            case ErrorReported error:
                var reported = error.Data.GetProperty("error");
                turn.Error = reported.GetProperty("message").GetString();
                // A stop at a budget that asks to go on, so the chat asks where that ask stands.
                turn.AsksToGoOn = reported.GetProperty("type").GetString() == StreamErrorKind.BudgetAsk.Wire();
                // A failed turn still reports what its requests used, so the chat total matches the server's.
                if (error.Data.TryGetProperty("usage", out var used) && used.ValueKind == JsonValueKind.Object)
                    turn.Usage = ReadUsage(used);
                break;
        }
    }

    /// <summary>Adds the block a <c>content_block_start</c> opened.</summary>
    private static void StartBlock(Turn turn, JsonElement block)
    {
        switch (block.GetProperty("type").GetString())
        {
            case "thinking":
                var thinking = new Block { Kind = BlockKind.Thinking };
                turn.Blocks.Add(thinking);
                break;
            case "text":
                var text = new Block { Kind = BlockKind.Text };
                turn.Blocks.Add(text);
                break;
            case "tool_use":
                var call = new Block
                {
                    Kind = BlockKind.Tool,
                    ToolUseId = block.GetProperty("id").GetString(),
                    ToolName = block.GetProperty("name").GetString(),
                    ToolInput = FormatInput(block.GetProperty("input"))
                };
                turn.Blocks.Add(call);
                break;
            case "tool_result":
                string? toolUseId = block.GetProperty("tool_use_id").GetString();
                if (turn.Blocks.LastOrDefault(b => b.ToolUseId == toolUseId) is { } tool)
                {
                    tool.ToolResult = block.GetProperty("content").GetString() ?? "";
                    tool.ToolFailed = block.GetProperty("is_error").GetBoolean();
                    // The images a tool read, taken now, before the saved chat cuts the text. A delegation call's
                    // result is the asked agent's own answer, written by a model, so it proves nothing.
                    if (!tool.ToolFailed && !Delegation.IsDelegationTool(tool.ToolName))
                        tool.Images = [.. ImageLinks.Of(tool.ToolResult)];
                }

                break;
        }
    }

    /// <summary>
    /// An event of a sub-session an AskAgent call opened, folded into that call's own turn the same way. A lookup
    /// agent's events arrive inside the asked agent's as a nested sub_session, so this recurses a level.
    /// </summary>
    private static void ApplySubSession(Turn turn, SubSessionStreamed sub)
    {
        string? callId = sub.ToolUseId.Length > 0 ? sub.ToolUseId : null;
        var call = (callId is null ? null : turn.Blocks.LastOrDefault(b => b.ToolUseId == callId))
                   ?? turn.Blocks.LastOrDefault(b => Delegation.IsDelegationTool(b.ToolName));
        // No call to fold into, or an event with no name (its "event" is missing): there is nothing to show, so it is
        // skipped. The reader gives such an event an empty EventType (SessionEventMapper.MapSubSession).
        if (call is null || sub.Inner is UnknownEvent { EventType: "" }) return;
        call.SubTurn ??= new Turn();
        if (sub.Data.TryGetProperty("agent", out var peer)) call.SubAgent ??= peer.GetString();
        // The asked agent's own session, so a page's window can carry the conversation on.
        if (sub.Inner is MessageStarted started && SessionIdOf(started.Data) is { } session)
            call.SubSessionId ??= session;
        Apply(call.SubTurn, sub.Inner);
    }

    /// <summary>The session a <c>message_start</c> names, or none.</summary>
    private static string? SessionIdOf(JsonElement data) =>
        data.TryGetProperty("message", out var message) && message.TryGetProperty("session_id", out var id) &&
        id.ValueKind == JsonValueKind.String
            ? id.GetString()
            : null;

    /// <summary>Reads the usage record a <c>message_delta</c> carries.</summary>
    private static TurnUsage ReadUsage(JsonElement usage)
    {
        long Count(string name) => usage.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
            ? value.GetInt64()
            : 0;

        return new TurnUsage(
            Count("input_tokens"), Count("cache_creation_input_tokens"), Count("cache_read_input_tokens"),
            Count("output_tokens"),
            (int)Count("requests"),
            usage.TryGetProperty("cost", out var cost) && cost.ValueKind == JsonValueKind.Number
                ? cost.GetDecimal()
                : null,
            usage.TryGetProperty("currency", out var currency) && currency.ValueKind == JsonValueKind.String
                ? currency.GetString()
                : null,
            (int)Count("unpriced"));
    }

    /// <summary>A tool call's input as the indented JSON the card shows.</summary>
    private static string? FormatInput(JsonElement input) =>
        input.ValueKind == JsonValueKind.Object && !input.EnumerateObject().Any()
            ? null
            : JsonSerializer.Serialize(input, new JsonSerializerOptions { WriteIndented = true });
}
