using Csh.Core.Storage;
using Csh.Data.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Csh.Data;

/// <summary>Csh.Data 의 서비스 등록.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// 저장소 구현을 등록하고 데이터 폴더를 준비한다.
    /// </summary>
    /// <param name="paths">데이터 폴더. 생략하면 <see cref="CshPaths.Resolve"/> 로 결정한다.</param>
    public static IServiceCollection AddCshData(this IServiceCollection services, ICshPaths? paths = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        ICshPaths resolved = paths ?? CshPaths.Resolve();
        resolved.EnsureCreated();

        services.TryAddSingleton(resolved);
        services.TryAddSingleton<ISecretProtector>(_ => CreateDefaultProtector());
        services.TryAddSingleton<ISessionProfileStore, JsonSessionProfileStore>();
        services.TryAddSingleton<ICredentialStore, ProtectedCredentialStore>();
        services.TryAddSingleton<IKnownHostStore, OpenSshKnownHostsFile>();

        return services;
    }

    /// <summary>
    /// 기본 비밀 보호기. Windows 에서는 DPAPI 를 쓴다.
    /// </summary>
    /// <remarks>
    /// 마스터 패스워드 모드(<see cref="AesGcmSecretProtector"/>)는 사용자에게 패스워드를 받아야 하므로
    /// UI 가 붙는 M5~M6 에서 선택지로 노출한다. 그전까지 Windows 가 아닌 환경에는 기본값이 없다 —
    /// 조용히 평문으로 떨어지느니 분명하게 실패하는 편이 낫다.
    /// </remarks>
    private static DpapiSecretProtector CreateDefaultProtector()
    {
        if (DpapiSecretProtector.IsSupported)
        {
            return new DpapiSecretProtector();
        }

        throw new PlatformNotSupportedException(
            "이 플랫폼에는 기본 비밀 보호 방식이 없습니다. " +
            "AesGcmSecretProtector 를 직접 등록하거나 Windows 에서 실행하세요.");
    }
}
