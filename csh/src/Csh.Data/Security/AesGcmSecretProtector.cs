using System.Security.Cryptography;
using System.Text;
using Csh.Core.Storage;

namespace Csh.Data.Security;

/// <summary>
/// 마스터 패스워드에서 유도한 키로 AES-GCM 암호화한다.
/// </summary>
/// <remarks>
/// 두 가지 역할을 한다.
/// <list type="number">
///   <item>DPAPI 를 쓸 수 없는 Linux 작업공간에서 저장 계층을 실제로 테스트하는 수단</item>
///   <item>데이터 폴더를 USB 로 들고 다니는 이식 모드의 실제 구현체 (UI 노출은 M5~M6)</item>
/// </list>
/// <para>
/// GCM 이므로 변조된 토큰은 복호화 단계에서 인증 실패로 걸러진다.
/// PBKDF2 는 비싸므로(의도된 것이다) <b>쓰기용 키는 인스턴스마다 한 번만</b> 유도하고,
/// 읽을 때는 토큰에 담긴 솔트로 유도하되 직전 결과를 기억해 반복 비용을 없앤다.
/// </para>
/// </remarks>
public sealed class AesGcmSecretProtector : ISecretProtector, IDisposable
{
    private const int SaltSize = 16;
    private const int NonceSize = 12;   // GCM 권장 96비트
    private const int TagSize = 16;
    private const int KeySize = 32;     // AES-256

    /// <summary>OWASP 권고(2023) 기준 PBKDF2-SHA256 반복 횟수.</summary>
    private const int Iterations = 600_000;

    private readonly byte[] _password;
    private readonly byte[] _writeSalt;
    private readonly byte[] _writeKey;

    private byte[]? _cachedSalt;
    private byte[]? _cachedKey;
    private bool _disposed;

    /// <param name="masterPassword">사용자가 입력한 마스터 패스워드.</param>
    /// <param name="writeSalt">
    /// 새로 쓰는 값에 사용할 솔트. 생략하면 무작위로 만든다.
    /// 테스트에서 결정적 결과가 필요할 때만 지정한다.
    /// </param>
    public AesGcmSecretProtector(string masterPassword, byte[]? writeSalt = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(masterPassword);

        _password = Encoding.UTF8.GetBytes(masterPassword);
        _writeSalt = writeSalt is null ? RandomNumberGenerator.GetBytes(SaltSize) : [.. writeSalt];

        if (_writeSalt.Length != SaltSize)
        {
            throw new ArgumentException($"솔트는 {SaltSize} 바이트여야 합니다.", nameof(writeSalt));
        }

        _writeKey = DeriveKey(_password, _writeSalt);
    }

    public string Scheme => "aesgcm";

    public string Protect(string plaintext)
    {
        ArgumentNullException.ThrowIfNull(plaintext);
        ObjectDisposedException.ThrowIf(_disposed, this);

        byte[] data = Encoding.UTF8.GetBytes(plaintext);
        byte[] nonce = RandomNumberGenerator.GetBytes(NonceSize);
        byte[] ciphertext = new byte[data.Length];
        byte[] tag = new byte[TagSize];

        try
        {
            using var aes = new AesGcm(_writeKey, TagSize);
            aes.Encrypt(nonce, data, ciphertext, tag);

            // salt || nonce || tag || ciphertext
            byte[] payload = new byte[SaltSize + NonceSize + TagSize + ciphertext.Length];
            _writeSalt.CopyTo(payload, 0);
            nonce.CopyTo(payload, SaltSize);
            tag.CopyTo(payload, SaltSize + NonceSize);
            ciphertext.CopyTo(payload, SaltSize + NonceSize + TagSize);

            return SecretToken.Format(Scheme, payload);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(data);
        }
    }

    public string? TryUnprotect(string token)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!SecretToken.TryParse(token, out string scheme, out byte[] payload) || scheme != Scheme)
        {
            return null;
        }

        if (payload.Length < SaltSize + NonceSize + TagSize)
        {
            return null;
        }

        ReadOnlySpan<byte> span = payload;
        ReadOnlySpan<byte> salt = span[..SaltSize];
        ReadOnlySpan<byte> nonce = span.Slice(SaltSize, NonceSize);
        ReadOnlySpan<byte> tag = span.Slice(SaltSize + NonceSize, TagSize);
        ReadOnlySpan<byte> ciphertext = span[(SaltSize + NonceSize + TagSize)..];

        byte[] key = GetKeyForSalt(salt);
        byte[] data = new byte[ciphertext.Length];

        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(nonce, ciphertext, tag, data);
            return Encoding.UTF8.GetString(data);
        }
        catch (CryptographicException)
        {
            // 마스터 패스워드가 틀렸거나 토큰이 변조됐다. 둘 다 "못 읽음"으로 같게 다룬다.
            return null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(data);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        CryptographicOperations.ZeroMemory(_password);
        CryptographicOperations.ZeroMemory(_writeKey);

        if (_cachedKey is not null)
        {
            CryptographicOperations.ZeroMemory(_cachedKey);
        }
    }

    /// <summary>같은 솔트로 반복 호출될 때 PBKDF2 를 다시 돌리지 않는다.</summary>
    private byte[] GetKeyForSalt(ReadOnlySpan<byte> salt)
    {
        if (salt.SequenceEqual(_writeSalt))
        {
            return _writeKey;
        }

        if (_cachedSalt is not null && salt.SequenceEqual(_cachedSalt))
        {
            return _cachedKey!;
        }

        byte[] saltCopy = salt.ToArray();
        byte[] key = DeriveKey(_password, saltCopy);

        if (_cachedKey is not null)
        {
            CryptographicOperations.ZeroMemory(_cachedKey);
        }

        _cachedSalt = saltCopy;
        _cachedKey = key;
        return key;
    }

    private static byte[] DeriveKey(byte[] password, byte[] salt)
        => Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
}
