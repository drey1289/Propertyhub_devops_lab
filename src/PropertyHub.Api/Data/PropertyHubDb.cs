using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PropertyHub.Contracts;
using AccountRoles = PropertyHub.Contracts.Roles;

namespace PropertyHub.Api.Data;

public sealed class PropertyHubDb(DbContextOptions<PropertyHubDb> options) : IdentityDbContext(options)
{
    public DbSet<Property> Properties => Set<Property>();
    public DbSet<PropertyPhoto> Photos => Set<PropertyPhoto>();
    public DbSet<PropertyVideo> Videos => Set<PropertyVideo>();
    public DbSet<PropertyEnquiry> Enquiries => Set<PropertyEnquiry>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);

        model.Entity<IdentityRole>().HasData(
            new IdentityRole { Id = "seeker", Name = AccountRoles.Seeker, NormalizedName = "SEEKER", ConcurrencyStamp = "seeker" },
            new IdentityRole { Id = "owner", Name = AccountRoles.Owner, NormalizedName = "OWNER", ConcurrencyStamp = "owner" });

        model.Entity<Property>(property =>
        {
            property.ToTable(table =>
            {
                table.HasCheckConstraint("CK_Properties_Price", "\"Price\" > 0");
                table.HasCheckConstraint("CK_Properties_Kind_Status",
                    "(\"Kind\" = 'Sale' AND \"Status\" IN ('Available', 'UnderOffer', 'Sold')) OR " +
                    "(\"Kind\" = 'Rent' AND \"Status\" IN ('Available', 'UnderOffer', 'Rented'))");
            });
            property.Property(item => item.Address).HasMaxLength(120);
            property.Property(item => item.City).HasMaxLength(80);
            property.Property(item => item.Postcode).HasMaxLength(12);
            property.Property(item => item.Description).HasMaxLength(3000);
            property.Property(item => item.Price).HasPrecision(11, 2);
            property.Property(item => item.Type).HasConversion<string>().HasMaxLength(24);
            property.Property(item => item.Kind).HasConversion<string>().HasMaxLength(8);
            property.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
            property.OwnsOne(item => item.Details, details =>
            {
                details.ToJson();
                details.Property(item => item.Furnishing).HasConversion<string>();
                details.Property(item => item.Tenure).HasConversion<string>();
                details.Property(item => item.CouncilTax).HasConversion<string>();
                details.Property(item => item.EnergyRating).HasConversion<string>();
                details.Property(item => item.ContactRole).HasConversion<string>();
            });
            property.Property(item => item.Version).IsRowVersion();
            property.HasIndex(item => new { item.Kind, item.Status, item.CreatedAt });
            property.HasIndex(item => new { item.OwnerId, item.CreatedAt });
            property.HasIndex(item => item.DemoNumber).IsUnique();
            property.HasOne(item => item.Owner).WithMany().HasForeignKey(item => item.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<PropertyPhoto>(photo =>
        {
            photo.Property(item => item.ContentType).HasMaxLength(20);
            photo.HasIndex(item => new { item.PropertyId, item.Position });
        });

        model.Entity<PropertyVideo>(video =>
        {
            video.HasKey(item => item.PropertyId);
            video.HasOne<Property>().WithOne(item => item.Video).HasForeignKey<PropertyVideo>(item => item.PropertyId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<PropertyEnquiry>(enquiry =>
        {
            enquiry.Property(item => item.Name).HasMaxLength(100);
            enquiry.Property(item => item.Email).HasMaxLength(254);
            enquiry.Property(item => item.Message).HasMaxLength(2000);
            enquiry.OwnsOne(item => item.Request, request =>
            {
                request.ToJson();
                request.Property(item => item.BuyingPosition).HasConversion<string>();
            });
            enquiry.HasIndex(item => new { item.PropertyId, item.CreatedAt });
        });
    }
}
