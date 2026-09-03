using Csh.Core;
using Serilog.Core;
using Serilog.Events;

namespace Csh.Data.Logging;

/// <summary>
/// 구조화 로깅에서 비밀을 담은 타입이 통째로 분해되는 것을 막는다.
/// </summary>
/// <remarks>
/// <see cref="SshCredentials.ToString"/> 이 이미 값을 가리지만, Serilog 의
/// <c>@</c> 구조화 연산자(<c>{@Credentials}</c>)는 ToString 을 거치지 않고 속성을 직접 훑는다.
/// 그 경로까지 막아야 "로그에 비밀정보 금지" 규칙이 실제로 지켜진다.
/// </remarks>
public sealed class SecretMaskingPolicy : IDestructuringPolicy
{
    /// <summary>가려진 값 자리에 들어가는 표시.</summary>
    public const string Mask = "***";

    public bool TryDestructure(object value, ILogEventPropertyValueFactory propertyValueFactory, out LogEventPropertyValue result)
    {
        if (value is SshCredentials)
        {
            result = new ScalarValue(Mask);
            return true;
        }

        result = null!;
        return false;
    }
}
