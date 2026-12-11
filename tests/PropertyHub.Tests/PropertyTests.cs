using System.ComponentModel.DataAnnotations;
using PropertyHub.Api.Data;
using PropertyHub.Contracts;

namespace PropertyHub.Tests;

public sealed class PropertyTests
{
    [Theory]
    [InlineData(ListingKind.Sale, PropertyStatus.Sold, true)]
    [InlineData(ListingKind.Rent, PropertyStatus.Rented, true)]
    [InlineData(ListingKind.Sale, PropertyStatus.Rented, false)]
    [InlineData(ListingKind.Rent, PropertyStatus.Sold, false)]
    [InlineData(ListingKind.Rent, PropertyStatus.UnderOffer, true)]
    public void StatusMustMatchTheListingKind(ListingKind kind, PropertyStatus status, bool expected)
    {
        var property = new PropertyInput
        {
            Address = "1 Example Road",
            City = "Example Town",
            Postcode = "EX0 0ZZ",
            Price = 200,
            Kind = kind,
            Status = status
        };

        Assert.Equal(expected, IsValid(property));
    }

    [Fact]
    public void PriceRangeRejectsMaximumBelowMinimum()
    {
        Assert.False(IsValid(new PropertyFilters { MinPrice = 500, MaxPrice = 200 }));
    }

    [Fact]
    public void FiltersApplyBothCategoryAndPrice()
    {
        Property[] listings =
        [
            new() { Kind = ListingKind.Rent, Status = PropertyStatus.Available, Price = 950 },
            new() { Kind = ListingKind.Rent, Status = PropertyStatus.Available, Price = 1600 },
            new() { Kind = ListingKind.Rent, Status = PropertyStatus.Rented, Price = 1100 },
            new() { Kind = ListingKind.Sale, Status = PropertyStatus.Available, Price = 75000 }
        ];

        var matching = PropertyQueries.Filter(listings.AsQueryable(),
            new() { Section = ListingSection.Rent, MinPrice = 900, MaxPrice = 1200 });

        Assert.Equal(950m, Assert.Single(matching).Price);
    }

    [Fact]
    public void ArchiveIncludesSoldAndRentedListings()
    {
        Property[] listings =
        [
            new() { Kind = ListingKind.Rent, Status = PropertyStatus.Rented },
            new() { Kind = ListingKind.Sale, Status = PropertyStatus.Sold },
            new() { Kind = ListingKind.Sale, Status = PropertyStatus.UnderOffer }
        ];

        var matching = PropertyQueries.Filter(listings.AsQueryable(), new() { Section = ListingSection.Archive });
        Assert.Equal([PropertyStatus.Rented, PropertyStatus.Sold], matching.Select(item => item.Status).ToArray());
    }

    [Fact]
    public void PhotoTypeUsesTheContentSignature()
    {
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jf6kAAAAASUVORK5CYII=");
        Assert.Equal("image/png", PropertyQueries.PhotoContentType(png));
        Assert.Null(PropertyQueries.PhotoContentType("<svg xmlns='http://www.w3.org/2000/svg'/>"u8.ToArray()));
        Assert.Null(PropertyQueries.PhotoContentType(png[..8]));
    }

    [Fact]
    public void PhotosOverTheSizeLimitAreRejected()
    {
        var data = new byte[ListingMediaLimits.PhotoBytes + 1];
        "RIFF"u8.CopyTo(data);
        "WEBP"u8.CopyTo(data.AsSpan(8));
        Assert.Null(PropertyQueries.PhotoContentType(data));
    }

    private static bool IsValid(object value) =>
        Validator.TryValidateObject(value, new ValidationContext(value), null, validateAllProperties: true);
}
