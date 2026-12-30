using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Takvim.Api.Models;
using Takvim.Api.Services;

namespace Takvim.Api.Data;

public class AppDbContext
    : IdentityDbContext<AppUser, IdentityRole<int>, int>
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<Calendar> Calendars => Set<Calendar>();
    public DbSet<CalendarEvent> Events => Set<CalendarEvent>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Reminder> Reminders => Set<Reminder>();
    public DbSet<Announcement> Announcements => Set<Announcement>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Türkçe harf duyarsız arama PostgreSQL'in kendi işleviyle yapılır
        modelBuilder
            .HasDbFunction(typeof(SearchText).GetMethod(nameof(SearchText.Translate))!)
            .HasName("translate")
            .IsBuiltIn();

        // USERS
        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.ToTable("Users");

            entity.Property(x => x.Name)
                .HasMaxLength(100)
                .IsRequired();

            entity.Property(x => x.IsActive)
                .HasDefaultValue(true);
        });

        // CALENDARS
        modelBuilder.Entity<Calendar>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.Name)
                .HasMaxLength(100)
                .IsRequired();

            entity.Property(x => x.Description)
                .HasMaxLength(500);

            entity.Property(x => x.ColorHex)
                .HasMaxLength(7)
                .IsRequired();

            entity.Property(x => x.IsVisible)
                .HasDefaultValue(true);

            entity.HasOne(x => x.User)
                .WithMany(x => x.Calendars)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(x => x.UserId);

            // Bir kullanıcının yalnızca bir varsayılan takvimi olabilir
            entity.HasIndex(x => x.UserId, "IX_Calendars_UserId_Default")
                .IsUnique()
                .HasFilter("\"IsDefault\"");
        });

        // CATEGORIES
        modelBuilder.Entity<Category>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.Name)
                .HasMaxLength(80)
                .IsRequired();

            entity.Property(x => x.ColorHex)
                .HasMaxLength(7)
                .IsRequired();

            entity.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // EVENTS
        modelBuilder.Entity<CalendarEvent>(entity =>
        {
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_Events_EndAfterStart", "\"EndAtUtc\" >= \"StartAtUtc\""));

            entity.HasKey(x => x.Id);

            entity.Property(x => x.Title)
                .HasMaxLength(200)
                .IsRequired();

            entity.Property(x => x.Description)
                .HasMaxLength(2000);

            entity.Property(x => x.Location)
                .HasMaxLength(250);

            entity.Property(x => x.ColorHex)
                .HasMaxLength(7);

            entity.Property(x => x.TimeZoneId)
                .HasMaxLength(64)
                .HasDefaultValue("Europe/Istanbul")
                .IsRequired();

            entity.Property(x => x.RecurrenceRule)
                .HasMaxLength(200);

            entity.HasOne(x => x.Calendar)
                .WithMany(x => x.Events)
                .HasForeignKey(x => x.CalendarId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.Category)
                .WithMany(x => x.Events)
                .HasForeignKey(x => x.CategoryId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(x => x.Series)
                .WithMany(x => x.Overrides)
                .HasForeignKey(x => x.SeriesId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(x =>
                new { x.CalendarId, x.StartAtUtc });

            // Serinin her tekrarı için en fazla bir istisna kaydı
            entity.HasIndex(x =>
                new { x.SeriesId, x.OriginalStartUtc })
                .IsUnique();
        });

        // REMINDERS
        modelBuilder.Entity<Reminder>(entity =>
        {
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_Reminders_MinutesBefore",
                $"\"MinutesBefore\" BETWEEN {ReminderRules.MinAllDayMinutes} " +
                $"AND {ReminderRules.MaxMinutes}"));

            entity.HasKey(x => x.Id);

            entity.Property(x => x.IsEnabled)
                .HasDefaultValue(true);

            entity.HasOne(x => x.Event)
                .WithMany(x => x.Reminders)
                .HasForeignKey(x => x.EventId)
                .OnDelete(DeleteBehavior.Cascade);

            // Aynı etkinlikte aynı zamana iki hatırlatıcı konamaz
            entity.HasIndex(x => new { x.EventId, x.MinutesBefore })
                .IsUnique();
        });

        // ANNOUNCEMENTS
        modelBuilder.Entity<Announcement>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.Title)
                .HasMaxLength(120)
                .IsRequired();

            entity.Property(x => x.Message)
                .HasMaxLength(1000)
                .IsRequired();
        });
    }
}
