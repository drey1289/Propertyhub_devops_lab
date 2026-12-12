using System.Globalization;
using PropertyHub.Contracts;

namespace PropertyHub.Web.Models;

public sealed record ListingGroup(ListingSection Section, string Title, PropertyPage Results);
public sealed record HomePage(ListingGroup[] Groups, PropertyStatus? ArchiveStatus);
public sealed record BrowsePage(PropertyFilters Filters, PropertyPage? Results);
public sealed record DetailPage(PropertyDetail Property, EnquiryInput Enquiry);
public sealed record OwnerPage(OwnerDashboard Dashboard);

public sealed class PropertyForm
{
    public Guid? Id { get; set; }
    public PropertyInput Input { get; set; } = new();
    public List<IFormFile> Files { get; set; } = [];
    public Guid[] RemovePhotoIds { get; set; } = [];
    public Guid[] ExistingPhotos { get; set; } = [];
    public IFormFile? VideoFile { get; set; }
    public bool RemoveVideo { get; set; }
    public bool HasVideo { get; set; }
}

public sealed record Pager(int Page, int PageSize, int Total, Func<int, string> PageUrl)
{
    public int LastPage => (int)Math.Ceiling(Total / (double)PageSize);
}

public static class Display
{
    private static readonly CultureInfo British = CultureInfo.GetCultureInfo("en-GB");

    public static string Price(decimal price) =>
        price.ToString(price == decimal.Truncate(price) ? "C0" : "C2", British);

    public static string Type(PropertyType type) => type == PropertyType.SemiDetached ? "Semi-detached" : type.ToString();

    public static string Status(PropertyStatus status) => status == PropertyStatus.UnderOffer ? "Under offer" : status.ToString();

    public static string Section(ListingSection section) => section switch
    {
        ListingSection.Buy => "Buy",
        ListingSection.Rent => "Rent",
        _ => "Sold & rented"
    };

    public static string? Image(PropertySummary listing) =>
        listing.CoverPhotoId is { } photo ? $"/properties/{listing.Id}/photos/{photo}" :
        listing.DemoImage is >= 0 and <= 11 ? $"/images/listing-{listing.DemoImage}.webp" : null;
}
