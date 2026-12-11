using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Pinventory.Services;

namespace Pinventory.Tests;

public class MouserClientTests
{
    // ---------- Anzeige der Mouser-Bestellungen ----------

    [Fact]
    public void On_order_is_shown_in_german()
    {
        using var _ = new Culture("de-DE");

        Assert.Equal("1.000 am 15.01.2027; 500", MouserClient.DisplayOnOrder("1000@2027-01-15; 500"));
    }

    [Fact]
    public void On_order_is_shown_in_english()
    {
        using var _ = new Culture("en-US");

        Assert.Equal("1,000 on 1/15/2027; 500", MouserClient.DisplayOnOrder("1000@2027-01-15; 500"));
    }

    [Theory]
    [InlineData("1.000 am 15.01.2027; 500")]   // schon formatiert (frühere Version)
    [InlineData("1,000 on 1/15/2027")]
    [InlineData("1000@15.01.2027")]
    [InlineData("1000@2027-01-15@x")]
    public void Older_on_order_texts_stay_as_they_are(string stored)
    {
        using var _ = new Culture("de-DE");

        Assert.Equal(stored, MouserClient.DisplayOnOrder(stored));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void No_orders_nothing_to_show(string? stored) => Assert.Null(MouserClient.DisplayOnOrder(stored));

    // ---------- Abfrage über die Bestellnummer ----------

    [Fact]
    public async Task Part_number_lookup_ignores_other_parts()
    {
        var number = Unique("595-SN74HC165N");
        var client = Client(Part(number + "E4"));

        Assert.Null(await client.GetByPartNumberAsync(number));
    }

    [Fact]
    public async Task Part_number_lookup_ignores_case_dashes_and_spaces()
    {
        var number = Unique("595-SN74HC165N");
        var client = Client(Part(number + "E4"), Part(number));

        var part = await client.GetByPartNumberAsync(" " + number.Replace("-", " ").ToLowerInvariant());

        Assert.NotNull(part);
        Assert.Equal(number, part.MouserPartNumber);
    }

    [Fact]
    public async Task Stored_values_do_not_depend_on_the_users_language()
    {
        using var _ = new Culture("de-DE");
        var number = Unique("511-LM317T");
        var client = Client(Part(number) + """
            , "AvailabilityOnOrder": [ { "Quantity": 1000, "Date": "2027-01-15T00:00:00" }, { "Quantity": 500 } ],
              "PriceBreaks": [ { "Quantity": 1, "RawPrice": 0.5, "Currency": "EUR" } ]
            """);

        var part = await client.GetByPartNumberAsync(number);

        Assert.NotNull(part);
        Assert.Equal("1000@2027-01-15; 500", part.OnOrder);
        Assert.Equal("0.500 EUR", part.Price);
    }

    // ---------- Hilfen ----------

    /// <summary>Eigene Nummer je Test – der Cache des Clients ist statisch und wird von allen Tests geteilt.</summary>
    private static string Unique(string number) => $"{number}-{Guid.NewGuid():N}"[..(number.Length + 9)].ToUpperInvariant();

    /// <summary>Beginn eines Treffers im Antwortformat der Mouser API, ohne schließende Klammer.</summary>
    private static string Part(string mouserPartNumber) =>
        $$"""{ "MouserPartNumber": "{{mouserPartNumber}}", "ManufacturerPartNumber": "X", "Manufacturer": "TI" """;

    private static MouserClient Client(params string[] parts)
    {
        var json = $$"""{ "Errors": [], "SearchResults": { "NumberOfResult": {{parts.Length}}, "Parts": [ {{string.Join(", ", parts.Select(p => p + "}"))}} ] } }""";
        var http = new HttpClient(new FakeMouser(json)) { BaseAddress = new Uri("https://api.mouser.test/api/v1/") };
        return new MouserClient(http, new FakeOptions(), NullLogger<MouserClient>.Instance);
    }

    private sealed class FakeMouser(string json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
    }

    private sealed class FakeOptions : IOptionsMonitor<MouserOptions>
    {
        public MouserOptions CurrentValue { get; } = new() { ApiKey = "test" };
        public MouserOptions Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<MouserOptions, string?> listener) => null;
    }

    private sealed class Culture : IDisposable
    {
        private readonly CultureInfo culture = CultureInfo.CurrentCulture, uiCulture = CultureInfo.CurrentUICulture;

        public Culture(string name) => CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new CultureInfo(name);

        public void Dispose()
        {
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = uiCulture;
        }
    }
}
