using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PropertyHub.Api.Data;
using PropertyHub.Contracts;

namespace PropertyHub.Api.Controllers;

[ApiController]
[Route("api/properties")]
public sealed class PropertiesController(PropertyHubDb db, IWebHostEnvironment environment, ILogger<PropertiesController> logger) : ControllerBase
{
    private string? UserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

    [HttpGet]
    public Task<PropertyPage> List([FromQuery] PropertyFilters filters, CancellationToken ct) =>
        PropertyQueries.PageAsync(PropertyQueries.Filter(db.Properties.AsNoTracking(), filters),
            filters.Page, filters.PageSize, ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PropertyDetail>> Detail(Guid id, CancellationToken ct)
    {
        var listing = await db.Properties.AsNoTracking().Where(item => item.Id == id)
            .Select(PropertyQueries.Summary).SingleOrDefaultAsync(ct);
        if (listing is null)
            return NotFound();

        var details = await db.Properties.AsNoTracking().Where(item => item.Id == id)
            .Select(item => new
            {
                item.Description,
                item.OwnerId,
                item.Details,
                item.DemoNumber,
                Photos = item.Photos.OrderBy(photo => photo.Position).Select(photo => photo.Id).ToArray()
            }).SingleOrDefaultAsync(ct);
        if (details is null)
            return NotFound();

        return new PropertyDetail(listing, details.Description, details.Photos,
            details.OwnerId is not null && listing.Status is PropertyStatus.Available or PropertyStatus.UnderOffer,
            details.Details, details.DemoNumber.HasValue);
    }

    [HttpGet("{id:guid}/photos/{photoId:guid}")]
    public async Task<IActionResult> Photo(Guid id, Guid photoId, CancellationToken ct)
    {
        var photo = await db.Photos.AsNoTracking()
            .SingleOrDefaultAsync(item => item.PropertyId == id && item.Id == photoId, ct);
        if (photo is null)
            return NotFound();

        Response.Headers.XContentTypeOptions = "nosniff";
        return File(photo.Data, photo.ContentType);
    }

    [HttpGet("{id:guid}/video"), HttpHead("{id:guid}/video")]
    public async Task<IActionResult> Video(Guid id, CancellationToken ct)
    {
        var video = await db.Properties.AsNoTracking().Where(item => item.Id == id)
            .Select(item => new { item.DemoVideo, Data = item.Video == null ? null : item.Video.Data })
            .SingleOrDefaultAsync(ct);

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "no-store";
        if (video?.Data is { } data)
            return File(data, "video/mp4", enableRangeProcessing: true);

        if (video?.DemoVideo is { } demo)
        {
            var file = environment.ContentRootFileProvider.GetFileInfo($"DemoVideos/listing-{demo}.mp4");
            if (file.PhysicalPath is { } path && file.Exists)
                return PhysicalFile(path, "video/mp4", enableRangeProcessing: true);
        }
        return NotFound();
    }

    [Authorize(Roles = Roles.Owner), HttpPost, RequestSizeLimit(ListingMediaLimits.RequestBytes)]
    public async Task<IActionResult> Create(PropertyInput input, CancellationToken ct)
    {
        var property = new Property { OwnerId = UserId };
        Apply(property, input);

        var (photos, _) = PreparePhotos(property.Id, input, [], 0);
        ValidateVideo(input.NewVideo);
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        db.Properties.Add(property);
        db.Photos.AddRange(photos);
        if (input.NewVideo is { } data)
            db.Videos.Add(new PropertyVideo { PropertyId = property.Id, Data = data });
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Created property {PropertyId} for owner {OwnerId}", property.Id, UserId);
        return CreatedAtAction(nameof(Detail), new { id = property.Id }, new CreatedProperty(property.Id));
    }

    [Authorize(Roles = Roles.Owner), HttpPut("{id:guid}"), RequestSizeLimit(ListingMediaLimits.RequestBytes)]
    public async Task<IActionResult> Update(Guid id, PropertyInput input, CancellationToken ct)
    {
        var property = await db.Properties.SingleOrDefaultAsync(item => item.Id == id && item.OwnerId == UserId, ct);
        if (property is null)
            return NotFound();

        var existing = await db.Photos.Where(item => item.PropertyId == id)
            .Select(item => new { item.Id, item.Position }).ToArrayAsync(ct);
        var (photos, removed) = PreparePhotos(id, input, existing.Select(item => item.Id).ToArray(),
            existing.Select(item => item.Position).DefaultIfEmpty(-1).Max() + 1);
        ValidateVideo(input.NewVideo);
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        Apply(property, input);
        db.Photos.RemoveRange(removed.Select(photoId => new PropertyPhoto { Id = photoId, PropertyId = id }));
        db.Photos.AddRange(photos);
        if (input.NewVideo is not null || input.RemoveVideo)
            await ChangeVideoAsync(property, input.NewVideo, ct);

        if (!await SaveChangesAsync(ct))
            return Conflict(new ProblemDetails { Title = "The listing changed. Reload it and try again." });

        logger.LogInformation("Updated property {PropertyId} to {Status} for owner {OwnerId}", id, property.Status, UserId);
        return NoContent();
    }

    [Authorize(Roles = Roles.Owner), HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var property = await db.Properties.SingleOrDefaultAsync(item => item.Id == id && item.OwnerId == UserId, ct);
        if (property is null)
            return NotFound();

        db.Properties.Remove(property);
        if (!await SaveChangesAsync(ct))
            return Conflict(new ProblemDetails { Title = "The listing changed. Reload it and try again." });

        logger.LogInformation("Deleted property {PropertyId} for owner {OwnerId}", id, UserId);
        return NoContent();
    }

    [Authorize(Roles = Roles.Seeker), HttpPost("{id:guid}/enquiries")]
    public async Task<IActionResult> Enquire(Guid id, EnquiryInput input, CancellationToken ct)
    {
        var property = await db.Properties.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, ct);
        if (property is null)
            return NotFound();

        if (property.OwnerId is null || property.Status is PropertyStatus.Sold or PropertyStatus.Rented)
            return Conflict(new ProblemDetails { Title = "This listing is closed to enquiries." });

        var request = input.Request;
        if (request is not null)
        {
            if (property.Kind == ListingKind.Rent)
                request.BuyingPosition = null;
            else
            {
                request.Occupants = null;
                request.TenancyMonths = null;
                request.HasPets = null;
            }
        }

        var enquiry = new PropertyEnquiry
        {
            PropertyId = id,
            Name = input.Name.Trim(),
            Email = User.FindFirstValue(ClaimTypes.Email)!,
            Message = input.Message?.Trim() ?? "",
            Request = request
        };
        db.Enquiries.Add(enquiry);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            return NotFound();
        }

        logger.LogInformation("Recorded enquiry {EnquiryId} for property {PropertyId}", enquiry.Id, id);
        return StatusCode(StatusCodes.Status201Created);
    }

    [Authorize(Roles = Roles.Owner)]
    [HttpGet("/api/owner/properties")]
    public async Task<OwnerDashboard> Dashboard([FromQuery] PropertyFilters filters, CancellationToken ct)
    {
        var query = db.Properties.AsNoTracking().Where(item => item.OwnerId == UserId);
        var groups = await query.GroupBy(item => item.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() }).ToDictionaryAsync(row => row.Status, row => row.Count, ct);
        var counts = new PropertyCounts(groups.Values.Sum(), groups.GetValueOrDefault(PropertyStatus.Available),
            groups.GetValueOrDefault(PropertyStatus.UnderOffer), groups.GetValueOrDefault(PropertyStatus.Sold),
            groups.GetValueOrDefault(PropertyStatus.Rented));
        return new(counts, await PropertyQueries.PageAsync(query, filters.Page, filters.PageSize, ct));
    }

    [Authorize(Roles = Roles.Owner), HttpGet("/api/owner/enquiries")]
    public async Task<EnquiryPage> Enquiries([FromQuery] PropertyFilters filters, CancellationToken ct)
    {
        var query = db.Enquiries.AsNoTracking().Where(item => item.Property.OwnerId == UserId);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(item => item.CreatedAt).ThenBy(item => item.Id)
            .Skip((filters.Page - 1) * filters.PageSize).Take(filters.PageSize)
            .Select(item => new EnquirySummary(item.Id, item.PropertyId, item.Property.Address, item.Name,
                item.Email, item.Message, item.CreatedAt, item.Request)).ToArrayAsync(ct);
        return new(items, total, filters.Page, filters.PageSize);
    }

    [Authorize(Roles = Roles.Owner), HttpGet("/api/owner/properties/{id:guid}")]
    public async Task<ActionResult<PropertyDetail>> OwnerDetail(Guid id, CancellationToken ct)
    {
        if (!await db.Properties.AnyAsync(item => item.Id == id && item.OwnerId == UserId, ct))
            return NotFound();

        return await Detail(id, ct);
    }

    private (PropertyPhoto[] Added, Guid[] Removed) PreparePhotos(Guid id, PropertyInput input, Guid[] existingIds, int position)
    {
        var retainedIds = existingIds.Except(input.RemovePhotoIds ?? []).ToHashSet();
        var photos = new List<PropertyPhoto>();
        foreach (var data in input.NewPhotos ?? [])
        {
            var contentType = PropertyQueries.PhotoContentType(data);
            if (contentType is null)
            {
                ModelState.AddModelError(nameof(input.NewPhotos), "Choose JPEG, PNG or WebP photos of up to 3 MiB each.");
                continue;
            }

            // Identical uploads have the same identity within a listing, including after a retried update.
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            hash.AppendData(id.ToByteArray());
            hash.AppendData(data);
            var photoId = new Guid(hash.GetHashAndReset().AsSpan(0, 16));
            if (retainedIds.Add(photoId) && !existingIds.Contains(photoId))
            {
                photos.Add(new PropertyPhoto
                {
                    Id = photoId,
                    PropertyId = id,
                    Position = position++,
                    Data = data,
                    ContentType = contentType
                });
            }
        }

        if (retainedIds.Count > ListingMediaLimits.PhotoCount)
            ModelState.AddModelError(nameof(input.NewPhotos), $"Keep up to {ListingMediaLimits.PhotoCount} photos on a listing.");

        return (photos.ToArray(), existingIds.Where(photoId => !retainedIds.Contains(photoId)).ToArray());
    }

    private void ValidateVideo(byte[]? data)
    {
        if (data is not null && !Mp4Video.IsValid(data))
            ModelState.AddModelError(nameof(PropertyInput.NewVideo),
                $"Choose a valid MP4 video of up to {ListingMediaLimits.VideoMiB} MiB.");
    }

    private async Task ChangeVideoAsync(Property property, byte[]? data, CancellationToken ct)
    {
        property.DemoVideo = null;
        var video = await db.Videos.FindAsync([property.Id], ct);
        if (data is null)
        {
            if (video is not null)
                db.Videos.Remove(video);
        }
        else if (video is null)
        {
            db.Videos.Add(new PropertyVideo { PropertyId = property.Id, Data = data });
        }
        else
        {
            video.Data = data;
        }
    }

    private async Task<bool> SaveChangesAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "PK_Photos" or "PK_Videos" })
        {
            return false;
        }
    }

    private static void Apply(Property property, PropertyInput input)
    {
        property.Address = input.Address.Trim();
        property.City = input.City.Trim();
        property.Postcode = input.Postcode.Trim().ToUpperInvariant();
        property.Type = input.Type;
        property.Kind = input.Kind;
        property.Price = input.Price;
        property.Status = input.Status;
        property.Bedrooms = input.Bedrooms;
        property.Bathrooms = input.Bathrooms;
        property.Description = input.Description?.Trim();
        if (input.Details is not null)
            property.Details = input.Details;
        property.UpdatedAt = DateTimeOffset.UtcNow;
    }
}
