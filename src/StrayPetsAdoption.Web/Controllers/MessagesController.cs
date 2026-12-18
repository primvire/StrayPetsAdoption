using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StrayPetsAdoption.Web.Hosting;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.Chat;
using StrayPetsAdoption.Web.ViewModels.Messages;

namespace StrayPetsAdoption.Web.Controllers;

/// <summary>
/// Post-adoption chat and the inbox. The service decides access; this controller only turns its answers into pages
/// and JSON. Every response is private and never cached.
/// </summary>
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class MessagesController(
    IChatService chat,
    IAdoptionUpdateService? updates = null,
    ICallSignalingBroker? calls = null) : Controller
{
    // Above the 25 MB video limit, so a slightly larger file receives the video-size error instead of HTTP 413.
    private const long MaxSendBytes = 30 * 1024 * 1024;

    private string UserId => User.GetUserId()!;

    private bool IsAdmin => User.IsInRole(AppRoles.Admin);

    [HttpGet("/messages")]
    public async Task<IActionResult> Index(string? search, string? show, int pageNumber = 1)
    {
        var unreadOnly = string.Equals(show, "unread", StringComparison.OrdinalIgnoreCase);
        return View(new InboxViewModel(await chat.InboxAsync(UserId, search, unreadOnly, pageNumber), search, unreadOnly));
    }

    [HttpGet("/messages/{id:int}")]
    public async Task<IActionResult> Conversation(int id, long? beforeId = null)
    {
        var thread = await chat.OpenAsync(id, UserId, IsAdmin);
        if (thread is null)
        {
            return NotFound();
        }

        var page = await chat.GetPageAsync(id, UserId, IsAdmin, beforeId) ?? new ChatMessagePage([], false);
        if (thread.Access != ChatAccess.AdminReadOnly)
        {
            await chat.MarkReadAsync(id, UserId);
        }

        var postUpdates = updates is null ? [] : await updates.ListAsync(id, UserId, IsAdmin) ?? [];
        return View(new ConversationViewModel(thread, page.Messages, page.HasOlder, beforeId, postUpdates));
    }

    /// <summary>Loads an earlier page of messages strictly before <paramref name="beforeId"/>.</summary>
    [HttpGet("/messages/{id:int}/older")]
    public async Task<IActionResult> Older(int id, long beforeId)
    {
        var page = await chat.GetPageAsync(id, UserId, IsAdmin, beforeId);
        if (page is null)
        {
            return NotFound();
        }

        return Json(new { messages = page.Messages, hasOlder = page.HasOlder });
    }

    /// <summary>Polled by the page while it is visible: messages after <paramref name="after"/>, and what was seen.</summary>
    [HttpGet("/messages/{id:int}/poll")]
    public async Task<IActionResult> Poll(int id, long after = 0)
    {
        var messages = await chat.GetMessagesAsync(id, UserId, IsAdmin, after);
        if (messages is null)
        {
            return NotFound();
        }

        var thread = await chat.OpenAsync(id, UserId, IsAdmin);
        return Json(new { messages, canSend = thread?.CanSend == true, seenUpTo = await chat.SeenUpToAsync(id, UserId) });
    }

    [HttpPost("/messages/{id:int}/send"), RequestSizeLimit(MaxSendBytes), EnableRateLimiting(AuthRateLimiting.ChatPolicyName)]
    public async Task<IActionResult> Send(int id, SendMessageForm form)
    {
        var result = ModelState.IsValid
            ? await chat.SendAsync(id, UserId, form.Body, form.Photo, form.ClientMessageId, form.Video)
            : ChatSendResult.Invalid(ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage);

        if (WantsJson)
        {
            return result.Status switch
            {
                ChatSendStatus.Sent or ChatSendStatus.Duplicate => Json(new { message = result.Message }),
                ChatSendStatus.NotAllowed => StatusCode(StatusCodes.Status403Forbidden, new { error = result.Error }),
                _ => BadRequest(new { error = result.Error }),
            };
        }

        // Without JavaScript the form posts normally and the page reloads.
        if (result.Status == ChatSendStatus.NotAllowed)
        {
            return NotFound();
        }

        if (result.Error is not null)
        {
            TempData[TempDataKeys.StatusMessage] = result.Error;
        }

        return RedirectToAction(nameof(Conversation), new { id });
    }

    [HttpPost("/messages/{id:int}/read")]
    public async Task<IActionResult> Read(int id) => Json(new { marked = await chat.MarkReadAsync(id, UserId) });

    [HttpPost("/messages/{id:int}/updates"), RequestSizeLimit(MaxSendBytes), EnableRateLimiting(AuthRateLimiting.ChatPolicyName)]
    public async Task<IActionResult> PostUpdate(int id, AdoptionMilestone milestone, string? note, IFormFile? photo)
    {
        if (updates is null)
        {
            return NotFound();
        }

        var result = await updates.PostAsync(id, UserId, milestone, note, photo);
        if (result.Status == AdoptionUpdateStatus.NotAllowed)
        {
            return NotFound();
        }

        TempData[TempDataKeys.StatusMessage] = result.Status == AdoptionUpdateStatus.Posted
            ? "Post-adoption update shared."
            : result.Error ?? "Could not share the update.";
        return Redirect($"{Url.Action(nameof(Conversation), new { id })}#updates");
    }

    /// <summary>A chat photo, only for the conversation's participants and administrators.</summary>
    [HttpGet("/messages/photo/{fileName}")]
    public async Task<IActionResult> Photo(string fileName)
    {
        var path = await chat.FindPhotoFileAsync(fileName, UserId, IsAdmin);
        if (path is null || !System.IO.File.Exists(path))
        {
            return NotFound();
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        var contentType = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "image/jpeg",
        };
        return PhysicalFile(path, contentType);
    }

    /// <summary>A chat video, only for the conversation's participants and administrators (supports range seeking).</summary>
    [HttpGet("/messages/video/{fileName}")]
    public async Task<IActionResult> Video(string fileName)
    {
        var path = await chat.FindVideoFileAsync(fileName, UserId, IsAdmin);
        if (path is null || !System.IO.File.Exists(path))
        {
            return NotFound();
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        var contentType = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".webm" => "video/webm",
            ".mov" => "video/quicktime",
            _ => "video/mp4",
        };
        return PhysicalFile(path, contentType, enableRangeProcessing: true);
    }

    /// <summary>HTTP fallback for sending a WebRTC call signal when WebSockets are unavailable.</summary>
    [HttpPost("/messages/{id:int}/call/signal"), EnableRateLimiting(AuthRateLimiting.CallSignalPolicyName)]
    public async Task<IActionResult> CallSignal(int id, [FromBody] CallSignalInput input)
    {
        if (calls is null || !calls.IsAllowedType(input.Type))
        {
            return BadRequest(new { error = "Invalid call signal." });
        }

        var thread = await chat.OpenAsync(id, UserId, viewerIsAdmin: false);
        if (thread is not { CanSend: true })
        {
            return Forbid();
        }

        var senderName = thread.ViewerId == thread.Adopter.Id ? thread.Adopter.DisplayName : thread.Rescuer.DisplayName;
        var envelope = await calls.PublishAsync(
            id,
            UserId,
            senderName,
            thread.Counterpart.Id,
            input.Type,
            input.CallType,
            input.Payload,
            HttpContext.RequestAborted);
        return envelope is null
            ? BadRequest(new { error = "Signal payload too large." })
            : Json(new { sequence = envelope.Sequence });
    }

    /// <summary>HTTP fallback for receiving WebRTC call signals when WebSockets are unavailable.</summary>
    [HttpGet("/messages/{id:int}/call/poll")]
    public async Task<IActionResult> CallPoll(int id, long after = 0)
    {
        if (calls is null)
        {
            return Json(new { signals = Array.Empty<CallSignalEnvelope>() });
        }

        var thread = await chat.OpenAsync(id, UserId, viewerIsAdmin: false);
        if (thread is not { CanSend: true })
        {
            return Forbid();
        }

        return Json(new { signals = calls.DrainSignals(id, UserId, after) });
    }

    private bool WantsJson => Request.Headers.Accept.Any(a => a?.Contains("application/json") == true);
}

public record CallSignalInput(string Type, string? CallType = null, string? Payload = null);
