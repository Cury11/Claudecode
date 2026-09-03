using Csh.Core.Storage;
using Csh.Data.Security;
using Xunit;

namespace Csh.Data.Tests;

public class SecretProtectorTests
{
    private const string Password = "마스터-패스워드-1234";

    [Fact]
    public void AES_왕복이_원문을_그대로_복원한다()
    {
        using var protector = new AesGcmSecretProtector(Password);

        string token = protector.Protect("서버비밀번호!@#한글");

        Assert.Equal("서버비밀번호!@#한글", protector.TryUnprotect(token));
    }

    [Fact]
    public void 토큰은_버전과_방식을_스스로_밝힌다()
    {
        // 나중에 보호 방식을 바꿔도 기존 값을 알아볼 수 있어야 한다.
        using var protector = new AesGcmSecretProtector(Password);

        string token = protector.Protect("x");

        Assert.StartsWith("csh1:aesgcm:", token, StringComparison.Ordinal);
    }

    [Fact]
    public void 같은_평문이라도_매번_다른_토큰이_나온다()
    {
        // nonce 가 재사용되면 GCM 의 보안 근거가 무너진다.
        using var protector = new AesGcmSecretProtector(Password);

        Assert.NotEqual(protector.Protect("같은값"), protector.Protect("같은값"));
    }

    [Fact]
    public void 마스터_패스워드가_다르면_복호화되지_않는다()
    {
        using var writer = new AesGcmSecretProtector(Password);
        using var reader = new AesGcmSecretProtector("틀린-패스워드");

        string token = writer.Protect("비밀");

        Assert.Null(reader.TryUnprotect(token));
    }

    [Fact]
    public void 변조된_토큰은_인증에_실패해_null_이_된다()
    {
        // AES-GCM 의 인증 태그가 있어서 한 바이트만 바뀌어도 걸러진다.
        using var protector = new AesGcmSecretProtector(Password);
        string token = protector.Protect("비밀");

        string[] parts = token.Split(':', 3);
        byte[] payload = Convert.FromBase64String(parts[2]);
        payload[^1] ^= 0xFF;
        string tampered = $"{parts[0]}:{parts[1]}:{Convert.ToBase64String(payload)}";

        Assert.Null(protector.TryUnprotect(tampered));
    }

    [Theory]
    [InlineData("")]
    [InlineData("그냥문자열")]
    [InlineData("csh1:aesgcm:이건base64가아님")]
    [InlineData("csh9:aesgcm:AAAA")]
    [InlineData("csh1:dpapi:AAAA")]
    [InlineData("csh1:aesgcm:AAAA")]
    public void 형식이_어긋난_토큰은_예외가_아니라_null_이다(string token)
    {
        // 저장 파일이 손상됐다고 앱이 죽으면 안 된다. "다시 물어보는" 흐름으로 이어져야 한다.
        using var protector = new AesGcmSecretProtector(Password);

        Assert.Null(protector.TryUnprotect(token));
    }

    [Fact]
    public void 쓰기용_솔트를_지정하면_같은_인스턴스가_재현된다()
    {
        byte[] salt = new byte[16];
        salt[0] = 42;

        using var first = new AesGcmSecretProtector(Password, salt);
        using var second = new AesGcmSecretProtector(Password, salt);

        // 인스턴스가 달라도 같은 (패스워드, 솔트) 면 서로의 값을 읽을 수 있어야 한다.
        Assert.Equal("교차확인", second.TryUnprotect(first.Protect("교차확인")));
    }

    [Fact]
    public void DPAPI_는_Windows_에서_왕복한다()
    {
        Assert.SkipUnless(DpapiSecretProtector.IsSupported, "DPAPI 는 Windows 에서만 동작합니다.");

        var protector = new DpapiSecretProtector();
        string token = protector.Protect("윈도우비밀번호");

        Assert.StartsWith("csh1:dpapi:", token, StringComparison.Ordinal);
        Assert.Equal("윈도우비밀번호", protector.TryUnprotect(token));
    }

    [Fact]
    public void DPAPI_는_Windows_가_아니면_Protect_에서_분명히_실패한다()
    {
        Assert.SkipWhen(DpapiSecretProtector.IsSupported, "Windows 에서는 이 경로를 탈 수 없습니다.");

        var protector = new DpapiSecretProtector();

        Assert.Throws<PlatformNotSupportedException>(() => protector.Protect("x"));
        Assert.Null(protector.TryUnprotect("csh1:dpapi:AAAA"));
    }

    [Fact]
    public void 보호기는_자기_방식_이름을_밝힌다()
    {
        // 저장소가 로그에 "어떤 방식으로 저장된 값인지"를 남길 때 쓴다.
        using var aes = new AesGcmSecretProtector(Password);

        Assert.Equal("aesgcm", aes.Scheme);
        Assert.Equal("dpapi", new DpapiSecretProtector().Scheme);
        Assert.IsAssignableFrom<ISecretProtector>(aes);
    }
}
