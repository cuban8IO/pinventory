using Pinventory.Data;

namespace Pinventory.Tests;

public class ProjectPlannerTests
{
    // Lager: 1 = Werkstatt, 2 = Projektkiste (unter 1), 3 = Fach in der Projektkiste
    private static readonly List<StorageLocation> Locations =
    [
        new() { Id = 1, Name = "Werkstatt" },
        new() { Id = 2, Name = "Projektkiste", ParentId = 1 },
        new() { Id = 3, Name = "Fach", ParentId = 2 },
    ];

    private static Part Part(int id, params (int VariantId, (int StockId, int? Location, int Quantity)[] Stock)[] variants) => new()
    {
        Id = id,
        Name = $"Teil {id}",
        Variants = variants.Select(v => new PartVariant
        {
            Id = v.VariantId,
            PartId = id,
            Stock = v.Stock.Select(s => new StockItem { Id = s.StockId, PartVariantId = v.VariantId, StorageLocationId = s.Location, Quantity = s.Quantity }).ToList(),
        }).ToList(),
    };

    private static Project Project(int? location, int build, params ProjectItem[] items) =>
        new() { Id = 1, Name = "Test", StorageLocationId = location, BuildQuantity = build, Items = items.ToList() };

    [Fact]
    public void Each_piece_is_allocated_only_once()
    {
        // Zwei Positionen mit demselben Bauteil teilen sich 10 Stück.
        var parts = new List<Part> { Part(1, (10, [(100, 1, 10)])) };
        var project = Project(null, 1,
            new ProjectItem { Id = 1, PartId = 1, Quantity = 6, SortOrder = 0 },
            new ProjectItem { Id = 2, PartId = 1, Quantity = 6, SortOrder = 1 });

        var allocations = ProjectPlanner.Allocate(project, parts, Locations);

        Assert.Equal(10, allocations.Sum(a => a.Quantity));
        Assert.Equal(6, allocations.Where(a => a.Item.Id == 1).Sum(a => a.Quantity));
        Assert.Equal(4, allocations.Where(a => a.Item.Id == 2).Sum(a => a.Quantity));
    }

    [Fact]
    public void Project_storage_first_including_sub_locations_then_largest_stock()
    {
        var parts = new List<Part> { Part(1, (10, [(100, 1, 50), (101, 3, 4), (102, null, 80)])) };
        var project = Project(2, 3, new ProjectItem { Id = 1, PartId = 1, Quantity = 20 });

        var allocations = ProjectPlanner.Allocate(project, parts, Locations);

        // 60 gebraucht: 4 aus dem Fach in der Projektkiste, dann 56 vom größten Bestand.
        Assert.Collection(allocations,
            a => { Assert.Equal(101, a.Stock.Id); Assert.Equal(4, a.Quantity); Assert.True(a.InProject); },
            a => { Assert.Equal(102, a.Stock.Id); Assert.Equal(56, a.Quantity); Assert.False(a.InProject); });
    }

    [Fact]
    public void Fixed_variant_is_served_before_any_variant()
    {
        // Variante 10 hat 5 Stück, Variante 11 hat 5 Stück. Position 1 (beliebige Bauform) steht zuerst in der Liste,
        // Position 2 braucht genau Variante 10 – sie wird zuerst bedient, Position 1 weicht auf Variante 11 aus.
        var parts = new List<Part> { Part(1, (10, [(100, 1, 5)]), (11, [(101, 1, 5)])) };
        var project = Project(null, 1,
            new ProjectItem { Id = 1, PartId = 1, Quantity = 5, SortOrder = 0 },
            new ProjectItem { Id = 2, PartId = 1, PartVariantId = 10, Quantity = 5, SortOrder = 1 });

        var allocations = ProjectPlanner.Allocate(project, parts, Locations);

        Assert.Equal(100, Assert.Single(allocations, a => a.Item.Id == 2).Stock.Id);
        Assert.Equal(101, Assert.Single(allocations, a => a.Item.Id == 1).Stock.Id);
    }

    [Fact]
    public void Evaluate_reports_missing_and_state()
    {
        var parts = new List<Part> { Part(1, (10, [(100, 3, 8)])), Part(2, (20, [(200, 1, 3)])) };
        var project = Project(2, 2,
            new ProjectItem { Id = 1, PartId = 1, Quantity = 4 },   // 8 gebraucht, 8 im Projektlager
            new ProjectItem { Id = 2, PartId = 2, Quantity = 1 },   // 2 gebraucht, 3 im Lager
            new ProjectItem { Id = 3, PartId = 2, Quantity = 1 },   // 2 gebraucht, nur noch 1 übrig
            new ProjectItem { Id = 4, Name = "Platine", Quantity = 1 });

        var statuses = ProjectPlanner.Evaluate(project, parts, Locations, new Dictionary<int, string>(), new Dictionary<int, List<PriceSnapshot>>());

        Assert.Equal([ItemState.Kommissioniert, ItemState.Vorhanden, ItemState.Teilweise, ItemState.Fehlt], statuses.Select(s => s.State));
        Assert.Equal([0, 0, 1, 2], statuses.Select(s => s.Missing));
    }
}
