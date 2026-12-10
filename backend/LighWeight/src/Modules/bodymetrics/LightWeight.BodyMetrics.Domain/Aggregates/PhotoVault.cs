using LightWeight.BodyMetrics.Domain.Exceptions;
using LightWeight.BodyMetrics.Domain.ValueObjects;
using LightWeight.shared.BuildingBlocks;

namespace LightWeight.BodyMetrics.Domain.Aggregates;

/// <summary>
/// Per-user envelope-encryption metadata for progress photos. The server stores only the PBKDF2 salt,
/// iteration count and the wrapped (AES-GCM encrypted) photo key — never the password or raw key.
/// </summary>
public sealed class PhotoVault : AggregateRoot<Guid>
{
    /// <summary>Expected PBKDF2 random salt length, in bytes</summary>
    public const int SaltLengthBytes = 16;
    /// <summary>Minimum PBKDF2 iteration count accepted from clients (standard client uses 600,000)</summary>
    public const int MinIterations = 100_000;
    /// <summary>Upper bound on PBKDF2 iterations to guard against abusive payloads</summary>
    public const int MaxIterations = 2_000_000;
    /// <summary>Minimum wrapped key payload size (12-byte IV + 16-byte GCM auth tag)</summary>
    public const int MinWrappedKeyBytes = 28;
    /// <summary>Maximum wrapped key payload size, in bytes</summary>
    public const int MaxWrappedKeyBytes = 256;

    private PhotoVault(
        Guid id,
        Guid userId,
        byte[] salt,
        int iterations,
        byte[] wrappedKey,
        DateTime createdAt,
        DateTime updatedAt) : base(id)
    {
        UserId = userId;
        Salt = salt;
        Iterations = iterations;
        WrappedKey = wrappedKey;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
    }

    public Guid UserId { get; private set; }
    /// <summary>16-byte random PBKDF2 salt generated on the client</summary>
    public byte[] Salt { get; private set; }
    /// <summary>PBKDF2-SHA256 iteration count used to derive the wrapping key</summary>
    public int Iterations { get; private set; }
    /// <summary>AES-GCM encrypted data-encryption key (opaque to the server)</summary>
    public byte[] WrappedKey { get; private set; }
    /// <summary>When the vault was created (UTC)</summary>
    public DateTime CreatedAt { get; private set; }
    /// <summary>When the vault password/wrapped key was last updated (UTC)</summary>
    public DateTime UpdatedAt { get; private set; }

    /// <summary>Creates the photo vault for a user</summary>
    public static PhotoVault Create(Guid userId, byte[] salt, int iterations, byte[] wrappedKey, DateTime now)
    {
        MeasurementRules.EnsureUser(userId);
        EnsureValidParameters(salt, iterations, wrappedKey);

        return new PhotoVault(
            Guid.CreateVersion7(),
            userId,
            salt.ToArray(),
            iterations,
            wrappedKey.ToArray(),
            now,
            now);
    }

    /// <summary>
    /// Rotates the vault password by replacing the salt, iteration count and re-wrapped key.
    /// The underlying photo key does not change, so existing encrypted photos stay intact.
    /// </summary>
    public void ChangePassword(byte[] salt, int iterations, byte[] wrappedKey, DateTime now)
    {
        EnsureValidParameters(salt, iterations, wrappedKey);

        Salt = salt.ToArray();
        Iterations = iterations;
        WrappedKey = wrappedKey.ToArray();
        UpdatedAt = now;
    }

    private static void EnsureValidParameters(byte[] salt, int iterations, byte[] wrappedKey)
    {
        if (salt is null || salt.Length != SaltLengthBytes)
            throw new InvalidPhotoVaultParametersDomainException($"Salt must be exactly {SaltLengthBytes} bytes");

        if (iterations < MinIterations || iterations > MaxIterations)
            throw new InvalidPhotoVaultParametersDomainException($"Iterations must be between {MinIterations} and {MaxIterations}");

        if (wrappedKey is null || wrappedKey.Length < MinWrappedKeyBytes || wrappedKey.Length > MaxWrappedKeyBytes)
            throw new InvalidPhotoVaultParametersDomainException($"WrappedKey must be between {MinWrappedKeyBytes} and {MaxWrappedKeyBytes} bytes");
    }
}
