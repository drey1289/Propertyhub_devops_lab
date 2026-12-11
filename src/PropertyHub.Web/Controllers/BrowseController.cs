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
        View(new DetailPage(await api.GetAsync<PropertyDetail>($"api/properties/{id}", ct), new()));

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
    public async Task<IActionResult> Enquire(Guid id, EnquiryInput enquiry, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await api.WriteAsync(HttpMethod.Post, $"api/properties/{id}/enquiries", enquiry, ct,
                    await HttpContext.GetTokenAsync("access_token"));
                TempData["Notice"] = "Your enquiry was sent to the property owner.";
                return RedirectToAction(nameof(Detail), new { id });
            }
            catch (ApiException exception) when (exception.IsFormError)
            {
                foreach (var error in exception.Errors.DefaultIfEmpty("Your enquiry could not be sent. Please try again."))
                    ModelState.AddModelError("", error);
            }
        }

        var listing = await api.GetAsync<PropertyDetail>($"api/properties/{id}", ct);
        return View(nameof(Detail), new DetailPage(listing, enquiry));
    }
}
