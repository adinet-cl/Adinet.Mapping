using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace AutoMapper;

internal enum CollectionKind
{
    None = 0,
    Array = 1,
    List = 2,
    HashSet = 3,
    Dictionary = 4,
    CustomCollection = 5
}

internal sealed class TypeDetails
{
    private static readonly ConcurrentDictionary<Type, TypeDetails> Cache = new();

    public Type Type { get; }
    public Type? NullableUnderlyingType { get; }
    public Type NonNullableType { get; }
    public PropertyInfo[] ReadableProperties { get; }
    public PropertyInfo[] WritableProperties { get; }
    public Dictionary<string, PropertyInfo> ReadablePropertyMap { get; }
    public Dictionary<string, PropertyInfo> WritablePropertyMap { get; }
    public Dictionary<string, MethodInfo> ParameterlessGetters { get; }
    public ConstructorInfo? ParameterlessConstructor { get; }
    public ConstructorInfo[] PublicConstructors { get; }
    public CollectionKind CollectionKind { get; }
    public Type? ElementType { get; }
    public Type? KeyType { get; }
    public Type? ValueType { get; }
    public Type? EnumerableElementType { get; }
    public bool CanConstructWithParameterlessCtor { get; }

    private TypeDetails(Type type)
    {
        Type = type;
        NullableUnderlyingType = Nullable.GetUnderlyingType(type);
        NonNullableType = NullableUnderlyingType ?? type;

        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;
        var allProperties = type.GetProperties(flags);

        var readableList = new List<PropertyInfo>(allProperties.Length);
        var readableMap = new Dictionary<string, PropertyInfo>(StringComparer.Ordinal);
        var writableList = new List<PropertyInfo>(allProperties.Length);
        var writableMap = new Dictionary<string, PropertyInfo>(StringComparer.Ordinal);

        // Derived declarations appear before base declarations in GetProperties; keep the most-derived one.
        foreach (var prop in allProperties)
        {
            if (prop.GetIndexParameters().Length != 0)
                continue;

            if (prop.GetMethod?.IsPublic == true && readableMap.TryAdd(prop.Name, prop))
                readableList.Add(prop);

            if (prop.SetMethod?.IsPublic == true && writableMap.TryAdd(prop.Name, prop))
                writableList.Add(prop);
        }

        ReadableProperties = readableList.ToArray();
        ReadablePropertyMap = readableMap;
        WritableProperties = writableList.ToArray();
        WritablePropertyMap = writableMap;

        var getters = new Dictionary<string, MethodInfo>(StringComparer.Ordinal);
        foreach (var method in type.GetMethods(flags))
        {
            if (method.IsSpecialName || method.ReturnType == typeof(void) || method.GetParameters().Length != 0)
                continue;
            if (method.DeclaringType == typeof(object))
                continue;
            getters.TryAdd(method.Name, method);
        }
        ParameterlessGetters = getters;

        ParameterlessConstructor = type.GetConstructor(flags, binder: null, Type.EmptyTypes, modifiers: null);
        CanConstructWithParameterlessCtor = !type.IsAbstract && !type.IsInterface &&
            (type.IsValueType || ParameterlessConstructor is not null);

        var ctors = type.GetConstructors(flags);
        Array.Sort(ctors, static (a, b) => b.GetParameters().Length.CompareTo(a.GetParameters().Length));
        PublicConstructors = ctors;

        (CollectionKind, ElementType, KeyType, ValueType, EnumerableElementType) = ClassifyCollection(type);
    }

    public static TypeDetails Get(Type type) => Cache.GetOrAdd(type, static t => new TypeDetails(t));

    public static bool IsInitOnly(PropertyInfo property)
    {
        var setMethod = property.SetMethod;
        if (setMethod is null) return false;
        foreach (var modifier in setMethod.ReturnParameter.GetRequiredCustomModifiers())
        {
            if (modifier == typeof(IsExternalInit))
                return true;
        }
        return false;
    }

    private static (CollectionKind Kind, Type? Element, Type? Key, Type? Value, Type? EnumerableElement) ClassifyCollection(Type type)
    {
        if (type == typeof(string) || type.IsPrimitive || type.IsEnum || Nullable.GetUnderlyingType(type) is not null)
            return (CollectionKind.None, null, null, null, null);

        if (type.IsArray)
        {
            if (type.GetArrayRank() != 1)
                return (CollectionKind.None, null, null, null, null);
            var elem = type.GetElementType()!;
            return (CollectionKind.Array, elem, null, null, elem);
        }

        Type? enumerableElement = null;
        if (type.IsInterface && type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>))
        {
            enumerableElement = type.GetGenericArguments()[0];
        }
        else
        {
            foreach (var iface in type.GetInterfaces())
            {
                if (iface.IsGenericType && iface.GetGenericTypeDefinition() == typeof(IEnumerable<>))
                {
                    enumerableElement = iface.GetGenericArguments()[0];
                    break;
                }
            }
        }

        if (type.IsGenericType)
        {
            var def = type.GetGenericTypeDefinition();
            var args = type.GetGenericArguments();

            if (args.Length == 2 && (
                def == typeof(Dictionary<,>) ||
                def == typeof(IDictionary<,>) ||
                def == typeof(IReadOnlyDictionary<,>)))
            {
                return (CollectionKind.Dictionary, enumerableElement, args[0], args[1], enumerableElement);
            }

            if (args.Length == 1)
            {
                var item = args[0];
                if (def == typeof(HashSet<>) || def == typeof(ISet<>) || def == typeof(IReadOnlySet<>))
                    return (CollectionKind.HashSet, item, null, null, enumerableElement ?? item);

                if (def == typeof(List<>) ||
                    def == typeof(IList<>) ||
                    def == typeof(ICollection<>) ||
                    def == typeof(IReadOnlyList<>) ||
                    def == typeof(IReadOnlyCollection<>) ||
                    def == typeof(IEnumerable<>))
                {
                    return (CollectionKind.List, item, null, null, enumerableElement ?? item);
                }
            }
        }

        if (!type.IsAbstract && !type.IsInterface && !type.IsValueType &&
            type.GetConstructor(BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null) is not null)
        {
            foreach (var iface in type.GetInterfaces())
            {
                if (iface.IsGenericType && iface.GetGenericTypeDefinition() == typeof(IDictionary<,>))
                {
                    var dArgs = iface.GetGenericArguments();
                    return (CollectionKind.Dictionary, enumerableElement, dArgs[0], dArgs[1], enumerableElement);
                }
            }

            foreach (var iface in type.GetInterfaces())
            {
                if (iface.IsGenericType && iface.GetGenericTypeDefinition() == typeof(ICollection<>))
                {
                    var item = iface.GetGenericArguments()[0];
                    return (CollectionKind.CustomCollection, item, null, null, enumerableElement ?? item);
                }
            }
        }

        return (CollectionKind.None, null, null, null, enumerableElement);
    }
}
