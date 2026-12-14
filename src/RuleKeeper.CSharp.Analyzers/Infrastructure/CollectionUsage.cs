using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace RuleKeeper.CSharp.Analyzers.Infrastructure;

// RKCS003 완화: 컬렉션 타입 변수를 실제로 어떻게 쓰는지 본다(2026-12-15 사용자 결정).
// 여러 개로 다루는 쓰임(foreach, LINQ 확장 메서드·쿼리 구문, Count·Add 같은 컬렉션 멤버, 컬렉션 매개변수로 넘김, spread)이 하나라도 있으면
// 복수형이 필요하다. 그런 쓰임 없이 인덱서·키 조회·그 타입 고유 멤버로 하나씩만 다루면 단수 이름을 허용한다.
// 같은 타입·object 매개변수로 넘김, 반환, 대입은 어느 쪽으로도 세지 않는다.
internal static class CollectionUsage
{
    private const string RangeTypeName = "System.Range";

    private static readonly string[] s_keyLookupNames = { "TryGetValue", "ContainsKey", "GetValueOrDefault" };
    private static readonly string[] s_sizeMemberNames = { "Count", "Length", "LongLength" };
    private static readonly string[] s_keyedInterfaceNames = { "IDictionary", "IReadOnlyDictionary" };

    // 컬렉션 인터페이스에는 없지만 값 전체를 훑거나(ContainsValue) Add·Remove와 같은 일을 하는(TryAdd, TryRemove) 멤버.
    private static readonly string[] s_collectionOperationNames = { "ContainsValue", "TryAdd", "TryRemove" };

    private enum UseKind
    {
        Neutral,
        Single,
        Many,
    }

    // 완화를 받는 타입. 지금은 키로 하나를 꺼내는 사전형(IDictionary·IReadOnlyDictionary 구현)만이다.
    // List·배열처럼 정수 위치로 읽는 컨테이너까지 넓히려면 여기서 true를 돌려준다.
    public static bool CanRelax(ITypeSymbol type)
    {
        return type is not IArrayTypeSymbol &&
            (IsKeyedInterface(type) || type.AllInterfaces.Any(IsKeyedInterface));
    }

    private static bool IsKeyedInterface(ITypeSymbol type)
    {
        var namespaceName = type.ContainingNamespace?.ToDisplayString();
        return type.TypeKind == TypeKind.Interface &&
            s_keyedInterfaceNames.Contains(type.Name, StringComparer.Ordinal) &&
            (namespaceName == "System.Collections.Generic" || namespaceName == "System.Collections");
    }

    public static bool IsDiscardName(string name)
    {
        return name.Length > 0 && name.All(character => character == '_');
    }

    // scope 안에서 symbol의 쓰임을 모두 보고, 단건 접근이 하나 이상이고 여러 개로 다루는 쓰임이 없으면 true.
    public static bool IsUsedAsSingleItem(
        SemanticModel model,
        ISymbol symbol,
        ITypeSymbol declaredType,
        SyntaxNode scope,
        ExpressionSyntax? initializer,
        CancellationToken cancellationToken)
    {
        var initializerUse = ClassifyInitializer(initializer);
        var hasSingleUse = initializerUse == UseKind.Single;
        if (initializerUse == UseKind.Many)
        {
            return false;
        }

        foreach (var reference in FindReferences(model, symbol, scope, cancellationToken))
        {
            var use = Classify(model, reference, declaredType, cancellationToken);
            if (use == UseKind.Many)
            {
                return false;
            }

            hasSingleUse |= use == UseKind.Single;
        }

        return hasSingleUse;
    }

    // 이름 글자가 같은 식별자만 골라 의미 모델에 묻는다.
    private static IEnumerable<IdentifierNameSyntax> FindReferences(
        SemanticModel model,
        ISymbol symbol,
        SyntaxNode scope,
        CancellationToken cancellationToken)
    {
        return scope.DescendantTokens()
            .Where(token => token.IsKind(SyntaxKind.IdentifierToken) && token.ValueText == symbol.Name)
            .Select(token => token.Parent)
            .OfType<IdentifierNameSyntax>()
            .Where(reference => IsReferenceTo(model, reference, symbol, cancellationToken));
    }

    private static bool IsReferenceTo(
        SemanticModel model,
        IdentifierNameSyntax reference,
        ISymbol symbol,
        CancellationToken cancellationToken)
    {
        var referenced = model.GetSymbolInfo(reference, cancellationToken).Symbol;
        return referenced is not null &&
            SymbolEqualityComparer.Default.Equals(referenced.OriginalDefinition, symbol.OriginalDefinition);
    }

    // 괄호·!·캐스트로 감싼 초기화식도 같은 초기화다. ??·조건 식은 두 쪽 중 센 쪽을 따른다.
    private static UseKind ClassifyInitializer(ExpressionSyntax? initializer)
    {
        switch (initializer)
        {
            case ParenthesizedExpressionSyntax parenthesized:
                return ClassifyInitializer(parenthesized.Expression);
            case PostfixUnaryExpressionSyntax postfix
                when postfix.IsKind(SyntaxKind.SuppressNullableWarningExpression):
                return ClassifyInitializer(postfix.Operand);
            case CastExpressionSyntax cast:
                return ClassifyInitializer(cast.Expression);
            case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.AsExpression):
                return ClassifyInitializer(binary.Left);
            case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.CoalesceExpression):
                return Stronger(ClassifyInitializer(binary.Left), ClassifyInitializer(binary.Right));
            case ConditionalExpressionSyntax conditional:
                return Stronger(
                    ClassifyInitializer(conditional.WhenTrue),
                    ClassifyInitializer(conditional.WhenFalse));
            case BaseObjectCreationExpressionSyntax { Initializer: { } objectInitializer }:
                return ClassifyObjectInitializer(objectInitializer);
            case CollectionExpressionSyntax collection:
                return collection.Elements.Count > 0 ? UseKind.Many : UseKind.Neutral;
            case ArrayCreationExpressionSyntax { Initializer: not null }:
            case ImplicitArrayCreationExpressionSyntax:
            case InitializerExpressionSyntax:
                return UseKind.Many;
            default:
                return UseKind.Neutral;
        }
    }

    // Many > Single > Neutral.
    private static UseKind Stronger(UseKind left, UseKind right)
    {
        return left > right ? left : right;
    }

    // { ["id"] = 1 }은 키로 하나씩 넣는 것이고, { 1, 2 }나 { { "a", 1 } }는 여러 개를 Add한다.
    private static UseKind ClassifyObjectInitializer(InitializerExpressionSyntax initializer)
    {
        if (initializer.IsKind(SyntaxKind.CollectionInitializerExpression))
        {
            return UseKind.Many;
        }

        var hasKeyedAssignment = initializer.Expressions.Any(expression =>
            expression is AssignmentExpressionSyntax { Left: ImplicitElementAccessSyntax });
        return hasKeyedAssignment ? UseKind.Single : UseKind.Neutral;
    }

    private static UseKind Classify(
        SemanticModel model,
        IdentifierNameSyntax reference,
        ITypeSymbol declaredType,
        CancellationToken cancellationToken)
    {
        var expression = OutermostReference(reference);
        switch (expression.Parent)
        {
            case ElementAccessExpressionSyntax access when access.Expression == expression:
                return HasRangeArgument(model, access.ArgumentList, cancellationToken) ? UseKind.Many : UseKind.Single;
            case ConditionalAccessExpressionSyntax conditional when conditional.Expression == expression:
                return ClassifyFirstBinding(model, conditional.WhenNotNull, cancellationToken);
            case MemberAccessExpressionSyntax member when member.Expression == expression:
                return ClassifyMember(model.GetSymbolInfo(member, cancellationToken).Symbol);
            case CommonForEachStatementSyntax loop when loop.Expression == expression:
            case FromClauseSyntax from when from.Expression == expression:
            case JoinClauseSyntax join when join.InExpression == expression:
            case SpreadElementSyntax:
                return UseKind.Many;
            case ArgumentSyntax argument:
                return ClassifyArgument(model, argument, declaredType, cancellationToken);
            default:
                return UseKind.Neutral;
        }
    }

    // this._items, other._items, Owner.s_items, other?._items, (items), items!를 하나의 참조로 본다.
    // 캐스트·as·??·조건 식은 값을 그대로 넘기므로 그 바깥 쓰임으로 판단한다.
    private static ExpressionSyntax OutermostReference(IdentifierNameSyntax reference)
    {
        ExpressionSyntax expression = reference;
        while (expression.Parent is ExpressionSyntax parent && IsSameValue(parent, expression))
        {
            expression = parent;
        }

        return expression;
    }

    private static bool IsSameValue(ExpressionSyntax parent, ExpressionSyntax expression)
    {
        return parent switch
        {
            MemberAccessExpressionSyntax member => member.Name == expression,
            MemberBindingExpressionSyntax binding => binding.Name == expression,
            ConditionalAccessExpressionSyntax conditional => conditional.WhenNotNull == expression,
            ParenthesizedExpressionSyntax or CastExpressionSyntax => true,
            PostfixUnaryExpressionSyntax postfix => postfix.IsKind(SyntaxKind.SuppressNullableWarningExpression),
            BinaryExpressionSyntax binary => binary.IsKind(SyntaxKind.CoalesceExpression) ||
                (binary.IsKind(SyntaxKind.AsExpression) && binary.Left == expression),
            ConditionalExpressionSyntax conditional => conditional.Condition != expression,
            _ => false,
        };
    }

    private static bool HasRangeArgument(
        SemanticModel model,
        BracketedArgumentListSyntax arguments,
        CancellationToken cancellationToken)
    {
        return arguments.Arguments.Any(argument =>
            model.GetTypeInfo(argument.Expression, cancellationToken).Type?.ToDisplayString() == RangeTypeName);
    }

    // items?.Count, items?["a"]처럼 ?. 바로 뒤의 첫 접근을 본다.
    private static UseKind ClassifyFirstBinding(
        SemanticModel model,
        ExpressionSyntax whenNotNull,
        CancellationToken cancellationToken)
    {
        var node = whenNotNull;
        while (node is not null)
        {
            switch (node)
            {
                case ElementBindingExpressionSyntax:
                    return UseKind.Single;
                case MemberBindingExpressionSyntax binding:
                    return ClassifyMember(model.GetSymbolInfo(binding, cancellationToken).Symbol);
            }

            node = InnerExpression(node);
        }

        return UseKind.Neutral;
    }

    private static ExpressionSyntax? InnerExpression(ExpressionSyntax node)
    {
        return node switch
        {
            InvocationExpressionSyntax invocation => invocation.Expression,
            MemberAccessExpressionSyntax member => member.Expression,
            ElementAccessExpressionSyntax access => access.Expression,
            ConditionalAccessExpressionSyntax conditional => conditional.Expression,
            PostfixUnaryExpressionSyntax postfix => postfix.Operand,
            _ => null,
        };
    }

    private static UseKind ClassifyMember(ISymbol? member)
    {
        if (member is null || IsObjectMember(member))
        {
            return UseKind.Neutral;
        }

        if (s_keyLookupNames.Contains(member.Name, StringComparer.Ordinal))
        {
            return UseKind.Single;
        }

        if (member is IMethodSymbol { ReducedFrom: { } extension })
        {
            return IsSequenceType(extension.Parameters[0].Type) ? UseKind.Many : UseKind.Neutral;
        }

        if (s_sizeMemberNames.Contains(member.Name, StringComparer.Ordinal) ||
            s_collectionOperationNames.Contains(member.Name, StringComparer.Ordinal) ||
            IsCollectionInterfaceMember(member))
        {
            return UseKind.Many;
        }

        return UseKind.Single;
    }

    // object에서 온 멤버(ToString, Equals, GetHashCode). 재정의한 것도 처음 선언한 곳을 따라가 본다.
    private static bool IsObjectMember(ISymbol member)
    {
        var declared = member;
        while (OverriddenMember(declared) is { } overridden)
        {
            declared = overridden;
        }

        return declared.ContainingType?.SpecialType == SpecialType.System_Object;
    }

    private static ISymbol? OverriddenMember(ISymbol member)
    {
        return member switch
        {
            IMethodSymbol method => method.OverriddenMethod,
            IPropertySymbol property => property.OverriddenProperty,
            IEventSymbol eventSymbol => eventSymbol.OverriddenEvent,
            _ => null,
        };
    }

    // LINQ처럼 컬렉션 인터페이스나 배열을 받는 확장 메서드. 구체 타입이나 T를 받는 확장 메서드는 세지 않는다.
    private static bool IsSequenceType(ITypeSymbol type)
    {
        return type is IArrayTypeSymbol ||
            (type.TypeKind == TypeKind.Interface && SymbolFacts.IsCollection(type));
    }

    private static bool IsCollectionInterfaceMember(ISymbol member)
    {
        var containingType = member.ContainingType;
        if (containingType is null)
        {
            return false;
        }

        if (containingType.TypeKind == TypeKind.Interface)
        {
            return SymbolFacts.IsCollection(containingType);
        }

        // 이름으로 본다. Dictionary.Keys·Values·Remove(key, out value)처럼 인터페이스를 명시적으로 구현하고
        // 같은 이름의 공개 멤버를 따로 둔 타입도 같은 쓰임으로 센다.
        return containingType.AllInterfaces
            .Where(SymbolFacts.IsCollection)
            .Any(interfaceType => !interfaceType.GetMembers(member.Name).IsEmpty);
    }

    private static UseKind ClassifyArgument(
        SemanticModel model,
        ArgumentSyntax argument,
        ITypeSymbol declaredType,
        CancellationToken cancellationToken)
    {
        if (model.GetOperation(argument, cancellationToken) is not IArgumentOperation operation ||
            operation.ArgumentKind == ArgumentKind.ParamArray ||
            operation.Parameter is not { RefKind: RefKind.None } parameter)
        {
            return UseKind.Neutral;
        }

        var parameterType = parameter.Type;
        if (SymbolEqualityComparer.Default.Equals(parameterType, declaredType))
        {
            return UseKind.Neutral;
        }

        return SymbolFacts.IsCollection(parameterType) ? UseKind.Many : UseKind.Neutral;
    }
}
