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
public enum FurnishingType { Furnished, [Display(Name = "Part furnished")] PartFurnished, Unfurnished }
public enum CouncilTaxBand { A, B, C, D, E, F, G, H, I }
public enum EpcRating { A, B, C, D, E, F, G }
public enum PropertyTenure { Freehold, Leasehold, [Display(Name = "Share of freehold")] ShareOfFreehold, Commonhold }
public enum ListingContactRole { Owner, Landlord, [Display(Name = "Property agent")] Agent }
public enum PurchasePosition
{
    [Display(Name = "First-time buyer")] FirstTimeBuyer,
    [Display(Name = "Home on the market")] HomeOnMarket,
    [Display(Name = "Home under offer")] HomeUnderOffer,
    [Display(Name = "No property to sell")] NoChain
}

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

    public ListingDetails? Details { get; set; }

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

public sealed class ListingDetails
{
    public DateOnly? AvailableFrom { get; set; }

    [Range(typeof(decimal), "0", "999999999.99")]
    public decimal? Deposit { get; set; }

    [EnumDataType(typeof(FurnishingType))]
    public FurnishingType? Furnishing { get; set; }

    [EnumDataType(typeof(PropertyTenure))]
    public PropertyTenure? Tenure { get; set; }

    [EnumDataType(typeof(CouncilTaxBand))]
    public CouncilTaxBand? CouncilTax { get; set; }

    [EnumDataType(typeof(EpcRating))]
    public EpcRating? EnergyRating { get; set; }

    [Range(1, 1_000_000)]
    public int? FloorAreaSqFt { get; set; }

    [StringLength(1600)]
    public string? KeyFeatures { get; set; }

    [StringLength(200)]
    public string? Parking { get; set; }

    [StringLength(200)]
    public string? OutdoorSpace { get; set; }

    [StringLength(200)]
    public string? Accessibility { get; set; }

    [StringLength(600)]
    public string? Utilities { get; set; }

    [StringLength(200)]
    public string? Broadband { get; set; }

    [StringLength(500), Url, RegularExpression(@"https://\S+", ErrorMessage = "Enter an HTTPS address for the brochure.")]
    public string? BrochureUrl { get; set; }

    [EnumDataType(typeof(ListingContactRole))]
    public ListingContactRole? ContactRole { get; set; }

    [StringLength(120)]
    public string? ContactName { get; set; }

    [RegularExpression(@"\+?[0-9][0-9 ()-]{5,29}", ErrorMessage = "Enter a public phone number with its area code.")]
    public string? ContactPhone { get; set; }

    [EmailAddress, StringLength(254)]
    public string? ContactEmail { get; set; }

    [StringLength(200)]
    public string? ContactAddress { get; set; }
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

public sealed record PropertyDetail(PropertySummary Listing, string? Description, Guid[] PhotoIds, bool CanEnquire,
    ListingDetails? Details = null, bool IsDemo = false);
public sealed record PropertyPage(PropertySummary[] Items, int Total, int Page, int PageSize);
public sealed record CreatedProperty(Guid Id);
public sealed record EnquiryPage(EnquirySummary[] Items, int Total, int Page, int PageSize);
public sealed record PropertyCounts(int Total, int Available, int UnderOffer, int Sold, int Rented);
public sealed record OwnerDashboard(PropertyCounts Counts, PropertyPage Properties);
public sealed record EnquirySummary(Guid Id, Guid PropertyId, string Address, string Name, string Email,
    string Message, DateTimeOffset CreatedAt, EnquiryPreferences? Request = null);

public sealed class EnquiryInput : IValidatableObject
{
    [Required, StringLength(100)]
    public string Name { get; set; } = "";

    [StringLength(2000)]
    public string? Message { get; set; }

    public EnquiryPreferences? Request { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var length = Message?.Trim().Length ?? 0;
        if (length < 10 && (Request is null || length > 0))
            yield return new("Enter at least 10 characters in your message.", [nameof(Message)]);
    }
}

public sealed class EnquiryPreferences : IValidatableObject
{
    public bool WantDetails { get; set; }
    public bool WantViewing { get; set; }
    public DateOnly? MoveDate { get; set; }

    [Phone, StringLength(35)]
    public string? Phone { get; set; }

    [StringLength(120)]
    public string? ViewingAvailability { get; set; }

    [Range(1, 30)]
    public int? Occupants { get; set; }

    [Range(1, 120)]
    public int? TenancyMonths { get; set; }

    public bool? HasPets { get; set; }

    [EnumDataType(typeof(PurchasePosition))]
    public PurchasePosition? BuyingPosition { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!WantDetails && !WantViewing)
            yield return new("Choose more details, a viewing, or both.", [nameof(WantDetails)]);
    }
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
