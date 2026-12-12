using System.Globalization;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using PropertyHub.Contracts;

namespace PropertyHub.Web.Models;

public sealed record ListingGroup(ListingSection Section, string Title, PropertyPage Results);
public sealed record HomePage(ListingGroup[] Groups, PropertyStatus? ArchiveStatus);
public sealed record BrowsePage(PropertyFilters Filters, PropertyPage? Results);
public sealed record PropertyRequestPage(PropertyDetail Property, EnquiryInput Enquiry);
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
    public static string Date(DateOnly date) => date.ToString("d MMMM yyyy", British);
    public static string Number(int number) => number.ToString("N0", British);
    public static string Label<T>(T value) where T : struct, Enum =>
        typeof(T).GetField(value.ToString())?.GetCustomAttribute<DisplayAttribute>()?.GetName() ?? value.ToString();

    public static string PhoneLink(string phone) =>
        (phone.StartsWith('+') ? "+" : "") + new string(phone.Where(char.IsAsciiDigit).ToArray());

    public static string EmailLink(string address) => Uri.EscapeDataString(address).Replace("%40", "@");

    public static bool IsArchived(PropertySummary listing) => listing.Status is PropertyStatus.Sold or PropertyStatus.Rented;

    public static bool IsRequestPreview(PropertyDetail property) =>
        property.IsDemo && !property.CanEnquire && !IsArchived(property.Listing);

    public static string ContactName(PropertyDetail property) =>
        !string.IsNullOrWhiteSpace(property.Details?.ContactName) ? property.Details.ContactName :
        (property.Details?.ContactRole ?? (property.Listing.Kind == ListingKind.Rent
            ? ListingContactRole.Landlord : ListingContactRole.Owner)) switch
        {
            ListingContactRole.Agent => "Property agent",
            ListingContactRole.Landlord => "Property landlord",
            _ => "Property owner"
        };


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
