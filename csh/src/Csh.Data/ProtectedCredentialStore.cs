using System.Globalization;
using System.Text.Json;
using Csh.Core;
using Csh.Core.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Csh.Data;

/// <summary>
/// 자격증명을 <see cref="ISecretProtector"/> 로 보호해 별도 파일에 보관한다.
/// </summary>
/// <remarks>
/// 세션 파일과 파일을 나눈 이유:
/// <list type="bullet">
///   <item>세션 목록만 따로 백업하거나 동료와 공유할 수 있다 (비밀이 섞여 있지 않으므로)</item>
///   <item>DPAPI 복호화 실패가 세션 목록 로딩까지 막지 않는다</item>
/// </list>
/// </remarks>
public sealed class ProtectedCredentialStore(
    ICshPaths paths,
    ISecretProtector protector,
    ILogger<ProtectedCredentialStore>? logger = null) : ICredentialStore, IDisposable
{
    /// <summary>현재 파일 형식 버전.</summary>
    public const int CurrentSchemaVersion = 1;

    private readonly ILogger<ProtectedCredentialStore> _logger =
        logger ?? NullLogger<ProtectedCredentialStore>.Instance;

    private readonly SemaphoreSlim _gate = new(1, 1);

    public async ValueTask<SshCredentials?> TryGetAsync(Guid profileId, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Dictionary<string, CredentialEntry> entries = await ReadAsync(cancellationToken).ConfigureAwait(false);

            if (!entries.TryGetValue(Key(profileId), out CredentialEntry? entry))
            {
                return null;
            }

            string? password = Unprotect(entry.Password, profileId);
            string? passphrase = Unprotect(entry.Passphrase, profileId);

            // 보호된 값이 있었는데 못 풀었다면(다른 PC 의 DPAPI 블롭 등) 저장된 게 없는 것으로 다룬다.
            // 반쪽짜리 자격증명으로 접속을 시도하면 원인을 알기 어려운 인증 실패가 된다.
            if ((entry.Password is not null && password is null)
                || (entry.Passphrase is not null && passphrase is null))
            {
                DataLog.CredentialUnprotectFailed(_logger, profileId);
                return null;
            }

            return new SshCredentials
            {
                Password = password,
                PrivateKeyPath = entry.PrivateKeyPath,
                Passphrase = passphrase,
            };
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask SaveAsync(Guid profileId, SshCredentials credentials, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(credentials);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Dictionary<string, CredentialEntry> entries = await ReadAsync(cancellationToken).ConfigureAwait(false);

            entries[Key(profileId)] = new CredentialEntry(
                Password: credentials.Password is null ? null : protector.Protect(credentials.Password),
                PrivateKeyPath: credentials.PrivateKeyPath,
                Passphrase: credentials.Passphrase is null ? null : protector.Protect(credentials.Passphrase));

            await WriteAsync(entries, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DeleteAsync(Guid profileId, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Dictionary<string, CredentialEntry> entries = await ReadAsync(cancellationToken).ConfigureAwait(false);

            if (entries.Remove(Key(profileId)))
            {
                await WriteAsync(entries, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose() => _gate.Dispose();

    private static string Key(Guid profileId) => profileId.ToString("D", CultureInfo.InvariantCulture);

    private string? Unprotect(string? token, Guid profileId)
    {
        if (token is null)
        {
            return null;
        }

        string? value = protector.TryUnprotect(token);
        if (value is null)
        {
            DataLog.CredentialTokenRejected(_logger, profileId, protector.Scheme);
        }

        return value;
    }

    private async ValueTask<Dictionary<string, CredentialEntry>> ReadAsync(CancellationToken cancellationToken)
    {
        try
        {
            string? json = await AtomicFile.ReadAllTextAsync(paths.CredentialsFile, cancellationToken).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(json))
            {
                return [];
            }

            CredentialsFile? file = JsonSerializer.Deserialize(json, CshJsonContext.Default.CredentialsFile);
            return file?.Entries is null
                ? []
                : new Dictionary<string, CredentialEntry>(file.Entries, StringComparer.OrdinalIgnoreCase);
        }
        catch (JsonException ex)
        {
            // 자격증명 파일이 깨져도 세션 목록은 살아 있어야 한다. 비어 있는 것으로 보고 다시 물어본다.
            DataLog.CredentialsFileUnreadable(_logger, ex, paths.CredentialsFile);
            return [];
        }
    }

    private async ValueTask WriteAsync(Dictionary<string, CredentialEntry> entries, CancellationToken cancellationToken)
    {
        var file = new CredentialsFile(CurrentSchemaVersion, entries);
        string json = JsonSerializer.Serialize(file, CshJsonContext.Default.CredentialsFile);
        await AtomicFile.WriteAllTextAsync(paths.CredentialsFile, json, cancellationToken).ConfigureAwait(false);
    }
}
