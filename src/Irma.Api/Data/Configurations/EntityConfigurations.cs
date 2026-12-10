using Irma.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Irma.Api.Data.Configurations;

internal sealed class PersonConfiguration : IEntityTypeConfiguration<Person>
{
    public void Configure(EntityTypeBuilder<Person> builder)
    {
        builder.ToTable("People");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.DisplayName).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Email).IsRequired().HasMaxLength(320);
        builder.Property(p => p.Status).IsRequired().HasConversion<string>().HasMaxLength(10);
        builder.Property(p => p.Location).HasColumnType("geography");
        builder.Property(p => p.Address).HasMaxLength(500);

        builder.HasIndex(p => p.Email).IsUnique();
        builder.HasIndex(p => p.EntraObjectId).IsUnique().HasFilter("[EntraObjectId] IS NOT NULL");
        builder.HasIndex(p => p.Status);
    }
}

internal sealed class StatusChangeConfiguration : IEntityTypeConfiguration<StatusChange>
{
    public void Configure(EntityTypeBuilder<StatusChange> builder)
    {
        builder.ToTable("StatusChanges");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.PreviousStatus).HasConversion<string>().HasMaxLength(10);
        builder.Property(s => s.NewStatus).IsRequired().HasConversion<string>().HasMaxLength(10);
        builder.Property(s => s.Note).HasMaxLength(1000);
        builder.Property(s => s.ChangedByName).IsRequired().HasMaxLength(200);

        builder.HasOne<Person>().WithMany().HasForeignKey(s => s.PersonId).IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => new { s.PersonId, s.ChangedAt }).IsDescending(false, true);
        builder.HasIndex(s => s.ChangedAt);
    }
}

internal sealed class EventConfiguration : IEntityTypeConfiguration<Event>
{
    public void Configure(EntityTypeBuilder<Event> builder)
    {
        builder.ToTable("Events");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Title).IsRequired().HasMaxLength(200);
        builder.Property(e => e.Location).IsRequired().HasColumnType("geography");
        builder.Property(e => e.LocationLabel).HasMaxLength(200);
        builder.Property(e => e.Address).HasMaxLength(500);
        builder.Property(e => e.RadiusMiles).HasPrecision(8, 2);

        builder.HasIndex(e => new { e.StartsAt, e.EndsAt });
    }
}
