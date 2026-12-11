using System.Net;
using Pinventory.Services;
using Pinventory.Services.Auth;

namespace Pinventory.Tests;

public class PublicNetworkTests
{
    [Theory]
    [InlineData("8.8.8.8")]
    [InlineData("1.1.1.1")]
    [InlineData("172.32.0.1")]
    [InlineData("100.128.0.1")]
    [InlineData("2a00:1450:4001:80b::200e")]
    [InlineData("64:ff9b::808:808")]   // NAT64 auf 8.8.8.8
    public void Public_addresses(string address) => Assert.True(PublicNetwork.IsPublic(IPAddress.Parse(address)));

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("10.1.2.3")]
    [InlineData("172.16.0.1")]
    [InlineData("172.31.255.255")]
    [InlineData("192.168.178.1")]
    [InlineData("169.254.169.254")]
    [InlineData("100.64.0.1")]
    [InlineData("0.0.0.0")]
    [InlineData("224.0.0.1")]
    [InlineData("::1")]
    [InlineData("fe80::1")]
    [InlineData("fd00::1")]
    [InlineData("::ffff:192.168.1.1")]  // IPv4-gemappt
    [InlineData("64:ff9b::a00:1")]      // NAT64 auf 10.0.0.1
    [InlineData("2002:c0a8:101::1")]    // 6to4 auf 192.168.1.1
    [InlineData("2001:db8::1")]
    public void Internal_addresses(string address) => Assert.False(PublicNetwork.IsPublic(IPAddress.Parse(address)));
}

public class AuthSetupTests
{
    [Theory]
    [InlineData("/")]
    [InlineData("/parts?x=1")]
    [InlineData("/settings/users#top")]
    public void Local_return_urls(string url) => Assert.True(AuthSetup.IsLocal(url));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://evil.example")]
    [InlineData("//evil.example")]
    [InlineData("/\\evil.example")]
    [InlineData("parts")]
    [InlineData("/parts\r\nSet-Cookie: x=1")]   // Steuerzeichen: LocalRedirect würde mit Fehler 500 abbrechen
    [InlineData("/parts\tlist")]
    [InlineData("/\u0000")]
    public void Foreign_return_urls(string? url) => Assert.False(AuthSetup.IsLocal(url));

    [Fact]
    public void Generated_passwords_are_four_groups_without_lookalikes()
    {
        var passwords = Enumerable.Range(0, 50).Select(_ => AuthSetup.GeneratePassword()).ToList();

        Assert.All(passwords, p => Assert.Matches("^[a-z2-9]{4}(-[a-z2-9]{4}){3}$", p));
        Assert.All(passwords, p => Assert.DoesNotContain(p, c => c is 'l' or 'o' or 'i' or '0' or '1'));
        Assert.Equal(passwords.Count, passwords.Distinct().Count());
    }
}
