using System;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace RuleKeeper.CSharp.Analyzers.Infrastructure;

// RKCS003 쓰임 판단 가운데 멤버 접근(x.Count, x.Keys, x.TryGetValue(...), x.AsObject())을 나눈다.
internal static class CollectionMemberUse
{
    private static readonly string[] s_keyLookupNames = { "TryGetValue", "ContainsKey", "GetValueOrDefault" };
    private static readonly string[] s_sizeMemberNames = { "Count", "Length", "LongLength" };

    // 컬렉션 인터페이스에는 없지만 여러 항목을 다루는 멤버. 값 전체를 훑거나(ContainsValue, IndexOfValue, ToArray),
    // Count == 0과 같은 뜻이거나(IsEmpty), Add·Remove와 같은 일을 하는(TryAdd, TryRemove, RemoveAt) 멤버,
    // 정수 위치로 읽고 쓰는(GetKeyAtIndex, GetValueAtIndex, SetValueAtIndex, GetAt, SetAt) 멤버.
    private static readonly string[] s_collectionOperationNames =
    {
        "ContainsValue", "IndexOfValue", "ToArray", "IsEmpty", "TryAdd", "TryRemove", "RemoveAt",
        "GetKeyAtIndex", "GetValueAtIndex", "SetValueAtIndex", "GetAt", "SetAt",
    };

    public static CollectionUseKind Classify(ISymbol? member)
    {
        if (member is null || IsObjectMember(member))
        {
            return CollectionUseKind.Neutral;
        }

        if (s_keyLookupNames.Contains(member.Name, StringComparer.Ordinal))
        {
            return CollectionUseKind.Single;
        }

        if (member is IMethodSymbol { ReducedFrom: { } extension })
        {
            return IsSequenceType(extension.Parameters[0].Type) ? CollectionUseKind.Many : CollectionUseKind.Neutral;
        }

        if (s_sizeMemberNames.Contains(member.Name, StringComparer.Ordinal) ||
            s_collectionOperationNames.Contains(member.Name, StringComparer.Ordinal) ||
            IsCollectionInterfaceMember(member))
        {
            return CollectionUseKind.Many;
        }

        return CollectionUseKind.Single;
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
}
