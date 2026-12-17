using System.Collections;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using static AutoMapper.MapperConfiguration;

namespace AutoMapper;

internal static class CompiledPlanBuilder
{
    private static readonly MethodInfo ThrowMemberFailureMethod =
        typeof(CompiledPlanBuilder).GetMethod(nameof(ThrowMemberFailure), BindingFlags.Public | BindingFlags.Static)!;

    private static readonly MethodInfo ThrowMissingCtorMethod =
        typeof(CompiledPlanBuilder).GetMethod(nameof(ThrowMissingConstructor), BindingFlags.Public | BindingFlags.Static)!;

    private static readonly MethodInfo ThrowDepthExceededMethod =
        typeof(CompiledPlanBuilder).GetMethod(nameof(ThrowDepthExceeded), BindingFlags.Public | BindingFlags.Static)!;

    private static readonly MethodInfo EnsureMutableMethod =
        typeof(ResolutionContext).GetMethod(nameof(ResolutionContext.EnsureMutable), BindingFlags.NonPublic | BindingFlags.Static)!;

    private static readonly MethodInfo TryEnterDepthMethod =
        typeof(ResolutionContext).GetMethod(nameof(ResolutionContext.TryEnterDepth), BindingFlags.NonPublic | BindingFlags.Instance)!;

    private static readonly MethodInfo ExitDepthMethod =
        typeof(ResolutionContext).GetMethod(nameof(ResolutionContext.ExitDepth), BindingFlags.NonPublic | BindingFlags.Instance)!;

    private static readonly MethodInfo ConvertDynamicGenericMethod =
        typeof(Mapper).GetMethod(nameof(Mapper.ConvertDynamic), BindingFlags.NonPublic | BindingFlags.Static)!;

    private static readonly MethodInfo MapMemberPolymorphicMethod =
        typeof(Mapper).GetMethod(nameof(Mapper.MapMemberPolymorphic), BindingFlags.NonPublic | BindingFlags.Static)!;

    private static readonly MethodInfo InvokePlanTypedMethod =
        typeof(CompiledPlanBuilder).GetMethod(nameof(InvokePlanTyped), BindingFlags.Public | BindingFlags.Static)!;

    private static readonly MethodInfo BoxedAdapterBuilderMethod =
        typeof(CompiledPlanBuilder).GetMethod(nameof(CreateBoxedAdapter), BindingFlags.NonPublic | BindingFlags.Static)!;

    public static CompiledPlanDelegates Build(MapperConfiguration configuration, MappingPlan plan)
    {
        var pair = plan.Pair;
        var typedDelegate = BuildTypedDelegate(configuration, plan, pair);
        var boxedBuilder = BoxedAdapterBuilderMethod.MakeGenericMethod(pair.Source, pair.Destination);
        var boxedDelegate = (Func<object, object?, bool, int, ResolutionContext, object?>)boxedBuilder.Invoke(null, [typedDelegate])!;
        return new CompiledPlanDelegates(typedDelegate, boxedDelegate);
    }

    private static Func<object, object?, bool, int, ResolutionContext, object?> CreateBoxedAdapter<TSource, TDestination>(
        Func<TSource, TDestination, bool, int, ResolutionContext, TDestination> typed)
    {
        return (source, existing, hasExisting, depth, context) =>
        {
            var typedExisting = hasExisting && existing is not null ? (TDestination)existing : default!;
            return typed((TSource)source, typedExisting, hasExisting, depth, context);
        };
    }

    public static TDestination InvokePlanTyped<TSource, TDestination>(
        MappingPlan plan,
        TSource source,
        TDestination existing,
        bool hasExisting,
        int depth,
        ResolutionContext context)
    {
        if (source is null)
            return default!;

        if (depth > 64)
            ThrowDepthExceeded();

        var fn = plan.GetOrCompileTyped<TSource, TDestination>();
        return fn(source, existing, hasExisting, depth, context);
    }

    private static Delegate BuildTypedDelegate(MapperConfiguration configuration, MappingPlan plan, Pair pair)
    {
        var sourceParam = Expression.Parameter(pair.Source, "source");
        var existingParam = Expression.Parameter(pair.Destination, "existing");
        var hasExistingParam = Expression.Parameter(typeof(bool), "hasExisting");
        var depthParam = Expression.Parameter(typeof(int), "depth");
        var contextParam = Expression.Parameter(typeof(ResolutionContext), "context");
        var targetVar = Expression.Variable(pair.Destination, "target");
        var atLimitVar = Expression.Variable(typeof(bool), "atDepthLimit");

        var localVars = new List<ParameterExpression> { targetVar };
        var bodyStatements = new List<Expression>();

        if (plan.DepthLimit > 0)
        {
            localVars.Add(atLimitVar);
            bodyStatements.Add(Expression.Assign(contextParam, Expression.Call(EnsureMutableMethod, contextParam)));

            var enteredOk = Expression.Call(
                contextParam,
                TryEnterDepthMethod,
                Expression.Constant(plan, typeof(object)),
                Expression.Constant(plan.DepthLimit),
                atLimitVar);

            var returnLabel = Expression.Label(pair.Destination);
            bodyStatements.Add(Expression.IfThen(
                Expression.Not(enteredOk),
                Expression.Return(returnLabel, Expression.Default(pair.Destination))));

            var innerStatements = new List<Expression>
            {
                Expression.Assign(depthParam, Expression.Constant(0))
            };
            AppendPlanBody(configuration, plan, pair, sourceParam, existingParam, hasExistingParam,
                depthParam, contextParam, targetVar, atLimitVar, hasDepthLimit: true, innerStatements);

            bodyStatements.Add(Expression.TryFinally(
                Expression.Block(innerStatements),
                Expression.Call(contextParam, ExitDepthMethod, Expression.Constant(plan, typeof(object)))));
            bodyStatements.Add(Expression.Label(returnLabel, targetVar));
        }
        else
        {
            bodyStatements.Add(Expression.IfThen(
                Expression.GreaterThan(depthParam, Expression.Constant(64)),
                Expression.Call(ThrowDepthExceededMethod)));

            AppendPlanBody(configuration, plan, pair, sourceParam, existingParam, hasExistingParam,
                depthParam, contextParam, targetVar, atLimitVar, hasDepthLimit: false, bodyStatements);
            bodyStatements.Add(targetVar);
        }

        var delegateType = typeof(Func<,,,,,>).MakeGenericType(
            pair.Source, pair.Destination, typeof(bool), typeof(int), typeof(ResolutionContext), pair.Destination);

        var body = Expression.Block(localVars, bodyStatements);
        return Expression.Lambda(delegateType, body, sourceParam, existingParam, hasExistingParam, depthParam, contextParam)
            .Compile();
    }

    private static void AppendPlanBody(
        MapperConfiguration configuration,
        MappingPlan plan,
        Pair pair,
        ParameterExpression sourceParam,
        ParameterExpression existingParam,
        ParameterExpression hasExistingParam,
        ParameterExpression depthParam,
        ParameterExpression contextParam,
        ParameterExpression targetVar,
        ParameterExpression atLimitVar,
        bool hasDepthLimit,
        List<Expression> statements)
    {
        var dstDetails = TypeDetails.Get(pair.Destination);
        Expression constructNew;
        if (dstDetails.ParameterlessConstructor is { } ctor)
            constructNew = Expression.New(ctor);
        else if (pair.Destination.IsValueType)
            constructNew = Expression.Default(pair.Destination);
        else
            constructNew = Expression.Call(ThrowMissingCtorMethod.MakeGenericMethod(pair.Destination));

        var useExistingCondition = pair.Destination.IsValueType
            ? (Expression)hasExistingParam
            : Expression.AndAlso(hasExistingParam, Expression.NotEqual(existingParam, Expression.Constant(null, pair.Destination)));

        statements.Add(Expression.Assign(
            targetVar,
            Expression.Condition(useExistingCondition, existingParam, constructNew)));

        foreach (var binding in plan.Bindings)
        {
            var rule = binding.Rule;
            if (rule?.Read is null)
                continue;

            var targetProp = binding.Target;
            var rawSourceExpr = BuildRawSourceExpression(rule, sourceParam, targetVar, targetProp, contextParam);
            var convertedExpr = BuildMemberConversionExpression(
                configuration,
                rawSourceExpr,
                rule.SourceType,
                targetProp.PropertyType,
                rule.UsesRuntimeType,
                binding.MayUsePlan,
                depthParam,
                contextParam,
                atLimitVar,
                hasDepthLimit);

            var setter = Expression.Call(targetVar, targetProp.SetMethod!, convertedExpr);
            var catchEx = Expression.Parameter(typeof(Exception), "ex");
            var wrappedCatch = Expression.Catch(
                catchEx,
                Expression.Call(
                    ThrowMemberFailureMethod,
                    Expression.Constant(pair),
                    Expression.Constant(targetProp.Name),
                    catchEx));

            statements.Add(Expression.TryCatch(setter, wrappedCatch));
        }

        for (var i = 0; i < plan.AfterMapActions.Length; i++)
        {
            if (i < plan.TypedAfterMapActions.Length && plan.TypedAfterMapActions[i] is { } typedAction)
            {
                statements.Add(Expression.Invoke(Expression.Constant(typedAction), sourceParam, targetVar, contextParam));
            }
            else
            {
                var boxedAction = plan.AfterMapActions[i];
                statements.Add(Expression.Invoke(
                    Expression.Constant(boxedAction),
                    Expression.Convert(sourceParam, typeof(object)),
                    Expression.Convert(targetVar, typeof(object)),
                    contextParam));
            }
        }
    }

    private static Expression BuildRawSourceExpression(
        MemberRule rule,
        ParameterExpression sourceParam,
        ParameterExpression targetVar,
        PropertyInfo targetProp,
        ParameterExpression contextParam)
    {
        if (rule.ConventionSource is { } srcProp)
            return Expression.Property(sourceParam, srcProp);

        if (rule.SourceExpression is { } lambda)
        {
            var replaced = new ParameterReplaceVisitor(lambda.Parameters[0], sourceParam).Visit(lambda.Body)!;
            var nullSafe = new NullSafeExpressionRewriter(sourceParam).Visit(replaced)!;
            if (nullSafe.Type != rule.SourceType)
                nullSafe = Expression.Convert(nullSafe, rule.SourceType);
            return nullSafe;
        }

        if (rule.TypedContextualResolver is { } typedResolver)
        {
            var currentVal = targetProp.GetMethod is not null
                ? (Expression)Expression.Property(targetVar, targetProp)
                : Expression.Default(targetProp.PropertyType);
            var invoke = Expression.Invoke(Expression.Constant(typedResolver), sourceParam, targetVar, currentVal, contextParam);
            return invoke.Type == rule.SourceType ? invoke : Expression.Convert(invoke, rule.SourceType);
        }

        var readCall = Expression.Invoke(
            Expression.Constant(rule.Read!),
            Expression.Convert(sourceParam, typeof(object)),
            Expression.Convert(targetVar, typeof(object)),
            Expression.Constant(targetProp, typeof(PropertyInfo)),
            contextParam);
        return Expression.Convert(readCall, rule.SourceType);
    }

    private static Expression BuildMemberConversionExpression(
        MapperConfiguration configuration,
        Expression rawSourceExpr,
        Type declaredSourceType,
        Type destinationType,
        bool usesRuntimeType,
        bool mayUsePlan,
        ParameterExpression depthParam,
        ParameterExpression contextParam,
        ParameterExpression atLimitVar,
        bool hasDepthLimit)
    {
        var nextDepth = Expression.Add(depthParam, Expression.Constant(1));

        if (usesRuntimeType)
        {
            return Expression.Call(
                ConvertDynamicGenericMethod.MakeGenericMethod(destinationType),
                Expression.Constant(configuration),
                Expression.Convert(rawSourceExpr, typeof(object)),
                Expression.Constant(declaredSourceType, typeof(Type)),
                nextDepth,
                contextParam,
                hasDepthLimit ? (Expression)atLimitVar : Expression.Constant(false),
                Expression.Constant(mayUsePlan));
        }

        if (mayUsePlan)
        {
            var pair = new Pair(declaredSourceType, destinationType);
            var hasExactPlan = configuration.TryPlan(pair, out var exactPlan);
            var hasPolymorphicDerived = configuration.HasPolymorphicSourcePlans(declaredSourceType, destinationType);

            if (hasExactPlan && !hasPolymorphicDerived)
            {
                var callPlan = Expression.Call(
                    InvokePlanTypedMethod.MakeGenericMethod(declaredSourceType, destinationType),
                    Expression.Constant(exactPlan!),
                    rawSourceExpr,
                    Expression.Default(destinationType),
                    Expression.Constant(false),
                    nextDepth,
                    contextParam);
                return callPlan;
            }

            if (hasExactPlan || hasPolymorphicDerived)
            {
                return Expression.Call(
                    MapMemberPolymorphicMethod.MakeGenericMethod(declaredSourceType, destinationType),
                    Expression.Constant(configuration),
                    Expression.Constant(exactPlan, typeof(MappingPlan)),
                    rawSourceExpr,
                    nextDepth,
                    contextParam,
                    hasDepthLimit ? (Expression)atLimitVar : Expression.Constant(false));
            }
        }

        var dstDetails = TypeDetails.Get(destinationType);
        if (dstDetails.CollectionKind != CollectionKind.None)
        {
            var collectionExpr = TryBuildCollectionExpression(
                configuration, rawSourceExpr, declaredSourceType, destinationType, dstDetails,
                nextDepth, contextParam, atLimitVar, hasDepthLimit);
            if (collectionExpr is not null)
                return collectionExpr;
        }

        if (BuiltInConversions.TryBuildExpression(rawSourceExpr, declaredSourceType, destinationType) is { } builtIn)
            return builtIn;

        return Expression.Call(
            ConvertDynamicGenericMethod.MakeGenericMethod(destinationType),
            Expression.Constant(configuration),
            Expression.Convert(rawSourceExpr, typeof(object)),
            Expression.Constant(declaredSourceType, typeof(Type)),
            nextDepth,
            contextParam,
            hasDepthLimit ? (Expression)atLimitVar : Expression.Constant(false),
            Expression.Constant(mayUsePlan));
    }

    private static Expression? TryBuildCollectionExpression(
        MapperConfiguration configuration,
        Expression rawSourceExpr,
        Type sourceType,
        Type destinationType,
        TypeDetails dstDetails,
        Expression nextDepth,
        ParameterExpression contextParam,
        ParameterExpression atLimitVar,
        bool hasDepthLimit)
    {
        var srcDetails = TypeDetails.Get(sourceType);
        var allowNull = Expression.Constant(false);

        if (dstDetails.CollectionKind == CollectionKind.Dictionary &&
            dstDetails.KeyType is { } dstKey &&
            dstDetails.ValueType is { } dstVal)
        {
            var srcKvp = FindDictionaryTypes(sourceType);
            if (srcKvp is var (srcKey, srcVal))
            {
                var kvpSrcType = typeof(IEnumerable<>).MakeGenericType(typeof(KeyValuePair<,>).MakeGenericType(srcKey, srcVal));
                var srcArg = sourceType == kvpSrcType || kvpSrcType.IsAssignableFrom(sourceType)
                    ? rawSourceExpr
                    : Expression.TypeAs(rawSourceExpr, kvpSrcType);
                srcArg = WrapSkipListItems(srcArg, atLimitVar, hasDepthLimit);

                var mapKey = BuildElementMapperLambda(configuration, srcKey, dstKey);
                var mapVal = BuildElementMapperLambda(configuration, srcVal, dstVal);
                if (mapKey is null || mapVal is null) return null;

                var method = typeof(CollectionKernels).GetMethod(nameof(CollectionKernels.MapToDictionary))!
                    .MakeGenericMethod(srcKey, srcVal, dstKey, dstVal);
                var call = Expression.Call(method, srcArg, mapKey, mapVal, nextDepth, contextParam, allowNull);
                return call.Type == destinationType ? call : Expression.Convert(call, destinationType);
            }
            return null;
        }

        if (dstDetails.ElementType is not { } dstElem)
            return null;

        if (srcDetails.EnumerableElementType is not { } srcElem)
        {
            // Non-generic IEnumerable or object declared type falls back to dynamic collection mapping when non-typed.
            if (typeof(IEnumerable).IsAssignableFrom(sourceType) || sourceType == typeof(object))
                return null;
            return null;
        }

        var seqType = typeof(IEnumerable<>).MakeGenericType(srcElem);
        var typedSourceSeq = seqType.IsAssignableFrom(sourceType)
            ? rawSourceExpr
            : Expression.TypeAs(rawSourceExpr, seqType);

        var effectiveSeq = dstDetails.CollectionKind == CollectionKind.Array
            ? typedSourceSeq
            : WrapSkipListItems(typedSourceSeq, atLimitVar, hasDepthLimit);

        var hasIdentityFastPath = srcElem == dstElem &&
            !configuration.HasAnyPlanForOrDerived(srcElem, dstElem);

        if (hasIdentityFastPath)
        {
            if (dstDetails.CollectionKind == CollectionKind.Array)
            {
                var copyArr = typeof(CollectionKernels).GetMethod(nameof(CollectionKernels.CopyArray))!.MakeGenericMethod(dstElem);
                return Expression.Call(copyArr, effectiveSeq, allowNull);
            }
            if (dstDetails.CollectionKind == CollectionKind.List)
            {
                var copyList = typeof(CollectionKernels).GetMethod(nameof(CollectionKernels.CopyList))!.MakeGenericMethod(dstElem);
                var call = Expression.Call(copyList, effectiveSeq, allowNull);
                return call.Type == destinationType ? call : Expression.Convert(call, destinationType);
            }
            if (dstDetails.CollectionKind == CollectionKind.HashSet)
            {
                var copySet = typeof(CollectionKernels).GetMethod(nameof(CollectionKernels.CopyHashSet))!.MakeGenericMethod(dstElem);
                var call = Expression.Call(copySet, effectiveSeq, allowNull);
                return call.Type == destinationType ? call : Expression.Convert(call, destinationType);
            }
        }

        var elemMapper = BuildElementMapperLambda(configuration, srcElem, dstElem);
        if (elemMapper is null)
            return null;

        MethodInfo kernelMethod = dstDetails.CollectionKind switch
        {
            CollectionKind.Array => typeof(CollectionKernels).GetMethod(nameof(CollectionKernels.MapToArray))!.MakeGenericMethod(srcElem, dstElem),
            CollectionKind.List => typeof(CollectionKernels).GetMethod(nameof(CollectionKernels.MapToList))!.MakeGenericMethod(srcElem, dstElem),
            CollectionKind.HashSet => typeof(CollectionKernels).GetMethod(nameof(CollectionKernels.MapToHashSet))!.MakeGenericMethod(srcElem, dstElem),
            CollectionKind.CustomCollection => typeof(CollectionKernels).GetMethod(nameof(CollectionKernels.MapToCustomCollection))!
                .MakeGenericMethod(destinationType, srcElem, dstElem),
            _ => throw new InvalidOperationException($"Unsupported collection kind: {dstDetails.CollectionKind}")
        };

        var resultCall = Expression.Call(kernelMethod, effectiveSeq, elemMapper, nextDepth, contextParam, allowNull);
        return resultCall.Type == destinationType ? resultCall : Expression.Convert(resultCall, destinationType);
    }

    private static Expression WrapSkipListItems(Expression seqExpr, ParameterExpression atLimitVar, bool hasDepthLimit)
    {
        if (!hasDepthLimit)
            return seqExpr;
        return Expression.Condition(atLimitVar, Expression.Constant(null, seqExpr.Type), seqExpr);
    }

    private static LambdaExpression? BuildElementMapperLambda(MapperConfiguration configuration, Type srcElem, Type dstElem)
    {
        var s = Expression.Parameter(srcElem, "item");
        var d = Expression.Parameter(dstElem, "existing");
        var h = Expression.Parameter(typeof(bool), "hasExisting");
        var dp = Expression.Parameter(typeof(int), "depth");
        var ctx = Expression.Parameter(typeof(ResolutionContext), "ctx");

        var pair = new Pair(srcElem, dstElem);
        var hasExact = configuration.TryPlan(pair, out var exactPlan);
        var hasPoly = configuration.HasPolymorphicSourcePlans(srcElem, dstElem);
        var mayUsePlan = configuration.HasAnyPlanForOrDerived(srcElem, dstElem);

        Expression body;
        if (hasExact && !hasPoly)
        {
            body = Expression.Call(
                InvokePlanTypedMethod.MakeGenericMethod(srcElem, dstElem),
                Expression.Constant(exactPlan!),
                s, d, h, dp, ctx);
        }
        else if (mayUsePlan)
        {
            body = Expression.Call(
                MapMemberPolymorphicMethod.MakeGenericMethod(srcElem, dstElem),
                Expression.Constant(configuration),
                Expression.Constant(exactPlan, typeof(MappingPlan)),
                s, dp, ctx, Expression.Constant(false));
        }
        else if (BuiltInConversions.TryBuildExpression(s, srcElem, dstElem) is { } builtIn)
        {
            body = builtIn;
        }
        else
        {
            body = Expression.Call(
                ConvertDynamicGenericMethod.MakeGenericMethod(dstElem),
                Expression.Constant(configuration),
                Expression.Convert(s, typeof(object)),
                Expression.Constant(srcElem, typeof(Type)),
                dp,
                ctx,
                Expression.Constant(false),
                Expression.Constant(false));
        }

        var delegateType = typeof(Func<,,,,,>).MakeGenericType(srcElem, dstElem, typeof(bool), typeof(int), typeof(ResolutionContext), dstElem);
        return Expression.Lambda(delegateType, body, s, d, h, dp, ctx);
    }

    private static (Type Key, Type Value)? FindDictionaryTypes(Type type)
    {
        if (type.IsGenericType)
        {
            var def = type.GetGenericTypeDefinition();
            var args = type.GetGenericArguments();
            if (args.Length == 2 && (def == typeof(Dictionary<,>) || def == typeof(IDictionary<,>) || def == typeof(IReadOnlyDictionary<,>)))
                return (args[0], args[1]);
        }
        foreach (var iface in type.GetInterfaces())
        {
            if (iface.IsGenericType)
            {
                var def = iface.GetGenericTypeDefinition();
                if (def == typeof(IDictionary<,>) || def == typeof(IReadOnlyDictionary<,>))
                {
                    var args = iface.GetGenericArguments();
                    return (args[0], args[1]);
                }
            }
        }
        return null;
    }

    public static TDestination ThrowMissingConstructor<TDestination>() =>
        throw new AutoMapperMappingException($"Cannot construct {typeof(TDestination).Name}; provide a public parameterless constructor.");

    public static void ThrowDepthExceeded() =>
        throw new AutoMapperMappingException("Mapping exceeded the supported depth; check for a circular reference.");

    public static void ThrowMemberFailure(Pair pair, string member, Exception error)
    {
        if (error is AutoMapperMappingException)
            throw new AutoMapperMappingException($"Cannot map {pair}.{member}: {error.Message}", error);

        var wrapped = error is TargetInvocationException ? error : new TargetInvocationException(error);
        throw new AutoMapperMappingException($"Cannot map {pair}.{member}: {wrapped.Message}", wrapped);
    }
}
