using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Media;
using Csh.Terminal;

namespace Csh.App;

/// <summary>
/// M0 스파이크 B 확인용 창.
/// </summary>
/// <remarks>
/// 이 창의 목적은 세 가지를 눈과 숫자로 확인하는 것이다.
/// 1) 색/속성/한글이 제대로 그려지는가
/// 2) 대량 출력이 쏟아져도 UI 가 멈추지 않는가
/// 3) 200x50 전체 갱신이 프레임당 5ms 이내인가 (계획서의 M0 게이트)
///
/// TODO(M4): 실제 앱에서는 MainWindow 가 세션 트리 + 탭 호스트가 된다. 이 창은 그때 진단용으로 옮긴다.
/// </remarks>
public partial class MainWindow : Window
{
    /// <summary>M0 게이트 기준: 200x50 전체 갱신 시간.</summary>
    private const double GateMilliseconds = 5.0;

    private const char Esc = '\u001b';

    private readonly TerminalEmulator _emulator = new(200, 50);

    private bool _renderLoopAttached;

    public MainWindow()
    {
        InitializeComponent();

        Terminal.Emulator = _emulator;
        Loaded += OnLoaded;
        Closed += (_, _) => DetachRenderLoop();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        AttachRenderLoop();
        WriteSample();
    }

    // ── 렌더 루프 ───────────────────────────────────────────────────────────

    /// <summary>
    /// 프레임마다 damage 를 확인해 바뀐 행만 다시 그린다.
    /// 출력이 아무리 쏟아져도 화면 갱신은 프레임당 한 번으로 묶이므로 UI 가 밀리지 않는다.
    /// </summary>
    private void AttachRenderLoop()
    {
        if (_renderLoopAttached)
        {
            return;
        }

        CompositionTarget.Rendering += OnRendering;
        _renderLoopAttached = true;
    }

    private void DetachRenderLoop()
    {
        if (!_renderLoopAttached)
        {
            return;
        }

        CompositionTarget.Rendering -= OnRendering;
        _renderLoopAttached = false;
    }

    private void OnRendering(object? sender, EventArgs e) => Terminal.Refresh();

    // ── 버튼 ────────────────────────────────────────────────────────────────

    private void OnSampleClick(object sender, RoutedEventArgs e) => WriteSample();

    private void OnFloodClick(object sender, RoutedEventArgs e)
    {
        // 실제 SSH 세션에서 대용량 파일을 cat 했을 때와 같은 상황을 흉내 낸다.
        byte[] payload = BuildFlood(60_000);

        var stopwatch = Stopwatch.StartNew();
        _emulator.Feed(payload);
        stopwatch.Stop();

        double megabytes = payload.Length / 1024.0 / 1024.0;
        SetStatus($"대량 출력 {megabytes:F1}MB 파싱 {stopwatch.Elapsed.TotalMilliseconds:F0}ms " +
                  $"({megabytes / stopwatch.Elapsed.TotalSeconds:F1} MB/s)");
    }

    private void OnBenchmarkClick(object sender, RoutedEventArgs e)
    {
        const int Iterations = 200;

        // 게이트 기준이 200x50 이므로 창 크기와 무관하게 그 격자로 고정해 잰다.
        Terminal.ForceGrid(200, 50);
        FillBenchmarkScreen();

        // 워밍업 — 글리프 캐시와 JIT 을 데운 뒤에 재야 의미가 있다.
        for (int i = 0; i < 20; i++)
        {
            Terminal.RenderAllRows();
        }

        var samples = new double[Iterations];
        for (int i = 0; i < Iterations; i++)
        {
            Terminal.RenderAllRows();
            samples[i] = Terminal.LastFullRenderMilliseconds;
        }

        Array.Sort(samples);
        double average = samples.Average();
        double p95 = samples[(int)(Iterations * 0.95)];
        bool passed = p95 <= GateMilliseconds;

        string verdict = passed ? "통과" : "미달";
        SetStatus($"{_emulator.Screen.Columns}x{_emulator.Screen.Rows} 전체 갱신 — "
                  + $"평균 {average:F2}ms / p95 {p95:F2}ms / 기준 {GateMilliseconds:F1}ms → {verdict} "
                  + "(GPU 합성 제외 · 렌더 내용 생성 시간)");
    }

    private void SetStatus(string text) => StatusText.Text = text;

    // ── 샘플 데이터 ─────────────────────────────────────────────────────────

    private void WriteSample()
    {
        var builder = new StringBuilder();

        builder.Append(Esc).Append("]0;user@server: ~\a");
        builder.Append(Esc).Append("[2J").Append(Esc).Append("[H");

        AppendPrompt(builder);
        builder.Append("ls --color\r\n");
        builder.Append(Esc).Append("[01;34m문서\u001b[0m  ")
               .Append(Esc).Append("[01;32m스크립트.sh").Append(Esc).Append("[0m  README.md\r\n");

        AppendPrompt(builder);
        builder.Append("한글 정렬 확인\r\n");
        builder.Append("│가나다라마바사아자차카타파하│\r\n");
        builder.Append("│abcdefghijklmnopqrstuvwxyz  │\r\n");

        AppendPrompt(builder);
        builder.Append("색상 확인\r\n");

        for (int i = 0; i < 8; i++)
        {
            builder.Append(Esc).Append(CultureInfo.InvariantCulture, $"[4{i}m  ");
        }

        builder.Append(Esc).Append("[0m\r\n");

        for (int i = 0; i < 8; i++)
        {
            builder.Append(Esc).Append(CultureInfo.InvariantCulture, $"[1;3{i}m굵게").Append(Esc).Append("[0m ");
        }

        builder.Append("\r\n");
        builder.Append(Esc).Append("[38;2;255;120;0m트루컬러").Append(Esc).Append("[0m ")
               .Append(Esc).Append("[4m밑줄").Append(Esc).Append("[0m ")
               .Append(Esc).Append("[7m반전").Append(Esc).Append("[0m ")
               .Append(Esc).Append("[9m취소선").Append(Esc).Append("[0m\r\n");

        AppendPrompt(builder);

        _emulator.Feed(Encoding.UTF8.GetBytes(builder.ToString()));
        SetStatus("샘플 출력 완료 — 한글 정렬과 색상을 확인하세요");
    }

    private static void AppendPrompt(StringBuilder builder)
        => builder.Append(Esc).Append("[01;32muser@server").Append(Esc).Append("[00m:")
                  .Append(Esc).Append("[01;34m~").Append(Esc).Append("[00m$ ");

    private static byte[] BuildFlood(int lines)
    {
        var builder = new StringBuilder(lines * 110);

        for (int i = 0; i < lines; i++)
        {
            builder.Append(Esc).Append("[0;32m2026-09-02 06:00:00").Append(Esc).Append("[0m [")
                   .Append(Esc).Append("[1;33mWARN").Append(Esc).Append("[0m] ")
                   .Append(CultureInfo.InvariantCulture, $"서버 응답 지연 감지 seq={i} latency=123ms host=web-01\r\n");
        }

        return Encoding.UTF8.GetBytes(builder.ToString());
    }

    /// <summary>벤치마크용으로 화면을 색과 문자로 가득 채운다 (빈 화면을 재면 의미가 없다).</summary>
    private void FillBenchmarkScreen()
    {
        var builder = new StringBuilder();
        builder.Append(Esc).Append("[2J").Append(Esc).Append("[H");

        for (int row = 0; row < _emulator.Screen.Rows; row++)
        {
            for (int column = 0; column < _emulator.Screen.Columns; column++)
            {
                int color = (row + column) % 8;
                builder.Append(Esc).Append(CultureInfo.InvariantCulture, $"[3{color}m");

                // 한글을 섞어 폴백 폰트 경로까지 벤치마크에 포함시킨다.
                builder.Append((row + column) % 12 == 0 ? '가' : (char)('a' + ((row + column) % 26)));
            }
        }

        builder.Append(Esc).Append("[0m");
        _emulator.Feed(Encoding.UTF8.GetBytes(builder.ToString()));
    }
}
