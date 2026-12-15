using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Pinventory.Data;

public class PinventoryDbContext(DbContextOptions<PinventoryDbContext> options) : IdentityDbContext<AppUser>(options)
{
    public DbSet<Part> Parts => Set<Part>();
    public DbSet<PartVariant> PartVariants => Set<PartVariant>();
    public DbSet<StockItem> StockItems => Set<StockItem>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<PriceSnapshot> PriceSnapshots => Set<PriceSnapshot>();
    public DbSet<CategoryMapping> CategoryMappings => Set<CategoryMapping>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectItem> ProjectItems => Set<ProjectItem>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<StorageLocation> StorageLocations => Set<StorageLocation>();
    public DbSet<BoxType> BoxTypes => Set<BoxType>();
    public DbSet<Package> Packages => Set<Package>();
    public DbSet<AttributeDefinition> AttributeDefinitions => Set<AttributeDefinition>();
    public DbSet<PartAttributeValue> PartAttributeValues => Set<PartAttributeValue>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Category>(e =>
        {
            e.HasOne(c => c.Parent).WithMany(c => c.Children)
                .HasForeignKey(c => c.ParentId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(c => new { c.ParentId, c.Name });
        });

        modelBuilder.Entity<StorageLocation>(e =>
        {
            e.HasOne(l => l.Parent).WithMany(l => l.Children)
                .HasForeignKey(l => l.ParentId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(l => new { l.ParentId, l.Name });
            e.HasOne(l => l.BoxType).WithMany(t => t.Boxes)
                .HasForeignKey(l => l.BoxTypeId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<BoxType>(e =>
        {
            e.HasIndex(t => t.Name).IsUnique();
            e.Property(t => t.Name).UseCollation("NOCASE");
        });

        modelBuilder.Entity<Package>(e =>
        {
            e.HasIndex(p => p.Name).IsUnique();
            e.Property(p => p.Name).UseCollation("NOCASE");
        });

        modelBuilder.Entity<AttributeDefinition>(e =>
        {
            e.HasOne(a => a.Category).WithMany(c => c.Attributes)
                .HasForeignKey(a => a.CategoryId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(a => new { a.CategoryId, a.SortOrder });
            e.Ignore(a => a.OptionList);
        });

        modelBuilder.Entity<PartAttributeValue>(e =>
        {
            e.HasOne(v => v.Part).WithMany(p => p.Attributes)
                .HasForeignKey(v => v.PartId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(v => v.AttributeDefinition).WithMany(a => a.Values)
                .HasForeignKey(v => v.AttributeDefinitionId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(v => new { v.PartId, v.AttributeDefinitionId }).IsUnique();
        });

        modelBuilder.Entity<Part>(e =>
        {
            e.HasOne(p => p.Category).WithMany(c => c.Parts)
                .HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(p => p.Name);
        });

        modelBuilder.Entity<PartVariant>(e =>
        {
            e.HasOne(v => v.Part).WithMany(p => p.Variants)
                .HasForeignKey(v => v.PartId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(v => v.Package).WithMany(k => k.Variants)
                .HasForeignKey(v => v.PackageId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(v => new { v.PartId, v.PackageId });
            e.HasIndex(v => v.PartNumber);
            e.OwnsOne(v => v.Mouser, m =>
            {
                m.Ignore(x => x.IsObsolete);
                m.Property(x => x.UnitWeightKg).HasConversion<double?>();
            });
            e.Ignore(v => v.TotalQuantity);
            e.Ignore(v => v.IsLowStock);
        });

        modelBuilder.Entity<StockItem>(e =>
        {
            e.HasOne(s => s.PartVariant).WithMany(v => v.Stock)
                .HasForeignKey(s => s.PartVariantId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(s => s.StorageLocation).WithMany(l => l.Stock)
                .HasForeignKey(s => s.StorageLocationId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(s => new { s.PartVariantId, s.StorageLocationId });
        });
        modelBuilder.Entity<StockMovement>(e =>
        {
            e.HasOne(m => m.PartVariant).WithMany()
                .HasForeignKey(m => m.PartVariantId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(m => m.FromLocation).WithMany()
                .HasForeignKey(m => m.FromLocationId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(m => m.ToLocation).WithMany()
                .HasForeignKey(m => m.ToLocationId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(m => m.CreatedAt);
        });

        modelBuilder.Entity<PriceSnapshot>(e =>
        {
            e.HasOne(p => p.PartVariant).WithMany()
                .HasForeignKey(p => p.PartVariantId).OnDelete(DeleteBehavior.Cascade);
            e.Property(p => p.Price).HasConversion<double>();
            e.HasIndex(p => new { p.PartVariantId, p.CapturedAt });
        });

        modelBuilder.Entity<CategoryMapping>(e =>
        {
            e.HasOne(m => m.Category).WithMany()
                .HasForeignKey(m => m.CategoryId).OnDelete(DeleteBehavior.Cascade);
            e.Property(m => m.MouserCategory).UseCollation("NOCASE");
            e.HasIndex(m => m.MouserCategory).IsUnique();
        });

        modelBuilder.Entity<Project>(e =>
        {
            e.HasOne(p => p.StorageLocation).WithMany()
                .HasForeignKey(p => p.StorageLocationId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<ProjectItem>(e =>
        {
            e.HasOne(i => i.Project).WithMany(p => p.Items)
                .HasForeignKey(i => i.ProjectId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(i => i.Part).WithMany()
                .HasForeignKey(i => i.PartId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(i => i.PartVariant).WithMany()
                .HasForeignKey(i => i.PartVariantId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(i => new { i.ProjectId, i.SortOrder });
        });

        modelBuilder.Entity<Category>().HasData(SeedCategories());
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<ITimestamped>())
        {
            if (entry.State == EntityState.Added) entry.Entity.CreatedAt = now;
            if (entry.State is EntityState.Added or EntityState.Modified) entry.Entity.UpdatedAt = now;
        }
        foreach (var entry in ChangeTracker.Entries<StockMovement>())
        {
            if (entry.State == EntityState.Added && entry.Entity.CreatedAt == default) entry.Entity.CreatedAt = now;
        }
        return base.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Startkategorien für die Elektronik-Werkstatt. Können in der App frei geändert werden.</summary>
    private static Category[] SeedCategories()
    {
        var list = new List<Category>();
        var id = 0;

        void Add(string name, params string[] children)
        {
            var parentId = ++id;
            list.Add(new Category { Id = parentId, Name = name });
            foreach (var child in children)
                list.Add(new Category { Id = ++id, Name = child, ParentId = parentId });
        }

        Add("Passive Bauelemente", "Widerstände", "Kondensatoren", "Elkos", "Spulen & Induktivitäten", "Potentiometer & Trimmer", "Quarze & Oszillatoren");
        Add("Halbleiter", "Dioden", "Z-Dioden", "Transistoren", "MOSFETs", "Spannungsregler", "Operationsverstärker", "Logik-ICs", "Mikrocontroller");
        Add("Optoelektronik", "LEDs", "Displays", "Optokoppler", "Fotodioden & -transistoren");
        Add("Elektromechanik", "Steckverbinder", "Schalter & Taster", "Relais", "Sicherungen", "Lautsprecher & Summer");
        Add("Module & Boards", "Entwicklungsboards", "Sensormodule", "Funkmodule", "Stromversorgungsmodule");
        Add("Kabel & Draht");
        Add("Mechanik & Zubehör", "Schrauben & Abstandshalter", "Gehäuse", "Kühlkörper");
        Add("Sonstiges");

        return [.. list];
    }
}
