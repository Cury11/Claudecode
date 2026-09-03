namespace Csh.Core.Storage;

/// <summary>
/// CSH 가 쓰는 파일들의 위치.
/// 구현은 Csh.Data 가 갖고, 테스트는 임시 폴더를 주입해 실제 사용자 데이터를 건드리지 않는다.
/// </summary>
public interface ICshPaths
{
    /// <summary>모든 데이터가 들어가는 루트 폴더.</summary>
    string Root { get; }

    /// <summary>세션 프로필 목록. 비밀정보는 들어가지 않는다.</summary>
    string SessionsFile { get; }

    /// <summary>암호화된 자격증명. 프로필과 파일을 나눠 둔 이유는 architecture.md 참조.</summary>
    string CredentialsFile { get; }

    /// <summary>OpenSSH 형식 known_hosts.</summary>
    string KnownHostsFile { get; }

    /// <summary>로그 파일이 쌓이는 폴더.</summary>
    string LogDirectory { get; }

    /// <summary>필요한 폴더를 만든다. 쓰기 권한이 없으면 예외.</summary>
    void EnsureCreated();
}
