using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;

namespace AutoMapper;

internal static class BuiltInConversions
{
    private static readonly MethodInfo ObjectToStringMethod = typeof(object).GetMethod(nameof(object.ToString), Type.EmptyTypes)!;

    public static bool CanConvert(Type source, Type destination)
    {
        if (source == destination || destination.IsAssignableFrom(source))
            return true;

        var srcUnderlying = Nullable.GetUnderlyingType(source);
        var dstUnderlying = Nullable.GetUnderlyingType(destination);
        var srcCore = srcUnderlying ?? source;
        var dstCore = dstUnderlying ?? destination;

        if (srcCore == dstCore)
            return true;

        if (dstCore.IsAssignableFrom(srcCore))
            return true;

        if (srcCore.IsEnum && dstCore.IsEnum)
            return true;

        if (srcCore.IsEnum && IsNumericType(dstCore))
            return true;

        if (IsNumericType(srcCore) && dstCore.IsEnum)
            return true;

        if (IsNumericType(srcCore) && IsNumericType(dstCore))
            return true;

        if (dstCore == typeof(string))
            return true;

        if (srcCore == typeof(string) && (dstCore.IsEnum || GetParseMethod(dstCore) is not null))
            return true;

        if (GetConversionOperator(srcCore, dstCore) is not null ||
            GetConversionOperator(source, destination) is not null)
            return true;

        return false;
    }

    public static bool IsProvablyNonThrowingWidening(Type source, Type destination)
    {
        if (source == destination)
            return true;

        var srcUnderlying = Nullable.GetUnderlyingType(source);
        var dstUnderlying = Nullable.GetUnderlyingType(destination);

        // Nullable<T> -> non-nullable T can throw InvalidOperationException when null, and object/string conversions can allocate/fail.
        if (srcUnderlying is not null && dstUnderlying is null)
            return false;

        var srcCore = srcUnderlying ?? source;
        var dstCore = dstUnderlying ?? destination;

        if (srcCore == dstCore)
            return true;

        return IsLosslessNumericWidening(srcCore, dstCore);
    }

    public static bool IsNarrowingConversion(Type source, Type destination)
    {
        var srcCore = Nullable.GetUnderlyingType(source) ?? source;
        var dstCore = Nullable.GetUnderlyingType(destination) ?? destination;

        if (srcCore == dstCore)
            return false;

        if (IsNumericType(srcCore) && IsNumericType(dstCore))
            return !IsLosslessNumericWidening(srcCore, dstCore);

        if (srcCore.IsEnum && IsNumericType(dstCore))
            return !IsLosslessNumericWideningOrSame(Enum.GetUnderlyingType(srcCore), dstCore);

        if (IsNumericType(srcCore) && dstCore.IsEnum)
            return !IsLosslessNumericWideningOrSame(srcCore, Enum.GetUnderlyingType(dstCore));

        return false;
    }

    public static bool CanParseFromString(Type destination) =>
        GetParseMethod(Nullable.GetUnderlyingType(destination) ?? destination) is not null;

    private static bool IsLosslessNumericWideningOrSame(Type source, Type destination) =>
        source == destination || IsLosslessNumericWidening(source, destination);

    private static bool IsLosslessNumericWidening(Type source, Type destination) =>
        Type.GetTypeCode(source) switch
        {
            TypeCode.SByte => Type.GetTypeCode(destination) is TypeCode.Int16 or TypeCode.Int32 or TypeCode.Int64 or TypeCode.Single or TypeCode.Double or TypeCode.Decimal,
            TypeCode.Byte => Type.GetTypeCode(destination) is TypeCode.Int16 or TypeCode.UInt16 or TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64 or TypeCode.Single or TypeCode.Double or TypeCode.Decimal,
            TypeCode.Int16 => Type.GetTypeCode(destination) is TypeCode.Int32 or TypeCode.Int64 or TypeCode.Single or TypeCode.Double or TypeCode.Decimal,
            TypeCode.UInt16 => Type.GetTypeCode(destination) is TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64 or TypeCode.Single or TypeCode.Double or TypeCode.Decimal,
            TypeCode.Int32 => Type.GetTypeCode(destination) is TypeCode.Int64 or TypeCode.Double or TypeCode.Decimal,
            TypeCode.UInt32 => Type.GetTypeCode(destination) is TypeCode.Int64 or TypeCode.UInt64 or TypeCode.Double or TypeCode.Decimal,
            TypeCode.Int64 => Type.GetTypeCode(destination) is TypeCode.Decimal,
            TypeCode.UInt64 => Type.GetTypeCode(destination) is TypeCode.Decimal,
            TypeCode.Single => Type.GetTypeCode(destination) is TypeCode.Double,
            TypeCode.Char => Type.GetTypeCode(destination) is TypeCode.UInt16 or TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64 or TypeCode.Single or TypeCode.Double or TypeCode.Decimal,
            _ => false
        };

    public static Expression? TryBuildExpression(Expression sourceExpr, Type sourceType, Type destinationType)
    {
        if (sourceType == destinationType)
            return sourceExpr;

        var srcUnderlying = Nullable.GetUnderlyingType(sourceType);
        var dstUnderlying = Nullable.GetUnderlyingType(destinationType);

        // Non-nullable or reference source -> Nullable<TDst>
        if (dstUnderlying is not null && srcUnderlying is null)
        {
            var inner = TryBuildCoreExpression(sourceExpr, sourceType, dstUnderlying);
            if (inner is null) return null;

            if (!sourceType.IsValueType)
            {
                var tmp = Expression.Variable(sourceType, "ns");
                var innerFromTmp = TryBuildCoreExpression(tmp, sourceType, dstUnderlying)!;
                return Expression.Block(
                    [tmp],
                    Expression.Assign(tmp, sourceExpr),
                    Expression.Condition(
                        Expression.Equal(tmp, Expression.Constant(null, sourceType)),
                        Expression.Default(destinationType),
                        Expression.Convert(innerFromTmp, destinationType)));
            }

            return Expression.Convert(inner, destinationType);
        }

        // Nullable<TSrc> -> TDst (non-nullable value type or reference type)
        if (srcUnderlying is not null && dstUnderlying is null)
        {
            if (destinationType == typeof(string))
            {
                var tmp = Expression.Variable(sourceType, "ns");
                return Expression.Block(
                    [tmp],
                    Expression.Assign(tmp, sourceExpr),
                    Expression.Condition(
                        Expression.Property(tmp, "HasValue"),
                        Expression.Call(Expression.Property(tmp, "Value"), ObjectToStringMethod),
                        Expression.Constant(null, typeof(string))));
            }

            var tmpVar = Expression.Variable(sourceType, "ns");
            var valExpr = Expression.Property(tmpVar, "Value");
            var inner = TryBuildCoreExpression(valExpr, srcUnderlying, destinationType);
            if (inner is null) return null;

            return Expression.Block(
                [tmpVar],
                Expression.Assign(tmpVar, sourceExpr),
                Expression.Condition(
                    Expression.Property(tmpVar, "HasValue"),
                    inner,
                    Expression.Default(destinationType)));
        }

        // Nullable<TSrc> -> Nullable<TDst>
        if (srcUnderlying is not null && dstUnderlying is not null)
        {
            var tmp = Expression.Variable(sourceType, "ns");
            var valExpr = Expression.Property(tmp, "Value");
            var inner = TryBuildCoreExpression(valExpr, srcUnderlying, dstUnderlying);
            if (inner is null) return null;

            return Expression.Block(
                [tmp],
                Expression.Assign(tmp, sourceExpr),
                Expression.Condition(
                    Expression.Property(tmp, "HasValue"),
                    Expression.Convert(inner, destinationType),
                    Expression.Default(destinationType)));
        }

        return TryBuildCoreExpression(sourceExpr, sourceType, destinationType);
    }

    private static Expression? TryBuildCoreExpression(Expression sourceExpr, Type sourceType, Type destinationType)
    {
        if (sourceType == destinationType)
            return sourceExpr;

        if (destinationType.IsAssignableFrom(sourceType))
            return Expression.Convert(sourceExpr, destinationType);

        if (sourceType.IsEnum && destinationType.IsEnum)
        {
            var helper = typeof(EnumConverter<,>).MakeGenericType(sourceType, destinationType)
                .GetMethod(nameof(EnumConverter<DayOfWeek, DayOfWeek>.Convert), BindingFlags.Public | BindingFlags.Static)!;
            return Expression.Call(helper, sourceExpr);
        }

        if (sourceType.IsEnum && IsNumericType(destinationType))
            return Expression.Convert(sourceExpr, destinationType);

        if (IsNumericType(sourceType) && destinationType.IsEnum)
        {
            var underlying = Enum.GetUnderlyingType(destinationType);
            var converted = sourceType == underlying ? sourceExpr : Expression.Convert(sourceExpr, underlying);
            return Expression.Convert(converted, destinationType);
        }

        if (IsNumericType(sourceType) && IsNumericType(destinationType))
            return Expression.Convert(sourceExpr, destinationType);

        if (destinationType == typeof(string))
        {
            if (sourceType.IsValueType)
                return Expression.Call(sourceExpr, ObjectToStringMethod);

            var tmp = Expression.Variable(sourceType, "strSrc");
            return Expression.Block(
                [tmp],
                Expression.Assign(tmp, sourceExpr),
                Expression.Condition(
                    Expression.Equal(tmp, Expression.Constant(null, sourceType)),
                    Expression.Constant(null, typeof(string)),
                    Expression.Call(tmp, ObjectToStringMethod)));
        }

        if (sourceType == typeof(string))
        {
            if (destinationType.IsEnum)
            {
                var helper = typeof(StringToEnumConverter<>).MakeGenericType(destinationType)
                    .GetMethod(nameof(StringToEnumConverter<DayOfWeek>.Convert), BindingFlags.Public | BindingFlags.Static)!;
                return Expression.Call(helper, sourceExpr);
            }

            if (GetParseMethod(destinationType) is { } parseMethod)
            {
                var tmp = Expression.Variable(typeof(string), "pstr");
                var parseCall = parseMethod.GetParameters().Length == 2
                    ? Expression.Call(parseMethod, tmp, Expression.Constant(CultureInfo.CurrentCulture, typeof(IFormatProvider)))
                    : Expression.Call(parseMethod, tmp);
                var isEmpty = Expression.Call(typeof(string).GetMethod(nameof(string.IsNullOrEmpty), [typeof(string)])!, tmp);
                return Expression.Block(
                    [tmp],
                    Expression.Assign(tmp, sourceExpr),
                    Expression.Condition(
                        isEmpty,
                        Expression.Default(destinationType),
                        parseCall));
            }
        }

        if (GetConversionOperator(sourceType, destinationType) is { } opMethod)
            return Expression.Convert(sourceExpr, destinationType, opMethod);

        return null;
    }

    private static bool IsNumericType(Type type)
    {
        if (type.IsEnum) return false;
        return Type.GetTypeCode(type) switch
        {
            TypeCode.SByte or TypeCode.Byte or TypeCode.Int16 or TypeCode.UInt16 or
            TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64 or
            TypeCode.Single or TypeCode.Double or TypeCode.Decimal or TypeCode.Char => true,
            _ => false
        };
    }

    private static MethodInfo? GetParseMethod(Type destinationType)
    {
        if (destinationType == typeof(bool))
            return typeof(bool).GetMethod(nameof(bool.Parse), [typeof(string)]);
        if (destinationType == typeof(Guid))
            return typeof(Guid).GetMethod(nameof(Guid.Parse), [typeof(string)]);
        if (destinationType == typeof(TimeSpan))
            return typeof(TimeSpan).GetMethod(nameof(TimeSpan.Parse), [typeof(string), typeof(IFormatProvider)])
                ?? typeof(TimeSpan).GetMethod(nameof(TimeSpan.Parse), [typeof(string)]);

        return destinationType.GetMethod("Parse", BindingFlags.Public | BindingFlags.Static, null, [typeof(string), typeof(IFormatProvider)], null)
            ?? destinationType.GetMethod("Parse", BindingFlags.Public | BindingFlags.Static, null, [typeof(string)], null);
    }

    private static MethodInfo? GetConversionOperator(Type sourceType, Type destinationType)
    {
        foreach (var type in new[] { sourceType, destinationType })
        {
            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                if (method.Name is not ("op_Implicit" or "op_Explicit"))
                    continue;
                var parameters = method.GetParameters();
                if (parameters.Length == 1 &&
                    parameters[0].ParameterType == sourceType &&
                    method.ReturnType == destinationType)
                    return method;
            }
        }
        return null;
    }

    internal static class EnumConverter<TSource, TDestination>
        where TSource : struct, Enum
        where TDestination : struct, Enum
    {
        private static readonly Dictionary<TSource, TDestination> Map = BuildMap();

        private static Dictionary<TSource, TDestination> BuildMap()
        {
            var dict = new Dictionary<TSource, TDestination>();
            var dstNames = Enum.GetNames<TDestination>();
            var dstValues = Enum.GetValues<TDestination>();
            var byName = new Dictionary<string, TDestination>(dstNames.Length, StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < dstNames.Length; i++)
                byName.TryAdd(dstNames[i], dstValues[i]);

            var srcNames = Enum.GetNames<TSource>();
            var srcValues = Enum.GetValues<TSource>();
            for (var i = 0; i < srcNames.Length; i++)
            {
                if (byName.TryGetValue(srcNames[i], out var matched))
                    dict[srcValues[i]] = matched;
            }
            return dict;
        }

        public static TDestination Convert(TSource value)
        {
            if (Map.TryGetValue(value, out var mapped))
                return mapped;
            var raw = System.Convert.ToInt64(value, CultureInfo.InvariantCulture);
            return (TDestination)Enum.ToObject(typeof(TDestination), raw);
        }
    }

    internal static class StringToEnumConverter<TDestination>
        where TDestination : struct, Enum
    {
        public static TDestination Convert(string? value)
        {
            if (string.IsNullOrEmpty(value))
                return default;
            return Enum.Parse<TDestination>(value, ignoreCase: true);
        }
    }
}
