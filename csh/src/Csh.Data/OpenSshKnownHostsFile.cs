using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Csh.Core;
using Csh.Core.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Csh.Data;

/// <summary>
/// OpenSSH <c>known_hosts</c> 형식의 신뢰 호스트키 목록.
/// </summary>
/// <remarks>
/// 자체 형식(JSON 등) 대신 OpenSSH 형식을 쓰는 이유는, 인프라 엔지니어가 이미 아는 형식이라
/// 필요하면 직접 열어보고 고칠 수 있고 다른 도구와 내용을 주고받을 수 있기 때문이다.
/// <para>
/// 다만 사용자의 <c>~/.ssh/known_hosts</c> 는 읽지도 쓰지도 않는다.
/// CSH 는 자기 데이터 폴더 안의 파일만 관리한다 (결정 근거: docs/DEVELOPMENT_PLAN.md).
/// </para>
/// </remarks>
public sealed class OpenSshKnownHostsFile(ICshPaths paths, ILogger<OpenSshKnownHostsFile>? logger = null)
    : IKnownHostStore, IDisposable
{
    private const string RevokedMarker = "@revoked";
    private const string CertAuthorityMarker = "@cert-authority";
    private const string HashPrefix = "|1|";

    private readonly ILogger<OpenSshKnownHostsFile> _logger = logger ?? NullLogger<OpenSshKnownHostsFile>.Instance;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async ValueTask<HostKeyVerdict> CheckAsync(HostKeyInfo key, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            string lookup = FormatHost(key.Host, key.Port);
            string encodedKey = Convert.ToBase64String(key.Key);

            bool sawKnown = false;
            bool sawChanged = false;

            await foreach (KnownHostEntry entry in ReadEntriesAsync(cancellationToken).ConfigureAwait(false))
            {
                if (entry.IsCertAuthority)
                {
                    // 인증서 기반 호스트키는 아직 다루지 않는다. 일치로 쳐서는 안 된다.
                    continue;
                }

                if (!entry.Matches(lookup))
                {
                    continue;
                }

                bool sameKey = string.Equals(entry.EncodedKey, encodedKey, StringComparison.Ordinal)
                               && string.Equals(entry.Algorithm, key.Algorithm, StringComparison.OrdinalIgnoreCase);

                if (entry.IsRevoked)
                {
                    if (sameKey)
                    {
                        // 폐기된 키는 다른 어떤 판정보다 우선한다.
                        return HostKeyVerdict.Revoked;
                    }

                    continue;
                }

                if (sameKey)
                {
                    sawKnown = true;
                }
                else if (string.Equals(entry.Algorithm, key.Algorithm, StringComparison.OrdinalIgnoreCase))
                {
                    // 같은 호스트, 같은 알고리즘인데 키가 다르다 — 중간자 공격의 전형적인 신호.
                    sawChanged = true;
                }
            }

            if (sawKnown)
            {
                return HostKeyVerdict.Known;
            }

            return sawChanged ? HostKeyVerdict.Changed : HostKeyVerdict.Unknown;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask TrustAsync(HostKeyInfo key, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            string line = string.Create(
                CultureInfo.InvariantCulture,
                $"{FormatHost(key.Host, key.Port)} {key.Algorithm} {Convert.ToBase64String(key.Key)}");

            string path = paths.KnownHostsFile;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);

            // 기존 파일이 개행으로 끝나지 않으면 새 항목이 앞 줄에 붙어버린다.
            bool needsLeadingNewline = File.Exists(path)
                                       && new FileInfo(path).Length > 0
                                       && !await EndsWithNewlineAsync(path, cancellationToken).ConfigureAwait(false);

            string text = (needsLeadingNewline ? Environment.NewLine : string.Empty) + line + Environment.NewLine;

            // BOM 없는 UTF-8 이어야 한다. BOM 이 붙으면 OpenSSH 가 첫 줄을 해석하지 못해
            // 이 파일을 다른 도구와 주고받는다는 전제가 깨진다 (실제 ssh-keygen -F 로 확인한 사항).
            await File.AppendAllTextAsync(path, text, AtomicFile.Utf8NoBom, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose() => _gate.Dispose();

    /// <summary>OpenSSH 규칙: 22번 포트는 호스트명만, 그 외는 <c>[host]:port</c>.</summary>
    internal static string FormatHost(string host, int port)
        => port == 22 ? host : string.Create(CultureInfo.InvariantCulture, $"[{host}]:{port}");

    private static async ValueTask<bool> EndsWithNewlineAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if (stream.Length == 0)
        {
            return true;
        }

        stream.Seek(-1, SeekOrigin.End);
        byte[] last = new byte[1];
        await stream.ReadExactlyAsync(last, cancellationToken).ConfigureAwait(false);
        return last[0] is (byte)'\n' or (byte)'\r';
    }

    private async IAsyncEnumerable<KnownHostEntry> ReadEntriesAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        string path = paths.KnownHostsFile;
        if (!File.Exists(path))
        {
            yield break;
        }

        int lineNumber = 0;

        await foreach (string raw in File.ReadLinesAsync(path, AtomicFile.Utf8NoBom, cancellationToken).ConfigureAwait(false))
        {
            lineNumber++;
            string line = raw.Trim();

            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            if (KnownHostEntry.TryParse(line, out KnownHostEntry? entry))
            {
                yield return entry;
            }
            else
            {
                // 깨진 줄 하나 때문에 나머지를 못 읽으면 안 된다. 건너뛰되 흔적은 남긴다.
                DataLog.KnownHostsLineSkipped(_logger, lineNumber, path);
            }
        }
    }

    /// <summary>known_hosts 한 줄.</summary>
    private sealed class KnownHostEntry
    {
        private readonly string[] _patterns;

        private KnownHostEntry(string[] patterns, string algorithm, string encodedKey, bool isRevoked, bool isCertAuthority)
        {
            _patterns = patterns;
            Algorithm = algorithm;
            EncodedKey = encodedKey;
            IsRevoked = isRevoked;
            IsCertAuthority = isCertAuthority;
        }

        public string Algorithm { get; }

        public string EncodedKey { get; }

        public bool IsRevoked { get; }

        public bool IsCertAuthority { get; }

        public static bool TryParse(string line, out KnownHostEntry entry)
        {
            entry = null!;

            string[] fields = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            int index = 0;

            bool revoked = false;
            bool certAuthority = false;

            if (fields.Length > 0 && fields[0].StartsWith('@'))
            {
                if (string.Equals(fields[0], RevokedMarker, StringComparison.OrdinalIgnoreCase))
                {
                    revoked = true;
                }
                else if (string.Equals(fields[0], CertAuthorityMarker, StringComparison.OrdinalIgnoreCase))
                {
                    certAuthority = true;
                }
                else
                {
                    return false; // 모르는 마커
                }

                index = 1;
            }

            // 호스트 패턴, 알고리즘, 키 세 개는 반드시 있어야 한다 (뒤의 주석은 있어도 없어도 된다).
            if (fields.Length < index + 3)
            {
                return false;
            }

            string[] patterns = fields[index].Split(',', StringSplitOptions.RemoveEmptyEntries);
            if (patterns.Length == 0)
            {
                return false;
            }

            string algorithm = fields[index + 1];
            string encodedKey = fields[index + 2];

            // 키가 base64 로 읽히지 않으면 이 줄은 신뢰할 수 없다.
            Span<byte> scratch = stackalloc byte[4];
            if (!Convert.TryFromBase64String(encodedKey, scratch, out _)
                && encodedKey.Length < 8)
            {
                return false;
            }

            entry = new KnownHostEntry(patterns, algorithm, encodedKey, revoked, certAuthority);
            return true;
        }

        public bool Matches(string lookup)
        {
            foreach (string pattern in _patterns)
            {
                if (pattern.StartsWith(HashPrefix, StringComparison.Ordinal))
                {
                    if (MatchesHashed(pattern, lookup))
                    {
                        return true;
                    }

                    continue;
                }

                if (MatchesGlob(pattern, lookup))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// <c>|1|salt|hash</c> 형식 (HashKnownHosts). 읽기만 지원한다.
        /// </summary>
        /// <remarks>
        /// 이걸 지원하지 않으면 해시된 파일을 쓰는 환경에서 이미 아는 서버가 매번 Unknown 으로 나오고,
        /// 지문 확인 창이 남발되어 결국 사용자가 경고를 습관적으로 무시하게 된다.
        /// </remarks>
        [System.Diagnostics.CodeAnalysis.SuppressMessage(
            "Security",
            "CA5350:Do Not Use Weak Cryptographic Algorithms",
            Justification = "HMAC-SHA1 은 OpenSSH known_hosts 해시 형식이 규격으로 정한 것이라 바꿀 수 없다. "
                            + "여기서는 호스트명 대조에만 쓰며, 키 자체는 base64 완전 일치로 비교한다.")]
        private static bool MatchesHashed(string pattern, string lookup)
        {
            string[] parts = pattern.Split('|', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 3 || parts[0] != "1")
            {
                return false;
            }

            try
            {
                byte[] salt = Convert.FromBase64String(parts[1]);
                byte[] expected = Convert.FromBase64String(parts[2]);
                byte[] actual = HMACSHA1.HashData(salt, Encoding.UTF8.GetBytes(lookup));
                return CryptographicOperations.FixedTimeEquals(actual, expected);
            }
            catch (FormatException)
            {
                return false;
            }
        }

        /// <summary>OpenSSH 호스트 패턴의 <c>*</c>, <c>?</c> 와일드카드를 처리한다.</summary>
        private static bool MatchesGlob(string pattern, string value)
        {
            if (!pattern.Contains('*', StringComparison.Ordinal) && !pattern.Contains('?', StringComparison.Ordinal))
            {
                return string.Equals(pattern, value, StringComparison.OrdinalIgnoreCase);
            }

            return IsMatch(pattern.AsSpan(), value.AsSpan());

            static bool IsMatch(ReadOnlySpan<char> pattern, ReadOnlySpan<char> value)
            {
                while (!pattern.IsEmpty)
                {
                    if (pattern[0] == '*')
                    {
                        pattern = pattern[1..];
                        if (pattern.IsEmpty)
                        {
                            return true;
                        }

                        for (int i = 0; i <= value.Length; i++)
                        {
                            if (IsMatch(pattern, value[i..]))
                            {
                                return true;
                            }
                        }

                        return false;
                    }

                    if (value.IsEmpty)
                    {
                        return false;
                    }

                    if (pattern[0] != '?'
                        && char.ToLowerInvariant(pattern[0]) != char.ToLowerInvariant(value[0]))
                    {
                        return false;
                    }

                    pattern = pattern[1..];
                    value = value[1..];
                }

                return value.IsEmpty;
            }
        }
    }
}
