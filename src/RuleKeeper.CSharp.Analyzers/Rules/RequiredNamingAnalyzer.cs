using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using RuleKeeper.CSharp.Analyzers.Infrastructure;

namespace RuleKeeper.CSharp.Analyzers.Rules;

// RKCS013: 인터페이스 I..., 특성 ...Attribute, 추상 클래스 ...Base, 비동기 메서드 ...Async.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RequiredNamingAnalyzer : DiagnosticAnalyzer
{
    private const string AttributeType = "System.Attribute";
    private const string AttributeSuffix = "Attribute";
    private const string BaseSuffix = "Base";
    private const string AsyncSuffix = "Async";
    private const string TasksNamespace = "System.Threading.Tasks";
    private const string MainName = "Main";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(RuleDefinitions.s_typeNaming);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(AnalyzeNamedType, SymbolKind.NamedType);
        context.RegisterSymbolAction(AnalyzeMethod, SymbolKind.Method);
    }

    private static void AnalyzeNamedType(SymbolAnalysisContext context)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.IsImplicitlyDeclared || type.Locations.Length == 0)
        {
            return;
        }

        var isAttribute = IsDerivedFrom(type, AttributeType);
        if (type.TypeKind == TypeKind.Interface && !HasInterfacePrefix(type.Name))
        {
            Report(context, type, "인터페이스", "'I' 다음에 대문자로 시작한다");
        }
        else if (isAttribute && !type.Name.EndsWith(AttributeSuffix, StringComparison.Ordinal))
        {
            Report(context, type, "특성 타입", "'Attribute'로 끝난다");
        }
        else if (type.TypeKind == TypeKind.Class &&
            type.IsAbstract &&
            !isAttribute &&
            !type.Name.EndsWith(BaseSuffix, StringComparison.Ordinal))
        {
            Report(context, type, "추상 클래스", "'Base'로 끝난다");
        }
    }

    private static void AnalyzeMethod(SymbolAnalysisContext context)
    {
        var method = (IMethodSymbol)context.Symbol;
        if (method.MethodKind != MethodKind.Ordinary ||
            method.IsImplicitlyDeclared ||
            !method.CanBeReferencedByName ||
            method.Name == MainName ||
            method.Name.EndsWith(AsyncSuffix, StringComparison.Ordinal) ||
            SymbolFacts.IsExternalContract(method) ||
            !HasTaskReturnType(method.ReturnType))
        {
            return;
        }

        Report(context, method, "비동기 메서드", "'Async'로 끝난다");
    }

    private static bool HasInterfacePrefix(string name)
    {
        return name.Length > 1 && name[0] == 'I' && char.IsUpper(name[1]);
    }

    private static bool IsDerivedFrom(INamedTypeSymbol type, string fullName)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.ToDisplayString() == fullName)
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasTaskReturnType(ITypeSymbol returnType)
    {
        if (returnType is not INamedTypeSymbol namedType ||
            namedType.ContainingNamespace?.ToDisplayString() != TasksNamespace)
        {
            return false;
        }

        return namedType.Name == "Task" || namedType.Name == "ValueTask";
    }

    private static void Report(SymbolAnalysisContext context, ISymbol symbol, string kind, string requirement)
    {
        context.ReportDiagnostic(Diagnostic.Create(
            RuleDefinitions.s_typeNaming,
            symbol.Locations[0],
            kind,
            symbol.Name,
            requirement));
    }
}
