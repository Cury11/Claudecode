using Csh.Core.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Csh.Core;

/// <summary>
/// Csh.Core 의 서비스 등록. 등록을 라이브러리가 소유해야 앱은 조립만 하면 된다.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// 연결/보안 관련 서비스를 등록한다.
    /// 저장소 구현(<c>AddCshData</c>)과 프롬프트 구현(UI)이 함께 등록되어야 실제로 동작한다.
    /// </summary>
    public static IServiceCollection AddCshCore(this IServiceCollection services, ConnectionOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(options ?? ConnectionOptions.Default);
        services.TryAddSingleton<ISshConnectionFactory, SshNetConnectionFactory>();
        services.TryAddSingleton<IHostKeyVerifier, KnownHostsVerifier>();
        services.TryAddSingleton<ICredentialProvider, StoredCredentialProvider>();

        return services;
    }
}
