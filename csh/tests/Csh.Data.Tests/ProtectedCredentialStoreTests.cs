using System.Text;
using Csh.Core;
using Csh.Data.Security;
using Xunit;

namespace Csh.Data.Tests;

public class ProtectedCredentialStoreTests
{
    private const string MasterPassword = "테스트-마스터-패스워드";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task 저장하지_않은_프로필은_null_이다()
    {
        using var workspace = new TempWorkspace();
        using var protector = new AesGcmSecretProtector(MasterPassword);
        using var store = new ProtectedCredentialStore(workspace.Paths, protector);

        Assert.Null(await store.TryGetAsync(Guid.NewGuid(), Ct));
    }

    [Fact]
    public async Task 비밀번호를_저장하고_다시_읽는다()
    {
        using var workspace = new TempWorkspace();
        using var protector = new AesGcmSecretProtector(MasterPassword);
        using var store = new ProtectedCredentialStore(workspace.Paths, protector);
        Guid id = Guid.NewGuid();

        await store.SaveAsync(id, SshCredentials.FromPassword("서버비밀번호"), Ct);
        SshCredentials? loaded = await store.TryGetAsync(id, Ct);

        Assert.NotNull(loaded);
        Assert.Equal("서버비밀번호", loaded.Password);
    }

    [Fact]
    public async Task 개인키_경로와_패스프레이즈도_왕복한다()
    {
        using var workspace = new TempWorkspace();
        using var protector = new AesGcmSecretProtector(MasterPassword);
        using var store = new ProtectedCredentialStore(workspace.Paths, protector);
        Guid id = Guid.NewGuid();

        await store.SaveAsync(id, SshCredentials.FromPrivateKey(@"C:\keys\id_ed25519", "패스프레이즈"), Ct);
        SshCredentials? loaded = await store.TryGetAsync(id, Ct);

        Assert.NotNull(loaded);
        Assert.Equal(@"C:\keys\id_ed25519", loaded.PrivateKeyPath);
        Assert.Equal("패스프레이즈", loaded.Passphrase);
        Assert.Null(loaded.Password);
    }

    [Fact]
    public async Task 디스크에는_평문이_남지_않는다()
    {
        using var workspace = new TempWorkspace();
        using var protector = new AesGcmSecretProtector(MasterPassword);
        using var store = new ProtectedCredentialStore(workspace.Paths, protector);

        await store.SaveAsync(Guid.NewGuid(), SshCredentials.FromPassword("절대로-평문이면-안됨"), Ct);
        string json = await File.ReadAllTextAsync(workspace.Paths.CredentialsFile, Ct);

        Assert.DoesNotContain("절대로-평문이면-안됨", json, StringComparison.Ordinal);
        Assert.Contains("csh1:aesgcm:", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task 개인키_경로는_비밀이_아니므로_평문으로_저장된다()
    {
        // 경로는 비밀이 아니고, 사용자가 파일을 열어 확인할 수 있는 편이 낫다.
        using var workspace = new TempWorkspace();
        using var protector = new AesGcmSecretProtector(MasterPassword);
        using var store = new ProtectedCredentialStore(workspace.Paths, protector);

        await store.SaveAsync(Guid.NewGuid(), SshCredentials.FromPrivateKey("/home/me/.ssh/id_rsa"), Ct);
        string json = await File.ReadAllTextAsync(workspace.Paths.CredentialsFile, Ct);

        Assert.Contains("/home/me/.ssh/id_rsa", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task 덮어쓰면_마지막_값이_남는다()
    {
        using var workspace = new TempWorkspace();
        using var protector = new AesGcmSecretProtector(MasterPassword);
        using var store = new ProtectedCredentialStore(workspace.Paths, protector);
        Guid id = Guid.NewGuid();

        await store.SaveAsync(id, SshCredentials.FromPassword("옛날비밀번호"), Ct);
        await store.SaveAsync(id, SshCredentials.FromPassword("새비밀번호"), Ct);

        SshCredentials? loaded = await store.TryGetAsync(id, Ct);
        Assert.Equal("새비밀번호", loaded?.Password);
    }

    [Fact]
    public async Task 삭제하면_사라지고_다른_프로필은_남는다()
    {
        using var workspace = new TempWorkspace();
        using var protector = new AesGcmSecretProtector(MasterPassword);
        using var store = new ProtectedCredentialStore(workspace.Paths, protector);
        Guid removed = Guid.NewGuid();
        Guid kept = Guid.NewGuid();

        await store.SaveAsync(removed, SshCredentials.FromPassword("지울것"), Ct);
        await store.SaveAsync(kept, SshCredentials.FromPassword("남길것"), Ct);
        await store.DeleteAsync(removed, Ct);

        Assert.Null(await store.TryGetAsync(removed, Ct));
        Assert.Equal("남길것", (await store.TryGetAsync(kept, Ct))?.Password);
    }

    [Fact]
    public async Task 없는_프로필_삭제는_조용히_넘어간다()
    {
        using var workspace = new TempWorkspace();
        using var protector = new AesGcmSecretProtector(MasterPassword);
        using var store = new ProtectedCredentialStore(workspace.Paths, protector);

        await store.DeleteAsync(Guid.NewGuid(), Ct);
    }

    [Fact]
    public async Task 다른_마스터_패스워드로는_읽히지_않는다()
    {
        // 데이터 폴더를 다른 PC 로 옮겼을 때(DPAPI) 벌어지는 상황과 같은 경로다.
        using var workspace = new TempWorkspace();
        Guid id = Guid.NewGuid();

        using (var writer = new AesGcmSecretProtector(MasterPassword))
        using (var writeStore = new ProtectedCredentialStore(workspace.Paths, writer))
        {
            await writeStore.SaveAsync(id, SshCredentials.FromPassword("비밀"), Ct);
        }

        using var reader = new AesGcmSecretProtector("전혀-다른-패스워드");
        using var readStore = new ProtectedCredentialStore(workspace.Paths, reader);

        // 반쪽짜리 자격증명으로 접속을 시도하면 원인 모를 인증 실패가 되므로 통째로 null 이어야 한다.
        Assert.Null(await readStore.TryGetAsync(id, Ct));
    }

    [Fact]
    public async Task 자격증명_파일이_깨져도_예외를_던지지_않는다()
    {
        // 세션 목록은 살아 있어야 하고, 비밀번호만 다시 물어보면 된다.
        using var workspace = new TempWorkspace();
        await File.WriteAllTextAsync(workspace.Paths.CredentialsFile, "완전히 깨진 내용 {{{", Encoding.UTF8, Ct);

        using var protector = new AesGcmSecretProtector(MasterPassword);
        using var store = new ProtectedCredentialStore(workspace.Paths, protector);

        Assert.Null(await store.TryGetAsync(Guid.NewGuid(), Ct));
    }
}
