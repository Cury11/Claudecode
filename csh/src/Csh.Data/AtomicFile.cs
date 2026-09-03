using System.Text;

namespace Csh.Data;

/// <summary>
/// 저장 도중 죽어도 원본이 깨지지 않게 파일을 쓴다.
/// </summary>
/// <remarks>
/// 임시 파일에 전부 쓴 뒤 원본 자리로 옮긴다. 사용자의 세션 목록 전체가 걸린 파일이라,
/// 절반만 기록된 JSON 이 남으면 다음 실행에서 모든 세션이 사라진 것처럼 보인다.
/// </remarks>
internal static class AtomicFile
{
    /// <summary>
    /// BOM 없는 UTF-8.
    /// BOM 이 붙으면 OpenSSH 같은 외부 도구가 파일의 첫 줄을 해석하지 못한다.
    /// </summary>
    internal static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public static async ValueTask WriteAllTextAsync(string path, string contents, CancellationToken cancellationToken)
    {
        string directory = Path.GetDirectoryName(path)
                           ?? throw new ArgumentException($"경로에 폴더가 없습니다: {path}", nameof(path));

        Directory.CreateDirectory(directory);

        string temporary = path + ".tmp";
        byte[] bytes = Utf8NoBom.GetBytes(contents);

        try
        {
            await using (var stream = new FileStream(
                temporary,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                FileOptions.Asynchronous))
            {
                await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            File.Move(temporary, path, overwrite: true);
        }
        catch
        {
            // 실패한 임시 파일을 남겨두면 다음 저장이 헷갈린다.
            TryDelete(temporary);
            throw;
        }
    }

    public static async ValueTask<string?> ReadAllTextAsync(string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        return await File.ReadAllTextAsync(path, Utf8NoBom, cancellationToken).ConfigureAwait(false);
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // 지우지 못해도 원본은 멀쩡하다. 여기서 더 할 일은 없다.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
