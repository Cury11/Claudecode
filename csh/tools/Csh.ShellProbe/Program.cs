using System.Diagnostics;
using System.Text;
using Csh.Core;
using Csh.Core.Security;
using Csh.Data;
using Csh.Terminal;

namespace Csh.ShellProbe;

/// <summary>
/// 실서버 접속 확인용 콘솔 하네스 (M0 스파이크 A).
/// </summary>
/// <remarks>
/// 두 가지 일을 한다.
/// 1) connect — 실제 SSH 서버에 붙어 원시 바이트를 파일로 덤프한다. SSH.NET 동작(접속/셸/리사이즈) 검증용.
/// 2) replay  — 덤프를 파서에 먹여 화면 결과를 출력한다. 이 덤프가 그대로 터미널 엔진의 테스트 픽스처가 된다.
///
/// 비밀번호는 인자로 받지 않는다 (ps 로 다 보인다). 환경변수 CSH_PROBE_PASSWORD 또는 콘솔 입력만 받는다.
/// </remarks>
internal static class Program
{
    private const string PasswordVariable = "CSH_PROBE_PASSWORD";

    private static async Task<int> Main(string[] args)
    {
        if (args.Length == 0)
        {
            PrintUsage();
            return 1;
        }

        try
        {
            return args[0] switch
            {
                "connect" => await ConnectAsync(ProbeOptions.Parse(args[1..])).ConfigureAwait(false),
                "replay" => Replay(ProbeOptions.Parse(args[1..])),
                _ => Fail($"알 수 없는 명령: {args[0]}"),
            };
        }
        catch (ArgumentException ex)
        {
            return Fail(ex.Message);
        }
        catch (Renci.SshNet.Common.SshException ex)
        {
            // 호스트키 거부, 인증 실패 등. 진단 도구가 스택 트레이스로 죽으면 읽기 어렵다.
            Console.Error.WriteLine($"SSH 오류: {ex.Message}");
            return 2;
        }
        catch (IOException ex)
        {
            Console.Error.WriteLine($"입출력 오류: {ex.Message}");
            return 2;
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("취소되었습니다.");
            return 130;
        }
    }

    // ── connect ─────────────────────────────────────────────────────────────

    private static async Task<int> ConnectAsync(ProbeOptions options)
    {
        if (options.Host is null || options.Username is null)
        {
            return Fail("--host 와 --user 는 필수입니다.");
        }

        SessionProfile profile = SessionProfile.Create("probe", options.Host, options.Username, options.Port) with
        {
            Auth = options.KeyPath is null ? AuthMethod.Password : AuthMethod.PrivateKey,
        };

        var credentials = new ConsoleCredentialProvider(options.KeyPath);

        // 앱과 똑같은 경로를 태운다 — known_hosts 대조 → TOFU 프롬프트 → 저장.
        CshPaths paths = CshPaths.Resolve(explicitRoot: options.DataRoot);
        paths.EnsureCreated();
        Console.Error.WriteLine($"[known_hosts] {paths.KnownHostsFile}");

        using var knownHosts = new OpenSshKnownHostsFile(paths);
        var verifier = new KnownHostsVerifier(knownHosts, new ConsoleHostKeyPrompt(options.AcceptNewHostKey));

        await using var connection = new SshNetConnection(profile, credentials, verifier);

        connection.StateChanged += (_, e) => Console.Error.WriteLine($"[상태] {e.State} {e.Message}");

        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(options.Seconds));
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cancellation.Cancel();
        };

        var stopwatch = Stopwatch.StartNew();
        await connection.ConnectAsync(options.Columns, options.Rows, cancellation.Token).ConfigureAwait(false);
        Console.Error.WriteLine($"[접속] {stopwatch.ElapsedMilliseconds}ms");

        if (options.Command is not null)
        {
            await connection
                .SendAsync(Encoding.UTF8.GetBytes(options.Command + "\n"), cancellation.Token)
                .ConfigureAwait(false);
        }

        // 단계는 수신 루프와 별도로 돌려야 한다. 아래에서 출력을 계속 읽는 동안 순서대로 입력이 나간다.
        Task steps = RunStepsAsync(connection, options.Steps, cancellation.Token);

        // 리사이즈가 실제로 통하는지 확인한다 (M0 게이트 항목).
        await connection.ResizeAsync(options.Columns, options.Rows, cancellation.Token).ConfigureAwait(false);
        Console.Error.WriteLine("[리사이즈] ChangeWindowSize 호출 성공");

        long total = 0;
        await using FileStream? dump = options.OutputPath is null
            ? null
            : File.Create(options.OutputPath);

        var emulator = new TerminalEmulator(options.Columns, options.Rows);

        try
        {
            await foreach (ReadOnlyMemory<byte> chunk in connection.Output.ReadAllAsync(cancellation.Token).ConfigureAwait(false))
            {
                total += chunk.Length;
                emulator.Feed(chunk.Span);

                if (dump is not null)
                {
                    await dump.WriteAsync(chunk, cancellation.Token).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // 지정한 시간이 지났거나 Ctrl+C. 정상 종료 경로.
        }

        try
        {
            await steps.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // 수신 시간이 먼저 끝난 경우. 정상이다.
        }

        await connection.DisconnectAsync().ConfigureAwait(false);

        Console.Error.WriteLine($"[수신] {total} 바이트");
        if (options.OutputPath is not null)
        {
            Console.Error.WriteLine($"[덤프] {options.OutputPath}");
        }

        PrintScreen(emulator);
        return 0;
    }

    /// <summary>--step 으로 준 단계를 순서대로 실행한다.</summary>
    private static async Task RunStepsAsync(
        SshNetConnection connection,
        IReadOnlyList<string> steps,
        CancellationToken cancellationToken)
    {
        foreach (string step in steps)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (step.StartsWith("wait:", StringComparison.Ordinal))
            {
                int milliseconds = int.Parse(step[5..], System.Globalization.CultureInfo.InvariantCulture);
                await Task.Delay(milliseconds, cancellationToken).ConfigureAwait(false);
                continue;
            }

            if (step.StartsWith("send:", StringComparison.Ordinal))
            {
                string text = Unescape(step[5..]);
                Console.Error.WriteLine($"[전송] {step[5..]}");
                await connection.SendAsync(Encoding.UTF8.GetBytes(text), cancellationToken).ConfigureAwait(false);
                continue;
            }

            throw new ArgumentException($"알 수 없는 단계: {step}");
        }
    }

    /// <summary>\r \n \t \e 를 실제 제어 문자로 바꾼다.</summary>
    private static string Unescape(string text)
    {
        var builder = new StringBuilder(text.Length);

        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] != '\\' || i + 1 >= text.Length)
            {
                builder.Append(text[i]);
                continue;
            }

            i++;
            builder.Append(text[i] switch
            {
                'r' => '\r',
                'n' => '\n',
                't' => '\t',
                'e' => '\u001b',
                '\\' => '\\',
                _ => text[i],
            });
        }

        return builder.ToString();
    }

    // ── replay ──────────────────────────────────────────────────────────────

    private static int Replay(ProbeOptions options)
    {
        if (options.InputPath is null)
        {
            return Fail("replay 에는 --in <덤프파일> 이 필요합니다.");
        }

        byte[] data = File.ReadAllBytes(options.InputPath);
        var emulator = new TerminalEmulator(options.Columns, options.Rows);

        var stopwatch = Stopwatch.StartNew();
        emulator.Feed(data);
        stopwatch.Stop();

        Console.Error.WriteLine(
            $"[파싱] {data.Length} 바이트 / {stopwatch.Elapsed.TotalMilliseconds:F1}ms " +
            $"({data.Length / Math.Max(stopwatch.Elapsed.TotalSeconds, 0.000_001) / 1024 / 1024:F1} MB/s)");

        PrintScreen(emulator);
        return 0;
    }

    // ── 출력 ────────────────────────────────────────────────────────────────

    private static void PrintScreen(TerminalEmulator emulator)
    {
        TerminalScreen screen = emulator.Screen;
        Console.WriteLine(new string('-', screen.Columns));

        for (int y = 0; y < screen.Rows; y++)
        {
            var line = new StringBuilder(screen.Columns);
            foreach (Cell cell in screen.GetRow(y))
            {
                if (!cell.IsWideTrailer)
                {
                    line.Append(char.ConvertFromUtf32(cell.Rune));
                }
            }

            Console.WriteLine(line.ToString().TrimEnd());
        }

        Console.WriteLine(new string('-', screen.Columns));
        Console.Error.WriteLine(
            $"[화면] {screen.Columns}x{screen.Rows} 커서=({screen.CursorX},{screen.CursorY}) " +
            $"스크롤백={screen.Scrollback.Count}줄 대체화면={screen.IsAlternateScreen}");

        PrintUnhandled(emulator);
    }

    /// <summary>
    /// 처리하지 않고 버린 시퀀스를 보여준다.
    /// 실제 앱이 무엇을 보내는지 알아야 지원 범위를 넓힐 판단이 선다 (docs/vt-support-matrix.md 갱신 근거).
    /// </summary>
    private static void PrintUnhandled(TerminalEmulator emulator)
    {
        IReadOnlyList<KeyValuePair<string, int>> unhandled = emulator.Unhandled.ToSortedList();

        if (unhandled.Count == 0)
        {
            Console.Error.WriteLine("[미처리] 없음");
            return;
        }

        Console.Error.WriteLine($"[미처리] {unhandled.Count}종류{(emulator.Unhandled.Truncated ? " (상한 초과, 일부 생략)" : string.Empty)}");

        foreach ((string description, int count) in unhandled)
        {
            Console.Error.WriteLine($"  {count,6}회  {description}");
        }
    }

    private static int Fail(string message)
    {
        Console.Error.WriteLine($"오류: {message}");
        PrintUsage();
        return 1;
    }

    private static void PrintUsage()
    {
        Console.Error.WriteLine(
            """
            사용법:
              connect --host <호스트> --user <계정> [옵션]
                  실서버에 접속해 원시 바이트를 받아본다.
              replay --in <덤프파일> [옵션]
                  덤프를 파서에 먹여 화면 결과와 파싱 속도를 출력한다.

            옵션:
              --port <번호>        기본 22
              --key <경로>         개인키 인증 (없으면 비밀번호 인증)
              --out <경로>         받은 바이트를 그대로 덤프
              --in <경로>          replay 입력 파일
              --command <명령>     접속 후 보낼 명령 한 줄
              --seconds <초>       수신 시간 (기본 10)
              --cols / --rows      터미널 크기 (기본 100x30)
              --accept-new         처음 보는 호스트키를 확인 없이 수락하고 저장 (자동화용)
              --data-root <경로>   known_hosts 등이 들어갈 폴더 (생략 시 앱과 동일 위치)
              --step <단계>        순서대로 실행 (여러 번 지정 가능)
                                     send:텍스트   — 그대로 전송 (\r \n \t \e 이스케이프 인식)
                                     wait:800      — 밀리초 대기

            비밀번호는 환경변수 CSH_PROBE_PASSWORD 로 주거나 실행 중 입력한다.
            """);
    }
}

/// <summary>명령행 옵션.</summary>
internal sealed record ProbeOptions
{
    public string? Host { get; init; }

    public string? Username { get; init; }

    public int Port { get; init; } = 22;

    public string? KeyPath { get; init; }

    public string? OutputPath { get; init; }

    public string? InputPath { get; init; }

    public string? Command { get; init; }

    public int Seconds { get; init; } = 10;

    public int Columns { get; init; } = 100;

    public int Rows { get; init; } = 30;

    public bool AcceptNewHostKey { get; init; }

    /// <summary>known_hosts 를 포함한 데이터 폴더. 생략하면 앱과 같은 위치를 쓴다.</summary>
    public string? DataRoot { get; init; }

    /// <summary>
    /// 순서대로 실행할 단계. <c>send:텍스트</c> 또는 <c>wait:밀리초</c>.
    /// vim/htop 같은 전체화면 앱의 출력을 재현 가능하게 캡처하려면 시간차 입력이 필요하다.
    /// </summary>
    public IReadOnlyList<string> Steps { get; init; } = [];

    public static ProbeOptions Parse(string[] args)
    {
        var options = new ProbeOptions();

        for (int i = 0; i < args.Length; i++)
        {
            string flag = args[i];
            if (flag == "--accept-new")
            {
                options = options with { AcceptNewHostKey = true };
                continue;
            }

            if (i + 1 >= args.Length)
            {
                throw new ArgumentException($"{flag} 에 값이 필요합니다.");
            }

            string value = args[++i];
            options = flag switch
            {
                "--host" => options with { Host = value },
                "--user" => options with { Username = value },
                "--port" => options with { Port = int.Parse(value, System.Globalization.CultureInfo.InvariantCulture) },
                "--key" => options with { KeyPath = value },
                "--out" => options with { OutputPath = value },
                "--in" => options with { InputPath = value },
                "--command" => options with { Command = value },
                "--seconds" => options with { Seconds = int.Parse(value, System.Globalization.CultureInfo.InvariantCulture) },
                "--cols" => options with { Columns = int.Parse(value, System.Globalization.CultureInfo.InvariantCulture) },
                "--rows" => options with { Rows = int.Parse(value, System.Globalization.CultureInfo.InvariantCulture) },
                "--data-root" => options with { DataRoot = value },
                "--step" => options with { Steps = [.. options.Steps, value] },
                _ => throw new ArgumentException($"알 수 없는 옵션: {flag}"),
            };
        }

        return options;
    }
}

/// <summary>환경변수 또는 콘솔 입력으로 자격증명을 받는다.</summary>
internal sealed class ConsoleCredentialProvider(string? keyPath) : ICredentialProvider
{
    public ValueTask<SshCredentials> GetCredentialsAsync(SessionProfile profile, CancellationToken cancellationToken)
    {
        if (keyPath is not null)
        {
            string? passphrase = Environment.GetEnvironmentVariable("CSH_PROBE_PASSPHRASE");
            return ValueTask.FromResult(SshCredentials.FromPrivateKey(keyPath, passphrase));
        }

        string password = Environment.GetEnvironmentVariable("CSH_PROBE_PASSWORD") ?? ReadHiddenLine("비밀번호: ");
        return ValueTask.FromResult(SshCredentials.FromPassword(password));
    }

    /// <summary>에코 없이 한 줄 읽는다. 터미널이 아니면(파이프 등) 일반 입력으로 대체한다.</summary>
    private static string ReadHiddenLine(string prompt)
    {
        Console.Error.Write(prompt);

        if (Console.IsInputRedirected)
        {
            return Console.ReadLine() ?? string.Empty;
        }

        var builder = new StringBuilder();
        while (true)
        {
            ConsoleKeyInfo key = Console.ReadKey(intercept: true);

            if (key.Key == ConsoleKey.Enter)
            {
                Console.Error.WriteLine();
                return builder.ToString();
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (builder.Length > 0)
                {
                    builder.Length--;
                }

                continue;
            }

            if (!char.IsControl(key.KeyChar))
            {
                builder.Append(key.KeyChar);
            }
        }
    }
}

/// <summary>지문을 보여주고 콘솔에서 승인받는 TOFU 프롬프트.</summary>
internal sealed class ConsoleHostKeyPrompt(bool acceptNew) : IHostKeyPrompt
{
    public ValueTask<HostKeyDecision> AskAsync(HostKeyInfo key, HostKeyVerdict verdict, CancellationToken cancellationToken)
    {
        Console.Error.WriteLine($"[호스트키] {key.Host}:{key.Port} {key.Algorithm} — {verdict}");
        Console.Error.WriteLine($"           SHA256:{key.Sha256Fingerprint}");

        if (verdict == HostKeyVerdict.Changed)
        {
            Console.Error.WriteLine("           ⚠ 등록된 키와 다릅니다. 중간자 공격일 수 있습니다.");
        }

        if (acceptNew && verdict == HostKeyVerdict.Unknown)
        {
            Console.Error.WriteLine("           --accept-new 로 수락하고 저장합니다");
            return ValueTask.FromResult(HostKeyDecision.AcceptAndSave);
        }

        Console.Error.Write("           yes(저장) / once(이번만) / no : ");
        string? answer = Console.ReadLine()?.Trim();

        return ValueTask.FromResult(answer?.ToLowerInvariant() switch
        {
            "yes" => HostKeyDecision.AcceptAndSave,
            "once" => HostKeyDecision.AcceptOnce,
            _ => HostKeyDecision.Reject,
        });
    }
}
