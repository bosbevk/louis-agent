using LouisAgent.Web.Chats;
using LouisAgent.Web.Text.Approvals;

namespace LouisAgent.Web.Text;

/// <summary>
/// The words the shared chat components show (TurnView, BlocksView, DelegationCard, CurrencySwitcher), so each app can
/// show them in its own language. English by default; a site registers its own copy.
/// Templates use numbered holes for <see cref="string.Format(string, object?[])"/>.
/// </summary>
public sealed record ChatText
{
    public string Thinking { get; init; } = "Thinking…";
    public string ThoughtFor { get; init; } = "Thought for {0}s";
    public string Input { get; init; } = "Input";
    public string Result { get; init; } = "Result";
    public string Processing { get; init; } = "PROCESSING";

    /// <summary>What a running subagent is doing, per role, in place of processing; none by default.</summary>
    public IReadOnlyDictionary<string, RolePhases> RolePhases { get; init; } = new Dictionary<string, RolePhases>();

    public string Stopped { get; init; } = "Stopped";

    /// <summary>The words of the card that asks about a call the agent wants to make.</summary>
    public ApprovalText Approvals { get; init; } = new();

    /// <summary>
    /// The line in the guide's chat while the business it asked answers in its own window.
    /// </summary>
    public string AnswersInItsWindow { get; init; } = "The answer is in the business's window.";

    /// <summary>The tag on the choice the agent suggests, among the cards it offers.</summary>
    public string Suggested { get; init; } = "Suggested";

    /// <summary>
    /// The chip over the guide's box while a piece of the page is selected; {0} its heading.
    /// </summary>
    public string AboutPiece { get; init; } = "About: {0}";

    /// <summary>What a picked piece asks the guide; {0} its heading.</summary>
    public string ExplainPiece { get; init; } = "Tell me about \"{0}\".";

    /// <summary>The button on a code listing that asks the site's agent about its code.</summary>
    public string AskCode { get; init; } = "Ask";

    /// <summary>
    /// What a code listing's Ask puts to the agent; {0} its file or language, {1} its language, {2} the code.
    /// </summary>
    public string ExplainCode { get; init; } = "Explain the code in {0}, line by line.\n\n```{1}\n{2}\n```";

    /// <summary>The chip's close button, read aloud: the piece is let go.</summary>
    public string ClosePiece { get; init; } = "Stop asking about this";

    /// <summary>The orb's press on the bar, for a screen reader: it opens the box to ask in.</summary>
    public string OpenTheBar { get; init; } = "Ask the guide";

    /// <summary>A piece's tag under the pointer: it can be asked about.</summary>
    public string PieceAsk { get; init; } = "Ask about this";

    /// <summary>A piece's tag once the visitor picked it.</summary>
    public string PiecePicked { get; init; } = "You picked this";

    /// <summary>A piece's tag while the agent shows it.</summary>
    public string PieceShown { get; init; } = "Agent shows this";

    /// <summary>The look switch's group of themes, read aloud.</summary>
    public string LookTheme { get; init; } = "Theme";

    /// <summary>The look switch's group of styles, read aloud.</summary>
    public string LookStyle { get; init; } = "Style";

    /// <summary>The dark style, on its button.</summary>
    public string StyleDark { get; init; } = "Dark";

    /// <summary>The light style, on its button.</summary>
    public string StyleLight { get; init; } = "Light";

    /// <summary>The button under a form the agent asks with.</summary>
    public string Send { get; init; } = "Send";

    public string DelegatedTo { get; init; } = "Delegated to";

    /// <summary>A lookup agent's card and Werk line: the subagent handed one page to it.</summary>
    public string LookupLabel { get; init; } = "Lookup agent";

    /// <summary>Between a lookup agent's address and its model: "acme.lookup on ollama".</summary>
    public string OnModel { get; init; } = "on";

    public string Subagent { get; init; } = "subagent";
    public string Task { get; init; } = "Task";
    public string Working { get; init; } = "Working";
    public string Work { get; init; } = "Work";
    public string Done { get; init; } = "Done";
    public string Failed { get; init; } = "Failed";
    public string Starting { get; init; } = "Starting";
    public string ToolCallOne { get; init; } = "tool call";
    public string ToolCallMany { get; init; } = "tool calls";
    public string ThoughtOne { get; init; } = "thought";
    public string ThoughtMany { get; init; } = "thoughts";

    /// <summary>A chat's title when its first message is empty and no attachment names it (W2: ChatRunner).</summary>
    public string NewChat { get; init; } = "New chat";

    /// <summary>The button under a full chat's last message, which leaves it for a new one.</summary>
    public string StartANewChat { get; init; } = "Start a new chat";

    public string AddFavourite { get; init; } = "Add to favourites";
    public string RemoveFavourite { get; init; } = "Remove from favourites";
    public string Share { get; init; } = "Share";
    public string Rename { get; init; } = "Rename";
    public string Archive { get; init; } = "Archive";
    public string Unarchive { get; init; } = "Take out of archive";
    public string Delete { get; init; } = "Delete";
    public string NewName { get; init; } = "New name";

    /// <summary>{0} is the chat's title.</summary>
    public string MoreFor { get; init; } = "More for {0}";

    public string SearchChats { get; init; } = "Search chats";
    public string SearchPlaceholder { get; init; } = "Search chats…";

    /// <summary>{0} is what was typed.</summary>
    public string NoChatsFor { get; init; } = "No chats for \"{0}\".";

    public string Recent { get; init; } = "Recent";
    public string Chats { get; init; } = "Chats";
    public string Archived { get; init; } = "Archived";
    public string SearchChoose { get; init; } = "choose";
    public string SearchOpen { get; init; } = "open";

    public string HideSidebar { get; init; } = "Hide the sidebar";

    /// <summary>A notice's closing button, read aloud.</summary>
    public string Close { get; init; } = "Close";

    public string CloseMenu { get; init; } = "Close the menu";
    public string OpenMenu { get; init; } = "Open the menu";
    public string ResizeSidebar { get; init; } = "Drag to change the width · double-click to reset";
    public string ChatNotSaved { get; init; } = "That chat isn't saved in this browser.";
    public string Copied { get; init; } = "Copied.";
    public string CopyFailed { get; init; } = "Couldn't copy.";

    /// <summary>{0} is what's coming.</summary>
    public string ComingSoon { get; init; } = "{0}: coming soon.";

    public string Favourites { get; init; } = "Favourites";
    public string Projects { get; init; } = "Projects";
    public string NewProject { get; init; } = "New project";
    public string Settings { get; init; } = "Settings";
    public string ApiKey { get; init; } = "API key";
    public string ApiKeyHint { get; init; } = "only if Api:ApiKey is set";
    public string Location { get; init; } = "Location";
    public string LocationExample { get; init; } = "e.g. Cape Town";
    public string Locating { get; init; } = "Finding…";
    public string UseMyLocation { get; init; } = "Use my location";

    /// <summary>{0} is the place.</summary>
    public string LocationFound { get; init; } = "Location: {0}";

    public string LocationUnknown { get; init; } = "Couldn't find your location.";
    public string LocationNoBrowser { get; init; } = "This browser can't give your location.";
    public string LocationDenied { get; init; } = "You didn't give permission for your location.";
    public string LocationNotNamed { get; init; } = "OpenStreetMap couldn't name the place.";
    public string LocationUnreachable { get; init; } = "Couldn't reach OpenStreetMap.";

    /// <summary>The languages OpenStreetMap names a place in, as a browser's language list.</summary>
    public string PlaceLanguages { get; init; } = "en";

    public string Names { get; init; } = "Names";
    public string ShowMotion { get; init; } = "Show animations although my system asks for less";
    public string SystemAsksNoLess { get; init; } = " (your system doesn't ask for less)";

    public string ShowSidebar { get; init; } = "Show the sidebar";
    public string MoreForThisChat { get; init; } = "More for this chat";
    public string ToggleWork { get; init; } = "Show or hide the work panel";
    public string ShowWork { get; init; } = "Show the work panel";

    public string Credits { get; init; } = "Credits";

    /// <summary>{0} is this month's cost.</summary>
    public string CreditsTitle { get; init; } = "Credits and usage: {0} this month";

    public string CreditsHeading { get; init; } = "Credits · pay as you go";
    public string ThisChat { get; init; } = "This chat";
    public string ThisMonth { get; init; } = "This month";
    public string ChatOne { get; init; } = "chat";
    public string ChatMany { get; init; } = "chats";

    public string CreditsNote { get; init; } =
        "No subscription: you pay only for the questions you ask, subagents included. From the chats in this browser.";

    public string BuyCredits { get; init; } = "Buy credits";

    public string Language { get; init; } = "Language";

    public string Profile { get; init; } = "Profile";
    public string GuestInitial { get; init; } = "G";
    public string Guest { get; init; } = "Guest";
    public string LocalOnly { get; init; } = "Local to this browser";
    public string Theme { get; init; } = "Theme";
    public string ThemeDark { get; init; } = "Dark";
    public string ThemeLight { get; init; } = "Light";
    public string ThemeLightSoon { get; init; } = "The light theme";
    public string ThemeAuto { get; init; } = "Automatic (system)";
    public string ThemeAutoSoon { get; init; } = "An automatic theme";
    public string SignOut { get; init; } = "Sign out";

    public string ChatEnded { get; init; } = "This chat ended when the API restarted - start a new chat";
    public string AskAnything { get; init; } = "Ask anything…";
    public string SendTitle { get; init; } = "Send (Enter)";
    public string StopTitle { get; init; } = "Stop";

    /// <summary>What the agent bar says while the agent's words arrive.</summary>
    public string AgentSpeaking { get; init; } = "Answering…";

    /// <summary>What the agent bar says while the agent shows a place on the page.</summary>
    public string AgentShowing { get; init; } = "Showing you the place…";

    /// <summary>The last word among the agent bar's chips: the box is there too.</summary>
    public string OrTypeYourOwn { get; init; } = "or type your own";

    /// <summary>Under the agent's caption, the way into the box.</summary>
    public string OrAskAnything { get; init; } = "Or ask me anything, in your own words";

    /// <summary>
    /// The caption's button that turns it over to how the answer was made, and its back's title.
    /// </summary>
    public string HowIDidThat { get; init; } = "How I did that";

    /// <summary>The button on the caption's back that turns it to the answer again.</summary>
    public string BackToTheAnswer { get; init; } = "Back to the answer";

    /// <summary>Beside the back's title: whose numbers these are.</summary>
    public string MeasuredByTheFramework { get; init; } = "measured by the framework";

    /// <summary>A time in seconds, as the caption's back writes it; {0} the number.</summary>
    public string Seconds { get; init; } = "{0}s";

    /// <summary>Under the back's figures: the time it thought, and what the answer cost.</summary>
    public string WorkThinking { get; init; } = "thinking";

    public string WorkThisAnswer { get; init; } = "this answer";

    /// <summary>Under the tokens an answer wrote, alone or with what it read from the cache, {0}.</summary>
    public string WorkTokensOut { get; init; } = "tokens out";

    public string WorkTokensOutCached { get; init; } = "tokens out, {0} cached";

    /// <summary>The caption's close button, read aloud and as its tip: the answer is put away.</summary>
    public string CloseCaption { get; init; } = "Put this answer away";

    /// <summary>The words of the whole talk over the agent's bar, and the visitor's day at its foot.</summary>
    public TalkText Talk { get; init; } = new();

    /// <summary>A chat window folds to its head.</summary>
    public string Minimise { get; init; } = "Minimise";

    /// <summary>A chat window spreads wide.</summary>
    public string Maximise { get; init; } = "Maximise";

    /// <summary>A minimised or maximised chat window goes back as it came.</summary>
    public string Restore { get; init; } = "Restore";

    public string AddToMessage { get; init; } = "Add";
    public string UploadFile { get; init; } = "Upload a file";
    public string AddScreenshot { get; init; } = "Add a screenshot";
    public string ScreenshotsSoon { get; init; } = "Screenshots";
    public string Tools { get; init; } = "Tools";
    public string SearchWeb { get; init; } = "Search the web";
    public string SearchWebDraft { get; init; } = "Search online: ";
    public string ReadFile { get; init; } = "Read a file";
    public string ReadFileDraft { get; init; } = "Read the file ";
    public string CreateImage { get; init; } = "Create an image";
    public string DeepResearch { get; init; } = "Deep research";
    public string ThinkLonger { get; init; } = "Think longer";
    public string Model { get; init; } = "Model";
    public string ServerModel { get; init; } = "The server's model";
    public string OtherModels { get; init; } = "Other models…";
    public string OtherModelsSoon { get; init; } = "Other models";
    public string VoiceMessage { get; init; } = "Voice message";
    public string VoiceMessagesSoon { get; init; } = "Voice messages";

    public string Copy { get; init; } = "Copy";
    public string EditMessage { get; init; } = "Edit the message";
    public string EditSoon { get; init; } = "Editing";
    public string CopyAnswer { get; init; } = "Copy the answer";
    public string TryAgain { get; init; } = "Try again";
    public string GoodAnswer { get; init; } = "Good answer";
    public string BadAnswer { get; init; } = "Bad answer";
    public string FeedbackSoon { get; init; } = "Feedback";
    public string ShowSources { get; init; } = "Show the sources in the work panel";
    public string SourceOne { get; init; } = "source";
    public string SourceMany { get; init; } = "sources";

    public string HideWork { get; init; } = "Hide the work panel";
    public string CloseWork { get; init; } = "Close the work panel";
    public string NoWorkYet { get; init; } = "No work yet";

    public string WorkEmpty { get; init; } =
        "When a task is handed over, you see the subagent's steps, tools and cost here, as it happens.";

    public string StepsLabel { get; init; } = "Steps";
    public string Requests { get; init; } = "requests";
    public string Cost { get; init; } = "Cost";
    public string Sources { get; init; } = "Sources";
    public string OwnCost { get; init; } = "This chat";
    public string Subagents { get; init; } = "Subagents";


    /// <summary>The page's notices and a turn's errors, as the pages wrote them. {0} is the file's name.</summary>
    public string AttachmentTooLarge { get; init; } = "{0} is larger than 1 MB and was not attached.";

    public string SessionGone { get; init; } =
        "This chat's session no longer exists on the server (the API was restarted). Start a new chat to continue.";

    /// <summary>
    /// A refused turn: on a site with accounts a person signs in; on one without, a key in the sidebar works.
    /// </summary>
    public string NeedsKey { get; init; } =
        "The API said no. Sign in, or, on a site without accounts, enter the host's Api:ApiKey under API key in the sidebar.";

    public string StillAnswering { get; init; } = "This chat is still answering; wait for it or press Stop.";

    /// <summary>
    /// A turn whose stream closed before its end. {0} is how many seconds it ran.
    /// </summary>
    public string AnswerCutShort { get; init; } =
        "The answer stopped after {0} seconds, before it finished, because the connection to the agent closed. " +
        "The agent may still be working, so if your next message is refused, wait a moment and send it again.";

    public string ApiUnreachable { get; init; } = "Can't reach the agent API. Is the api container running?";

    /// <summary>A chat at its spending limit that was refused going on, as when nobody has agreed yet.</summary>
    public string CantGoOnYet { get; init; } = "This chat can't go on yet.";

    /// <summary>The button that carries the answer on past a spending limit the chat may now go past.</summary>
    public string GoOn { get; init; } = "Go on";

    /// <summary>The quiet line under a visitor's chat at its limit while the site's owner hasn't answered.</summary>
    public string WaitingForTheOwner { get; init; } = "Waiting for the site's owner to answer.";

    /// <summary>The line under a visitor's chat the site's owner kept at its limit.</summary>
    public string NotThisTime { get; init; } = "Not this time. The site's owner kept this chat at its limit.";

    public string Currency { get; init; } = "Currency";
    public string AsCharged { get; init; } = "As charged";

    /// <summary>{0} the base currency, {1} the rate, {2} the shown currency, {3} the rates' date.</summary>
    public string ConvertedAt { get; init; } = "1 {0} = {1} {2} on {3}; the ledger keeps what was charged";

    /// <summary>"tokens out, 37k cached" in this language, or "tokens out" when nothing came from the cache.</summary>
    public string TokensOut(string? cached) =>
        cached is null ? WorkTokensOut : string.Format(WorkTokensOutCached, cached);

    /// <summary>"3 tool calls, 1 thought" in this language.</summary>
    public string Steps(int tools, int thoughts) =>
        $"{tools} {(tools == 1 ? ToolCallOne : ToolCallMany)}, {thoughts} {(thoughts == 1 ? ThoughtOne : ThoughtMany)}";
}
