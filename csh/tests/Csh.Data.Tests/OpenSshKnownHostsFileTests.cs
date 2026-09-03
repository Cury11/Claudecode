using System.Security.Cryptography;
using System.Text;
using Csh.Core;
using Xunit;

namespace Csh.Data.Tests;

public class OpenSshKnownHostsFileTests
{
    // 실제 형태를 흉내 낸 고정 키. 값 자체에 의미는 없고 base64 로 읽히기만 하면 된다.
    private const string KeyA = "AAAAC3NzaC1lZDI1NTE5AAAAIAABAgMEBQYHCAkKCwwNDg8QERITFBUWFxgZGhscHR4f";
    private const string KeyB = "AAAAC3NzaC1lZDI1NTE5AAAAIAMKERgfJi00O0JJUFdeZWxzeoGIj5adpKuyucDHztXc";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static HostKeyInfo Key(string host = "web-01", int port = 22, string encoded = KeyA, string algorithm = "ssh-ed25519")
        => new(host, port, algorithm, Convert.FromBase64String(encoded), "지문은판정에쓰이지않음");

    private static async Task WriteAsync(TempWorkspace workspace, params string[] lines)
        => await File.WriteAllTextAsync(
            workspace.Paths.KnownHostsFile,
            string.Join('\n', lines) + '\n',
            Encoding.UTF8,
            TestContext.Current.CancellationToken);

    [Fact]
    public async Task 파일이_없으면_처음_보는_호스트다()
    {
        using var workspace = new TempWorkspace();
        using var store = new OpenSshKnownHostsFile(workspace.Paths);

        Assert.Equal(HostKeyVerdict.Unknown, await store.CheckAsync(Key(), Ct));
    }

    [Fact]
    public async Task 같은_호스트의_같은_키는_Known()
    {
        using var workspace = new TempWorkspace();
        await WriteAsync(workspace, $"web-01 ssh-ed25519 {KeyA}");
        using var store = new OpenSshKnownHostsFile(workspace.Paths);

        Assert.Equal(HostKeyVerdict.Known, await store.CheckAsync(Key(), Ct));
    }

    [Fact]
    public async Task 같은_호스트의_다른_키는_Changed()
    {
        // 중간자 공격의 전형적인 신호. 이걸 Unknown 으로 뭉개면 경고가 무의미해진다.
        using var workspace = new TempWorkspace();
        await WriteAsync(workspace, $"web-01 ssh-ed25519 {KeyB}");
        using var store = new OpenSshKnownHostsFile(workspace.Paths);

        Assert.Equal(HostKeyVerdict.Changed, await store.CheckAsync(Key(), Ct));
    }

    [Fact]
    public async Task 다른_호스트의_항목은_영향을_주지_않는다()
    {
        using var workspace = new TempWorkspace();
        await WriteAsync(workspace, $"db-01 ssh-ed25519 {KeyB}");
        using var store = new OpenSshKnownHostsFile(workspace.Paths);

        Assert.Equal(HostKeyVerdict.Unknown, await store.CheckAsync(Key(), Ct));
    }

    [Fact]
    public async Task 비표준_포트는_대괄호_형식으로_구분된다()
    {
        // OpenSSH 규칙. 2222 포트의 서버가 22 포트 항목과 섞이면 안 된다.
        using var workspace = new TempWorkspace();
        await WriteAsync(workspace, $"[web-01]:2222 ssh-ed25519 {KeyA}");
        using var store = new OpenSshKnownHostsFile(workspace.Paths);

        Assert.Equal(HostKeyVerdict.Known, await store.CheckAsync(Key(port: 2222), Ct));
        Assert.Equal(HostKeyVerdict.Unknown, await store.CheckAsync(Key(port: 22), Ct));
    }

    [Fact]
    public async Task 쉼표로_묶인_여러_호스트를_모두_인식한다()
    {
        using var workspace = new TempWorkspace();
        await WriteAsync(workspace, $"web-01,10.0.0.1 ssh-ed25519 {KeyA}");
        using var store = new OpenSshKnownHostsFile(workspace.Paths);

        Assert.Equal(HostKeyVerdict.Known, await store.CheckAsync(Key("web-01"), Ct));
        Assert.Equal(HostKeyVerdict.Known, await store.CheckAsync(Key("10.0.0.1"), Ct));
    }

    [Fact]
    public async Task 와일드카드_패턴을_처리한다()
    {
        using var workspace = new TempWorkspace();
        await WriteAsync(workspace, $"*.example.com ssh-ed25519 {KeyA}");
        using var store = new OpenSshKnownHostsFile(workspace.Paths);

        Assert.Equal(HostKeyVerdict.Known, await store.CheckAsync(Key("web-01.example.com"), Ct));
        Assert.Equal(HostKeyVerdict.Unknown, await store.CheckAsync(Key("web-01.other.com"), Ct));
    }

    [Fact]
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Security",
        "CA5350:Do Not Use Weak Cryptographic Algorithms",
        Justification = "OpenSSH known_hosts 의 해시 형식이 HMAC-SHA1 로 규정되어 있어, 그 형식의 픽스처를 만들려면 같은 알고리즘을 써야 한다.")]
    public async Task 해시된_항목도_대조된다()
    {
        // HashKnownHosts 를 쓰는 환경에서 이미 아는 서버가 매번 Unknown 으로 나오면
        // 지문 확인 창이 남발되고 결국 사용자가 경고를 습관적으로 무시하게 된다.
        using var workspace = new TempWorkspace();

        byte[] salt = RandomNumberGenerator.GetBytes(20);
        byte[] hash = HMACSHA1.HashData(salt, Encoding.UTF8.GetBytes("web-01"));
        string pattern = $"|1|{Convert.ToBase64String(salt)}|{Convert.ToBase64String(hash)}";

        await WriteAsync(workspace, $"{pattern} ssh-ed25519 {KeyA}");
        using var store = new OpenSshKnownHostsFile(workspace.Paths);

        Assert.Equal(HostKeyVerdict.Known, await store.CheckAsync(Key("web-01"), Ct));
        Assert.Equal(HostKeyVerdict.Unknown, await store.CheckAsync(Key("web-02"), Ct));
    }

    [Fact]
    public async Task 폐기된_키는_Revoked_이며_다른_항목보다_우선한다()
    {
        using var workspace = new TempWorkspace();
        await WriteAsync(
            workspace,
            $"web-01 ssh-ed25519 {KeyA}",
            $"@revoked web-01 ssh-ed25519 {KeyA}");

        using var store = new OpenSshKnownHostsFile(workspace.Paths);

        Assert.Equal(HostKeyVerdict.Revoked, await store.CheckAsync(Key(), Ct));
    }

    [Fact]
    public async Task cert_authority_항목은_일치로_치지_않는다()
    {
        // 인증서 기반 호스트키는 아직 지원하지 않는다. 아는 척하면 검증을 건너뛰는 셈이 된다.
        using var workspace = new TempWorkspace();
        await WriteAsync(workspace, $"@cert-authority web-01 ssh-ed25519 {KeyA}");
        using var store = new OpenSshKnownHostsFile(workspace.Paths);

        Assert.Equal(HostKeyVerdict.Unknown, await store.CheckAsync(Key(), Ct));
    }

    [Fact]
    public async Task 알고리즘이_다르면_바뀐_것이_아니라_모르는_것이다()
    {
        // 같은 서버가 ed25519 와 rsa 키를 각각 갖는 것은 정상이다.
        using var workspace = new TempWorkspace();
        await WriteAsync(workspace, $"web-01 ssh-rsa {KeyB}");
        using var store = new OpenSshKnownHostsFile(workspace.Paths);

        Assert.Equal(HostKeyVerdict.Unknown, await store.CheckAsync(Key(algorithm: "ssh-ed25519"), Ct));
    }

    [Fact]
    public async Task 주석과_빈_줄과_깨진_줄은_건너뛴다()
    {
        using var workspace = new TempWorkspace();
        await WriteAsync(
            workspace,
            "# 이건 주석",
            string.Empty,
            "필드가모자란줄",
            "@모르는마커 web-01 ssh-ed25519 " + KeyA,
            $"web-01 ssh-ed25519 {KeyA}");

        using var store = new OpenSshKnownHostsFile(workspace.Paths);

        // 깨진 줄 하나 때문에 뒤의 정상 항목을 못 읽으면 안 된다.
        Assert.Equal(HostKeyVerdict.Known, await store.CheckAsync(Key(), Ct));
    }

    [Fact]
    public async Task 신뢰하면_다음_조회에서_Known_이_된다()
    {
        using var workspace = new TempWorkspace();
        using var store = new OpenSshKnownHostsFile(workspace.Paths);
        HostKeyInfo key = Key();

        Assert.Equal(HostKeyVerdict.Unknown, await store.CheckAsync(key, Ct));
        await store.TrustAsync(key, Ct);

        Assert.Equal(HostKeyVerdict.Known, await store.CheckAsync(key, Ct));
    }

    [Fact]
    public async Task 신뢰_추가는_기존_내용을_보존한다()
    {
        using var workspace = new TempWorkspace();
        await WriteAsync(workspace, $"db-01 ssh-ed25519 {KeyB}");
        using var store = new OpenSshKnownHostsFile(workspace.Paths);

        await store.TrustAsync(Key("web-01"), Ct);

        Assert.Equal(HostKeyVerdict.Known, await store.CheckAsync(Key("web-01"), Ct));
        Assert.Equal(HostKeyVerdict.Known, await store.CheckAsync(Key("db-01", encoded: KeyB), Ct));
    }

    [Fact]
    public async Task 개행으로_끝나지_않는_파일에_추가해도_줄이_붙지_않는다()
    {
        using var workspace = new TempWorkspace();
        await File.WriteAllTextAsync(
            workspace.Paths.KnownHostsFile,
            $"db-01 ssh-ed25519 {KeyB}",   // 마지막 개행 없음
            Encoding.UTF8,
            Ct);

        using var store = new OpenSshKnownHostsFile(workspace.Paths);
        await store.TrustAsync(Key("web-01"), Ct);

        Assert.Equal(HostKeyVerdict.Known, await store.CheckAsync(Key("web-01"), Ct));
        Assert.Equal(HostKeyVerdict.Known, await store.CheckAsync(Key("db-01", encoded: KeyB), Ct));
    }

    [Fact]
    public async Task 파일에_BOM_이_붙지_않는다()
    {
        // BOM 이 붙으면 OpenSSH 가 첫 줄을 해석하지 못한다.
        // 실제로 ssh-keygen -F 가 항목을 못 찾는 것을 확인하고 잡은 버그다.
        using var workspace = new TempWorkspace();
        using var store = new OpenSshKnownHostsFile(workspace.Paths);

        await store.TrustAsync(Key(), Ct);
        byte[] bytes = await File.ReadAllBytesAsync(workspace.Paths.KnownHostsFile, Ct);

        Assert.True(bytes.Length >= 3);
        Assert.False(bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, "known_hosts 파일에 UTF-8 BOM 이 있으면 안 된다.");
        Assert.Equal((byte)'w', bytes[0]);
    }

    [Fact]
    public async Task 비표준_포트를_신뢰하면_대괄호_형식으로_기록된다()
    {
        using var workspace = new TempWorkspace();
        using var store = new OpenSshKnownHostsFile(workspace.Paths);

        await store.TrustAsync(Key(port: 2222), Ct);
        string content = await File.ReadAllTextAsync(workspace.Paths.KnownHostsFile, Ct);

        // OpenSSH 와 형식이 맞아야 사용자가 파일을 읽고 다룰 수 있다.
        Assert.Contains("[web-01]:2222 ssh-ed25519 ", content, StringComparison.Ordinal);
    }
}
