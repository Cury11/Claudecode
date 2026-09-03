using Csh.Core.Storage;

namespace Csh.Data;

/// <summary>
/// CSH 데이터 폴더의 위치를 정한다.
/// </summary>
/// <remarks>
/// CSH 는 "설치 없이 실행되는 포터블 exe" 를 지향하므로, exe 옆에 데이터를 두는 방식을 먼저 본다.
/// USB 에 넣어 다니는 사용과 설치해서 쓰는 사용을 둘 다 지원하기 위한 자동 감지다.
/// <para>
/// 주의: 데이터 폴더가 따라다녀도 DPAPI 로 암호화한 비밀번호는 Windows 계정에 묶여 있어
/// 다른 PC 에서는 복호화되지 않는다. 세션 목록은 따라가고 비밀번호만 다시 물어보게 된다.
/// </para>
/// </remarks>
public sealed class CshPaths : ICshPaths
{
    /// <summary>이 파일이 exe 옆에 있으면 포터블 모드로 동작한다.</summary>
    public const string PortableMarkerFileName = "csh.portable";

    /// <summary>포터블 모드에서 데이터가 들어가는 폴더 이름.</summary>
    public const string PortableDataFolderName = "data";

    private CshPaths(string root, bool isPortable)
    {
        Root = root;
        IsPortable = isPortable;
    }

    public string Root { get; }

    /// <summary>exe 옆에 데이터를 두고 있는지.</summary>
    public bool IsPortable { get; }

    public string SessionsFile => Path.Combine(Root, "sessions.json");

    public string CredentialsFile => Path.Combine(Root, "credentials.json");

    public string KnownHostsFile => Path.Combine(Root, "known_hosts");

    public string LogDirectory => Path.Combine(Root, "logs");

    /// <summary>
    /// 데이터 폴더를 결정한다.
    /// <list type="number">
    ///   <item><paramref name="explicitRoot"/> 가 있으면 그대로 (테스트/명령행 옵션)</item>
    ///   <item>exe 옆에 <c>csh.portable</c> 파일이나 <c>data</c> 폴더가 있으면 거기</item>
    ///   <item>아니면 <c>%APPDATA%\CSH</c> (Linux 에서는 <c>~/.config/CSH</c>)</item>
    /// </list>
    /// </summary>
    public static CshPaths Resolve(string? explicitRoot = null, string? baseDirectory = null)
    {
        if (!string.IsNullOrWhiteSpace(explicitRoot))
        {
            return new CshPaths(Path.GetFullPath(explicitRoot), isPortable: false);
        }

        string exeFolder = baseDirectory ?? AppContext.BaseDirectory;
        string portableRoot = Path.Combine(exeFolder, PortableDataFolderName);

        if (File.Exists(Path.Combine(exeFolder, PortableMarkerFileName)) || Directory.Exists(portableRoot))
        {
            return new CshPaths(portableRoot, isPortable: true);
        }

        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return new CshPaths(Path.Combine(appData, "CSH"), isPortable: false);
    }

    public void EnsureCreated()
    {
        try
        {
            Directory.CreateDirectory(Root);
            Directory.CreateDirectory(LogDirectory);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            // Program Files 아래에 포터블로 두면 여기서 걸린다. 원인을 분명히 알려야 한다.
            throw new InvalidOperationException(
                $"데이터 폴더를 만들 수 없습니다: {Root}{Environment.NewLine}" +
                "쓰기 권한이 있는 위치로 옮기거나, 포터블 모드를 끄고 %APPDATA% 를 쓰도록 하세요.",
                ex);
        }
    }

    public override string ToString() => IsPortable ? $"{Root} (포터블)" : Root;
}
