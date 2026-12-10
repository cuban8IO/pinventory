using Pinventory.Services;

namespace Pinventory.Tests;

public class BomImportTests
{
    [Theory]
    [InlineData("4k7", "4,7kΩ")]
    [InlineData("4k7", "4.7k ohm")]
    [InlineData("4k7", "4700")]
    [InlineData("100n", "100nF")]
    [InlineData("100n", "0,1µF")]
    [InlineData("100n", "0.1uF")]
    [InlineData("1M", "1meg")]
    [InlineData("10R", "10Ω")]
    [InlineData("0R", "0")]
    [InlineData("4R7", "4.7Ω")]
    [InlineData("NE555", "ne555")]
    public void Equal_values_have_the_same_key(string a, string b) =>
        Assert.Equal(BomImport.ValueKey(a), BomImport.ValueKey(b));

    [Theory]
    [InlineData("1M", "1m")]   // Mega ist nicht milli
    [InlineData("10R", "10k")]
    [InlineData("10k", "100k")]
    [InlineData("100nF", "100pF")]
    public void Different_values_have_different_keys(string a, string b) =>
        Assert.NotEqual(BomImport.ValueKey(a), BomImport.ValueKey(b));

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void No_value_no_key(string? value) => Assert.Null(BomImport.ValueKey(value));

    [Theory]
    [InlineData(7, null, null, 7)]
    [InlineData(0, null, null, 1)]
    [InlineData(7, 10, null, 10)]
    [InlineData(7, null, 5, 10)]
    [InlineData(12, 10, 5, 15)]
    [InlineData(3, 25, 25, 25)]
    public void Order_quantity_respects_minimum_and_multiple(int needed, int? minimum, int? multiple, int expected) =>
        Assert.Equal(expected, BomImport.OrderQuantity(needed, minimum, multiple));

    [Fact]
    public void KiCad_csv_with_quoted_fields()
    {
        var table = BomImport.Parse(
            "﻿\"Reference\",\"Value\",\"Footprint\",\"Qty\",\"DNP\"\r\n" +
            "\"R1,R2,R3\",\"10k\",\"Resistor_SMD:R_0805_2012Metric\",\"3\",\"\"\r\n" +
            "\"C1\",\"100n \"\"X7R\"\"\",\"Capacitor_SMD:C_0603_1608Metric\",\"\",\"DNP\"\r\n" +
            "\r\n");

        Assert.Equal("KiCad", table.Format);
        Assert.Equal(["Reference", "Value", "Footprint", "Qty", "DNP"], table.Headers);
        Assert.Equal(2, table.Rows.Count);

        var lines = BomImport.BuildLines(table, []);
        Assert.Equal(2, lines.Count);
        Assert.Equal("R1,R2,R3", lines[0].References);
        Assert.Equal(3, lines[0].Quantity);
        Assert.True(lines[0].Include);
        Assert.Equal("100n \"X7R\"", lines[1].Value);
        Assert.Equal(1, lines[1].Quantity);          // ohne Menge: Zahl der Referenzen
        Assert.True(lines[1].DoNotPopulate);
        Assert.False(lines[1].Include);
    }

    [Fact]
    public void Semicolon_csv_and_jlcpcb_detection()
    {
        var table = BomImport.Parse("Comment;Designator;Footprint;LCSC\nNE555;U1;SOIC-8;C7593\n10k;R1 R2;0805;C17414\n");

        Assert.Equal("JLCPCB", table.Format);
        var lines = BomImport.BuildLines(table, []);
        Assert.Equal(["NE555", "10k"], lines.Select(l => l.Value));
        Assert.Equal(["C7593", "C17414"], lines.Select(l => l.LcscNumber));
        Assert.Equal(2, lines[1].Quantity);
    }

    [Fact]
    public void Only_the_first_column_of_a_kind_counts()
    {
        var table = BomImport.Parse("Value,Wert,Qty\n10k,22k,1\n");

        Assert.Equal([BomColumn.Wert, BomColumn.Ignorieren, BomColumn.Menge], table.Mapping);
    }

    [Fact]
    public void Empty_file_gives_empty_table()
    {
        var table = BomImport.Parse("\r\n\r\n");

        Assert.Empty(table.Headers);
        Assert.Empty(BomImport.BuildLines(table, []));
    }
}
