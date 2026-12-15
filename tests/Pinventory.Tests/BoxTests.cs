using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Pinventory.Data;

namespace Pinventory.Tests;

public class BoxLayoutTests
{
    [Fact]
    public void Grid_numbers_row_by_row_from_the_top_left()
    {
        var layout = BoxLayout.Grid(2, 3);

        Assert.Equal("1,2,3/4,5,6", layout.ToString());
        Assert.Equal(6, layout.Count);
        Assert.Equal(new Compartment(5, 1, 1, 1, 1), layout.Compartments[4]);
    }

    [Fact]
    public void Merge_creates_one_rectangular_compartment_and_renumbers()
    {
        var merged = BoxLayout.Grid(2, 3).Merge([1, 2])!;

        Assert.Equal("1,1,2/3,4,5", merged.ToString());
        Assert.Equal(new Compartment(1, 0, 0, 1, 2), merged.Compartments[0]);
        Assert.Equal(5, merged.Count);
    }

    [Fact]
    public void Merge_fills_the_enclosing_rectangle()
    {
        // 1 und 5 liegen diagonal – zusammengefasst wird das ganze 2×2-Feld.
        var merged = BoxLayout.Grid(2, 3).Merge([1, 5])!;

        Assert.Equal("1,1,2/1,1,3", merged.ToString());
        Assert.Equal(new Compartment(1, 0, 0, 2, 2), merged.Compartments[0]);
    }

    [Fact]
    public void Merge_refuses_to_cut_another_compartment()
    {
        // Fach 1 ist doppelt breit; das Rechteck um 2 und 4 würde seine rechte Hälfte anschneiden.
        var layout = BoxLayout.Parse("1,1,2/3,4,5");

        Assert.Null(layout.Merge([2, 4]));
        Assert.Equal("1,1,2/3,3,4", layout.Merge([3, 4])!.ToString());
    }

    [Fact]
    public void Merge_needs_at_least_two_compartments() =>
        Assert.Null(BoxLayout.Grid(2, 2).Merge([1]));

    [Fact]
    public void Split_turns_a_compartment_back_into_cells()
    {
        var split = BoxLayout.Parse("1,1,2/1,1,3").Split(1);

        Assert.Equal(BoxLayout.Grid(2, 3).ToString(), split.ToString());
    }

    [Fact]
    public void Resize_keeps_merged_compartments_that_still_fit()
    {
        var layout = BoxLayout.Parse("1,1,2/3,4,5");

        Assert.Equal("1,1,2/3,4,5/6,7,8", layout.Resize(3, 3).ToString());
        Assert.Equal("1,1/2,3", layout.Resize(2, 2).ToString());
        Assert.Equal("1", layout.Resize(0, 0).ToString());
    }

    [Theory]
    [InlineData(null, "1")]
    [InlineData("", "1")]
    [InlineData("1,2/3", "1")]           // ungleich lange Zeilen
    [InlineData("1,x", "1")]             // keine Zahl
    [InlineData("7,7,9/8,8,9", "1,1,2/3,3,2")]  // wird neu nummeriert
    [InlineData("1,2,1", "1,2,3")]       // Fach 1 ist kein Rechteck → aufgeteilt
    public void Parse_repairs_invalid_layouts(string? text, string expected) =>
        Assert.Equal(expected, BoxLayout.Parse(text).ToString());
}

public class BoxStackTests
{
    private static StorageLocation Box(int number, int? slot = null) =>
        new() { Id = number, Kind = LocationKind.Box, Number = number, Name = $"Box {number}", Slot = slot };

    [Fact]
    public void Boxes_without_slot_stand_alone()
    {
        var stacks = Boxes.Stacks([Box(2), Box(1), Box(3)]);

        Assert.Equal([[1], [2], [3]], stacks.Select(s => s.Select(b => b.Number!.Value).ToList()).ToList());
    }

    [Fact]
    public void Same_slot_forms_a_stack_lowest_number_at_the_bottom()
    {
        var stacks = Boxes.Stacks([Box(1, 1), Box(2, 1), Box(3), Box(4, 2), Box(5, 2)]);

        Assert.Equal([[1, 2], [3], [4, 5]], stacks.Select(s => s.Select(b => b.Number!.Value).ToList()).ToList());
    }

    [Fact]
    public void Slots_set_everywhere_decide_the_order()
    {
        var stacks = Boxes.Stacks([Box(1, 3), Box(2, 1), Box(3, 2), Box(4, 1)]);

        Assert.Equal([[2, 4], [3], [1]], stacks.Select(s => s.Select(b => b.Number!.Value).ToList()).ToList());
    }
}

public sealed class BoxTypeApplyTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly PinventoryDbContext db;

    public BoxTypeApplyTests()
    {
        connection.Open();
        db = new PinventoryDbContext(new DbContextOptionsBuilder<PinventoryDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
    }

    public void Dispose()
    {
        db.Dispose();
        connection.Dispose();
    }

    private async Task<(StorageLocation Box, BoxType Small, BoxType Large)> SetupAsync()
    {
        var box = new StorageLocation { Kind = LocationKind.Box, Number = 1, Name = "Box 1" };
        var small = new BoxType { Name = "2×2", Layout = BoxLayout.Grid(2, 2).ToString() };
        var large = new BoxType { Name = "2×3", Layout = BoxLayout.Grid(2, 3).ToString() };
        db.AddRange(box, small, large);
        await db.SaveChangesAsync();
        return (box, small, large);
    }

    private List<int> CompartmentNumbers(StorageLocation box) =>
        db.StorageLocations.AsNoTracking().Where(l => l.ParentId == box.Id && l.Kind == LocationKind.Fach)
            .Select(l => l.Number!.Value).OrderBy(n => n).ToList();

    [Fact]
    public async Task Applying_a_type_creates_the_compartments()
    {
        var (box, _, large) = await SetupAsync();

        Assert.Empty(await Boxes.ApplyTypeAsync(db, box, large));
        await db.SaveChangesAsync();

        Assert.Equal([1, 2, 3, 4, 5, 6], CompartmentNumbers(box));
        Assert.Equal(large.Id, db.StorageLocations.AsNoTracking().Single(l => l.Id == box.Id).BoxTypeId);
    }

    [Fact]
    public async Task Smaller_type_removes_empty_compartments_and_keeps_the_rest()
    {
        var (box, small, large) = await SetupAsync();
        await Boxes.ApplyTypeAsync(db, box, large);
        await db.SaveChangesAsync();
        var first = db.StorageLocations.Single(l => l.ParentId == box.Id && l.Number == 1).Id;

        Assert.Empty(await Boxes.ApplyTypeAsync(db, box, small));
        await db.SaveChangesAsync();

        Assert.Equal([1, 2, 3, 4], CompartmentNumbers(box));
        Assert.Contains(db.StorageLocations.AsNoTracking(), l => l.Id == first);
    }

    [Fact]
    public async Task Compartments_with_stock_block_a_smaller_type()
    {
        var (box, small, large) = await SetupAsync();
        await Boxes.ApplyTypeAsync(db, box, large);
        await db.SaveChangesAsync();
        var sixth = db.StorageLocations.Single(l => l.ParentId == box.Id && l.Number == 6);
        var part = new Part { Name = "Widerstand", Variants = [new PartVariant { Stock = [new StockItem { StorageLocationId = sixth.Id, Quantity = 5 }] }] };
        db.Parts.Add(part);
        await db.SaveChangesAsync();

        var blocked = await Boxes.ApplyTypeAsync(db, box, small);

        Assert.Equal([sixth.Id], blocked.Select(f => f.Id));
        db.ChangeTracker.Clear();
        Assert.Equal([1, 2, 3, 4, 5, 6], CompartmentNumbers(box));
    }
}
