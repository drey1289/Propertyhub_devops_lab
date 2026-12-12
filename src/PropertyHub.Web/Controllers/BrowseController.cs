using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PropertyHub.Contracts;
using PropertyHub.Web.Models;
using PropertyHub.Web.Services;

namespace PropertyHub.Web.Controllers;

public sealed class BrowseController(PropertyHubClient api) : Controller
{
    [HttpGet("/browse")]
    public async Task<IActionResult> Index(PropertyFilters filters, CancellationToken ct)
    {
        var results = ModelState.IsValid
            ? await api.GetAsync<PropertyPage>("api/properties" + PropertyHubClient.Query(filters), ct)
            : null;
        return View(new BrowsePage(filters, results));
    }

    [HttpGet("/properties/{id:guid}")]
    public async Task<IActionResult> Detail(Guid id, CancellationToken ct) =>
        View(await FindProperty(id, ct));

    [HttpGet("/properties/{id:guid}/request")]
    public async Task<IActionResult> RequestDetails(Guid id, CancellationToken ct) =>
        View(new PropertyRequestPage(await FindProperty(id, ct), new() { Request = new() { WantDetails = true } }));

    [Authorize(Roles = Roles.Seeker), HttpPost("/properties/{id:guid}/request")]
    public Task<IActionResult> RequestDetails(Guid id, [Bind(Prefix = "Enquiry")] EnquiryInput enquiry, CancellationToken ct)
    {
        if (enquiry.Request is null)
            ModelState.AddModelError("Enquiry.Request", "Choose more details, a viewing, or both.");
        return SendEnquiry(id, enquiry, ct);
    }

    [HttpGet("/properties/{id:guid}/photos/{photoId:guid}")]
    public async Task<IActionResult> Photo(Guid id, Guid photoId, CancellationToken ct)
    {
        var photo = await api.GetPhotoAsync(id, photoId, ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(photo.Content, photo.ContentType);
    }

    [HttpGet("/properties/{id:guid}/video"), HttpHead("/properties/{id:guid}/video")]
    public async Task<IActionResult> Video(Guid id, CancellationToken ct)
    {
        await api.CopyVideoAsync(id, HttpContext, ct);
        return new EmptyResult();
    }

    [Authorize(Roles = Roles.Seeker), HttpPost("/properties/{id:guid}/enquiries")]
    public Task<IActionResult> Enquire(Guid id, EnquiryInput enquiry, CancellationToken ct) =>
        SendEnquiry(id, enquiry, ct);

    private async Task<IActionResult> SendEnquiry(Guid id, EnquiryInput enquiry, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await api.WriteAsync(HttpMethod.Post, $"api/properties/{id}/enquiries", enquiry, ct,
                    await HttpContext.GetTokenAsync("access_token"));
                TempData["Notice"] = "Your request was sent. The listing contact can reply to your account email.";
                return RedirectToAction(nameof(Detail), new { id });
            }
            catch (ApiException exception) when (exception.IsFormError)
            {
                foreach (var error in exception.Errors.DefaultIfEmpty("Your enquiry could not be sent. Please try again."))
                    ModelState.AddModelError("", error);
            }
        }

        enquiry.Request ??= new() { WantDetails = true };
        return View(nameof(RequestDetails), new PropertyRequestPage(await FindProperty(id, ct), enquiry));
    }

    private Task<PropertyDetail> FindProperty(Guid id, CancellationToken ct) =>
        api.GetAsync<PropertyDetail>($"api/properties/{id}", ct);
}
