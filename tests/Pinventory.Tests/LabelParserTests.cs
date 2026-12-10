using Pinventory.Services.Scanning;

namespace Pinventory.Tests;

public class LabelParserTests
{
    [Fact]
    public void Mouser_DataMatrix_with_typed_separators()
    {
        // Handscanner liefern die Steuerzeichen oft als Ersatztext.
        var label = LabelParser.Parse("[)>{RS}06{GS}K12345{GS}14K001{GS}P595-NE555P{GS}1PNE555P{GS}Q25{GS}11K0{GS}4LMY{GS}1TLOT7{GS}9D2432{RS}\u0004");

        Assert.Equal(LabelSource.Mouser, label.Source);
        Assert.Equal("NE555P", label.PartNumber);
        Assert.Equal("595-NE555P", label.MouserPartNumber);
        Assert.Equal(25, label.Quantity);
        Assert.Equal("12345", label.PurchaseOrder);
        Assert.Equal("MY", label.CountryOfOrigin);
        Assert.Equal("LOT7", label.LotCode);
        Assert.Equal("2432", label.DateCode);
        Assert.Equal("595-NE555P", label.SearchTerm);
    }

    [Fact]
    public void DigiKey_DataMatrix_with_control_characters()
    {
        var label = LabelParser.Parse("[)>\u001e06\u001dPRMCF0805FT10K0CT-ND\u001d1PRMCF0805FT10K0\u001dQ100\u001e\u0004");

        Assert.Equal(LabelSource.DigiKey, label.Source);
        Assert.Equal("RMCF0805FT10K0", label.PartNumber);
        Assert.Equal("RMCF0805FT10K0CT-ND", label.DigiKeyPartNumber);
        Assert.Null(label.MouserPartNumber);
        Assert.Equal(100, label.Quantity);
        Assert.Equal("RMCF0805FT10K0", label.SearchTerm);
    }

    [Fact]
    public void Lcsc_qr_code()
    {
        var label = LabelParser.Parse("{pbn:PICK2301,on:SO2301010001,pc:C25804,pm:0603WAF1002T5E,qty:100,mc:,cc:1,pdi:1,hp:null}");

        Assert.Equal(LabelSource.Lcsc, label.Source);
        Assert.Equal("0603WAF1002T5E", label.PartNumber);
        Assert.Equal("C25804", label.LcscPartNumber);
        Assert.Equal(100, label.Quantity);
        Assert.Equal("SO2301010001", label.PurchaseOrder);
    }

    [Theory]
    [InlineData("https://pinventory.local/l/1-02-03", "1-02-03")]
    [InlineData("http://192.168.1.5:8080/l/1.2.3/?x=1", "1-2-3")]
    [InlineData("/l/7", "7")]
    public void Pinventory_location_label(string raw, string code)
    {
        var label = LabelParser.Parse(raw);

        Assert.Equal(LabelSource.Location, label.Source);
        Assert.Equal(code, label.LocationCode);
    }

    [Fact]
    public void Plain_text_is_the_search_term()
    {
        var label = LabelParser.Parse("  BC547B\r\n");

        Assert.Equal(LabelSource.Text, label.Source);
        Assert.Equal("BC547B", label.SearchTerm);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \r\n")]
    public void Empty_input_is_unknown(string? raw)
    {
        var label = LabelParser.Parse(raw);

        Assert.Equal(LabelSource.Unknown, label.Source);
        Assert.Null(label.SearchTerm);
    }
}
