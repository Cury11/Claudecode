using Xunit;

namespace Csh.Core.Tests;

public class ReconnectPolicyTests
{
    private static ReconnectPolicy Policy(int maxAttempts = 5, double jitterRatio = 0)
        => new(maxAttempts, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(30), jitterRatio);

    [Fact]
    public void 지연이_두_배씩_늘어난다()
    {
        ReconnectPolicy policy = Policy();

        Assert.Equal(TimeSpan.FromSeconds(1), policy.NextDelay(1, jitter: 0));
        Assert.Equal(TimeSpan.FromSeconds(2), policy.NextDelay(2, jitter: 0));
        Assert.Equal(TimeSpan.FromSeconds(4), policy.NextDelay(3, jitter: 0));
        Assert.Equal(TimeSpan.FromSeconds(8), policy.NextDelay(4, jitter: 0));
    }

    [Fact]
    public void 상한을_넘지_않는다()
    {
        ReconnectPolicy policy = new(maxAttempts: 20, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(30), jitterRatio: 0);

        Assert.Equal(TimeSpan.FromSeconds(30), policy.NextDelay(10, jitter: 0));
        Assert.Equal(TimeSpan.FromSeconds(30), policy.NextDelay(20, jitter: 0));
    }

    [Fact]
    public void 최대_시도를_넘기면_포기한다()
    {
        ReconnectPolicy policy = Policy(maxAttempts: 3);

        Assert.NotNull(policy.NextDelay(3, jitter: 0));
        Assert.Null(policy.NextDelay(4, jitter: 0));
    }

    [Fact]
    public void 재시도하지_않는_정책은_첫_시도부터_null_이다()
    {
        Assert.Null(ReconnectPolicy.None.NextDelay(1, jitter: 0));
    }

    [Fact]
    public void 지터는_계산된_지연의_아래쪽으로만_흔든다()
    {
        // 위로 늘리면 상한(MaxDelay)을 넘길 수 있으므로 항상 [1-ratio, 1) 구간을 곱한다.
        ReconnectPolicy policy = Policy(jitterRatio: 0.3);

        TimeSpan lowest = policy.NextDelay(3, jitter: 0)!.Value;
        TimeSpan highest = policy.NextDelay(3, jitter: 0.999_999)!.Value;

        Assert.InRange(lowest, TimeSpan.FromSeconds(2.799), TimeSpan.FromSeconds(2.801));
        Assert.True(highest < TimeSpan.FromSeconds(4));
        Assert.True(highest > lowest);
    }

    [Fact]
    public void 지터가_있어도_상한을_넘지_않는다()
    {
        ReconnectPolicy policy = new(maxAttempts: 20, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(30), jitterRatio: 0.5);

        for (int attempt = 1; attempt <= 20; attempt++)
        {
            Assert.True(policy.NextDelay(attempt, jitter: 0.999_999) <= TimeSpan.FromSeconds(30));
        }
    }

    [Fact]
    public void 지터를_주지_않으면_무작위지만_범위_안이다()
    {
        ReconnectPolicy policy = Policy(jitterRatio: 0.3);

        for (int i = 0; i < 50; i++)
        {
            TimeSpan delay = policy.NextDelay(3)!.Value;
            Assert.InRange(delay, TimeSpan.FromSeconds(4 * 0.7), TimeSpan.FromSeconds(4));
        }
    }

    [Fact]
    public void 잘못된_인자는_생성_시점에_걸린다()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ReconnectPolicy(-1, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), 0));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ReconnectPolicy(1, TimeSpan.Zero, TimeSpan.FromSeconds(1), 0));

        // 상한이 초기 지연보다 작으면 의미가 없다.
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ReconnectPolicy(1, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(1), 0));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ReconnectPolicy(1, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), 1.5));
    }

    [Fact]
    public void 시도_횟수는_1부터_센다()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Policy().NextDelay(0, jitter: 0));
    }

    [Fact]
    public void 기본_정책은_1초에서_30초까지_10회다()
    {
        // 값을 바꾸려면 이 테스트도 함께 고쳐야 한다는 것을 의도적으로 남긴다.
        ReconnectPolicy policy = ReconnectPolicy.Default;

        Assert.Equal(10, policy.MaxAttempts);
        Assert.Equal(TimeSpan.FromSeconds(1), policy.InitialDelay);
        Assert.Equal(TimeSpan.FromSeconds(30), policy.MaxDelay);
    }

    [Fact]
    public void 기본_연결_옵션은_keepalive_를_켠다()
    {
        // NAT/방화벽이 유휴 세션을 끊는 것을 막는 것이 목적이라 0 이면 안 된다.
        Assert.True(ConnectionOptions.Default.KeepAliveInterval > TimeSpan.Zero);
        Assert.True(ConnectionOptions.Default.ConnectTimeout > TimeSpan.Zero);
    }
}
