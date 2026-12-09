# FX399 workspace reads on a verified handle

On `29d1b8d05`, ordinary Linux files passed through all four read tools. Each tool exceeded a two-second deadline when its input was a FIFO with no writer. Both full reads check size by path before opening. Both searches eventually call `WorkspaceWalk.ReadLines`, which checks for links immediately before reopening the path.

Use one shared boundary reader in `LouisAgent.Abstractions`. Linux opens relative to the root directory handle with `openat2`, refuses symlinks, and uses a nonblocking open. It checks the returned descriptor with `statx`. Windows opens each component relative to its parent directory handle with reparse traversal disabled, holds the directory handles until the file is opened, and checks the returned handle for a regular disk file. Both use the validated handle for size and content. Unsupported platforms and unavailable primitives fail closed.

`DocsTools.ReadDoc` and `WorkspaceFileTools.ReadWorkspaceFile` retain their existing refusal, missing and oversized responses. Both searches retain their selection rules and skip ineligible files. The audit link checks and write paths keep their existing policies.

1. Exercise all four entry points with normal, linked and FIFO paths. Use Linux process deadlines for the FIFO tests and verify the native Windows path separately.
2. Add the shared opener and connect the four callers. Check size on the opened file and keep search line numbers and full-read encoding behavior.
3. Update the workspace safety documentation and work log. Run focused integration tests, record the OS and filesystem covered, then review the boundary on the exact PR head.

The Linux ABI and Windows NT API are documented by the Linux manual and Microsoft. No runtime package is required. The fix is done when the Linux tests prove ordinary files still read, links are refused and FIFO reads return promptly, the Windows backend has direct coverage, and the grouped PR merges.
