using Xunit;

namespace Csh.Data.Tests;

public class CshPathsTests
{
    [Fact]
    public void 명시적_경로를_주면_그대로_쓴다()
    {
        string root = Path.Combine(Path.GetTempPath(), "csh-tests", Guid.NewGuid().ToString("N"));

        var paths = CshPaths.Resolve(explicitRoot: root);

        Assert.Equal(Path.GetFullPath(root), paths.Root);
        Assert.False(paths.IsPortable);
    }

    [Fact]
    public void exe_옆에_마커_파일이_있으면_포터블_모드다()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, CshPaths.PortableMarkerFileName), string.Empty);

        var paths = CshPaths.Resolve(baseDirectory: temp.Path);

        Assert.True(paths.IsPortable);
        Assert.Equal(Path.Combine(temp.Path, CshPaths.PortableDataFolderName), paths.Root);
    }

    [Fact]
    public void exe_옆에_data_폴더가_있어도_포터블_모드다()
    {
        // USB 에 넣어 다니다 보면 마커 파일 없이 data 폴더만 남는 경우가 흔하다.
        using var temp = new TempDirectory();
        Directory.CreateDirectory(Path.Combine(temp.Path, CshPaths.PortableDataFolderName));

        var paths = CshPaths.Resolve(baseDirectory: temp.Path);

        Assert.True(paths.IsPortable);
    }

    [Fact]
    public void 아무_표시가_없으면_사용자_프로필_아래를_쓴다()
    {
        using var temp = new TempDirectory();

        var paths = CshPaths.Resolve(baseDirectory: temp.Path);

        Assert.False(paths.IsPortable);
        Assert.StartsWith(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            paths.Root,
            StringComparison.Ordinal);
    }

    [Fact]
    public void 모든_파일이_루트_아래에_모인다()
    {
        using var temp = new TempDirectory();
        var paths = CshPaths.Resolve(explicitRoot: temp.Path);

        Assert.Equal(Path.Combine(paths.Root, "sessions.json"), paths.SessionsFile);
        Assert.Equal(Path.Combine(paths.Root, "credentials.json"), paths.CredentialsFile);
        Assert.Equal(Path.Combine(paths.Root, "known_hosts"), paths.KnownHostsFile);
        Assert.Equal(Path.Combine(paths.Root, "logs"), paths.LogDirectory);
    }

    [Fact]
    public void EnsureCreated_는_루트와_로그_폴더를_만든다()
    {
        using var temp = new TempDirectory();
        string root = Path.Combine(temp.Path, "새폴더");
        var paths = CshPaths.Resolve(explicitRoot: root);

        paths.EnsureCreated();

        Assert.True(Directory.Exists(paths.Root));
        Assert.True(Directory.Exists(paths.LogDirectory));
    }

    [Fact]
    public void EnsureCreated_를_두_번_불러도_문제없다()
    {
        using var temp = new TempDirectory();
        var paths = CshPaths.Resolve(explicitRoot: temp.Path);

        paths.EnsureCreated();
        paths.EnsureCreated();
    }

    private sealed class TempDirectory : IDisposable
    {
        public TempDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "csh-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }
}
