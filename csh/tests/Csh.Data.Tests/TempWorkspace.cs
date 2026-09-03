using Csh.Core.Storage;
using Csh.Data;

namespace Csh.Data.Tests;

/// <summary>
/// 테스트마다 격리된 임시 데이터 폴더를 준다.
/// 실수로 사용자의 실제 %APPDATA%\CSH 를 건드리는 일이 없도록 항상 이걸 통해서만 경로를 얻는다.
/// </summary>
internal sealed class TempWorkspace : IDisposable
{
    public TempWorkspace()
    {
        Root = Path.Combine(Path.GetTempPath(), "csh-tests", Guid.NewGuid().ToString("N"));
        Paths = CshPaths.Resolve(explicitRoot: Root);
        Paths.EnsureCreated();
    }

    public string Root { get; }

    public ICshPaths Paths { get; }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, recursive: true);
            }
        }
        catch (IOException)
        {
            // 임시 폴더가 남는 것은 테스트 결과에 영향이 없다.
        }
    }
}
