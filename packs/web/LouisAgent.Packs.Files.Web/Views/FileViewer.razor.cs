using LouisAgent.Packs.Files.Web.Reading;
using LouisAgent.Web.Controls.Workspace;
using LouisAgent.Web.Scripts;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Packs.Files.Web.Views;

/// <summary>One open file with line numbers and highlighting, and the buttons to review or ask about it.</summary>
public partial class FileViewer : IAsyncDisposable
{
    private JsModule? _code;

    /// <summary>The turn's module (CL31): the one highlighter for a turn's blocks and for a whole file.</summary>
    private JsModule Code => _code ??= new JsModule(JS, FrameworkScripts.TurnView);

    /// <summary>The file open.</summary>
    [Parameter, EditorRequired] public WorkspaceFile File { get; set; } = default!;

    /// <summary>Whether the agent is busy, so the file can't be handed to it again yet.</summary>
    [Parameter] public bool Busy { get; set; }

    /// <summary>Asks the agent to review the file.</summary>
    [Parameter] public EventCallback OnReview { get; set; }

    /// <summary>Starts a question about the file.</summary>
    [Parameter] public EventCallback OnAsk { get; set; }

    /// <summary>Closes the file.</summary>
    [Parameter] public EventCallback OnClose { get; set; }

    private CodeView? _view;
    private WorkspaceFile? _renderedFile;
    private string _gutter = "";
    private string? _language;
    private int LineCount { get; set; }

    /// <summary>The language after the file's size, where the file's name says one.</summary>
    private string LanguagePart => _language is null ? "" : $" · {_language}";

    /// <summary>Counts the lines for the gutter, and works out the language from the file's name.</summary>
    protected override void OnParametersSet()
    {
        LineCount = File.Content.Length == 0 ? 0 : File.Content.TrimEnd('\n').Split('\n').Length;
        _gutter = string.Join('\n', Enumerable.Range(1, Math.Max(LineCount, 1)));
        _language = CodeLanguage.For(File.Name);
    }

    /// <summary>
    /// Hands a newly opened file to the turn's module to highlight in the code view's box; the same file isn't done
    /// twice.
    /// </summary>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (ReferenceEquals(_renderedFile, File) || _view is null) return;
        _renderedFile = File;
        await Code.InvokeVoidAsync("renderCode", _view.Element, File.Content, _language);
    }

    /// <summary>Lets the module go, if it was ever loaded.</summary>
    public ValueTask DisposeAsync() => _code?.DisposeAsync() ?? ValueTask.CompletedTask;
}
