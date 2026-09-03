namespace Csh.Data.Security;

/// <summary>
/// 보호된 비밀의 직렬화 형식: <c>csh1:{방식}:{base64}</c>.
/// </summary>
/// <remarks>
/// 자기 서술적으로 만든 이유는 두 가지다.
/// 하나는 나중에 보호 방식을 바꿔도 기존 값을 읽을 수 있게 하려는 것이고,
/// 다른 하나는 "이 값은 DPAPI 로 만들어졌으니 이 PC 것이 아니다"를 복호화 시도 전에 판별하기 위해서다.
/// </remarks>
internal static class SecretToken
{
    private const string Version = "csh1";

    public static string Format(string scheme, ReadOnlySpan<byte> payload)
        => $"{Version}:{scheme}:{Convert.ToBase64String(payload)}";

    public static bool TryParse(string? token, out string scheme, out byte[] payload)
    {
        scheme = string.Empty;
        payload = [];

        if (string.IsNullOrEmpty(token))
        {
            return false;
        }

        string[] parts = token.Split(':', 3);
        if (parts.Length != 3 || parts[0] != Version || parts[1].Length == 0)
        {
            return false;
        }

        try
        {
            payload = Convert.FromBase64String(parts[2]);
        }
        catch (FormatException)
        {
            return false;
        }

        scheme = parts[1];
        return true;
    }
}
