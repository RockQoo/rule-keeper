namespace RuleKeeper.CSharp.Analyzers;

public static class RuleIds
{
    public const string PublicField = "RKCS001";
    public const string BooleanName = "RKCS002";
    public const string CollectionName = "RKCS003";
    public const string Nameof = "RKCS004";
    public const string MagicNumber = "RKCS005";
    public const string MethodLength = "RKCS006";
    public const string TypeLength = "RKCS007";
    public const string ExplicitAccessibility = "RKCS008";
    public const string TrailingComment = "RKCS009";
    public const string ConsecutiveBlankLines = "RKCS010";
    public const string IntegerTypeName = "RKCS011";
    public const string LineLength = "RKCS012";
    public const string TypeNaming = "RKCS013";
    public const string FieldPrefix = "RKCS014";
    public const string FileLength = "RKCS015";

    // 설정 진단은 900번대를 써서 코딩 규칙과 섞여 보이지 않게 한다.
    public const string InvalidOption = "RKCS900";
}
