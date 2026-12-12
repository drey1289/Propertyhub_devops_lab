using Microsoft.AspNetCore.Identity;
using PropertyHub.Contracts;

namespace PropertyHub.Api.Data;

public sealed class Property
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string? OwnerId { get; set; }
    public IdentityUser? Owner { get; set; }
    public string Address { get; set; } = "";
    public string City { get; set; } = "";
    public string Postcode { get; set; } = "";
    public PropertyType Type { get; set; }
    public ListingKind Kind { get; set; }
    public decimal Price { get; set; }
    public PropertyStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public int Bedrooms { get; set; }
    public int Bathrooms { get; set; }
    public string? Description { get; set; }
    public ListingDetails? Details { get; set; }
    public int? DemoNumber { get; set; }
    public int? DemoImage { get; set; }
    public int? DemoVideo { get; set; }
    public uint Version { get; set; }
    public List<PropertyPhoto> Photos { get; set; } = [];
    public PropertyVideo? Video { get; set; }
}

public sealed class PropertyPhoto
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public int Position { get; set; }
    public string ContentType { get; set; } = "";
    public byte[] Data { get; set; } = [];
}

public sealed class PropertyVideo
{
    public Guid PropertyId { get; set; }
    public byte[] Data { get; set; } = [];
}

public sealed class PropertyEnquiry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PropertyId { get; set; }
    public Property Property { get; set; } = null!;
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Message { get; set; } = "";
    public EnquiryPreferences? Request { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
