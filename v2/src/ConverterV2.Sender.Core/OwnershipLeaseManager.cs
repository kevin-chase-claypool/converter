using System.Security.Cryptography;
using System.Text;

namespace ConverterV2.Sender.Core;

public sealed record OwnerLeaseSnapshot(
    string OwnerId,
    DateTimeOffset ClaimedAt,
    DateTimeOffset ExpiresAt);

public sealed record OwnerLeaseClaim(
    string LeaseToken,
    OwnerLeaseSnapshot Snapshot);

public sealed class OwnershipLeaseManager
{
    private readonly object _gate = new();
    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _leaseDuration;
    private byte[]? _tokenHash;
    private OwnerLeaseSnapshot? _snapshot;

    public OwnershipLeaseManager(
        TimeProvider timeProvider,
        TimeSpan? leaseDuration = null)
    {
        _timeProvider = timeProvider ??
                        throw new ArgumentNullException(nameof(timeProvider));
        _leaseDuration = leaseDuration ?? TimeSpan.FromSeconds(60);
        if (_leaseDuration < TimeSpan.FromSeconds(10) ||
            _leaseDuration > TimeSpan.FromMinutes(10))
        {
            throw new ArgumentOutOfRangeException(nameof(leaseDuration));
        }
    }

    public OwnerLeaseClaim Claim(string ownerId)
    {
        ownerId = NormalizeOwnerId(ownerId);
        lock (_gate)
        {
            ClearExpired();
            if (_snapshot is not null)
            {
                throw new SenderLeaseException(
                    $"Owner lease is held by {_snapshot.OwnerId} until {_snapshot.ExpiresAt:O}.");
            }

            var token = Convert.ToHexString(
                RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
            var now = _timeProvider.GetUtcNow();
            _tokenHash = SHA256.HashData(Encoding.UTF8.GetBytes(token));
            _snapshot = new OwnerLeaseSnapshot(
                ownerId,
                now,
                now + _leaseDuration);
            return new OwnerLeaseClaim(token, _snapshot);
        }
    }

    public OwnerLeaseSnapshot Renew(string token)
    {
        lock (_gate)
        {
            var snapshot = RequireLocked(token);
            var now = _timeProvider.GetUtcNow();
            _snapshot = snapshot with { ExpiresAt = now + _leaseDuration };
            return _snapshot;
        }
    }

    public void Release(string token)
    {
        lock (_gate)
        {
            RequireLocked(token);
            _tokenHash = null;
            _snapshot = null;
        }
    }

    public OwnerLeaseSnapshot Require(string token)
    {
        lock (_gate)
        {
            return RequireLocked(token);
        }
    }

    public OwnerLeaseSnapshot? GetStatus()
    {
        lock (_gate)
        {
            ClearExpired();
            return _snapshot;
        }
    }

    private OwnerLeaseSnapshot RequireLocked(string token)
    {
        ClearExpired();
        if (_snapshot is null || _tokenHash is null)
        {
            throw new SenderLeaseException("No active owner lease.");
        }

        var suppliedHash = SHA256.HashData(
            Encoding.UTF8.GetBytes(token ?? ""));
        if (!CryptographicOperations.FixedTimeEquals(
                suppliedHash,
                _tokenHash))
        {
            throw new SenderLeaseException("Invalid owner lease.");
        }

        return _snapshot;
    }

    private void ClearExpired()
    {
        if (_snapshot is not null &&
            _timeProvider.GetUtcNow() >= _snapshot.ExpiresAt)
        {
            _tokenHash = null;
            _snapshot = null;
        }
    }

    private static string NormalizeOwnerId(string ownerId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerId);
        ownerId = ownerId.Trim();
        if (ownerId.Length > 100 ||
            ownerId.Any(character => char.IsControl(character)))
        {
            throw new ArgumentException(
                "OwnerId must be 1-100 printable characters.",
                nameof(ownerId));
        }

        return ownerId;
    }
}
