using System.Collections.Concurrent;
using System.Linq.Expressions;
using System.Reflection;

namespace AutoMapper;

internal sealed record FlattenedMember(
    Type ResultType,
    string Description,
    MemberInfo[] Chain,
    LambdaExpression Lambda);

internal static class FlatteningResolver
{
    private static readonly ConcurrentDictionary<(Type Source, string Name, bool IgnoreCase), FlattenedMember?> Cache = new();

    public static FlattenedMember? TryResolve(Type sourceType, string destinationName, bool ignoreCase = false) =>
        Cache.GetOrAdd((sourceType, destinationName, ignoreCase), static key => ResolveCore(key.Source, key.Name, key.IgnoreCase));

    private static FlattenedMember? ResolveCore(Type sourceType, string destinationName, bool ignoreCase)
    {
        if (string.IsNullOrEmpty(destinationName))
            return null;

        var chain = new List<MemberInfo>(4);
        if (!TryMatchChain(sourceType, destinationName.AsSpan(), ignoreCase, chain, isRoot: true))
            return null;

        var param = Expression.Parameter(sourceType, "s");
        Expression body = param;
        var descParts = new string[chain.Count];

        for (var i = 0; i < chain.Count; i++)
        {
            var member = chain[i];
            if (member is PropertyInfo prop)
            {
                body = Expression.Property(body, prop);
                descParts[i] = prop.Name;
            }
            else if (member is MethodInfo method)
            {
                body = Expression.Call(body, method);
                descParts[i] = method.Name + "()";
            }
        }

        var lambda = Expression.Lambda(body, param);
        return new FlattenedMember(body.Type, string.Join('.', descParts), chain.ToArray(), lambda);
    }

    private static bool TryMatchChain(
        Type currentType,
        ReadOnlySpan<char> remaining,
        bool ignoreCase,
        List<MemberInfo> chain,
        bool isRoot)
    {
        var details = TypeDetails.Get(currentType);

        // 1. Exact/direct match on the full remaining name.
        if (TryFindProperty(details, remaining, ignoreCase, out var directProp))
        {
            chain.Add(directProp);
            return true;
        }

        if (TryFindGetter(details, remaining, ignoreCase, out var directGetter))
        {
            chain.Add(directGetter);
            return true;
        }

        // 2. Split along PascalCase boundaries (and underscores) longest-prefix first.
        for (var split = remaining.Length - 1; split >= 1; split--)
        {
            if (!IsWordBoundary(remaining, split))
                continue;

            var prefix = remaining[..split];
            var suffix = remaining[split..];
            if (suffix.Length > 0 && suffix[0] == '_')
                suffix = suffix[1..];
            if (suffix.IsEmpty)
                continue;

            if (TryFindProperty(details, prefix, ignoreCase, out var nestedProp))
            {
                chain.Add(nestedProp);
                if (TryMatchChain(nestedProp.PropertyType, suffix, ignoreCase, chain, isRoot: false))
                    return true;
                chain.RemoveAt(chain.Count - 1);
            }

            if (TryFindGetter(details, prefix, ignoreCase, out var nestedGetter))
            {
                chain.Add(nestedGetter);
                if (TryMatchChain(nestedGetter.ReturnType, suffix, ignoreCase, chain, isRoot: false))
                    return true;
                chain.RemoveAt(chain.Count - 1);
            }
        }

        return false;
    }

    private static bool IsWordBoundary(ReadOnlySpan<char> span, int index)
    {
        if (index <= 0 || index >= span.Length)
            return false;

        var prev = span[index - 1];
        var curr = span[index];
        if (prev == '_' || curr == '_')
            return true;

        return char.IsUpper(curr) && !char.IsUpper(prev);
    }

    private static bool TryFindProperty(TypeDetails details, ReadOnlySpan<char> name, bool ignoreCase, out PropertyInfo property)
    {
        var comparison = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!ignoreCase && details.ReadablePropertyMap.TryGetValue(name.ToString(), out property!))
            return true;

        foreach (var candidate in details.ReadableProperties)
        {
            if (candidate.Name.AsSpan().Equals(name, comparison))
            {
                property = candidate;
                return true;
            }
        }

        property = null!;
        return false;
    }

    private static bool TryFindGetter(TypeDetails details, ReadOnlySpan<char> name, bool ignoreCase, out MethodInfo method)
    {
        var comparison = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        foreach (var (getterName, candidate) in details.ParameterlessGetters)
        {
            if (getterName.StartsWith("Get", StringComparison.Ordinal) &&
                getterName.AsSpan(3).Equals(name, comparison))
            {
                method = candidate;
                return true;
            }
        }

        method = null!;
        return false;
    }
}
