using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using PropertyHub.Contracts;

namespace PropertyHub.Api.Data;

public static class PropertyQueries
{
    public static readonly Expression<Func<Property, PropertySummary>> Summary = item =>
        new(item.Id, item.Address, item.City, item.Postcode, item.Type, item.Kind, item.Price,
            item.Status, item.CreatedAt, item.Bedrooms, item.Bathrooms, item.DemoImage,
            item.Photos.OrderBy(photo => photo.Position).Select(photo => (Guid?)photo.Id).FirstOrDefault(),
            item.Video != null || item.DemoVideo != null);

    public static IQueryable<Property> Filter(IQueryable<Property> query, PropertyFilters filter)
    {
        query = filter.Section switch
        {
            ListingSection.Buy => query.Where(item => item.Kind == ListingKind.Sale && item.Status != PropertyStatus.Sold),
            ListingSection.Rent => query.Where(item => item.Kind == ListingKind.Rent && item.Status != PropertyStatus.Rented),
            ListingSection.Archive => query.Where(item => item.Status == PropertyStatus.Sold || item.Status == PropertyStatus.Rented),
            _ => query
        };

        if (!string.IsNullOrWhiteSpace(filter.Location))
        {
            var term = "%" + filter.Location.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            query = query.Where(item => EF.Functions.ILike(item.Address, term, "\\") ||
                EF.Functions.ILike(item.City, term, "\\") || EF.Functions.ILike(item.Postcode, term, "\\"));
        }

        if (filter.Type is { } type)
            query = query.Where(item => item.Type == type);
        if (filter.Status is { } status)
            query = query.Where(item => item.Status == status);
        if (filter.MinPrice is { } min)
            query = query.Where(item => item.Price >= min);
        if (filter.MaxPrice is { } max)
            query = query.Where(item => item.Price <= max);

        return query;
    }

    public static async Task<PropertyPage> PageAsync(IQueryable<Property> query, int page, int size, CancellationToken ct)
    {
        var total = await query.CountAsync(ct);
        var listings = await query.OrderByDescending(item => item.CreatedAt).ThenBy(item => item.Id)
            .Skip((page - 1) * size).Take(size).Select(Summary).ToArrayAsync(ct);
        return new(listings, total, page, size);
    }

    public static string? PhotoContentType(byte[]? data)
    {
        if (data is not { Length: >= 16 and <= ListingMediaLimits.PhotoBytes })
            return null;

        var bytes = data.AsSpan();
        if (bytes[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
            return "image/png";
        if (bytes[..3].SequenceEqual(new byte[] { 255, 216, 255 }))
            return "image/jpeg";
        if (bytes[..4].SequenceEqual("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8))
            return "image/webp";

        return null;
    }
}
