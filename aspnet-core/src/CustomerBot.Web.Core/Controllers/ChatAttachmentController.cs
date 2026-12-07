using System;
using System.Threading.Tasks;
using CustomerBot.Chat.Attachments;
using CustomerBot.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CustomerBot.Web.Controllers;

[Authorize]
[Route("api/chat-attachments")]
public class ChatAttachmentController : CustomerBotControllerBase
{
    private readonly IChatAttachmentDownloadService _downloadService;

    public ChatAttachmentController(IChatAttachmentDownloadService downloadService)
    {
        _downloadService = downloadService;
    }

    [HttpGet("{id:guid}/download")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Download(Guid id, [FromQuery] bool download = true)
    {
        var attachment = await _downloadService.OpenReadAsync(id);

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Cache-Control"] = "private, no-store";

        // No download filename means the browser may render supported image types inline.
        var result = File(attachment.Content, attachment.ContentType, enableRangeProcessing: true);
        if (download)
            result.FileDownloadName = attachment.FileName;
        return result;
    }
}
