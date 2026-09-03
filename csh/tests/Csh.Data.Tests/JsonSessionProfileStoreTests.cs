using System.Text;
using Csh.Core;
using Xunit;

namespace Csh.Data.Tests;

public class JsonSessionProfileStoreTests
{
    /// <summary>테스트가 중간에 취소될 수 있도록 xunit 이 주는 토큰을 그대로 넘긴다.</summary>
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static SessionProfile Profile(string name, string host = "10.0.0.1")
        => SessionProfile.Create(name, host, "deploy");

    [Fact]
    public async Task 파일이_없으면_빈_목록이다()
    {
        using var workspace = new TempWorkspace();
        using var store = new JsonSessionProfileStore(workspace.Paths);

        Assert.Empty(await store.LoadAsync(Ct));
    }

    [Fact]
    public async Task 저장한_프로필이_그대로_복원된다()
    {
        using var workspace = new TempWorkspace();
        using var store = new JsonSessionProfileStore(workspace.Paths);

        SessionProfile original = Profile("웹서버") with
        {
            Port = 2222,
            Auth = AuthMethod.PrivateKey,
            GroupPath = "운영/웹",
            Terminal = new TerminalOptions { TerminalType = "xterm", ScrollbackLines = 1234 },
        };

        await store.SaveAsync([original], Ct);
        IReadOnlyList<SessionProfile> loaded = await store.LoadAsync(Ct);

        SessionProfile actual = Assert.Single(loaded);
        Assert.Equal(original, actual);
    }

    [Fact]
    public async Task 저장_파일에_비밀번호로_보이는_것이_없다()
    {
        // 프로필 파일은 백업하거나 공유할 수 있어야 한다. 비밀이 섞이면 그 전제가 깨진다.
        using var workspace = new TempWorkspace();
        using var store = new JsonSessionProfileStore(workspace.Paths);

        await store.SaveAsync([Profile("웹서버")], Ct);
        string json = await File.ReadAllTextAsync(workspace.Paths.SessionsFile, Ct);

        // 값이 아니라 속성 키를 본다 — AuthMethod.Password 는 정상적인 '값' 이므로 걸리면 안 된다.
        Assert.DoesNotContain("\"password\":", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"passphrase\":", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"secret\":", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task 열거형은_숫자가_아니라_이름으로_저장된다()
    {
        // 사람이 파일을 열어봤을 때 읽히는 것이 중요하고, 열거형 순서를 바꿔도 값이 안 깨진다.
        using var workspace = new TempWorkspace();
        using var store = new JsonSessionProfileStore(workspace.Paths);

        await store.SaveAsync([Profile("웹서버") with { Auth = AuthMethod.PrivateKey }], Ct);
        string json = await File.ReadAllTextAsync(workspace.Paths.SessionsFile, Ct);

        Assert.Contains("PrivateKey", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task 저장은_임시_파일을_남기지_않는다()
    {
        using var workspace = new TempWorkspace();
        using var store = new JsonSessionProfileStore(workspace.Paths);

        await store.SaveAsync([Profile("웹서버")], Ct);

        Assert.False(File.Exists(workspace.Paths.SessionsFile + ".tmp"));
        Assert.True(File.Exists(workspace.Paths.SessionsFile));
    }

    [Fact]
    public async Task 저장을_반복하면_마지막_내용만_남는다()
    {
        using var workspace = new TempWorkspace();
        using var store = new JsonSessionProfileStore(workspace.Paths);

        await store.SaveAsync([Profile("첫번째")], Ct);
        await store.SaveAsync([Profile("두번째"), Profile("세번째")], Ct);

        IReadOnlyList<SessionProfile> loaded = await store.LoadAsync(Ct);

        Assert.Equal(2, loaded.Count);
        Assert.DoesNotContain(loaded, p => p.Name == "첫번째");
    }

    [Fact]
    public async Task 손상된_파일은_앱을_멈추지_않고_빈_목록으로_읽힌다()
    {
        // 여기서 예외를 던지면 사용자는 앱을 아예 못 켠다. 그것보다는 빈 목록이 낫다.
        using var workspace = new TempWorkspace();
        await File.WriteAllTextAsync(workspace.Paths.SessionsFile, "{ 이건 JSON 이 아님", Encoding.UTF8, Ct);

        using var store = new JsonSessionProfileStore(workspace.Paths);

        Assert.Empty(await store.LoadAsync(Ct));
        // 원본은 그대로 두어야 사용자가 복구할 여지가 있다.
        Assert.Contains("이건 JSON 이 아님", await File.ReadAllTextAsync(workspace.Paths.SessionsFile, Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task 더_새로운_형식_버전은_덮어쓰지_않고_거부한다()
    {
        // 최신 CSH 가 쓴 파일을 구버전이 열었을 때, 조용히 덮어써서 세션을 날리는 것이 최악이다.
        using var workspace = new TempWorkspace();
        await File.WriteAllTextAsync(
            workspace.Paths.SessionsFile,
            """{ "schemaVersion": 999, "profiles": [] }""",
            Encoding.UTF8, Ct);

        using var store = new JsonSessionProfileStore(workspace.Paths);

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await store.LoadAsync(Ct));

        Assert.Contains("999", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task 모르는_필드가_있어도_읽을_수_있다()
    {
        // 신버전이 추가한 필드가 있는 파일을 구버전이 열어도 나머지는 살아야 한다.
        using var workspace = new TempWorkspace();
        Guid id = Guid.NewGuid();

        await File.WriteAllTextAsync(
            workspace.Paths.SessionsFile,
            $$"""
            {
              "schemaVersion": 1,
              "profiles": [
                {
                  "id": "{{id}}",
                  "name": "웹서버",
                  "host": "10.0.0.1",
                  "port": 22,
                  "username": "deploy",
                  "auth": "Password",
                  "미래에추가된필드": { "무엇이든": 1 }
                }
              ]
            }
            """,
            Encoding.UTF8, Ct);

        using var store = new JsonSessionProfileStore(workspace.Paths);
        SessionProfile profile = Assert.Single(await store.LoadAsync(Ct));

        Assert.Equal(id, profile.Id);
        Assert.Equal("웹서버", profile.Name);
    }
}
