namespace RuleKeeper.Tests;

// RKCPP003을 RKCS003처럼 선언 타입이 아니라 쓰임으로 판단하는지 확인한다(예제: samples/CppNaming/src).
// 테스트마다 짝이 되는 C# 테스트(CollectionUsageTests, CollectionUsageEdgeTests)를 적었다.
public sealed partial class CppEndToEndTests
{
    // DictionaryReadByKeyIsSingleAsync와 짝: 사전형을 키로 하나씩만 꺼내 쓰면 단수 이름도 된다.
    // 지역 변수, 본문 있는 함수의 매개변수(출력 매개변수 포함), 멤버 함수가 모두 같은 파일에 있는 class의 private 멤버.
    [TestMethod]
    [Timeout(300_000, CooperativeCancellation = true)]
    public async Task MapReadByKeyIsSingleAsync()
    {
        await AssertMarkedSamplesAsync("map_single.cpp");
    }

    // JsonObjectTreatedAsManyNeedsPluralAsync·DictionaryCollectionMembersNeedPluralAsync와 짝: 여러 개로 다루는 쓰임
    // (range-for, 크기·전체 멤버, 넣기·지우기, 순서 위치, 범위 알고리즘)이 하나라도 있으면 복수형이다.
    [TestMethod]
    [Timeout(300_000, CooperativeCancellation = true)]
    public async Task MapTreatedAsManyNeedsPluralAsync()
    {
        await AssertMarkedSamplesAsync("map_many.cpp");
    }

    // NeutralUsesNeedOneSingleAccessAsync와 짝: 같은 타입(참조 포함)으로 넘김, 반환, 대입, move, swap은
    // 어느 쪽으로도 세지 않는다. 단건 접근이 하나도 없으면 복수형을 요구한다.
    [TestMethod]
    [Timeout(300_000, CooperativeCancellation = true)]
    public async Task NeutralUsesNeedOneSingleAccessAsync()
    {
        await AssertMarkedSamplesAsync("map_neutral.cpp");
    }

    // PositionalContainersReadByIndexStillNeedPluralAsync와 짝: 완화는 키로 하나를 꺼내는 사전형(map, unordered_map,
    // flat_map)만 받는다. vector·array·배열, 키가 겹치는 multimap, set은 단건 접근만 해도 복수형이다.
    [TestMethod]
    [Timeout(300_000, CooperativeCancellation = true)]
    public async Task NonMapContainersStillNeedPluralAsync()
    {
        await AssertMarkedSamplesAsync("positional.cpp");
    }

    // DeclarationsUsedOutsideNeedPluralAsync와 짝: 쓰임을 다 알 수 없는 선언은 복수형을 요구한다.
    // public·protected 멤버, 전역 변수, 본문 없는 선언의 매개변수, friend가 있는 class의 private 멤버,
    // 멤버 함수 정의가 다른 파일에 있는 class의 private 멤버. 멤버 함수가 모두 같은 파일에 있으면 쓰임을 안다.
    [TestMethod]
    [Timeout(300_000, CooperativeCancellation = true)]
    public async Task DeclarationsUsedOutsideNeedPluralAsync()
    {
        await AssertMarkedSamplesAsync("scope.h", "scope.cpp");
    }

    // ParenthesizedCollectionInitializerNeedsPluralAsync와 짝: 원소가 있는 초기화 목록은 여러 개를 넣는다.
    [TestMethod]
    [Timeout(300_000, CooperativeCancellation = true)]
    public async Task InitializerListNeedsPluralAsync()
    {
        await AssertMarkedSamplesAsync("initializer.cpp");
    }

    // CastAndCoalesceKeepTheUseAsync와 짝: 괄호, 캐스트, 조건 식, std::move·std::as_const는 값을 그대로 넘기므로
    // 그 바깥 쓰임으로 판단한다.
    [TestMethod]
    [Timeout(300_000, CooperativeCancellation = true)]
    public async Task WrappedReferencesKeepTheUseAsync()
    {
        await AssertMarkedSamplesAsync("wrapped.cpp");
    }

    // LambdaPatternAndOutVariablesUseTheirScopeAsync와 짝: 람다의 매개변수와 람다 안 지역 변수는 그 람다 안의 쓰임으로 본다.
    // 같은 타입 매개변수로 넘긴 것(read(table))은 세지 않는다.
    [TestMethod]
    [Timeout(300_000, CooperativeCancellation = true)]
    public async Task LambdaScopesUseTheirBodyAsync()
    {
        await AssertMarkedSamplesAsync("lambdas.cpp");
    }

    // QualifiedMemberReferencesAreUsesAsync와 짝: this가 아닌 한정 참조(다른 객체, 클래스 이름)도 같은 private 멤버의 쓰임이다.
    [TestMethod]
    [Timeout(300_000, CooperativeCancellation = true)]
    public async Task QualifiedMemberReferencesAreUsesAsync()
    {
        await AssertMarkedSamplesAsync("qualified.cpp");
    }
}
