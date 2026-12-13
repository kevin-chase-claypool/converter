using ConverterV2.Sender.Core;

namespace ConverterV2.Tests;

public sealed class OwnershipLeaseTests
{
    [Fact]
    public void Only_one_owner_can_claim_and_token_controls_release()
    {
        var time = new AdjustableTimeProvider(
            new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero));
        var leases = new OwnershipLeaseManager(
            time,
            TimeSpan.FromSeconds(30));
        var claim = leases.Claim("windows-converter");

        Assert.Equal("windows-converter", claim.Snapshot.OwnerId);
        Assert.Throws<SenderLeaseException>(() => leases.Claim("hmi"));
        Assert.Throws<SenderLeaseException>(() => leases.Require("wrong-token"));
        Assert.Equal(
            claim.Snapshot,
            leases.Require(claim.LeaseToken));

        leases.Release(claim.LeaseToken);
        Assert.Null(leases.GetStatus());
        Assert.Equal("hmi", leases.Claim("hmi").Snapshot.OwnerId);
    }

    [Fact]
    public void Renew_extends_the_lease_and_expiry_allows_a_new_owner()
    {
        var time = new AdjustableTimeProvider(
            new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero));
        var leases = new OwnershipLeaseManager(
            time,
            TimeSpan.FromSeconds(30));
        var claim = leases.Claim("windows-converter");
        time.Advance(TimeSpan.FromSeconds(20));

        var renewed = leases.Renew(claim.LeaseToken);
        Assert.Equal(
            time.GetUtcNow() + TimeSpan.FromSeconds(30),
            renewed.ExpiresAt);
        time.Advance(TimeSpan.FromSeconds(31));
        Assert.Null(leases.GetStatus());
        Assert.Equal("hmi", leases.Claim("hmi").Snapshot.OwnerId);
    }

    [Fact]
    public void Invalid_owner_names_are_rejected()
    {
        var leases = new OwnershipLeaseManager(
            TimeProvider.System,
            TimeSpan.FromSeconds(30));

        Assert.Throws<ArgumentException>(() => leases.Claim(""));
        Assert.Throws<ArgumentException>(() =>
            leases.Claim(new string('x', 101)));
        Assert.Throws<ArgumentException>(() =>
            leases.Claim("bad\nowner"));
    }

    private sealed class AdjustableTimeProvider(DateTimeOffset value)
        : TimeProvider
    {
        private DateTimeOffset _value = value;

        public override DateTimeOffset GetUtcNow()
        {
            return _value;
        }

        public void Advance(TimeSpan duration)
        {
            _value += duration;
        }
    }
}
