using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PropertyHub.Contracts;
using PropertyHub.Web.Models;
using PropertyHub.Web.Services;

namespace PropertyHub.Web.Controllers;

[Authorize(Roles = Roles.Owner)]
[Route("dashboard")]
public sealed class OwnerController(PropertyHubClient api) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(int page, CancellationToken ct)
    {
        var result = await api.GetAsync<OwnerDashboard>("api/owner/properties" + PageQuery(page), ct, await AccessToken());
        return View(new OwnerPage(result));
    }

    [HttpGet("enquiries")]
    public async Task<IActionResult> Enquiries(int page, CancellationToken ct) =>
        View(await api.GetAsync<EnquiryPage>("api/owner/enquiries" + PageQuery(page), ct, await AccessToken()));

    [HttpGet("new")]
    public IActionResult Create() => View("Edit", new PropertyForm { Input = new() { Details = new() } });

    [HttpPost("new"), RequestSizeLimit(ListingMediaLimits.RequestBytes)]
    public Task<IActionResult> Create(PropertyForm form, CancellationToken ct) => Save(null, form, ct);

    [HttpGet("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, CancellationToken ct)
    {
        var detail = await OwnedProperty(id, ct);
        var listing = detail.Listing;
        return View(new PropertyForm
        {
            Id = id,
            ExistingPhotos = detail.PhotoIds,
            HasVideo = listing.HasVideo,
            Input = new PropertyInput
            {
                Address = listing.Address,
                City = listing.City,
                Postcode = listing.Postcode,
                Type = listing.Type,
                Kind = listing.Kind,
                Price = listing.Price,
                Status = listing.Status,
                Bedrooms = listing.Bedrooms,
                Bathrooms = listing.Bathrooms,
                Description = detail.Description,
                Details = detail.Details ?? new()
            }
        });
    }

    [HttpPost("{id:guid}/edit"), RequestSizeLimit(ListingMediaLimits.RequestBytes)]
    public Task<IActionResult> Edit(Guid id, PropertyForm form, CancellationToken ct) => Save(id, form, ct);

    [HttpGet("{id:guid}/delete")]
    public async Task<IActionResult> ConfirmDelete(Guid id, CancellationToken ct) => View(await OwnedProperty(id, ct));

    [HttpPost("{id:guid}/delete")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        try
        {
            await api.WriteAsync(HttpMethod.Delete, $"api/properties/{id}", null, ct, await AccessToken());
            TempData["Notice"] = "The listing was deleted.";
        }
        catch (ApiException exception) when (exception.IsFormError)
        {
            TempData["Error"] = exception.Errors.FirstOrDefault() ?? "The listing could not be deleted.";
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> Save(Guid? id, PropertyForm form, CancellationToken ct)
    {
        form.Id = id;
        ValidateFiles(form);
        if (ModelState.IsValid)
        {
            form.Input.RemovePhotoIds = id.HasValue ? form.RemovePhotoIds : [];
            form.Input.RemoveVideo = id.HasValue && form.RemoveVideo;
            var photos = new List<byte[]>(form.Files.Count);
            foreach (var file in form.Files)
                photos.Add(await ReadFileAsync(file, ct));
            form.Input.NewPhotos = photos.ToArray();
            form.Input.NewVideo = form.VideoFile is { } upload ? await ReadFileAsync(upload, ct) : null;

            try
            {
                var token = await AccessToken();
                if (id is { } listingId)
                    await api.WriteAsync(HttpMethod.Put, $"api/properties/{listingId}", form.Input, ct, token);
                else
                    await api.WriteAsync(HttpMethod.Post, "api/properties", form.Input, ct, token);

                TempData["Notice"] = id.HasValue ? "Your changes were saved." : "Your listing was published.";
                return RedirectToAction(nameof(Index));
            }
            catch (ApiException exception) when (exception.IsFormError)
            {
                foreach (var error in exception.Errors.DefaultIfEmpty("The listing could not be saved. Please try again."))
                    ModelState.AddModelError("", error);
            }
        }

        if (id is { } ownedId)
        {
            var detail = await OwnedProperty(ownedId, ct);
            form.ExistingPhotos = detail.PhotoIds;
            form.HasVideo = detail.Listing.HasVideo;
        }
        form.Input.Details ??= new();
        return View("Edit", form);
    }

    private void ValidateFiles(PropertyForm form)
    {
        if (form.Files.Count > ListingMediaLimits.PhotoCount || form.Files.Any(file => file.Length is 0 or > ListingMediaLimits.PhotoBytes))
            ModelState.AddModelError(nameof(PropertyForm.Files), "Choose up to five photos of 3 MiB or less each.");

        if (form.VideoFile is { } video)
        {
            if (video.Length is 0 or > ListingMediaLimits.VideoBytes ||
                !string.Equals(Path.GetExtension(video.FileName), ".mp4", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError(nameof(PropertyForm.VideoFile),
                    $"Choose one MP4 video of up to {ListingMediaLimits.VideoMiB} MiB.");
            }
            if (form.RemoveVideo)
                ModelState.AddModelError(nameof(PropertyForm.VideoFile), "Choose either to replace or remove the video.");
        }
    }

    private static async Task<byte[]> ReadFileAsync(IFormFile file, CancellationToken ct)
    {
        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);
        return buffer.ToArray();
    }

    private async Task<PropertyDetail> OwnedProperty(Guid id, CancellationToken ct) =>
        await api.GetAsync<PropertyDetail>($"api/owner/properties/{id}", ct, await AccessToken());

    private Task<string?> AccessToken() => HttpContext.GetTokenAsync("access_token");

    private static string PageQuery(int page) =>
        PropertyHubClient.Query(new PropertyFilters { Page = Math.Clamp(page, 1, int.MaxValue / 60) });
}
