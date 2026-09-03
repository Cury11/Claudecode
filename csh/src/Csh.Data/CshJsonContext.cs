using System.Text.Json.Serialization;
using Csh.Core;

namespace Csh.Data;

/// <summary>디스크에 저장되는 세션 파일의 최상위 모양.</summary>
/// <param name="SchemaVersion">형식이 바뀌면 올린다. 읽을 때 마이그레이션 분기의 근거가 된다.</param>
/// <param name="Profiles">세션 프로필 목록. <b>비밀정보는 절대 포함하지 않는다.</b></param>
internal sealed record SessionsFile(int SchemaVersion, IReadOnlyList<SessionProfile> Profiles);

/// <summary>프로필 하나에 대해 저장된 자격증명. 비밀 항목은 보호된 토큰 문자열이다.</summary>
/// <param name="Password">보호된 비밀번호 토큰.</param>
/// <param name="PrivateKeyPath">개인키 파일 경로. 비밀이 아니므로 평문.</param>
/// <param name="Passphrase">보호된 패스프레이즈 토큰.</param>
internal sealed record CredentialEntry(string? Password, string? PrivateKeyPath, string? Passphrase);

/// <summary>디스크에 저장되는 자격증명 파일의 최상위 모양.</summary>
internal sealed record CredentialsFile(int SchemaVersion, IReadOnlyDictionary<string, CredentialEntry> Entries);

/// <summary>
/// System.Text.Json 소스 생성 컨텍스트.
/// 리플렉션 기반 직렬화보다 빠르고, 무엇이 직렬화되는지가 컴파일 시점에 드러난다.
/// </summary>
[JsonSourceGenerationOptions(
    WriteIndented = true,
    UseStringEnumConverter = true,
    // 사람이 열어보고 손댈 수 있는 파일이므로 JSON 관례인 camelCase 를 쓴다.
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    // 손으로 편집한 파일이 PascalCase 로 적혀 있어도 읽히게 한다.
    PropertyNameCaseInsensitive = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(SessionsFile))]
[JsonSerializable(typeof(CredentialsFile))]
internal sealed partial class CshJsonContext : JsonSerializerContext;
