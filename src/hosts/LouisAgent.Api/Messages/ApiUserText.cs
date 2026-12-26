using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Messages.Holes.Admin;
using LouisAgent.Api.Messages.Holes.Budgets;
using LouisAgent.Api.Messages.Holes.Door;
using LouisAgent.Api.Messages.Holes.Feeds;
using LouisAgent.Api.Messages.Holes.Files;
using LouisAgent.Api.Messages.Holes.Pairs;
using LouisAgent.Api.Messages.Holes.Replay;
using LouisAgent.Api.Messages.Holes.Routes;
using LouisAgent.Api.Messages.Holes.Screens;
using LouisAgent.Api.Messages.Holes.Sessions;
using LouisAgent.Api.Messages.Holes.Turns;
using LouisAgent.Api.Messages.Holes.Workspace;

namespace LouisAgent.Api.Messages;

/// <summary>
/// What the API answers its clients and the web app: why a request was refused, and what was not found. The git tabs'
/// answers are <see cref="ApiGitText"/>.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0009-message-text-as-enum-templates.md">ADR 0009: message text as enum templates</seealso>
public enum ApiUserText
{
    [Description("{Name} is larger than {Max}.")]
    [Holes(typeof(FileTooLargeHoles))]
    FileTooLarge,

    [Description("{Name} is a binary file.")]
    [Holes(typeof(BinaryFileHoles))]
    BinaryFile,

    [Description("'{Tag}' must be at most {Max} printable characters.")]
    [Holes(typeof(InvalidTagHoles))]
    InvalidTag,

    [Description("'cause' is for the host's own messages: a visitor's message carries none.")]
    VisitorCause,

    [Description("Unknown time zone '{TimeZone}'. Use an IANA name, e.g. Africa/Johannesburg.")]
    [Holes(typeof(UnknownTimeZoneHoles))]
    UnknownTimeZone,

    [Description("Missing or invalid API key (x-api-key or Authorization: Bearer).")]
    InvalidApiKey,

    [Description("""
                 This API runs without a key, so it answers only this machine, as localhost or a loopback address. Set Api:ApiKey to reach it any other way.
                 """)]
    OnlyThisMachine,

    [Description("This API has no route /v1/{Path}.")]
    [Holes(typeof(UnknownRouteHoles))]
    UnknownRoute,

    [Description("No price table loaded: set Agent:PricesFile or Agent:PricesUrl.")]
    NoPriceTable,

    [Description("No exchange rates loaded: Agent:RatesUrl couldn't be used and Agent:RatesFile is unset.")]
    NoRates,

    [Description("No feed '{Name}' here; GET /v1/feeds lists the ones there are.")]
    [Holes(typeof(UnknownFeedHoles))]
    UnknownFeed,

    [Description("The feed '{Name}' has no item '{Id}'.")]
    [Holes(typeof(UnknownFeedItemHoles))]
    UnknownFeedItem,

    [Description("No upload '{Name}' here; GET /v1/admin/imports lists the ones there are.")]
    [Holes(typeof(UnknownImportHoles))]
    UnknownImport,

    [Description("No screen '{Name}' here; GET /v1/admin/screens lists the ones there are.")]
    [Holes(typeof(UnknownScreenHoles))]
    UnknownScreen,

    [Description("The screen '{Name}' has no action '{Action}'; GET /v1/admin/screens lists what each can do.")]
    [Holes(typeof(UnknownScreenActionHoles))]
    UnknownScreenAction,

    [Description("'{Action}' acts on a row, so it needs a row_id.")]
    [Holes(typeof(ScreenActionNeedsRowHoles))]
    ScreenActionNeedsRow,

    [Description("The screen '{Name}' has no row '{Row}'.")]
    [Holes(typeof(UnknownScreenRowHoles))]
    UnknownScreenRow,

    [Description("Send the files to upload: 'files', each with its 'slot', 'file_name' and 'content'.")]
    ImportNoFiles,

    [Description("The files come to {Size}; an upload takes at most {Max}.")]
    [Holes(typeof(ImportTooLargeHoles))]
    ImportTooLarge,

    [Description("Send a non-empty 'message' and/or 'attachments'.")]
    EmptyMessage,

    [Description("Every attachment needs a 'name'.")]
    AttachmentUnnamed,

    [Description("This session is still answering a message; wait for it or POST /v1/sessions/{Id}/cancel.")]
    [Holes(typeof(SessionBusyHoles))]
    SessionBusy,

    [Description("Unknown session: {Id}")]
    [Holes(typeof(UnknownSessionHoles))]
    UnknownSession,

    [Description("This chat can't be opened right now. It is kept, so please try again later.")]
    ChatNotOpenedNow,

    [Description("This chat can't be opened right now. Please try again later.")]
    NewChatNotOpened,

    [Description("Pass the file's workspace-relative 'path'.")]
    PathRequired,

    [Description("No folder at '{Path}'.")]
    [Holes(typeof(NoFolderHoles))]
    NoFolder,

    [Description("No file at '{Path}'.")]
    [Holes(typeof(NoFileHoles))]
    NoFile,

    [Description("Secret files (.env, keys, certificates) can't be opened.")]
    SecretFileHidden,

    [Description("""
                 The admin portal is closed: set Api:Admin:Key (or Api:ApiKey) in the host's settings and restart it.
                 """)]
    AdminClosed,

    [Description("No run in progress.")] NoBenchmarkRun,

    [Description("No stored run '{Id}'.")] NoStoredRun,

    [Description("Unknown stream format '{Format}'. Use one of: {Supported}.")]
    [Holes(typeof(UnknownStreamFormatHoles))]
    UnknownStreamFormat,

    [Description("Name a session's model with both 'model' and 'effort', the effort one of: {Efforts}.")]
    [Holes(typeof(PairUnreadableHoles))]
    PairUnreadable,

    [Description("""
        Only the operator, with the API key, may open a chat of their own on a pair other than the host's default. Leave out 'model' and 'effort', or name the default: {DefaultPair}.
        """)]
    [Holes(typeof(PairNeedsTheOperatorHoles))]
    PairNeedsTheOperator,

    [Description("""
        An open identity runs on a pair other than the host's default only in an eval run: send its 'run' tag with the key. Without one, leave out 'model' and 'effort', or name the default: {DefaultPair}.
        """)]
    [Holes(typeof(PairNeedsARunHoles))]
    PairNeedsARun,

    [Description("'{Name}' is a file of kind '{Kind}', which a model can't read. Send one of: {Supported}.")]
    [Holes(typeof(UnknownFileKindHoles))]
    UnknownFileKind,

    [Description("'{Name}' is {Size}; a file may be at most {Max}.")]
    [Holes(typeof(SessionFileTooLargeHoles))]
    SessionFileTooLarge,

    [Description("'{Name}' would take this chat's files to {Size}; a chat keeps at most {Max} of files.")]
    [Holes(typeof(SessionFilesFullHoles))]
    SessionFilesFull,

    [Description(
        "'replay' is only for an eval session: send a 'run' tag with it. A live chat is never recorded or replayed.")]
    ReplayNeedsRunTag,

    [Description("Unknown replay.web '{Value}'. Use one of: {Supported}.")]
    [Holes(typeof(UnknownReplayWebHoles))]
    UnknownReplayWeb,

    [Description("""
                 replay.model is only for web 'replay': the model's answers are replayed from a recording, so send replay.web 'replay' with it (and 'of').
                 """)]
    ReplayModelNeedsReplay,

    [Description("""
                 This instance keeps no recordings, so it can't record or replay web pages: its replay folder isn't set in the Agent settings.
                 """)]
    ReplayNoRecordings,

    [Description("replay.web 'replay' needs 'of': the recorded trial to read its pages from.")]
    ReplayNeedsOf,

    [Description("""
                 The guide answers {Cap} conversations a day from one address, and this address has had them. Try again tomorrow, or sign in.
                 """)]
    [Holes(typeof(OpenDoorCapReachedHoles))]
    OpenDoorCapReached,

    [Description("This chat has reached its {Limit} messages. Start a new chat to carry on.")]
    [Holes(typeof(VisitorChatFullHoles))]
    VisitorChatFull,

    [Description("That message is too long for this chat. Send a shorter one.")]
    VisitorMessageTooLong,

    [Description("'{Day}' isn't a day. Use yyyy-MM-dd, e.g. 2026-11-12, or leave it out for today.")]
    [Holes(typeof(UnknownDayHoles))]
    UnknownDay,

    [Description("""
                 Sorry, something went wrong on our side and this answer didn't come through. Please try again in a minute.
                 """)]
    TurnFailed,

    [Description("Sorry, this answer stopped before it could give you your next choices. Please ask again.")]
    EndingMissing,

    [Description("This agent has reached its usage limit and can't answer until {Resumes}. Please come back then.")]
    [Holes(typeof(AccountLimitUntilHoles))]
    AccountLimitUntil,

    [Description("This agent has reached its usage limit and can't answer until its owner raises it.")]
    AccountLimitUntilRaised,

    [Description("""
                 This agent has reached its spending limit for now and can't answer until {Opens}. Please come back then.
                 """)]
    [Holes(typeof(BudgetReachedUntilHoles))]
    BudgetReachedUntil,

    [Description("This chat has reached its spending limit, so the agent can't answer any more here.")]
    BudgetReachedInThisChat,

    [Description("""
                 This chat has reached its spending limit.
                 We've asked the site's owner for more, and you can go on here once they agree.
                 """)]
    BudgetAskedTheOwner,

    [Description("This chat has reached its spending limit. Go on to give it one more of its limit.")]
    BudgetGoOnHere,

    [Description("You've used {Percent}% of today's spending limit.")]
    [Holes(typeof(BudgetWarnedTodayHoles))]
    BudgetWarnedToday,

    [Description("This chat has used {Percent}% of its spending limit.")]
    [Holes(typeof(BudgetWarnedInThisChatHoles))]
    BudgetWarnedInThisChat,

    [Description("A peer session operation requires a host key and UUID.")]
    PeerOperationInvalid,

    [Description("The peer session operation was cancelled.")]
    PeerOperationCancelled,

    [Description("The peer session operation id belongs to a different request.")]
    PeerOperationConflict,

    [Description("Too many peer session operations are retained.")]
    PeerOperationsFull,
}
