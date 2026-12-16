namespace RuleKeeper.Tests;

// C#·C++ 규칙 짝 대조(2026-12-16)에서 C#에만 있던 세부 동작을 C++에도 넣은 것(예제: samples/CppNaming/src).
public sealed partial class CppEndToEndTests
{
    // RKCS002 BooleanNamesNeedStatePrefixAsync의 TryOpen(out bool opened)와 짝: Try 함수가 결과를 내보내는 bool 매개변수
    // (const가 아닌 참조)는 이름 규칙을 보지 않는다. 값이나 const 참조로 받는 bool, Try가 아닌 함수의 매개변수는 그대로 본다.
    [TestMethod]
    [Timeout(300_000, CooperativeCancellation = true)]
    public async Task TryOutputBooleanParameterIsExemptAsync()
    {
        await AssertMarkedSamplesAsync("try_output.cpp");
    }

    // RKCS003의 버림 이름(CollectionUsage.IsDiscardName)과 짝: 이름이 밑줄뿐인 매개변수는 컬렉션 이름 규칙을 보지 않는다.
    [TestMethod]
    [Timeout(300_000, CooperativeCancellation = true)]
    public async Task DiscardNameIsNotCheckedAsync()
    {
        await AssertMarkedSamplesAsync("discard.cpp");
    }

    // RKCS002 ConversionMethodsAreExemptAsync와 짝(2026-12-16 사용자 결정): To·Read·Write·Parse·Opt로 시작하고
    // Bool·Boolean으로 끝나는 변환 함수와 그 매개변수는 bool 이름 규칙을 보지 않는다. 한쪽만 맞으면 그대로 본다.
    [TestMethod]
    [Timeout(300_000, CooperativeCancellation = true)]
    public async Task ConversionFunctionIsExemptAsync()
    {
        await AssertMarkedSamplesAsync("conversion.cpp");
    }

    // main·wmain의 매개변수(argc, argv)는 언어 관례 이름이라 보지 않는다. 다른 함수의 argv는 그대로 본다.
    [TestMethod]
    [Timeout(300_000, CooperativeCancellation = true)]
    public async Task EntryPointParametersAreNotCheckedAsync()
    {
        await AssertMarkedSamplesAsync("entry_point.cpp");
    }
}
