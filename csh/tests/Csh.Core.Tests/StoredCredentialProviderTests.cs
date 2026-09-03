using Csh.Core.Security;
using Csh.Core.Storage;
using Xunit;

namespace Csh.Core.Tests;

public class StoredCredentialProviderTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static SessionProfile Profile() => SessionProfile.Create("웹서버", "10.0.0.1", "deploy");

    [Fact]
    public async Task 저장된_값이_있으면_묻지_않는다()
    {
        var store = new FakeStore { Stored = SshCredentials.FromPassword("저장된비밀번호") };
        var prompt = new FakePrompt(null);
        var provider = new StoredCredentialProvider(store, prompt);

        SshCredentials result = await provider.GetCredentialsAsync(Profile(), Ct);

        Assert.Equal("저장된비밀번호", result.Password);
        Assert.Equal(0, prompt.AskCount);
    }

    [Fact]
    public async Task 저장된_값이_없으면_사용자에게_묻는다()
    {
        var store = new FakeStore();
        var prompt = new FakePrompt(new CredentialPromptResult(SshCredentials.FromPassword("입력한값"), Remember: false));
        var provider = new StoredCredentialProvider(store, prompt);

        SshCredentials result = await provider.GetCredentialsAsync(Profile(), Ct);

        Assert.Equal("입력한값", result.Password);
        Assert.Equal(1, prompt.AskCount);
        Assert.Null(store.Saved);
    }

    [Fact]
    public async Task 저장을_체크하면_저장소에_기록한다()
    {
        var store = new FakeStore();
        var prompt = new FakePrompt(new CredentialPromptResult(SshCredentials.FromPassword("입력한값"), Remember: true));
        var provider = new StoredCredentialProvider(store, prompt);

        await provider.GetCredentialsAsync(Profile(), Ct);

        Assert.Equal("입력한값", store.Saved?.Password);
    }

    [Fact]
    public async Task 취소하면_OperationCanceledException_이_난다()
    {
        // 조용히 빈 자격증명으로 접속을 시도하면 원인 모를 인증 실패가 된다.
        var provider = new StoredCredentialProvider(new FakeStore(), new FakePrompt(null));

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await provider.GetCredentialsAsync(Profile(), Ct));
    }

    private sealed class FakeStore : ICredentialStore
    {
        public SshCredentials? Stored { get; init; }

        public SshCredentials? Saved { get; private set; }

        public ValueTask<SshCredentials?> TryGetAsync(Guid profileId, CancellationToken cancellationToken = default)
            => ValueTask.FromResult(Stored);

        public ValueTask SaveAsync(Guid profileId, SshCredentials credentials, CancellationToken cancellationToken = default)
        {
            Saved = credentials;
            return ValueTask.CompletedTask;
        }

        public ValueTask DeleteAsync(Guid profileId, CancellationToken cancellationToken = default)
            => ValueTask.CompletedTask;
    }

    private sealed class FakePrompt(CredentialPromptResult? result) : ICredentialPrompt
    {
        public int AskCount { get; private set; }

        public ValueTask<CredentialPromptResult?> AskAsync(
            SessionProfile profile,
            string? message,
            CancellationToken cancellationToken)
        {
            AskCount++;
            return ValueTask.FromResult(result);
        }
    }
}
