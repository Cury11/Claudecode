using System.Text.Json;
using Csh.Core;
using Csh.Core.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Csh.Data;

/// <summary>
/// 세션 프로필을 JSON 파일 하나에 보관한다.
/// </summary>
/// <remarks>
/// 목록을 통째로 읽고 쓴다. 세션이 수백 개가 되어도 파일 크기는 수십 KB 수준이라
/// SQLite 같은 것을 끌어올 이유가 없다 (그건 세션 수가 정말 커질 때 다시 판단한다).
/// <para>비밀정보는 이 파일에 들어가지 않는다 — <see cref="ICredentialStore"/> 가 따로 맡는다.</para>
/// </remarks>
public sealed class JsonSessionProfileStore(ICshPaths paths, ILogger<JsonSessionProfileStore>? logger = null)
    : ISessionProfileStore, IDisposable
{
    /// <summary>현재 파일 형식 버전.</summary>
    public const int CurrentSchemaVersion = 1;

    private readonly ILogger<JsonSessionProfileStore> _logger = logger ?? NullLogger<JsonSessionProfileStore>.Instance;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async ValueTask<IReadOnlyList<SessionProfile>> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            string? json = await AtomicFile.ReadAllTextAsync(paths.SessionsFile, cancellationToken).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(json))
            {
                return [];
            }

            SessionsFile? file = JsonSerializer.Deserialize(json, CshJsonContext.Default.SessionsFile);
            if (file is null)
            {
                return [];
            }

            if (file.SchemaVersion > CurrentSchemaVersion)
            {
                // 최신 버전 CSH 가 쓴 파일을 구버전이 읽는 상황. 덮어써서 날려버리는 것보다 막는 게 낫다.
                throw new InvalidOperationException(
                    $"세션 파일의 형식 버전({file.SchemaVersion})이 이 버전의 CSH 가 아는 것({CurrentSchemaVersion})보다 새롭습니다. " +
                    "CSH 를 최신 버전으로 올려주세요.");
            }

            // 손으로 편집하다 "profiles" 키를 통째로 지운 파일도 있을 수 있다.
            return file.Profiles ?? [];
        }
        catch (JsonException ex)
        {
            // 손상된 파일 때문에 앱이 아예 안 뜨는 것이 최악이다. 빈 목록으로 시작하되 원본은 건드리지 않는다.
            DataLog.SessionsFileUnreadable(_logger, ex, paths.SessionsFile);
            return [];
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask SaveAsync(IReadOnlyList<SessionProfile> profiles, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profiles);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var file = new SessionsFile(CurrentSchemaVersion, profiles);
            string json = JsonSerializer.Serialize(file, CshJsonContext.Default.SessionsFile);
            await AtomicFile.WriteAllTextAsync(paths.SessionsFile, json, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose() => _gate.Dispose();
}
