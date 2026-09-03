using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Csh.Core;
using Csh.Core.Security;
using Csh.Core.Storage;
using Csh.Data;
using Csh.Data.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Events;

namespace Csh.App;

/// <summary>
/// 애플리케이션 진입점. DI 컨테이너와 로깅을 구성한다.
/// </summary>
public partial class App : Application
{
    private ServiceProvider? _services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        CshPaths paths = CshPaths.Resolve();
        ConfigureLogging(paths);

        DispatcherUnhandledException += OnDispatcherUnhandledException;

        var services = new ServiceCollection();

        services.AddLogging(builder => builder.AddSerilog(dispose: false));
        services.AddCshData(paths);
        services.AddCshCore();

        // TODO(M4): 아래 두 개를 실제 WPF 다이얼로그 구현으로 교체한다.
        // 그전까지는 "거부"가 기본값이다 — 물어볼 방법이 없을 때 통과시키는 것이 최악이다.
        services.AddSingleton<IHostKeyPrompt, DenyingHostKeyPrompt>();
        services.AddSingleton<ICredentialPrompt, UnavailableCredentialPrompt>();

        services.AddTransient<MainWindow>();

        _services = services.BuildServiceProvider();

        Serilog.Log.Information("CSH 시작 — 데이터 폴더 {DataRoot}", paths.Root);

        _services.GetRequiredService<MainWindow>().Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        Serilog.Log.CloseAndFlush();
        base.OnExit(e);
    }

    private static void ConfigureLogging(CshPaths paths)
    {
        paths.EnsureCreated();

        Serilog.Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()

            // 비밀정보가 구조화 로깅으로 새는 것을 막는다. SshCredentials.ToString 과 두 겹이다.
            .Destructure.With<SecretMaskingPolicy>()

            .WriteTo.File(
                Path.Combine(paths.LogDirectory, "csh-.log"),
                formatProvider: CultureInfo.InvariantCulture,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                restrictedToMinimumLevel: LogEventLevel.Information)
            .CreateLogger();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // 처리되지 않은 예외로 조용히 죽으면 원인을 알 수 없다. 최소한 로그는 남긴다.
        Serilog.Log.Fatal(e.Exception, "처리되지 않은 예외로 종료합니다");
        Serilog.Log.CloseAndFlush();
    }
}

/// <summary>
/// 호스트키 확인 창이 아직 없으므로 무조건 거부한다.
/// </summary>
/// <remarks>TODO(M4): 지문을 보여주고 사용자가 고르는 다이얼로그로 교체.</remarks>
internal sealed class DenyingHostKeyPrompt : IHostKeyPrompt
{
    public ValueTask<HostKeyDecision> AskAsync(HostKeyInfo key, HostKeyVerdict verdict, CancellationToken cancellationToken)
    {
        Serilog.Log.Warning(
            "호스트키 확인 창이 아직 구현되지 않아 접속을 거부했습니다: {Host}:{Port} ({Verdict})",
            key.Host,
            key.Port,
            verdict);

        return ValueTask.FromResult(HostKeyDecision.Reject);
    }
}

/// <summary>
/// 자격증명 입력 창이 아직 없으므로 취소로 처리한다.
/// </summary>
/// <remarks>TODO(M4): 비밀번호/패스프레이즈 입력 다이얼로그로 교체.</remarks>
internal sealed class UnavailableCredentialPrompt : ICredentialPrompt
{
    public ValueTask<CredentialPromptResult?> AskAsync(
        SessionProfile profile,
        string? message,
        CancellationToken cancellationToken)
    {
        Serilog.Log.Warning("자격증명 입력 창이 아직 구현되지 않았습니다: {Profile}", profile.Name);
        return ValueTask.FromResult<CredentialPromptResult?>(null);
    }
}
