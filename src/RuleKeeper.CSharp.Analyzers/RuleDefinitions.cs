using Microsoft.CodeAnalysis;

namespace RuleKeeper.CSharp.Analyzers;

internal static class RuleDefinitions
{
    private const string ConfigurationCategory = "Configuration";
    private const string DesignCategory = "Design";
    private const string MaintainabilityCategory = "Maintainability";
    private const string NamingCategory = "Naming";
    private const string StyleCategory = "Style";
    private const string HelpLinkBase = "https://github.com/RockQoo/rule-keeper/blob/main/docs/rules-csharp.md";

    internal static readonly DiagnosticDescriptor s_publicField = Create(
        RuleIds.PublicField,
        "public 인스턴스 필드 금지",
        "public 인스턴스 필드 '{0}'는 속성으로 바꾼다(struct는 예외)",
        DesignCategory,
        DiagnosticSeverity.Error);

    internal static readonly DiagnosticDescriptor s_booleanName = Create(
        RuleIds.BooleanName,
        "bool 이름은 상태를 나타낸다",
        "bool {0} '{1}'는 다음 중 하나로 시작한다: {2}",
        NamingCategory,
        DiagnosticSeverity.Warning);

    internal static readonly DiagnosticDescriptor s_collectionName = Create(
        RuleIds.CollectionName,
        "컬렉션 이름은 복수형",
        "컬렉션 {0} '{1}'는 복수형 이름을 쓴다",
        NamingCategory,
        DiagnosticSeverity.Warning);

    internal static readonly DiagnosticDescriptor s_nameof = Create(
        RuleIds.Nameof,
        "식별자 문자열 대신 nameof",
        "문자열 '{0}'는 이미 있는 {1} 이름이므로 nameof를 쓴다",
        DesignCategory,
        DiagnosticSeverity.Warning);

    internal static readonly DiagnosticDescriptor s_magicNumber = Create(
        RuleIds.MagicNumber,
        "매직 넘버 금지",
        "숫자 '{0}'는 이름 있는 상수, enum, 변수로 뺀다",
        MaintainabilityCategory,
        DiagnosticSeverity.Warning);

    internal static readonly DiagnosticDescriptor s_methodLengthWarning = Create(
        RuleIds.MethodLength,
        "메서드가 길다",
        "메서드 '{0}'가 {1}줄로 경고 기준 {2}줄을 넘는다",
        MaintainabilityCategory,
        DiagnosticSeverity.Warning);

    internal static readonly DiagnosticDescriptor s_methodLengthError = Create(
        RuleIds.MethodLength,
        "메서드가 너무 길다",
        "메서드 '{0}'가 {1}줄로 최대 {2}줄을 넘는다",
        MaintainabilityCategory,
        DiagnosticSeverity.Error);

    internal static readonly DiagnosticDescriptor s_typeLengthWarning = Create(
        RuleIds.TypeLength,
        "타입이 길다",
        "타입 '{0}'가 {1}줄로 경고 기준 {2}줄을 넘는다",
        MaintainabilityCategory,
        DiagnosticSeverity.Warning);

    internal static readonly DiagnosticDescriptor s_typeLengthError = Create(
        RuleIds.TypeLength,
        "타입이 너무 길다",
        "타입 '{0}'가 {1}줄로 최대 {2}줄을 넘는다",
        MaintainabilityCategory,
        DiagnosticSeverity.Error);

    internal static readonly DiagnosticDescriptor s_fileLengthWarning = Create(
        RuleIds.FileLength,
        "소스 파일이 길다",
        "소스 파일이 {0}줄로 경고 기준 {1}줄을 넘는다",
        MaintainabilityCategory,
        DiagnosticSeverity.Warning);

    internal static readonly DiagnosticDescriptor s_fileLengthError = Create(
        RuleIds.FileLength,
        "소스 파일이 너무 길다",
        "소스 파일이 {0}줄로 최대 {1}줄을 넘는다",
        MaintainabilityCategory,
        DiagnosticSeverity.Error);

    internal static readonly DiagnosticDescriptor s_explicitAccessibility = Create(
        RuleIds.ExplicitAccessibility,
        "접근 한정자를 항상 쓴다",
        "{0} '{1}'에 접근 한정자를 쓴다(기본값이어도 '{2}'를 쓴다)",
        StyleCategory,
        DiagnosticSeverity.Warning);

    internal static readonly DiagnosticDescriptor s_trailingComment = Create(
        RuleIds.TrailingComment,
        "줄 끝 주석 금지",
        "줄 끝 주석은 바로 위의 따로 한 줄로 옮긴다",
        StyleCategory,
        DiagnosticSeverity.Warning);

    internal static readonly DiagnosticDescriptor s_consecutiveBlankLines = Create(
        RuleIds.ConsecutiveBlankLines,
        "연속된 빈 줄 금지",
        "빈 줄은 한 줄만 둔다",
        StyleCategory,
        DiagnosticSeverity.Warning);

    internal static readonly DiagnosticDescriptor s_integerTypeName = Create(
        RuleIds.IntegerTypeName,
        "크기가 드러나는 정수 타입 이름",
        "'{1}' 대신 '{0}'를 쓴다",
        StyleCategory,
        DiagnosticSeverity.Warning);

    internal static readonly DiagnosticDescriptor s_lineLength = Create(
        RuleIds.LineLength,
        "줄이 너무 길다",
        "줄이 {0}자로 최대 {1}자를 넘는다",
        StyleCategory,
        DiagnosticSeverity.Warning);

    internal static readonly DiagnosticDescriptor s_typeNaming = Create(
        RuleIds.TypeNaming,
        "이름 모양 규칙",
        "{0} '{1}'는 {2}",
        NamingCategory,
        DiagnosticSeverity.Warning);

    internal static readonly DiagnosticDescriptor s_fieldPrefix = Create(
        RuleIds.FieldPrefix,
        "필드 접두사",
        "필드 '{0}'는 '{1}' 접두사 다음에 camelCase 이름을 쓴다",
        NamingCategory,
        DiagnosticSeverity.Error);

    internal static readonly DiagnosticDescriptor s_suppressionWithoutReason = Create(
        RuleIds.SuppressionWithoutReason,
        "규칙을 끌 때는 이유를 적는다",
        "{0}로 {1}을 끄려면 이유를 적는다({2})",
        MaintainabilityCategory,
        DiagnosticSeverity.Warning);

    internal static readonly DiagnosticDescriptor s_suppressionRecord = Create(
        RuleIds.SuppressionRecord,
        "이유를 적고 규칙을 껐다",
        "{0}로 {1}을 껐다: {2}",
        ConfigurationCategory,
        DiagnosticSeverity.Info);

    // 컴파일 하나에 한 번, 잘못된 값이 적용되는 첫 소스 파일(경로 순)의 첫 줄에 보고한다.
    internal static readonly DiagnosticDescriptor s_invalidOption = Create(
        RuleIds.InvalidOption,
        "rule-keeper 설정 값이 잘못됐다",
        "설정 '{0}'의 값 '{1}'이 잘못돼({2}) 대신 {3}을 쓴다",
        ConfigurationCategory,
        DiagnosticSeverity.Warning,
        WellKnownDiagnosticTags.CompilationEnd);

    private static DiagnosticDescriptor Create(
        string id,
        string title,
        string messageFormat,
        string category,
        DiagnosticSeverity severity,
        params string[] customTags)
    {
        return new DiagnosticDescriptor(
            id,
            title,
            messageFormat,
            category,
            severity,
            isEnabledByDefault: true,
            helpLinkUri: $"{HelpLinkBase}#{id.ToLowerInvariant()}",
            customTags: customTags);
    }
}
