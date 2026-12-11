using System.Text;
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

    // ---------- Datei lesen ----------

    [Fact]
    public void Decode_reads_utf8()
    {
        const string text = "Wert;Menge\n100µF;2\n";

        Assert.Equal(text, BomImport.Decode(Encoding.UTF8.GetBytes(text)));
    }

    [Fact]
    public void Decode_reads_utf16_with_byte_order_mark()
    {
        const string text = "Wert\t€\n";

        Assert.Equal(text, BomImport.Decode([.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes(text)]));
        Assert.Equal(text, BomImport.Decode([.. Encoding.BigEndianUnicode.GetPreamble(), .. Encoding.BigEndianUnicode.GetBytes(text)]));
    }

    [Fact]
    public void Decode_falls_back_to_windows_1252()
    {
        // Älterer Excel-Export: „a“ – € ä in Windows-1252, kein gültiges UTF-8
        byte[] bytes = [0x93, (byte)'a', 0x94, (byte)' ', 0x96, (byte)' ', 0x80, (byte)' ', 0xE4];

        Assert.Equal("“a” – € ä", BomImport.Decode(bytes));
    }

    [Theory]
    [InlineData("sep=;\nValue;Qty\n10k;2\n")]
    [InlineData("sep=;\r\nValue;Qty\r\n10k;2\r\n")]
    [InlineData("SEP=;\nValue;Qty\n10k;2")]
    public void Excel_separator_line_sets_the_delimiter_and_is_skipped(string content)
    {
        var table = BomImport.Parse(content);

        Assert.Equal(["Value", "Qty"], table.Headers);
        Assert.Equal(["10k", "2"], Assert.Single(table.Rows));
    }

    [Fact]
    public void Quote_inside_a_value_stays_a_character()
    {
        var table = BomImport.Parse("Value,Footprint,Qty\nHeader 0.1\" 1x04,PinHeader_1x04,1\n10k,R_0805,2\n");

        Assert.Equal(2, table.Rows.Count);
        Assert.Equal(["Header 0.1\" 1x04", "PinHeader_1x04", "1"], table.Rows[0]);
        Assert.Equal(["10k", "R_0805", "2"], table.Rows[1]);
    }

    [Fact]
    public void Old_mac_line_endings()
    {
        var table = BomImport.Parse("Value,Qty\r10k,2\r22k,3\r");

        Assert.Equal(["Value", "Qty"], table.Headers);
        Assert.Equal(2, table.Rows.Count);
        Assert.Equal(["22k", "3"], table.Rows[1]);
    }

    [Fact]
    public void Spaces_before_a_quoted_field_are_dropped()
    {
        var table = BomImport.Parse("Reference,Value\n \"R1,R2\", \"10k\"\n");

        Assert.Equal(["R1,R2", "10k"], Assert.Single(table.Rows));
    }

    [Fact]
    public void Quoted_field_may_span_lines()
    {
        var table = BomImport.Parse("Value;Note\n10k;\"first\r\nsecond\"\n22k;\n");

        Assert.Equal(2, table.Rows.Count);
        Assert.Equal("first\r\nsecond", table.Rows[0][1]);
        Assert.Equal(["22k", ""], table.Rows[1]);
    }
}
