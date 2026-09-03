using System.Security.Cryptography;
using System.Text;
using Csh.Core.Storage;

namespace Csh.Data.Security;

/// <summary>
/// Windows DPAPI(현재 사용자 범위)로 비밀을 보호한다. Windows 에서의 기본 구현.
/// </summary>
/// <remarks>
/// 키 관리를 OS 에 맡기므로 우리가 마스터 키를 들고 있지 않아도 된다는 것이 장점이다.
/// 대신 <b>암호화한 Windows 계정에서만 복호화된다</b> — 다른 PC 로 데이터 폴더를 옮기면
/// 비밀번호는 복구되지 않고 <see cref="TryUnprotect"/> 가 null 을 돌려준다.
/// 이식성이 필요하면 <see cref="AesGcmSecretProtector"/>(마스터 패스워드 모드)를 쓴다.
/// </remarks>
public sealed class DpapiSecretProtector : ISecretProtector
{
    /// <summary>다른 앱이 만든 DPAPI 블롭과 섞이지 않도록 하는 추가 엔트로피.</summary>
    private static readonly byte[] Entropy = "CSH.SecretProtector.v1"u8.ToArray();

    public string Scheme => "dpapi";

    /// <summary>이 플랫폼에서 DPAPI 를 쓸 수 있는지.</summary>
    public static bool IsSupported => OperatingSystem.IsWindows();

    public string Protect(string plaintext)
    {
        ArgumentNullException.ThrowIfNull(plaintext);

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("DPAPI 는 Windows 에서만 사용할 수 있습니다.");
        }

        byte[] data = Encoding.UTF8.GetBytes(plaintext);
        try
        {
            byte[] blob = ProtectedData.Protect(data, Entropy, DataProtectionScope.CurrentUser);
            return SecretToken.Format(Scheme, blob);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(data);
        }
    }

    public string? TryUnprotect(string token)
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        if (!SecretToken.TryParse(token, out string scheme, out byte[] payload) || scheme != Scheme)
        {
            return null;
        }

        try
        {
            byte[] data = ProtectedData.Unprotect(payload, Entropy, DataProtectionScope.CurrentUser);
            try
            {
                return Encoding.UTF8.GetString(data);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(data);
            }
        }
        catch (CryptographicException)
        {
            // 다른 Windows 계정/PC 에서 만든 블롭. 오류가 아니라 "다시 물어봐야 하는 상태"다.
            return null;
        }
    }
}
