using LouisAgent.Web.Text;
using Microsoft.AspNetCore.Components.Forms;

namespace LouisAgent.Web.Chats.Files;

/// <summary>Reads the text files a person picked into the next message, and turns away one that is too large.</summary>
/// <remarks>
/// Extract Class: reading a picked file has its own reason to change, so it stands apart from the runner, which keeps
/// the chat's life and shows what this says.
/// </remarks>
/// <seealso href="https://refactoring.com/catalog/extractClass.html">Fowler: Extract Class</seealso>
/// <param name="text">The app's words.</param>
/// <param name="maxBytes">The largest file it takes.</param>
public sealed class AttachmentReader(ChatText text, long maxBytes)
{
    /// <summary>The most files one pick may bring.</summary>
    private const int MaxFiles = 10;

    /// <summary>
    /// Adds each picked file to the attachments, and says which one was too large; nothing when all were taken.
    /// </summary>
    public async Task<string?> AddAsync(InputFileChangeEventArgs picked, List<Attachment> attachments)
    {
        string? refusal = null;
        foreach (var file in picked.GetMultipleFiles(MaxFiles))
        {
            if (file.Size > maxBytes)
            {
                refusal = string.Format(text.AttachmentTooLarge, file.Name);
                continue;
            }

            using var reader = new StreamReader(file.OpenReadStream(maxBytes));
            attachments.Add(new Attachment(file.Name, await reader.ReadToEndAsync()));
        }

        return refusal;
    }
}
