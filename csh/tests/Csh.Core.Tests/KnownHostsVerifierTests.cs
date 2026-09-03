using Csh.Core.Security;
using Csh.Core.Storage;
using Xunit;

namespace Csh.Core.Tests;

public class KnownHostsVerifierTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static HostKeyInfo Key() => new("web-01", 22, "ssh-ed25519", [1, 2, 3], "지문");

    [Fact]
    public async Task 아는_키는_묻지_않고_통과한다()
    {
        var store = new FakeStore(HostKeyVerdict.Known);
        var prompt = new FakePrompt(HostKeyDecision.Reject);
        var verifier = new KnownHostsVerifier(store, prompt);

        Assert.True(await verifier.VerifyAsync(Key(), Ct));
        Assert.Equal(0, prompt.AskCount);
    }

    [Fact]
    public async Task 폐기된_키는_사용자에게_묻지도_않고_거부한다()
    {
        // 물어볼 여지를 두면 결국 누군가는 누른다. @revoked 는 선택지가 아니다.
        var store = new FakeStore(HostKeyVerdict.Revoked);
        var prompt = new FakePrompt(HostKeyDecision.AcceptAndSave);
        var verifier = new KnownHostsVerifier(store, prompt);

        Assert.False(await verifier.VerifyAsync(Key(), Ct));
        Assert.Equal(0, prompt.AskCount);
        Assert.Empty(store.Trusted);
    }

    [Fact]
    public async Task 처음_보는_호스트는_사용자에게_묻는다()
    {
        var store = new FakeStore(HostKeyVerdict.Unknown);
        var prompt = new FakePrompt(HostKeyDecision.AcceptAndSave);
        var verifier = new KnownHostsVerifier(store, prompt);

        Assert.True(await verifier.VerifyAsync(Key(), Ct));
        Assert.Equal(1, prompt.AskCount);
        Assert.Equal(HostKeyVerdict.Unknown, prompt.LastVerdict);
    }

    [Fact]
    public async Task 저장을_선택하면_신뢰_목록에_추가된다()
    {
        var store = new FakeStore(HostKeyVerdict.Unknown);
        var verifier = new KnownHostsVerifier(store, new FakePrompt(HostKeyDecision.AcceptAndSave));

        await verifier.VerifyAsync(Key(), Ct);

        Assert.Single(store.Trusted);
    }

    [Fact]
    public async Task 이번만_허용하면_저장하지_않는다()
    {
        var store = new FakeStore(HostKeyVerdict.Unknown);
        var verifier = new KnownHostsVerifier(store, new FakePrompt(HostKeyDecision.AcceptOnce));

        Assert.True(await verifier.VerifyAsync(Key(), Ct));
        Assert.Empty(store.Trusted);
    }

    [Fact]
    public async Task 거부하면_접속이_막힌다()
    {
        var store = new FakeStore(HostKeyVerdict.Unknown);
        var verifier = new KnownHostsVerifier(store, new FakePrompt(HostKeyDecision.Reject));

        Assert.False(await verifier.VerifyAsync(Key(), Ct));
        Assert.Empty(store.Trusted);
    }

    [Fact]
    public async Task 키가_바뀐_경우에도_판정을_그대로_프롬프트에_전달한다()
    {
        // 프롬프트가 "처음 보는 호스트"와 "키가 바뀐 호스트"를 다르게 경고할 수 있어야 한다.
        var store = new FakeStore(HostKeyVerdict.Changed);
        var prompt = new FakePrompt(HostKeyDecision.Reject);
        var verifier = new KnownHostsVerifier(store, prompt);

        Assert.False(await verifier.VerifyAsync(Key(), Ct));
        Assert.Equal(HostKeyVerdict.Changed, prompt.LastVerdict);
    }

    private sealed class FakeStore(HostKeyVerdict verdict) : IKnownHostStore
    {
        public List<HostKeyInfo> Trusted { get; } = [];

        public ValueTask<HostKeyVerdict> CheckAsync(HostKeyInfo key, CancellationToken cancellationToken = default)
            => ValueTask.FromResult(verdict);

        public ValueTask TrustAsync(HostKeyInfo key, CancellationToken cancellationToken = default)
        {
            Trusted.Add(key);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class FakePrompt(HostKeyDecision decision) : IHostKeyPrompt
    {
        public int AskCount { get; private set; }

        public HostKeyVerdict? LastVerdict { get; private set; }

        public ValueTask<HostKeyDecision> AskAsync(HostKeyInfo key, HostKeyVerdict verdict, CancellationToken cancellationToken)
        {
            AskCount++;
            LastVerdict = verdict;
            return ValueTask.FromResult(decision);
        }
    }
}
