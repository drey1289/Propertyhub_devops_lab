using System.ComponentModel.DataAnnotations;

namespace PropertyHub.Contracts;

public static class Roles
{
    public const string Seeker = "Seeker";
    public const string Owner = "Owner";
}

public enum PropertyType { Detached, SemiDetached, Terraced, Flat, Bungalow }
public enum ListingKind { Sale, Rent }
public enum PropertyStatus { Available, UnderOffer, Sold, Rented }
public enum ListingSection { Buy, Rent, Archive }

public static class ListingMediaLimits
{
    public const int PhotoCount = 5;
    public const int PhotoBytes = 3 * 1024 * 1024;
    public const int VideoMiB = 20;
    public const int VideoBytes = VideoMiB * 1024 * 1024;

    // Allows Base64 encoding of five photos and one video in a single API request.
    public const int RequestBytes = 48 * 1024 * 1024;
}

public sealed class PropertyInput : IValidatableObject
{
    [Required, StringLength(120)]
    public string Address { get; set; } = "";

    [Required, StringLength(80)]
    public string City { get; set; } = "";

    [Required, StringLength(12)]
    public string Postcode { get; set; } = "";

    [EnumDataType(typeof(PropertyType))]
    public PropertyType Type { get; set; }

    [EnumDataType(typeof(ListingKind))]
    public ListingKind Kind { get; set; }

    [Range(typeof(decimal), "0.01", "999999999.99")]
    public decimal Price { get; set; }

    [EnumDataType(typeof(PropertyStatus))]
    public PropertyStatus Status { get; set; }

    [Range(0, 30)]
    public int Bedrooms { get; set; }

    [Range(0, 30)]
    public int Bathrooms { get; set; }

    [StringLength(3000)]
    public string? Description { get; set; }

    [MaxLength(ListingMediaLimits.PhotoCount)]
    public byte[][]? NewPhotos { get; set; }

    [MaxLength(ListingMediaLimits.PhotoCount)]
    public Guid[]? RemovePhotoIds { get; set; }

    [MaxLength(ListingMediaLimits.VideoBytes)]
    public byte[]? NewVideo { get; set; }

    public bool RemoveVideo { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if ((Kind == ListingKind.Sale && Status == PropertyStatus.Rented) ||
            (Kind == ListingKind.Rent && Status == PropertyStatus.Sold))
        {
            yield return new("Choose a status that matches the listing type.", [nameof(Status)]);
        }

        if (RemoveVideo && NewVideo is not null)
            yield return new("Choose either to replace or remove the video.", [nameof(NewVideo), nameof(RemoveVideo)]);

        if (decimal.Round(Price, 2) != Price)
            yield return new("Enter a price with up to two decimal places.", [nameof(Price)]);
    }
}

public sealed class PropertyFilters : IValidatableObject
{
    [StringLength(120)]
    public string? Location { get; set; }

    [EnumDataType(typeof(ListingSection))]
    public ListingSection? Section { get; set; }

    [EnumDataType(typeof(PropertyType))]
    public PropertyType? Type { get; set; }

    [EnumDataType(typeof(PropertyStatus))]
    public PropertyStatus? Status { get; set; }

    [Range(typeof(decimal), "0", "999999999.99")]
    public decimal? MinPrice { get; set; }

    [Range(typeof(decimal), "0", "999999999.99")]
    public decimal? MaxPrice { get; set; }

    [Range(1, int.MaxValue / 60)]
    public int Page { get; set; } = 1;

    [Range(1, 60)]
    public int PageSize { get; set; } = 12;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (MinPrice > MaxPrice)
            yield return new("Maximum price must be at least the minimum price.", [nameof(MaxPrice)]);
    }
}

public sealed record PropertySummary(Guid Id, string Address, string City, string Postcode,
    PropertyType Type, ListingKind Kind, decimal Price, PropertyStatus Status, DateTimeOffset CreatedAt,
    int Bedrooms, int Bathrooms, int? DemoImage, Guid? CoverPhotoId, bool HasVideo);

public sealed record PropertyDetail(PropertySummary Listing, string? Description, Guid[] PhotoIds, bool CanEnquire);
public sealed record PropertyPage(PropertySummary[] Items, int Total, int Page, int PageSize);
public sealed record CreatedProperty(Guid Id);
public sealed record EnquiryPage(EnquirySummary[] Items, int Total, int Page, int PageSize);
public sealed record PropertyCounts(int Total, int Available, int UnderOffer, int Sold, int Rented);
public sealed record OwnerDashboard(PropertyCounts Counts, PropertyPage Properties);
public sealed record EnquirySummary(Guid Id, Guid PropertyId, string Address, string Name, string Email,
    string Message, DateTimeOffset CreatedAt);

public sealed class EnquiryInput
{
    [Required, StringLength(100)]
    public string Name { get; set; } = "";

    [Required, StringLength(2000, MinimumLength = 10)]
    public string Message { get; set; } = "";
}

public sealed class Credentials
{
    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = "";

    [Required, StringLength(128), DataType(DataType.Password)]
    public string Password { get; set; } = "";
}

public sealed class Registration
{
    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = "";

    [Required, StringLength(128, MinimumLength = 12), DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Required, RegularExpression("Seeker|Owner", ErrorMessage = "Choose a property seeker or owner account.")]
    public string Role { get; set; } = Roles.Seeker;
}

public sealed record AccountProfile(string Id, string Email, string Role);
public sealed record ApiToken(string AccessToken, int ExpiresIn);
