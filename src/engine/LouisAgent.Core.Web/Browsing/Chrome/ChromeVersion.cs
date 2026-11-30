namespace LouisAgent.Core.Web.Browsing.Chrome;

/// <summary>What Chrome's <c>/json/version</c> answers that we read: where its DevTools WebSocket is.</summary>
/// <seealso href="https://chromedevtools.github.io/devtools-protocol/#endpoints">Chrome DevTools Protocol: HTTP endpoints</seealso>
internal sealed record ChromeVersion(string WebSocketDebuggerUrl);
