using System.Net;
using ApecShield.Domain.Common;
using ApecShield.Domain.Networks;

namespace ApecShield.UnitTests.Sessions;

public sealed class NetworkRangeTests
{
    [Theory]
    [InlineData("10.12.2.0/24")]
    [InlineData("192.168.0.0/16")]
    [InlineData("10.0.0.5/32")]
    [InlineData("2001:db8::/32")]
    public void Problem_AcceptsCanonicalRanges(string cidr) => NetworkRange.Problem(cidr).ShouldBeNull();

    [Theory]
    [InlineData("")]
    [InlineData("10.12.2.0")]
    [InlineData("10.12.2.0/33")]
    [InlineData("not-an-ip/24")]
    [InlineData("10.12.2.7/24")]
    [InlineData("2001:db8::1/32")]
    public void Problem_RejectsInvalidOrNonCanonical(string cidr) => NetworkRange.Problem(cidr).ShouldBe(NetworkRange.InvalidCode);

    [Theory]
    [InlineData("0.0.0.0/0")]
    [InlineData("::/0")]
    public void Problem_RejectsWholeAddressFamily(string cidr) => NetworkRange.Problem(cidr).ShouldBe(NetworkRange.TooWideCode);

    [Theory]
    [InlineData("10.12.2.200", true)]
    [InlineData("10.12.3.1", false)]
    [InlineData("::ffff:10.12.2.9", true)]
    public void Contains_MatchesIpv4AndMappedIpv6(string address, bool expected) =>
        NetworkRange.Contains([NetworkRange.Parse("10.12.2.0/24")], IPAddress.Parse(address)).ShouldBe(expected);

    [Fact]
    public void Contains_UnknownAddressIsOutside() => NetworkRange.Contains([NetworkRange.Parse("10.0.0.0/8")], null).ShouldBeFalse();

    [Fact]
    public void NamedNetwork_NormalizesAndDeduplicates()
    {
        var network = NamedNetwork.Create(" Lab 2 ", ["10.12.2.0/24", " 10.12.2.0/24", "2001:DB8::/32"]);

        network.Name.ShouldBe("Lab 2");
        network.Cidrs.ShouldBe(["10.12.2.0/24", "2001:db8::/32"]);
    }

    [Fact]
    public void NamedNetwork_RefusesUniversalRange() =>
        Should.Throw<DomainException>(() => NamedNetwork.Create("Everyone", ["0.0.0.0/0"])).Code.ShouldBe(NetworkRange.TooWideCode);
}
