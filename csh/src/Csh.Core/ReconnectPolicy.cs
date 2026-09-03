namespace Csh.Core;

/// <summary>
/// 연결이 끊겼을 때 언제 다시 시도할지 정하는 정책. 순수 계산이라 단위 테스트로 전부 고정할 수 있다.
/// </summary>
/// <remarks>
/// 지수 백오프에 지터를 섞는다. 지터가 없으면 네트워크가 잠깐 끊겼다 돌아올 때
/// 열려 있던 세션 전부가 같은 순간에 재접속을 시도해 서버를 때린다.
/// <para>실제 재시도 루프에 연결하는 것은 M5 이며, 여기서는 정책만 정의한다.</para>
/// </remarks>
public sealed class ReconnectPolicy
{
    /// <param name="maxAttempts">최대 재시도 횟수. 0 이면 재시도하지 않는다.</param>
    /// <param name="initialDelay">첫 재시도까지의 대기.</param>
    /// <param name="maxDelay">지수 증가의 상한.</param>
    /// <param name="jitterRatio">0~1. 0.3 이면 계산된 지연의 70~100% 사이에서 무작위로 정해진다.</param>
    public ReconnectPolicy(int maxAttempts, TimeSpan initialDelay, TimeSpan maxDelay, double jitterRatio)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxAttempts);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(initialDelay.Ticks);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxDelay.Ticks, initialDelay.Ticks);
        ArgumentOutOfRangeException.ThrowIfNegative(jitterRatio);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(jitterRatio, 1.0);

        MaxAttempts = maxAttempts;
        InitialDelay = initialDelay;
        MaxDelay = maxDelay;
        JitterRatio = jitterRatio;
    }

    /// <summary>기본값: 1초에서 시작해 30초까지, 최대 10회, 지터 30%.</summary>
    public static ReconnectPolicy Default { get; } =
        new(maxAttempts: 10, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(30), jitterRatio: 0.3);

    /// <summary>재시도를 아예 하지 않는 정책.</summary>
    public static ReconnectPolicy None { get; } =
        new(maxAttempts: 0, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), jitterRatio: 0);

    public int MaxAttempts { get; }

    public TimeSpan InitialDelay { get; }

    public TimeSpan MaxDelay { get; }

    public double JitterRatio { get; }

    /// <summary>
    /// <paramref name="attempt"/> 번째(1부터) 재시도까지 기다릴 시간.
    /// 더 시도하지 않아야 하면 <c>null</c>.
    /// </summary>
    public TimeSpan? NextDelay(int attempt) => NextDelay(attempt, Random.Shared.NextDouble());

    /// <summary>지터 값을 직접 주는 결정적 버전. 테스트 전용이지만 공개해 두면 시뮬레이션에도 쓸 수 있다.</summary>
    /// <param name="jitter">0 이상 1 미만.</param>
    public TimeSpan? NextDelay(int attempt, double jitter)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(attempt, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(jitter);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(jitter, 1.0);

        if (attempt > MaxAttempts)
        {
            return null;
        }

        // 2^(attempt-1) 배. double 로 계산해 오버플로를 피하고 상한에서 자른다.
        double scale = Math.Pow(2, attempt - 1);
        double ticks = Math.Min(InitialDelay.Ticks * scale, MaxDelay.Ticks);

        // 지터: [1 - ratio, 1) 구간을 곱한다.
        double factor = 1.0 - (JitterRatio * (1.0 - jitter));
        return TimeSpan.FromTicks((long)(ticks * factor));
    }
}
