using Csh.Core;
using Csh.Core.Security;
using Csh.Core.Storage;
using Csh.Data.Security;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Csh.Data.Tests;

/// <summary>
/// DI 배선이 실제로 성립하는지 확인한다.
/// 이걸 테스트로 잡지 않으면 배선 실수가 Windows 에서 앱을 켤 때에야 드러난다.
/// </summary>
public class ServiceRegistrationTests
{
    [Fact]
    public void 등록된_모든_서비스가_해석된다()
    {
        using var workspace = new TempWorkspace();
        using ServiceProvider provider = BuildProvider(workspace);

        Assert.NotNull(provider.GetRequiredService<ICshPaths>());
        Assert.NotNull(provider.GetRequiredService<ISessionProfileStore>());
        Assert.NotNull(provider.GetRequiredService<ICredentialStore>());
        Assert.NotNull(provider.GetRequiredService<IKnownHostStore>());
        Assert.NotNull(provider.GetRequiredService<ISshConnectionFactory>());
        Assert.NotNull(provider.GetRequiredService<IHostKeyVerifier>());
        Assert.NotNull(provider.GetRequiredService<ICredentialProvider>());
        Assert.NotNull(provider.GetRequiredService<ConnectionOptions>());
    }

    [Fact]
    public void 저장소는_싱글턴이라_파일_접근이_한_곳으로_모인다()
    {
        // 인스턴스가 여러 개면 같은 파일에 동시에 쓰다 내용이 엉킬 수 있다.
        using var workspace = new TempWorkspace();
        using ServiceProvider provider = BuildProvider(workspace);

        Assert.Same(
            provider.GetRequiredService<ISessionProfileStore>(),
            provider.GetRequiredService<ISessionProfileStore>());
    }

    [Fact]
    public void AddCshData_는_데이터_폴더를_만들어_둔다()
    {
        string root = Path.Combine(Path.GetTempPath(), "csh-tests", Guid.NewGuid().ToString("N"));
        try
        {
            var services = new ServiceCollection();
            services.AddCshData(CshPaths.Resolve(explicitRoot: root));

            Assert.True(Directory.Exists(root));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void 미리_등록한_보호기가_기본값보다_우선한다()
    {
        // Windows 가 아닌 환경이나 마스터 패스워드 모드에서 이 교체가 성립해야 한다.
        using var workspace = new TempWorkspace();
        using var expected = new AesGcmSecretProtector("테스트");

        var services = new ServiceCollection();
        services.AddSingleton<ISecretProtector>(expected);
        services.AddCshData(workspace.Paths);

        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.Same(expected, provider.GetRequiredService<ISecretProtector>());
    }

    private static ServiceProvider BuildProvider(TempWorkspace workspace)
    {
        var services = new ServiceCollection();

        // Linux 에는 DPAPI 가 없으므로 AES 구현을 먼저 등록한다 (TryAddSingleton 이라 기본값을 덮는다).
        services.AddSingleton<ISecretProtector>(new AesGcmSecretProtector("테스트-마스터-패스워드"));

        services.AddCshData(workspace.Paths);
        services.AddCshCore();

        // 프롬프트의 실제 구현(WPF)은 M4. 여기서는 배선 확인이 목적이라 가짜로 채운다.
        services.AddSingleton<IHostKeyPrompt, FakeHostKeyPrompt>();
        services.AddSingleton<ICredentialPrompt, FakeCredentialPrompt>();

        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true,
        });
    }

    private sealed class FakeHostKeyPrompt : IHostKeyPrompt
    {
        public ValueTask<HostKeyDecision> AskAsync(HostKeyInfo key, HostKeyVerdict verdict, CancellationToken cancellationToken)
            => ValueTask.FromResult(HostKeyDecision.Reject);
    }

    private sealed class FakeCredentialPrompt : ICredentialPrompt
    {
        public ValueTask<CredentialPromptResult?> AskAsync(SessionProfile profile, string? message, CancellationToken cancellationToken)
            => ValueTask.FromResult<CredentialPromptResult?>(null);
    }
}
