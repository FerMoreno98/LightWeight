using LightWeight.BodyMetrics.Domain.Aggregates;
using LightWeight.BodyMetrics.Domain.Exceptions;

namespace LightWeight.BodyMetrics.UnitTests.Domain;

public class PhotoVaultTests
{
    private static readonly DateTime Now = new(2026, 11, 26, 10, 0, 0, DateTimeKind.Utc);
    private static byte[] ValidSalt() => Enumerable.Range(1, PhotoVault.SaltLengthBytes).Select(i => (byte)i).ToArray();
    private static byte[] ValidWrappedKey(int length = 60) => Enumerable.Repeat((byte)0xAB, length).ToArray();

    [Fact]
    public void Create_WithValidParameters_StoresDefensiveCopiesAndTimestamps()
    {
        var userId = Guid.CreateVersion7();
        byte[] salt = ValidSalt();
        byte[] wrapped = ValidWrappedKey();

        PhotoVault vault = PhotoVault.Create(userId, salt, 600_000, wrapped, Now);

        // Mutate caller arrays to confirm the aggregate holds defensive copies
        salt[0] = 0xFF;
        wrapped[0] = 0x00;

        Assert.Equal(userId, vault.UserId);
        Assert.Equal(600_000, vault.Iterations);
        Assert.Equal((byte)1, vault.Salt[0]);
        Assert.Equal((byte)0xAB, vault.WrappedKey[0]);
        Assert.Equal(Now, vault.CreatedAt);
        Assert.Equal(Now, vault.UpdatedAt);
    }

    [Fact]
    public void Create_WithEmptyUserId_ThrowsDomainException()
    {
        Assert.Throws<UserIdEmptyDomainException>(() =>
            PhotoVault.Create(Guid.Empty, ValidSalt(), 600_000, ValidWrappedKey(), Now));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    [InlineData(15)]
    [InlineData(17)]
    [InlineData(32)]
    public void Create_WithInvalidSaltLength_ThrowsDomainException(int saltLength)
    {
        Assert.Throws<InvalidPhotoVaultParametersDomainException>(() =>
            PhotoVault.Create(Guid.CreateVersion7(), new byte[saltLength], 600_000, ValidWrappedKey(), Now));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(99_999)]
    [InlineData(2_000_001)]
    public void Create_WithIterationsOutOfRange_ThrowsDomainException(int iterations)
    {
        Assert.Throws<InvalidPhotoVaultParametersDomainException>(() =>
            PhotoVault.Create(Guid.CreateVersion7(), ValidSalt(), iterations, ValidWrappedKey(), Now));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(27)]
    [InlineData(257)]
    public void Create_WithWrappedKeyOutOfRange_ThrowsDomainException(int wrappedKeyLength)
    {
        Assert.Throws<InvalidPhotoVaultParametersDomainException>(() =>
            PhotoVault.Create(Guid.CreateVersion7(), ValidSalt(), 600_000, new byte[wrappedKeyLength], Now));
    }

    [Fact]
    public void ChangePassword_ReplacesCryptoParametersAndUpdatesTimestampOnly()
    {
        PhotoVault vault = PhotoVault.Create(Guid.CreateVersion7(), ValidSalt(), 600_000, ValidWrappedKey(), Now);
        byte[] newSalt = Enumerable.Repeat((byte)0x42, PhotoVault.SaltLengthBytes).ToArray();
        byte[] newWrapped = Enumerable.Repeat((byte)0x99, 64).ToArray();
        DateTime later = Now.AddDays(5);

        vault.ChangePassword(newSalt, 700_000, newWrapped, later);

        Assert.Equal(newSalt, vault.Salt);
        Assert.Equal(700_000, vault.Iterations);
        Assert.Equal(newWrapped, vault.WrappedKey);
        Assert.Equal(Now, vault.CreatedAt);
        Assert.Equal(later, vault.UpdatedAt);
    }

    [Fact]
    public void ChangePassword_WithInvalidParameters_ThrowsAndPreservesExistingState()
    {
        byte[] originalSalt = ValidSalt();
        byte[] originalWrapped = ValidWrappedKey();
        PhotoVault vault = PhotoVault.Create(Guid.CreateVersion7(), originalSalt, 600_000, originalWrapped, Now);

        Assert.Throws<InvalidPhotoVaultParametersDomainException>(() =>
            vault.ChangePassword(new byte[4], 600_000, ValidWrappedKey(), Now.AddHours(1)));

        Assert.Equal(originalSalt, vault.Salt);
        Assert.Equal(600_000, vault.Iterations);
        Assert.Equal(originalWrapped, vault.WrappedKey);
        Assert.Equal(Now, vault.UpdatedAt);
    }
}
