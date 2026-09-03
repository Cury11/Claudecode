using Xunit;

namespace Csh.Core.Tests;

/// <summary>
/// 네트워크 없이 확인할 수 있는 것만 다룬다.
/// 실제 접속 동작은 <c>Csh.ShellProbe</c> 로 실서버에 붙어 확인한다 (CI 에서는 돌릴 수 없다).
/// </summary>
public class SshNetConnectionTests
{
    private static SshNetConnection Create(SessionProfile? profile = null)
        => new(
            profile ?? SessionProfile.Create("테스트", "example.invalid", "root"),
            new StubCredentialProvider(),
            new AcceptAllHostKeyVerifier());

    [Fact]
    public async Task 새_연결은_Disconnected_상태로_시작한다()
    {
        await using SshNetConnection connection = Create();

        Assert.Equal(ConnectionState.Disconnected, connection.State);
    }

    [Fact]
    public async Task DisposeAsync_는_여러_번_불러도_안전하다()
    {
        SshNetConnection connection = Create();

        await connection.DisposeAsync();
        await connection.DisposeAsync();
    }

    [Fact]
    public async Task Dispose_후_ConnectAsync_는_ObjectDisposedException_을_던진다()
    {
        SshNetConnection connection = Create();
        await connection.DisposeAsync();

        await Assert.ThrowsAsync<ObjectDisposedException>(
            () => connection.ConnectAsync(80, 24, CancellationToken.None));
    }

    [Fact]
    public async Task 연결되지_않은_상태의_전송과_리사이즈는_조용히_무시된다()
    {
        // 탭을 닫는 도중에 키 입력이 들어오는 등 경합이 실제로 생기는 자리라 예외를 던지면 안 된다.
        await using SshNetConnection connection = Create();

        await connection.SendAsync(new byte[] { 0x41 }, CancellationToken.None);
        await connection.ResizeAsync(120, 40, CancellationToken.None);

        Assert.Equal(ConnectionState.Disconnected, connection.State);
    }

    [Fact]
    public async Task 접속_실패는_Failed_상태로_바뀌고_예외를_다시_던진다()
    {
        // .invalid 는 RFC 2606 상 절대 해석되지 않는 TLD 라 네트워크 없이도 실패 경로를 재현할 수 있다.
        await using SshNetConnection connection = Create(
            SessionProfile.Create("없는호스트", "csh-nonexistent.invalid", "root"));

        var states = new List<ConnectionState>();
        connection.StateChanged += (_, e) => states.Add(e.State);

        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        await Assert.ThrowsAnyAsync<Exception>(
            () => connection.ConnectAsync(80, 24, cancellation.Token));

        Assert.Equal(ConnectionState.Failed, connection.State);
        Assert.Contains(ConnectionState.Connecting, states);
    }

    private sealed class StubCredentialProvider : ICredentialProvider
    {
        public ValueTask<SshCredentials> GetCredentialsAsync(SessionProfile profile, CancellationToken cancellationToken)
            => ValueTask.FromResult(SshCredentials.FromPassword("테스트용-실제로-사용되지-않음"));
    }

    private sealed class AcceptAllHostKeyVerifier : IHostKeyVerifier
    {
        public ValueTask<bool> VerifyAsync(HostKeyInfo key, CancellationToken cancellationToken)
            => ValueTask.FromResult(true);
    }
}
