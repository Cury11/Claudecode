namespace Csh.Core.Storage;

/// <summary>
/// 비밀번호·패스프레이즈를 디스크에 쓸 수 있는 형태로 바꾼다.
/// </summary>
/// <remarks>
/// 평문 저장 경로는 제공하지 않는다. 구현체는 DPAPI(기본) 또는 마스터 패스워드 기반 AES-GCM 이다.
/// </remarks>
public interface ISecretProtector
{
    /// <summary>이 구현이 만들어내는 토큰의 방식 이름 (예: "dpapi", "aesgcm").</summary>
    string Scheme { get; }

    /// <summary>평문을 자기 서술적 토큰 문자열로 바꾼다.</summary>
    string Protect(string plaintext);

    /// <summary>
    /// 토큰을 평문으로 되돌린다. <b>실패는 예외가 아니라 <c>null</c></b> 이다 —
    /// DPAPI 로 암호화한 값을 다른 PC 에서 여는 것은 오류가 아니라 정상적인 실패 경로이고,
    /// 그때 앱이 죽는 대신 "비밀번호를 다시 입력받는" 흐름으로 이어져야 한다.
    /// </summary>
    string? TryUnprotect(string token);
}
