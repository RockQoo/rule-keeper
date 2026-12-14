namespace RuleKeeper.CSharp.Analyzers.Infrastructure;

// RKCS003 쓰임의 종류. 센 순서는 Many > Single > Neutral이다.
internal enum CollectionUseKind
{
    // 어느 쪽으로도 세지 않는 쓰임(같은 타입으로 넘김, 반환, 대입, object 멤버 등).
    Neutral,

    // 키로 하나를 꺼내는 단건 접근.
    Single,

    // 여러 개로 다루는 쓰임.
    Many,
}
