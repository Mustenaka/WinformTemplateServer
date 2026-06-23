using Microsoft.EntityFrameworkCore;
using WinformTemplateServer.Models;

namespace WinformTemplateServer.Data;

public sealed class DemoDbContext(DbContextOptions<DemoDbContext> options) : DbContext(options)
{
    public DbSet<DemoNote> DemoNotes => Set<DemoNote>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DemoNote>(entity =>
        {
            entity.ToTable("DemoNotes");
            entity.HasKey(note => note.Id);
            entity.Property(note => note.Title).HasMaxLength(120).IsRequired();
            entity.Property(note => note.Content).HasMaxLength(4000);
            entity.Property(note => note.CreateAt).IsRequired();
            entity.Property(note => note.UpdateAt).IsRequired();
            entity.HasIndex(note => note.CreateAt);
            entity.HasIndex(note => note.Pinned);
        });
    }
}
