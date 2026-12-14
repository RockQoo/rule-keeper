using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace RuleKeeper.CSharp.Analyzers.Infrastructure;

internal static class SymbolFacts
{
    private const string IsTestProjectProperty = "build_property.IsTestProject";
    private const string UndottedTestSuffix = "Tests";
    private const string EnumerableOfT = "System.Collections.Generic.IEnumerable<T>";
    private const string AttributeSuffix = "Attribute";

    // 어셈블리 이름의 마지막 점 뒤 조각과 비교한다.
    private static readonly string[] s_testAssemblySegments =
    {
        "Test",
        "Tests",
        "UnitTest",
        "UnitTests",
        "IntegrationTest",
        "IntegrationTests",
        "Specs",
        "Benchmark",
        "Benchmarks",
    };

    public static bool IsBoolean(ITypeSymbol? type)
    {
        return type?.SpecialType == SpecialType.System_Boolean;
    }

    public static bool IsCollection(ITypeSymbol? type)
    {
        if (type is null || type.SpecialType == SpecialType.System_String)
        {
            return false;
        }

        if (type is IArrayTypeSymbol || IsEnumerableInterface(type))
        {
            return true;
        }

        return type.AllInterfaces.Any(IsEnumerableInterface);
    }

    private static bool IsEnumerableInterface(ITypeSymbol type)
    {
        return type.OriginalDefinition.SpecialType == SpecialType.System_Collections_IEnumerable ||
            type.OriginalDefinition.ToDisplayString() == EnumerableOfT;
    }

    public static bool IsExternalContract(ISymbol symbol)
    {
        return symbol.IsOverride ||
            HasExplicitInterfaceImplementation(symbol) ||
            IsInterfaceImplementation(symbol);
    }

    private static bool HasExplicitInterfaceImplementation(ISymbol symbol)
    {
        return symbol switch
        {
            IMethodSymbol method => method.ExplicitInterfaceImplementations.Length > 0,
            IPropertySymbol property => property.ExplicitInterfaceImplementations.Length > 0,
            IEventSymbol declaredEvent => declaredEvent.ExplicitInterfaceImplementations.Length > 0,
            _ => false,
        };
    }

    private static bool IsInterfaceImplementation(ISymbol symbol)
    {
        var containingType = symbol.ContainingType;
        if (containingType is null)
        {
            return false;
        }

        foreach (var interfaceType in containingType.AllInterfaces)
        {
            foreach (var member in interfaceType.GetMembers())
            {
                var implementation = containingType.FindImplementationForInterfaceMember(member);
                if (SymbolEqualityComparer.Default.Equals(implementation, symbol))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static bool IsTestProject(Compilation compilation, AnalyzerOptions options)
    {
        var globalOptions = options.AnalyzerConfigOptionsProvider.GlobalOptions;
        if (globalOptions.TryGetValue(IsTestProjectProperty, out var value) &&
            bool.TryParse(value, out var isTestProject) &&
            isTestProject)
        {
            return true;
        }

        return IsTestAssembly(compilation.AssemblyName);
    }

    // "Calculator.UnitTests"와 "CalculatorTests"는 테스트 어셈블리다. "Contests"처럼 점 없이 끝나는 이름은
    // PascalCase 단어 "Tests"로 끝날 때만 테스트로 본다.
    public static bool IsTestAssembly(string? assemblyName)
    {
        if (assemblyName is null)
        {
            return false;
        }

        var lastSegment = assemblyName.Substring(assemblyName.LastIndexOf('.') + 1);
        return s_testAssemblySegments.Any(segment =>
                string.Equals(segment, lastSegment, StringComparison.OrdinalIgnoreCase)) ||
            assemblyName.EndsWith(UndottedTestSuffix, StringComparison.Ordinal);
    }

    public static string StripFieldPrefix(string name)
    {
        string[] prefixes = { "t_", "s_", "_" };
        foreach (var prefix in prefixes)
        {
            if (name.StartsWith(prefix, StringComparison.Ordinal))
            {
                return name.Substring(prefix.Length);
            }
        }

        return name;
    }

    public static bool HasAttribute(ISymbol symbol, ISet<string> allowedAttributeNames)
    {
        foreach (var attribute in symbol.GetAttributes())
        {
            var attributeClass = attribute.AttributeClass;
            if (attributeClass is not null && IsAllowedAttribute(attributeClass, allowedAttributeNames))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsAllowedAttribute(INamedTypeSymbol attributeClass, ISet<string> allowedAttributeNames)
    {
        var shortName = attributeClass.Name;
        var nameWithoutSuffix = shortName.EndsWith(AttributeSuffix, StringComparison.Ordinal)
            ? shortName.Substring(0, shortName.Length - AttributeSuffix.Length)
            : shortName;
        return allowedAttributeNames.Contains(attributeClass.ToDisplayString()) ||
            allowedAttributeNames.Contains(shortName) ||
            allowedAttributeNames.Contains(nameWithoutSuffix);
    }
}
