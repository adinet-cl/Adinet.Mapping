using System.Collections;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using AutoMapper.Configuration;
using static AutoMapper.MapperConfiguration;

namespace AutoMapper;

internal static class CompiledPlanBuilder
{
    private static readonly MethodInfo ThrowMemberFailureMethod =
        typeof(CompiledPlanBuilder).GetMethod(nameof(ThrowMemberFailure), BindingFlags.Public | BindingFlags.Static)!;

    private static readonly MethodInfo ThrowMissingCtorMethod =
        typeof(CompiledPlanBuilder).GetMethod(nameof(ThrowMissingConstructor), BindingFlags.Public | BindingFlags.Static)!;

    private static readonly MethodInfo ThrowCtorErrorMethod =
        typeof(CompiledPlanBuilder).GetMethod(nameof(ThrowConstructorError), BindingFlags.Public | BindingFlags.Static)!;

    private static readonly MethodInfo ThrowDepthExceededMethod =
        typeof(CompiledPlanBuilder).GetMethod(nameof(ThrowDepthExceeded), BindingFlags.Public | BindingFlags.Static)!;

    private static readonly MethodInfo EnsureMutableMethod =
        typeof(ResolutionContext).GetMethod(nameof(ResolutionContext.EnsureMutable), BindingFlags.NonPublic | BindingFlags.Static)!;

    private static readonly MethodInfo TryGetCachedMethod =
        typeof(ResolutionContext).GetMethod(nameof(ResolutionContext.TryGetCached), BindingFlags.NonPublic | BindingFlags.Instance)!;

    private static readonly MethodInfo CacheDestinationMethod =
        typeof(ResolutionContext).GetMethod(nameof(ResolutionContext.CacheDestination), BindingFlags.NonPublic | BindingFlags.Instance)!;

    private static readonly MethodInfo TryEnterDepthMethod =
        typeof(ResolutionContext).GetMethod(nameof(ResolutionContext.TryEnterDepth), BindingFlags.NonPublic | BindingFlags.Instance)!;

    private static readonly MethodInfo ExitDepthMethod =
        typeof(ResolutionContext).GetMethod(nameof(ResolutionContext.ExitDepth), BindingFlags.NonPublic | BindingFlags.Instance)!;

    private static readonly MethodInfo CreateServiceGenericMethod =
        typeof(ResolutionContext).GetMethod(nameof(ResolutionContext.CreateService), BindingFlags.NonPublic | BindingFlags.Instance, Type.EmptyTypes)!;

    private static readonly MethodInfo CreateServiceTypeMethod =
        typeof(ResolutionContext).GetMethod(nameof(ResolutionContext.CreateService), BindingFlags.NonPublic | BindingFlags.Instance, [typeof(Type)])!;

    private static readonly MethodInfo InvokePerCallBeforeMethod =
        typeof(ResolutionContext).GetMethod(nameof(ResolutionContext.InvokePerCallBeforeMap), BindingFlags.NonPublic | BindingFlags.Instance)!;

    private static readonly MethodInfo InvokePerCallAfterMethod =
        typeof(ResolutionContext).GetMethod(nameof(ResolutionContext.InvokePerCallAfterMap), BindingFlags.NonPublic | BindingFlags.Instance)!;

    private static readonly PropertyInfo HasPerCallBeforeProp =
        typeof(ResolutionContext).GetProperty(nameof(ResolutionContext.HasPerCallBeforeMap), BindingFlags.NonPublic | BindingFlags.Instance)!;

    private static readonly PropertyInfo HasPerCallAfterProp =
        typeof(ResolutionContext).GetProperty(nameof(ResolutionContext.HasPerCallAfterMap), BindingFlags.NonPublic | BindingFlags.Instance)!;

    private static readonly MethodInfo ConvertDynamicGenericMethod =
        typeof(Mapper).GetMethod(nameof(Mapper.ConvertDynamic), BindingFlags.NonPublic | BindingFlags.Static)!;

    private static readonly MethodInfo MapMemberPolymorphicMethod =
        typeof(Mapper).GetMethod(nameof(Mapper.MapMemberPolymorphic), BindingFlags.NonPublic | BindingFlags.Static)!;

    private static readonly MethodInfo InvokePlanTypedMethod =
        typeof(CompiledPlanBuilder).GetMethod(nameof(InvokePlanTyped), BindingFlags.Public | BindingFlags.Static)!;

    private static readonly MethodInfo BoxedAdapterBuilderMethod =
        typeof(CompiledPlanBuilder).GetMethod(nameof(CreateBoxedAdapter), BindingFlags.NonPublic | BindingFlags.Static)!;

    private static readonly MethodInfo FastNewBuilderMethod =
        typeof(CompiledPlanBuilder).GetMethod(nameof(BuildFastNewTypedCore), BindingFlags.NonPublic | BindingFlags.Static)!;

    public static CompiledPlanDelegates Build(MapperConfiguration configuration, MappingPlan plan)
    {
        var pair = plan.Pair;
        var typedDelegate = BuildTypedDelegate(configuration, plan, pair);
        var boxedBuilder = BoxedAdapterBuilderMethod.MakeGenericMethod(pair.Source, pair.Destination);
        var boxedDelegate = (Func<object, object?, bool, int, ResolutionContext, object?>)boxedBuilder.Invoke(null, [typedDelegate])!;
        return new CompiledPlanDelegates(typedDelegate, boxedDelegate);
    }

    public static Func<TSource, ResolutionContext, TDestination> BuildFastNewTyped<TSource, TDestination>(
        MapperConfiguration configuration,
        MappingPlan plan)
    {
        var inliningStack = new HashSet<Pair>();
        if (!CanInlineElementPlan(configuration, plan, inliningStack))
        {
            var typed = plan.GetOrCompileTyped<TSource, TDestination>();
            return (source, context) => typed(source, default!, false, 0, context);
        }

        var method = FastNewBuilderMethod.MakeGenericMethod(typeof(TSource), typeof(TDestination));
        return (Func<TSource, ResolutionContext, TDestination>)method.Invoke(null, [configuration, plan])!;
    }

    private static Func<TSource, ResolutionContext, TDestination> BuildFastNewTypedCore<TSource, TDestination>(
        MapperConfiguration configuration,
        MappingPlan plan)
    {
        var sourceParam = Expression.Parameter(typeof(TSource), "source");
        var contextParam = Expression.Parameter(typeof(ResolutionContext), "context");
        var depthParam = Expression.Constant(0);
        var inliningStack = new HashSet<Pair> { plan.Pair };
        var mappedExpr = BuildInlinedNewElementExpression(
            configuration,
            plan,
            sourceParam,
            depthParam,
            contextParam,
            inliningStack);

        Expression body;
        if (!typeof(TSource).IsValueType || Nullable.GetUnderlyingType(typeof(TSource)) is not null)
        {
            body = Expression.Condition(
                Expression.Equal(sourceParam, Expression.Constant(null, typeof(TSource))),
                Expression.Default(typeof(TDestination)),
                mappedExpr);
        }
        else
        {
            body = mappedExpr;
        }

        return Expression.Lambda<Func<TSource, ResolutionContext, TDestination>>(body, sourceParam, contextParam).Compile();
    }

    public static CompiledPlanDelegates? TryBuildDynamicPlan(
        MapperConfiguration configuration,
        Type sourceType,
        Type destinationType)
    {
        if (sourceType == typeof(string))
            return null;

        var dstDetails = TypeDetails.Get(destinationType);
        if (dstDetails.CollectionKind == CollectionKind.None)
            return null;

        var sourceParam = Expression.Parameter(sourceType, "source");
        var existingParam = Expression.Parameter(destinationType, "existing");
        var hasExistingParam = Expression.Parameter(typeof(bool), "hasExisting");
        var depthParam = Expression.Parameter(typeof(int), "depth");
        var contextParam = Expression.Parameter(typeof(ResolutionContext), "context");
        var dummyAtLimit = Expression.Parameter(typeof(bool), "atLimit");

        var inliningStack = new HashSet<Pair>();
        var collectionExpr = TryBuildCollectionExpression(
            configuration,
            sourceParam,
            sourceType,
            destinationType,
            dstDetails,
            Expression.Add(depthParam, Expression.Constant(1)),
            contextParam,
            dummyAtLimit,
            hasDepthLimit: false,
            allowNullCollections: configuration.DefaultAllowNullCollections,
            inliningStack);

        if (collectionExpr is null)
            return null;

        var resultVar = Expression.Variable(destinationType, "result");
        var body = Expression.Block(
            [resultVar],
            Expression.IfThen(
                Expression.GreaterThan(depthParam, Expression.Constant(64)),
                Expression.Call(ThrowDepthExceededMethod)),
            Expression.Assign(resultVar, collectionExpr),
            Expression.IfThen(
                Expression.AndAlso(
                    Expression.Equal(depthParam, Expression.Constant(0)),
                    Expression.Property(contextParam, HasPerCallAfterProp)),
                Expression.Call(
                    contextParam,
                    InvokePerCallAfterMethod,
                    Expression.Convert(sourceParam, typeof(object)),
                    Expression.Convert(resultVar, typeof(object)))),
            resultVar);

        var delegateType = typeof(Func<,,,,,>).MakeGenericType(
            sourceType, destinationType, typeof(bool), typeof(int), typeof(ResolutionContext), destinationType);

        var typedDelegate = Expression.Lambda(delegateType, body, sourceParam, existingParam, hasExistingParam, depthParam, contextParam)
            .Compile();
        var boxedBuilder = BoxedAdapterBuilderMethod.MakeGenericMethod(sourceType, destinationType);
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
        var preserveRefs = plan.PreserveReferences && !pair.Source.IsValueType && !pair.Destination.IsValueType;
        var returnLabel = Expression.Label(pair.Destination);
        var needsReturnLabel = plan.DepthLimit > 0 || preserveRefs;
        var inliningStack = new HashSet<Pair> { pair };

        if (plan.DepthLimit > 0 || preserveRefs)
            bodyStatements.Add(Expression.Assign(contextParam, Expression.Call(EnsureMutableMethod, contextParam)));

        if (preserveRefs)
        {
            var cachedObjVar = Expression.Variable(typeof(object), "cached");
            localVars.Add(cachedObjVar);
            var hitCheck = Expression.AndAlso(
                Expression.Not(hasExistingParam),
                Expression.Call(
                    contextParam,
                    TryGetCachedMethod,
                    Expression.Convert(sourceParam, typeof(object)),
                    Expression.Constant(pair.Destination, typeof(Type)),
                    cachedObjVar));
            bodyStatements.Add(Expression.IfThen(
                hitCheck,
                Expression.Return(returnLabel, Expression.Convert(cachedObjVar, pair.Destination))));
        }

        if (plan.DepthLimit > 0)
        {
            localVars.Add(atLimitVar);

            var enteredOk = Expression.Call(
                contextParam,
                TryEnterDepthMethod,
                Expression.Constant(plan, typeof(object)),
                Expression.Constant(plan.DepthLimit),
                atLimitVar);

            bodyStatements.Add(Expression.IfThen(
                Expression.Not(enteredOk),
                Expression.Return(returnLabel, Expression.Default(pair.Destination))));

            var innerStatements = new List<Expression>
            {
                Expression.Assign(depthParam, Expression.Constant(0))
            };
            AppendPlanBody(configuration, plan, pair, sourceParam, existingParam, hasExistingParam,
                depthParam, contextParam, targetVar, atLimitVar, hasDepthLimit: true, preserveRefs, inliningStack, innerStatements);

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
                depthParam, contextParam, targetVar, atLimitVar, hasDepthLimit: false, preserveRefs, inliningStack, bodyStatements);
            bodyStatements.Add(needsReturnLabel ? Expression.Label(returnLabel, targetVar) : targetVar);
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
        bool preserveRefs,
        HashSet<Pair> inliningStack,
        List<Expression> statements)
    {
        if (plan.HasTypeConverter)
        {
            var initialTarget = pair.Destination.IsValueType
                ? (Expression)Expression.Condition(hasExistingParam, existingParam, Expression.Default(pair.Destination))
                : Expression.Condition(
                    Expression.AndAlso(hasExistingParam, Expression.NotEqual(existingParam, Expression.Constant(null, pair.Destination))),
                    existingParam,
                    Expression.Constant(null, pair.Destination));

            statements.Add(Expression.Assign(targetVar, initialTarget));
            AppendBeforeMapActions(plan, pair, sourceParam, targetVar, depthParam, contextParam, statements);
            statements.Add(Expression.Assign(targetVar, BuildTypeConverterCall(plan, pair, sourceParam, targetVar, contextParam)));
            if (preserveRefs)
            {
                statements.Add(Expression.IfThen(
                    Expression.NotEqual(targetVar, Expression.Constant(null, pair.Destination)),
                    Expression.Call(contextParam, CacheDestinationMethod,
                        Expression.Convert(sourceParam, typeof(object)),
                        Expression.Constant(pair.Destination, typeof(Type)),
                        Expression.Convert(targetVar, typeof(object)))));
            }
            AppendAfterMapActions(plan, pair, sourceParam, targetVar, depthParam, contextParam, statements);
            return;
        }

        var constructNew = BuildConstructionExpression(configuration, plan, pair, sourceParam, depthParam, contextParam, inliningStack);
        var useExistingCondition = pair.Destination.IsValueType
            ? (Expression)hasExistingParam
            : Expression.AndAlso(hasExistingParam, Expression.NotEqual(existingParam, Expression.Constant(null, pair.Destination)));

        statements.Add(Expression.Assign(
            targetVar,
            Expression.Condition(useExistingCondition, existingParam, constructNew)));

        if (preserveRefs)
        {
            statements.Add(Expression.Call(
                contextParam,
                CacheDestinationMethod,
                Expression.Convert(sourceParam, typeof(object)),
                Expression.Constant(pair.Destination, typeof(Type)),
                Expression.Convert(targetVar, typeof(object))));
        }

        AppendBeforeMapActions(plan, pair, sourceParam, targetVar, depthParam, contextParam, statements);

        foreach (var binding in plan.Bindings)
        {
            if (binding.CoveredByConstructor)
                continue;

            var rule = binding.Rule;
            if (rule is null || rule.IsIgnored || !rule.HasProducer)
                continue;

            var targetProp = binding.Target;
            var memberStatements = BuildMemberAssignmentStatements(
                configuration, plan, pair, rule, targetProp, binding.MayUsePlan,
                sourceParam, targetVar, depthParam, contextParam, atLimitVar, hasDepthLimit, inliningStack);

            if (IsProvablyNonThrowingBinding(configuration, plan, binding))
            {
                statements.AddRange(memberStatements);
            }
            else
            {
                var catchEx = Expression.Parameter(typeof(Exception), "ex");
                var wrappedCatch = Expression.Catch(
                    catchEx,
                    Expression.Call(
                        ThrowMemberFailureMethod,
                        Expression.Constant(pair),
                        Expression.Constant(targetProp.Name),
                        catchEx));

                statements.Add(Expression.TryCatch(Expression.Block(memberStatements), wrappedCatch));
            }
        }

        foreach (var pathBinding in plan.PathBindings)
        {
            if (pathBinding.Rule.IsIgnored || !pathBinding.Rule.HasProducer)
                continue;

            var pathBlock = BuildPathAssignmentBlock(
                configuration, plan, pair, pathBinding,
                sourceParam, targetVar, depthParam, contextParam, atLimitVar, hasDepthLimit, inliningStack);

            var catchEx = Expression.Parameter(typeof(Exception), "ex");
            var wrappedCatch = Expression.Catch(
                catchEx,
                Expression.Call(
                    ThrowMemberFailureMethod,
                    Expression.Constant(pair),
                    Expression.Constant(pathBinding.PathKey),
                    catchEx));

            statements.Add(Expression.TryCatch(pathBlock, wrappedCatch));
        }

        AppendAfterMapActions(plan, pair, sourceParam, targetVar, depthParam, contextParam, statements);
    }

    private static Expression BuildConstructionExpression(
        MapperConfiguration configuration,
        MappingPlan plan,
        Pair pair,
        ParameterExpression sourceParam,
        ParameterExpression depthParam,
        ParameterExpression contextParam,
        HashSet<Pair> inliningStack)
    {
        if (plan.ConstructUsingExpression is { } ctorLambda)
        {
            var replaced = new ParameterReplaceVisitor(ctorLambda.Parameters[0], sourceParam).Visit(ctorLambda.Body)!;
            return new NullSafeExpressionRewriter(sourceParam).Visit(replaced)!;
        }

        if (plan.ConstructUsingDelegate is { } ctorDelegate)
            return Expression.Invoke(Expression.Constant(ctorDelegate), sourceParam, contextParam);

        if (plan.ConstructorPlan is { } cp)
        {
            if (!cp.IsSatisfied || cp.Constructor is null)
                return Expression.Call(ThrowCtorErrorMethod.MakeGenericMethod(pair.Destination),
                    Expression.Constant(cp.FailureReason ?? $"Cannot construct {pair.Destination.Name}."));

            var argExprs = new Expression[cp.Arguments.Length];
            for (var i = 0; i < cp.Arguments.Length; i++)
            {
                var arg = cp.Arguments[i];
                if (arg.IsDefaultValue)
                {
                    argExprs[i] = Expression.Constant(arg.DefaultValue, arg.Parameter.ParameterType);
                    continue;
                }

                Expression rawArg;
                if (arg.ContextualDelegate is { } del)
                {
                    rawArg = Expression.Invoke(Expression.Constant(del), sourceParam, contextParam);
                }
                else
                {
                    var replaced = new ParameterReplaceVisitor(arg.SourceExpression!.Parameters[0], sourceParam)
                        .Visit(arg.SourceExpression.Body)!;
                    rawArg = new NullSafeExpressionRewriter(sourceParam).Visit(replaced)!;
                }

                var paramType = arg.Parameter.ParameterType;
                argExprs[i] = BuildMemberConversionExpression(
                    configuration,
                    rawArg,
                    arg.SourceType,
                    paramType,
                    usesRuntimeType: arg.SourceType == typeof(object) && paramType != typeof(object),
                    mayUsePlan: configuration.HasAnyPlanForOrDerived(arg.SourceType, paramType) || TypeDetails.Get(paramType).CollectionKind != CollectionKind.None,
                    depthParam,
                    contextParam,
                    atLimitVar: Expression.Parameter(typeof(bool)),
                    hasDepthLimit: false,
                    allowNullCollections: plan.AllowNullCollections,
                    allowNullDestinationValues: plan.AllowNullDestinationValues,
                    inliningStack);
            }

            return Expression.New(cp.Constructor, argExprs);
        }

        var dstDetails = TypeDetails.Get(pair.Destination);
        if (dstDetails.ParameterlessConstructor is { } ctor)
            return Expression.New(ctor);
        if (pair.Destination.IsValueType)
            return Expression.Default(pair.Destination);
        return Expression.Call(ThrowMissingCtorMethod.MakeGenericMethod(pair.Destination));
    }

    private static Expression BuildTypeConverterCall(
        MappingPlan plan,
        Pair pair,
        ParameterExpression sourceParam,
        ParameterExpression targetVar,
        ParameterExpression contextParam)
    {
        if (plan.TypeConverterDelegate is { } del)
        {
            return plan.TypeConverterArity == 2
                ? Expression.Invoke(Expression.Constant(del), sourceParam, targetVar)
                : Expression.Invoke(Expression.Constant(del), sourceParam, targetVar, contextParam);
        }

        var converterInterface = typeof(ITypeConverter<,>).MakeGenericType(pair.Source, pair.Destination);
        var convertMethod = converterInterface.GetMethod(nameof(ITypeConverter<object, object>.Convert))!;

        Expression instanceExpr;
        if (plan.TypeConverterInstance is { } inst)
        {
            instanceExpr = Expression.Constant(inst, converterInterface);
        }
        else
        {
            var created = Expression.Call(contextParam, CreateServiceTypeMethod, Expression.Constant(plan.TypeConverterType!, typeof(Type)));
            instanceExpr = Expression.Convert(created, converterInterface);
        }

        return Expression.Call(instanceExpr, convertMethod, sourceParam, targetVar, contextParam);
    }

    private static void AppendBeforeMapActions(
        MappingPlan plan,
        Pair pair,
        ParameterExpression sourceParam,
        ParameterExpression targetVar,
        ParameterExpression depthParam,
        ParameterExpression contextParam,
        List<Expression> statements)
    {
        statements.Add(Expression.IfThen(
            Expression.AndAlso(
                Expression.Equal(depthParam, Expression.Constant(0)),
                Expression.Property(contextParam, HasPerCallBeforeProp)),
            Expression.Call(
                contextParam,
                InvokePerCallBeforeMethod,
                Expression.Convert(sourceParam, typeof(object)),
                Expression.Convert(targetVar, typeof(object)))));

        for (var i = 0; i < plan.BeforeMapActions.Length; i++)
        {
            if (i < plan.TypedBeforeMapActions.Length && plan.TypedBeforeMapActions[i] is { } typedAction)
            {
                statements.Add(InvokeDelegateConverted(typedAction, sourceParam, targetVar, contextParam));
            }
            else
            {
                var boxedAction = plan.BeforeMapActions[i];
                statements.Add(Expression.Invoke(
                    Expression.Constant(boxedAction),
                    Expression.Convert(sourceParam, typeof(object)),
                    Expression.Convert(targetVar, typeof(object)),
                    contextParam));
            }
        }

        foreach (var serviceType in plan.BeforeMapServiceTypes)
        {
            var actionInterface = GetActionInterface(serviceType, pair);
            var processMethod = actionInterface.GetMethod(nameof(IMappingAction<object, object>.Process))!;
            var svc = Expression.Convert(Expression.Call(contextParam, CreateServiceTypeMethod, Expression.Constant(serviceType)), actionInterface);
            var pTypes = processMethod.GetParameters();
            statements.Add(Expression.Call(
                svc,
                processMethod,
                ConvertIfNeeded(sourceParam, pTypes[0].ParameterType),
                ConvertIfNeeded(targetVar, pTypes[1].ParameterType),
                contextParam));
        }
    }

    private static void AppendAfterMapActions(
        MappingPlan plan,
        Pair pair,
        ParameterExpression sourceParam,
        ParameterExpression targetVar,
        ParameterExpression depthParam,
        ParameterExpression contextParam,
        List<Expression> statements)
    {
        for (var i = 0; i < plan.AfterMapActions.Length; i++)
        {
            if (i < plan.TypedAfterMapActions.Length && plan.TypedAfterMapActions[i] is { } typedAction)
            {
                statements.Add(InvokeDelegateConverted(typedAction, sourceParam, targetVar, contextParam));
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

        foreach (var serviceType in plan.AfterMapServiceTypes)
        {
            var actionInterface = GetActionInterface(serviceType, pair);
            var processMethod = actionInterface.GetMethod(nameof(IMappingAction<object, object>.Process))!;
            var svc = Expression.Convert(Expression.Call(contextParam, CreateServiceTypeMethod, Expression.Constant(serviceType)), actionInterface);
            var pTypes = processMethod.GetParameters();
            statements.Add(Expression.Call(
                svc,
                processMethod,
                ConvertIfNeeded(sourceParam, pTypes[0].ParameterType),
                ConvertIfNeeded(targetVar, pTypes[1].ParameterType),
                contextParam));
        }

        statements.Add(Expression.IfThen(
            Expression.AndAlso(
                Expression.Equal(depthParam, Expression.Constant(0)),
                Expression.Property(contextParam, HasPerCallAfterProp)),
            Expression.Call(
                contextParam,
                InvokePerCallAfterMethod,
                Expression.Convert(sourceParam, typeof(object)),
                Expression.Convert(targetVar, typeof(object)))));
    }

    private static List<Expression> BuildMemberAssignmentStatements(
        MapperConfiguration configuration,
        MappingPlan plan,
        Pair pair,
        MemberRule rule,
        PropertyInfo targetProp,
        bool mayUsePlan,
        ParameterExpression sourceParam,
        ParameterExpression targetVar,
        ParameterExpression depthParam,
        ParameterExpression contextParam,
        ParameterExpression atLimitVar,
        bool hasDepthLimit,
        HashSet<Pair> inliningStack)
    {
        var rawSourceExpr = BuildRawSourceExpression(pair, rule, sourceParam, targetVar, targetProp, contextParam);
        var effectiveAllowNullCol = rule.AllowNullCollection ?? plan.AllowNullCollections;

        Expression convertedExpr;
        if (rule.HasNullSubstitute)
        {
            convertedExpr = BuildNullSubstitutedConversion(
                configuration, rawSourceExpr, rule, targetProp.PropertyType,
                mayUsePlan,
                depthParam, contextParam, atLimitVar, hasDepthLimit,
                effectiveAllowNullCol, plan.AllowNullDestinationValues,
                inliningStack);
        }
        else
        {
            convertedExpr = BuildMemberConversionExpression(
                configuration,
                rawSourceExpr,
                rule.SourceType,
                targetProp.PropertyType,
                rule.UsesRuntimeType,
                mayUsePlan,
                depthParam,
                contextParam,
                atLimitVar,
                hasDepthLimit,
                effectiveAllowNullCol,
                plan.AllowNullDestinationValues,
                inliningStack);
        }

        Expression assignBlock;
        if (rule.Conditions is { Count: > 0 } conditions)
        {
            var candVar = Expression.Variable(targetProp.PropertyType, "cand");
            var condExpr = BuildCombinedConditionExpression(conditions, sourceParam, targetVar, candVar, targetProp, contextParam);
            var assignStmt = Expression.Call(targetVar, targetProp.SetMethod!, candVar);
            assignBlock = Expression.Block(
                [candVar],
                Expression.Assign(candVar, convertedExpr),
                Expression.IfThen(condExpr, assignStmt));
        }
        else
        {
            assignBlock = Expression.Call(targetVar, targetProp.SetMethod!, convertedExpr);
        }

        if (rule.PreConditions is { Count: > 0 } preConditions)
        {
            var preCondExpr = BuildCombinedPreConditionExpression(preConditions, sourceParam, targetVar, contextParam);
            assignBlock = Expression.IfThen(preCondExpr, assignBlock);
        }

        return [assignBlock];
    }

    private static bool bindingMayUsePlan(MapperConfiguration configuration, Type targetPropertyType) =>
        configuration.HasAnyPlanForOrDerived(targetPropertyType, targetPropertyType) ||
        TypeDetails.Get(targetPropertyType).CollectionKind != CollectionKind.None ||
        (!targetPropertyType.IsSealed && !targetPropertyType.IsValueType);

    private static Expression BuildPathAssignmentBlock(
        MapperConfiguration configuration,
        MappingPlan plan,
        Pair pair,
        PathBinding pathBinding,
        ParameterExpression sourceParam,
        ParameterExpression targetVar,
        ParameterExpression depthParam,
        ParameterExpression contextParam,
        ParameterExpression atLimitVar,
        bool hasDepthLimit,
        HashSet<Pair> inliningStack)
    {
        var path = pathBinding.Path;
        var leafProp = path[^1];
        var rule = pathBinding.Rule;

        var rawSourceExpr = BuildRawSourceExpression(pair, rule, sourceParam, targetVar, leafProp, contextParam);
        var convertedExpr = BuildMemberConversionExpression(
            configuration,
            rawSourceExpr,
            rule.SourceType,
            leafProp.PropertyType,
            rule.UsesRuntimeType,
            MayUsePlanForTarget(configuration, leafProp.PropertyType),
            depthParam,
            contextParam,
            atLimitVar,
            hasDepthLimit,
            rule.AllowNullCollection ?? plan.AllowNullCollections,
            plan.AllowNullDestinationValues,
            inliningStack);

        var candVar = Expression.Variable(leafProp.PropertyType, "pathVal");
        var stmts = new List<Expression>
        {
            Expression.Assign(candVar, convertedExpr),
            BuildPathMaterializeIntermediateHops(targetVar, path)
        };

        var assignLeaf = BuildPathAssignLeaf(targetVar, path, candVar);
        if (pathBinding.PathCondition is { } pathCond)
        {
            // ConditionParameters<TSource, TDestination, TMember>(src, dst, srcMember, dstMember, ctx)
            var paramType = pathCond.Method.GetParameters()[0].ParameterType;
            var ctor = paramType.GetConstructors()[0];
            var memberType = paramType.GetGenericArguments()[2];
            var currentLeaf = BuildSafeDestinationPathRead(targetVar, path, memberType);
            var condArgs = Expression.New(
                ctor,
                sourceParam,
                targetVar,
                candVar.Type == memberType ? (Expression)candVar : Expression.Convert(candVar, memberType),
                currentLeaf,
                contextParam);

            stmts.Add(Expression.IfThen(Expression.Invoke(Expression.Constant(pathCond), condArgs), assignLeaf));
        }
        else
        {
            stmts.Add(assignLeaf);
        }

        Expression result = Expression.Block([candVar], stmts);
        if (rule.PreConditions is { Count: > 0 } preConditions)
            result = Expression.IfThen(BuildCombinedPreConditionExpression(preConditions, sourceParam, targetVar, contextParam), result);

        return result;
    }

    private static Expression BuildSafeDestinationPathRead(ParameterExpression targetVar, PropertyInfo[] path, Type resultType)
    {
        Expression current = targetVar;
        for (var i = 0; i < path.Length; i++)
            current = Expression.Property(current, path[i]);
        var nullSafe = new NullSafeExpressionRewriter(targetVar).Visit(current)!;
        return nullSafe.Type == resultType ? nullSafe : Expression.Convert(nullSafe, resultType);
    }

    private static Expression BuildPathMaterializeIntermediateHops(ParameterExpression targetVar, PropertyInfo[] path)
    {
        if (path.Length <= 1)
            return Expression.Empty();

        var stmts = new List<Expression>(path.Length - 1);
        Expression current = targetVar;
        for (var i = 0; i < path.Length - 1; i++)
        {
            var prop = path[i];
            var hopAccess = Expression.Property(current, prop);
            if (!prop.PropertyType.IsValueType)
            {
                var hopCtor = TypeDetails.Get(prop.PropertyType).ParameterlessConstructor;
                if (hopCtor is not null)
                {
                    stmts.Add(Expression.IfThen(
                        Expression.Equal(hopAccess, Expression.Constant(null, prop.PropertyType)),
                        Expression.Call(current, prop.SetMethod!, Expression.New(hopCtor))));
                }
            }
            current = hopAccess;
        }
        return Expression.Block(stmts);
    }

    private static Expression BuildPathAssignLeaf(ParameterExpression targetVar, PropertyInfo[] path, ParameterExpression candVar)
    {
        Expression current = targetVar;
        for (var i = 0; i < path.Length - 1; i++)
            current = Expression.Property(current, path[i]);
        return Expression.Call(current, path[^1].SetMethod!, candVar);
    }

    private static bool MayUsePlanForTarget(MapperConfiguration configuration, Type targetType) =>
        configuration.HasAnyPlanForOrDerived(targetType, targetType);

    private static Expression BuildNullSubstitutedConversion(
        MapperConfiguration configuration,
        Expression rawSourceExpr,
        MemberRule rule,
        Type destinationType,
        bool mayUsePlan,
        ParameterExpression depthParam,
        ParameterExpression contextParam,
        ParameterExpression atLimitVar,
        bool hasDepthLimit,
        bool allowNullCollections,
        bool allowNullDestinationValues,
        HashSet<Pair> inliningStack)
    {
        var subVal = rule.NullSubstituteValue;
        var srcType = rawSourceExpr.Type;

        if (!srcType.IsValueType || Nullable.GetUnderlyingType(srcType) is not null)
        {
            var underlying = Nullable.GetUnderlyingType(srcType);
            if (subVal is null || srcType.IsInstanceOfType(subVal) || (underlying is not null && underlying.IsInstanceOfType(subVal)))
            {
                var subExpr = Expression.Constant(subVal, srcType);
                var tmp = Expression.Variable(srcType, "nsrc");
                var substituted = Expression.Block(
                    [tmp],
                    Expression.Assign(tmp, rawSourceExpr),
                    Expression.Condition(
                        Expression.Equal(tmp, Expression.Constant(null, srcType)),
                        subExpr,
                        tmp));

                return BuildMemberConversionExpression(
                    configuration, substituted, rule.SourceType, destinationType,
                    rule.UsesRuntimeType, mayUsePlan, depthParam, contextParam,
                    atLimitVar, hasDepthLimit, allowNullCollections, allowNullDestinationValues, inliningStack);
            }

            // Substitute at destination type when the substitute already targets destinationType.
            var tmpSrc = Expression.Variable(srcType, "nsrc");
            var convertedNonNull = BuildMemberConversionExpression(
                configuration, tmpSrc, rule.SourceType, destinationType,
                rule.UsesRuntimeType, mayUsePlan, depthParam, contextParam,
                atLimitVar, hasDepthLimit, allowNullCollections, allowNullDestinationValues, inliningStack);
            var dstSubExpr = subVal is not null && destinationType.IsInstanceOfType(subVal)
                ? (Expression)Expression.Constant(subVal, destinationType)
                : Expression.Convert(Expression.Constant(subVal), destinationType);

            return Expression.Block(
                [tmpSrc],
                Expression.Assign(tmpSrc, rawSourceExpr),
                Expression.Condition(
                    Expression.Equal(tmpSrc, Expression.Constant(null, srcType)),
                    dstSubExpr,
                    convertedNonNull));
        }

        return BuildMemberConversionExpression(
            configuration, rawSourceExpr, rule.SourceType, destinationType,
            rule.UsesRuntimeType, mayUsePlan, depthParam, contextParam,
            atLimitVar, hasDepthLimit, allowNullCollections, allowNullDestinationValues, inliningStack);
    }

    private static Expression BuildCombinedPreConditionExpression(
        List<PreConditionSpec> preConditions,
        ParameterExpression sourceParam,
        ParameterExpression targetVar,
        ParameterExpression contextParam)
    {
        Expression? combined = null;
        foreach (var pre in preConditions)
        {
            Expression invoke = pre.Kind switch
            {
                PreConditionKind.Ctx => InvokeDelegateConverted(pre.Predicate, contextParam),
                PreConditionKind.Src => InvokeDelegateConverted(pre.Predicate, sourceParam),
                PreConditionKind.SrcCtx => InvokeDelegateConverted(pre.Predicate, sourceParam, contextParam),
                PreConditionKind.SrcDstCtx => InvokeDelegateConverted(pre.Predicate, sourceParam, targetVar, contextParam),
                _ => Expression.Constant(true)
            };
            combined = combined is null ? invoke : Expression.AndAlso(combined, invoke);
        }
        return combined ?? Expression.Constant(true);
    }

    private static Expression BuildCombinedConditionExpression(
        List<ConditionSpec> conditions,
        ParameterExpression sourceParam,
        ParameterExpression targetVar,
        ParameterExpression candVar,
        PropertyInfo targetProp,
        ParameterExpression contextParam)
    {
        Expression? combined = null;
        foreach (var cond in conditions)
        {
            Expression CastArg(Expression expr, Type expected) =>
                expr.Type == expected ? expr : Expression.Convert(expr, expected);

            Expression CurrentDest() =>
                targetProp.GetMethod is not null
                    ? CastArg(Expression.Property(targetVar, targetProp), cond.DeclaredMemberType)
                    : Expression.Default(cond.DeclaredMemberType);

            Expression invoke = cond.Kind switch
            {
                ConditionKind.Src => InvokeDelegateConverted(cond.Predicate, sourceParam),
                ConditionKind.SrcDst => InvokeDelegateConverted(cond.Predicate, sourceParam, targetVar),
                ConditionKind.SrcDstMember => InvokeDelegateConverted(
                    cond.Predicate,
                    sourceParam, targetVar, CastArg(candVar, cond.DeclaredMemberType)),
                ConditionKind.SrcDstMemberDestMember => InvokeDelegateConverted(
                    cond.Predicate,
                    sourceParam, targetVar, CastArg(candVar, cond.DeclaredMemberType), CurrentDest()),
                ConditionKind.SrcDstMemberDestMemberCtx => InvokeDelegateConverted(
                    cond.Predicate,
                    sourceParam, targetVar, CastArg(candVar, cond.DeclaredMemberType), CurrentDest(), contextParam),
                _ => Expression.Constant(true)
            };
            combined = combined is null ? invoke : Expression.AndAlso(combined, invoke);
        }
        return combined ?? Expression.Constant(true);
    }

    private static Expression BuildRawSourceExpression(
        Pair pair,
        MemberRule rule,
        ParameterExpression sourceParam,
        ParameterExpression targetVar,
        PropertyInfo targetProp,
        ParameterExpression contextParam)
    {
        if (rule.ConventionSource is { } srcProp)
            return Expression.Property(sourceParam, srcProp);

        if (rule.ProducerKind == MemberProducerKind.Expression && rule.SourceExpression is { } lambda)
        {
            var replaced = new ParameterReplaceVisitor(lambda.Parameters[0], sourceParam).Visit(lambda.Body)!;
            var nullSafe = new NullSafeExpressionRewriter(sourceParam).Visit(replaced)!;
            return nullSafe.Type == rule.SourceType ? nullSafe : Expression.Convert(nullSafe, rule.SourceType);
        }

        if (rule.ProducerKind == MemberProducerKind.ContextualDelegate && rule.TypedContextualResolver is { } typedResolver)
        {
            if (rule.ContextualResolverArity == 2)
            {
                var invoke2 = InvokeDelegateConverted(typedResolver, sourceParam, targetVar);
                return invoke2.Type == rule.SourceType ? invoke2 : Expression.Convert(invoke2, rule.SourceType);
            }

            var currentVal = targetProp.GetMethod is not null
                ? (Expression)Expression.Property(targetVar, targetProp)
                : Expression.Default(targetProp.PropertyType);

            if (rule.ContextualResolverArity == 3)
            {
                var invoke3 = InvokeDelegateConverted(typedResolver, sourceParam, targetVar, currentVal);
                return invoke3.Type == rule.SourceType ? invoke3 : Expression.Convert(invoke3, rule.SourceType);
            }

            var invoke4 = InvokeDelegateConverted(typedResolver, sourceParam, targetVar, currentVal, contextParam);
            return invoke4.Type == rule.SourceType ? invoke4 : Expression.Convert(invoke4, rule.SourceType);
        }

        if (rule.ProducerKind == MemberProducerKind.ValueResolver)
        {
            var resolverInterface = GetClosedInterface(
                rule.ResolverOrConverterInstance?.GetType() ?? rule.ResolverOrConverterType!,
                typeof(IValueResolver<,,>))
                ?? typeof(IValueResolver<,,>).MakeGenericType(pair.Source, pair.Destination, targetProp.PropertyType);
            var resolveMethod = resolverInterface.GetMethod(nameof(IValueResolver<object, object, object>.Resolve))!;
            var pTypes = resolveMethod.GetParameters();
            var instanceExpr = rule.ResolverOrConverterInstance is { } inst
                ? (Expression)Expression.Constant(inst, resolverInterface)
                : Expression.Convert(
                    Expression.Call(contextParam, CreateServiceTypeMethod, Expression.Constant(rule.ResolverOrConverterType!, typeof(Type))),
                    resolverInterface);
            var currentVal = targetProp.GetMethod is not null
                ? (Expression)Expression.Property(targetVar, targetProp)
                : Expression.Default(targetProp.PropertyType);
            return Expression.Call(
                instanceExpr,
                resolveMethod,
                ConvertIfNeeded(sourceParam, pTypes[0].ParameterType),
                ConvertIfNeeded(targetVar, pTypes[1].ParameterType),
                ConvertIfNeeded(currentVal, pTypes[2].ParameterType),
                contextParam);
        }

        if (rule.ProducerKind == MemberProducerKind.MemberValueResolver)
        {
            var srcMemberType = rule.SourceMemberType!;
            var resolverInterface = typeof(IMemberValueResolver<,,,>).MakeGenericType(pair.Source, pair.Destination, srcMemberType, targetProp.PropertyType);
            var resolveMethod = resolverInterface.GetMethod(nameof(IMemberValueResolver<object, object, object, object>.Resolve))!;
            var instanceExpr = rule.ResolverOrConverterInstance is { } inst
                ? (Expression)Expression.Constant(inst, resolverInterface)
                : Expression.Convert(
                    Expression.Call(contextParam, CreateServiceTypeMethod, Expression.Constant(rule.ResolverOrConverterType!, typeof(Type))),
                    resolverInterface);
            var srcExpr = new NullSafeExpressionRewriter(sourceParam).Visit(
                new ParameterReplaceVisitor(rule.SourceExpression!.Parameters[0], sourceParam).Visit(rule.SourceExpression.Body)!)!;
            if (srcExpr.Type != srcMemberType)
                srcExpr = Expression.Convert(srcExpr, srcMemberType);
            var currentVal = targetProp.GetMethod is not null
                ? (Expression)Expression.Property(targetVar, targetProp)
                : Expression.Default(targetProp.PropertyType);
            return Expression.Call(instanceExpr, resolveMethod, sourceParam, targetVar, srcExpr, currentVal, contextParam);
        }

        if (rule.ProducerKind == MemberProducerKind.ValueConverter)
        {
            var srcMemberType = rule.SourceMemberType!;
            var convInterface = typeof(IValueConverter<,>).MakeGenericType(srcMemberType, targetProp.PropertyType);
            var convertMethod = convInterface.GetMethod(nameof(IValueConverter<object, object>.Convert))!;
            var instanceExpr = rule.ResolverOrConverterInstance is { } inst
                ? (Expression)Expression.Constant(inst, convInterface)
                : Expression.Convert(
                    Expression.Call(contextParam, CreateServiceTypeMethod, Expression.Constant(rule.ResolverOrConverterType!, typeof(Type))),
                    convInterface);

            Expression srcMemberExpr;
            if (rule.SourceExpression is not null)
            {
                srcMemberExpr = new NullSafeExpressionRewriter(sourceParam).Visit(
                    new ParameterReplaceVisitor(rule.SourceExpression.Parameters[0], sourceParam).Visit(rule.SourceExpression.Body)!)!;
            }
            else
            {
                var prop = TypeDetails.Get(pair.Source).ReadablePropertyMap.TryGetValue(rule.SourceMemberName!, out var found)
                    ? found
                    : throw new AutoMapperConfigurationException($"Cannot find source property '{rule.SourceMemberName}' on {pair.Source.Name}.");
                srcMemberExpr = Expression.Property(sourceParam, prop);
            }

            if (srcMemberExpr.Type != srcMemberType)
                srcMemberExpr = Expression.Convert(srcMemberExpr, srcMemberType);

            return Expression.Call(instanceExpr, convertMethod, srcMemberExpr, contextParam);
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
        bool hasDepthLimit,
        bool allowNullCollections,
        bool allowNullDestinationValues,
        HashSet<Pair> inliningStack)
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
                if (CanInlineElementPlan(configuration, exactPlan!, inliningStack))
                {
                    var srcVar = Expression.Variable(declaredSourceType, "nsrc");
                    var depthVar = Expression.Variable(typeof(int), "ndepth");
                    var mappedExpr = BuildInlinedNewElementExpression(
                        configuration, exactPlan!, srcVar, depthVar, contextParam, inliningStack);

                    Expression? nullFallback = null;
                    if (!declaredSourceType.IsValueType || Nullable.GetUnderlyingType(declaredSourceType) is not null)
                    {
                        if (!allowNullDestinationValues && !declaredSourceType.IsValueType && !destinationType.IsValueType)
                        {
                            var dstCtor = TypeDetails.Get(destinationType).ParameterlessConstructor;
                            nullFallback = dstCtor is not null
                                ? (Expression)Expression.New(dstCtor)
                                : Expression.Constant(null, destinationType);
                        }
                        else
                        {
                            nullFallback = Expression.Default(destinationType);
                        }
                    }

                    var guardAndMap = Expression.Block(
                        [depthVar],
                        Expression.Assign(depthVar, nextDepth),
                        Expression.IfThen(
                            Expression.GreaterThan(depthVar, Expression.Constant(64)),
                            Expression.Call(ThrowDepthExceededMethod)),
                        mappedExpr);

                    if (nullFallback is not null)
                    {
                        return Expression.Block(
                            [srcVar],
                            Expression.Assign(srcVar, rawSourceExpr),
                            Expression.Condition(
                                Expression.Equal(srcVar, Expression.Constant(null, declaredSourceType)),
                                nullFallback,
                                guardAndMap));
                    }

                    return Expression.Block(
                        [srcVar],
                        Expression.Assign(srcVar, rawSourceExpr),
                        guardAndMap);
                }

                Expression callPlan = Expression.Call(
                    InvokePlanTypedMethod.MakeGenericMethod(declaredSourceType, destinationType),
                    Expression.Constant(exactPlan!),
                    rawSourceExpr,
                    Expression.Default(destinationType),
                    Expression.Constant(false),
                    nextDepth,
                    contextParam);

                if (!allowNullDestinationValues && !declaredSourceType.IsValueType && !destinationType.IsValueType)
                {
                    var dstCtor = TypeDetails.Get(destinationType).ParameterlessConstructor;
                    if (dstCtor is not null)
                    {
                        var tmpRes = Expression.Variable(destinationType, "nonNull");
                        callPlan = Expression.Block(
                            [tmpRes],
                            Expression.Assign(tmpRes, callPlan),
                            Expression.Condition(
                                Expression.Equal(tmpRes, Expression.Constant(null, destinationType)),
                                Expression.New(dstCtor),
                                tmpRes));
                    }
                }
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
                nextDepth, contextParam, atLimitVar, hasDepthLimit, allowNullCollections, inliningStack);
            if (collectionExpr is not null)
                return collectionExpr;
        }

        if (BuiltInConversions.TryBuildExpression(rawSourceExpr, declaredSourceType, destinationType) is { } builtIn)
        {
            if (!allowNullDestinationValues && destinationType == typeof(string) && !declaredSourceType.IsValueType)
            {
                var tmpStr = Expression.Variable(typeof(string), "nonNullStr");
                return Expression.Block(
                    [tmpStr],
                    Expression.Assign(tmpStr, builtIn),
                    Expression.Coalesce(tmpStr, Expression.Constant(string.Empty)));
            }
            return builtIn;
        }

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
        bool hasDepthLimit,
        bool allowNullCollections,
        HashSet<Pair> inliningStack)
    {
        var srcDetails = TypeDetails.Get(sourceType);
        var allowNull = Expression.Constant(allowNullCollections);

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
            return null;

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

        // Hoist element plan lookup directly outside the collection loop when a single non-polymorphic plan applies.
        var elemPair = new Pair(srcElem, dstElem);
        if (configuration.TryPlan(elemPair, out var directElemPlan) &&
            !configuration.HasPolymorphicSourcePlans(srcElem, dstElem))
        {
            if (dstDetails.CollectionKind is CollectionKind.Array or CollectionKind.List &&
                CanInlineElementPlan(configuration, directElemPlan!, inliningStack))
            {
                return BuildInlinedCollectionExpression(
                    configuration, rawSourceExpr, sourceType, destinationType, dstDetails,
                    srcElem, dstElem, directElemPlan!, nextDepth, contextParam,
                    atLimitVar, hasDepthLimit, allowNullCollections, inliningStack);
            }

            if (dstDetails.CollectionKind == CollectionKind.Array)
            {
                var m = typeof(CollectionKernels).GetMethod(nameof(CollectionKernels.MapToArrayWithPlan))!.MakeGenericMethod(srcElem, dstElem);
                return Expression.Call(m, effectiveSeq, Expression.Constant(directElemPlan), nextDepth, contextParam, allowNull);
            }
            if (dstDetails.CollectionKind == CollectionKind.List)
            {
                var m = typeof(CollectionKernels).GetMethod(nameof(CollectionKernels.MapToListWithPlan))!.MakeGenericMethod(srcElem, dstElem);
                var call = Expression.Call(m, effectiveSeq, Expression.Constant(directElemPlan), nextDepth, contextParam, allowNull);
                return call.Type == destinationType ? call : Expression.Convert(call, destinationType);
            }
            if (dstDetails.CollectionKind == CollectionKind.HashSet)
            {
                var m = typeof(CollectionKernels).GetMethod(nameof(CollectionKernels.MapToHashSetWithPlan))!.MakeGenericMethod(srcElem, dstElem);
                var call = Expression.Call(m, effectiveSeq, Expression.Constant(directElemPlan), nextDepth, contextParam, allowNull);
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

    private static bool IsProvablyNonThrowingBinding(MapperConfiguration configuration, MappingPlan plan, Binding binding)
    {
        if (binding.Rule is not { ProducerKind: MemberProducerKind.Convention, ConventionSource: { } srcProp } rule)
            return false;

        if (srcProp.GetMethod is not { } getter || !getter.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false))
            return false;

        if (binding.Target.SetMethod is not { } setter || !setter.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false))
            return false;

        if (rule.Conditions is { Count: > 0 } || rule.PreConditions is { Count: > 0 } || rule.HasNullSubstitute || rule.UsesRuntimeType)
            return false;

        if (!plan.AllowNullDestinationValues)
            return false;

        if (binding.MayUsePlan && configuration.HasAnyPlanForOrDerived(srcProp.PropertyType, binding.Target.PropertyType))
            return false;

        return srcProp.PropertyType == binding.Target.PropertyType ||
               binding.Target.PropertyType.IsAssignableFrom(srcProp.PropertyType) ||
               BuiltInConversions.IsProvablyNonThrowingWidening(srcProp.PropertyType, binding.Target.PropertyType);
    }

    private static bool CanUseMemberInitFastPath(MapperConfiguration configuration, MappingPlan plan)
    {
        if (plan.HasTypeConverter || plan.HasCustomConstruction || plan.ConstructorPlan is not null)
            return false;

        if (!plan.Pair.Destination.IsValueType && TypeDetails.Get(plan.Pair.Destination).ParameterlessConstructor is null)
            return false;

        if (plan.PathBindings.Length > 0 || plan.PreserveReferences || plan.DepthLimit > 0 || plan.HasConfiguredHooks)
            return false;

        foreach (var binding in plan.Bindings)
        {
            if (binding.CoveredByConstructor)
                continue;

            var rule = binding.Rule;
            if (rule is null || rule.IsIgnored || !rule.HasProducer)
                continue;

            if (!IsProvablyNonThrowingBinding(configuration, plan, binding))
                return false;
        }

        return true;
    }

    private static bool CanInlineElementPlan(MapperConfiguration configuration, MappingPlan elemPlan, HashSet<Pair> inliningStack)
    {
        if (inliningStack.Contains(elemPlan.Pair) || inliningStack.Count >= 2)
            return false;

        if (elemPlan.PreserveReferences || elemPlan.DepthLimit > 0 || elemPlan.HasTypeConverter || elemPlan.HasConfiguredHooks)
            return false;

        if (elemPlan.Bindings.Length + elemPlan.PathBindings.Length > 32)
            return false;

        return !configuration.HasPolymorphicSourcePlans(elemPlan.Pair.Source, elemPlan.Pair.Destination);
    }

    private static Expression BuildMemberInitFastPath(MappingPlan plan, Expression sourceExpr)
    {
        var ctor = TypeDetails.Get(plan.Pair.Destination).ParameterlessConstructor;
        var newExpr = ctor is not null ? Expression.New(ctor) : Expression.New(plan.Pair.Destination);
        var needsTemp = sourceExpr is not ParameterExpression;
        var srcVar = sourceExpr as ParameterExpression ?? Expression.Variable(plan.Pair.Source, "msrc");

        var memberBindings = new List<MemberBinding>(plan.Bindings.Length);
        foreach (var binding in plan.Bindings)
        {
            if (binding.CoveredByConstructor)
                continue;

            var rule = binding.Rule;
            if (rule is null || rule.IsIgnored || !rule.HasProducer)
                continue;

            Expression propExpr = Expression.Property(srcVar, rule.ConventionSource!);
            var targetType = binding.Target.PropertyType;
            Expression valExpr = propExpr.Type == targetType
                ? propExpr
                : BuiltInConversions.TryBuildExpression(propExpr, propExpr.Type, targetType)
                  ?? ConvertIfNeeded(propExpr, targetType);

            memberBindings.Add(Expression.Bind(binding.Target, valExpr));
        }

        var initExpr = Expression.MemberInit(newExpr, memberBindings);
        if (!needsTemp)
            return initExpr;

        return Expression.Block(
            [srcVar],
            Expression.Assign(srcVar, sourceExpr),
            initExpr);
    }

    private static Expression BuildInlinedNewElementExpression(
        MapperConfiguration configuration,
        MappingPlan elemPlan,
        Expression sourceExpr,
        Expression depthExpr,
        ParameterExpression contextParam,
        HashSet<Pair> inliningStack)
    {
        var added = inliningStack.Add(elemPlan.Pair);
        try
        {
            if (CanUseMemberInitFastPath(configuration, elemPlan))
                return BuildMemberInitFastPath(elemPlan, sourceExpr);

            var vars = new List<ParameterExpression>(4);
            var stmts = new List<Expression>();

            ParameterExpression srcVar;
            if (sourceExpr is ParameterExpression sp)
            {
                srcVar = sp;
            }
            else
            {
                srcVar = Expression.Variable(elemPlan.Pair.Source, "isrc");
                vars.Add(srcVar);
                stmts.Add(Expression.Assign(srcVar, sourceExpr));
            }

            ParameterExpression depthVar;
            if (depthExpr is ParameterExpression dp)
            {
                depthVar = dp;
            }
            else
            {
                depthVar = Expression.Variable(typeof(int), "idepth");
                vars.Add(depthVar);
                stmts.Add(Expression.Assign(depthVar, depthExpr));
            }

            var targetVar = Expression.Variable(elemPlan.Pair.Destination, "itgt");
            var dummyAtLimit = Expression.Parameter(typeof(bool), "iatLimit");
            vars.Add(targetVar);

            var constructNew = BuildConstructionExpression(configuration, elemPlan, elemPlan.Pair, srcVar, depthVar, contextParam, inliningStack);
            stmts.Add(Expression.Assign(targetVar, constructNew));

            foreach (var binding in elemPlan.Bindings)
            {
                if (binding.CoveredByConstructor)
                    continue;

                var rule = binding.Rule;
                if (rule is null || rule.IsIgnored || !rule.HasProducer)
                    continue;

                var targetProp = binding.Target;
                var memberStatements = BuildMemberAssignmentStatements(
                    configuration, elemPlan, elemPlan.Pair, rule, targetProp, binding.MayUsePlan,
                    srcVar, targetVar, depthVar, contextParam, dummyAtLimit, hasDepthLimit: false, inliningStack);

                if (IsProvablyNonThrowingBinding(configuration, elemPlan, binding))
                {
                    stmts.AddRange(memberStatements);
                }
                else
                {
                    var catchEx = Expression.Parameter(typeof(Exception), "ex");
                    var wrappedCatch = Expression.Catch(
                        catchEx,
                        Expression.Call(
                            ThrowMemberFailureMethod,
                            Expression.Constant(elemPlan.Pair),
                            Expression.Constant(targetProp.Name),
                            catchEx));

                    stmts.Add(Expression.TryCatch(Expression.Block(memberStatements), wrappedCatch));
                }
            }

            foreach (var pathBinding in elemPlan.PathBindings)
            {
                if (pathBinding.Rule.IsIgnored || !pathBinding.Rule.HasProducer)
                    continue;

                var pathBlock = BuildPathAssignmentBlock(
                    configuration, elemPlan, elemPlan.Pair, pathBinding,
                    srcVar, targetVar, depthVar, contextParam, dummyAtLimit, hasDepthLimit: false, inliningStack);

                var catchEx = Expression.Parameter(typeof(Exception), "ex");
                var wrappedCatch = Expression.Catch(
                    catchEx,
                    Expression.Call(
                        ThrowMemberFailureMethod,
                        Expression.Constant(elemPlan.Pair),
                        Expression.Constant(pathBinding.PathKey),
                        catchEx));

                stmts.Add(Expression.TryCatch(pathBlock, wrappedCatch));
            }

            stmts.Add(targetVar);
            return Expression.Block(vars, stmts);
        }
        finally
        {
            if (added)
                inliningStack.Remove(elemPlan.Pair);
        }
    }

    private static Expression BuildInlinedCollectionExpression(
        MapperConfiguration configuration,
        Expression rawSourceExpr,
        Type sourceType,
        Type destinationType,
        TypeDetails dstDetails,
        Type srcElem,
        Type dstElem,
        MappingPlan directElemPlan,
        Expression nextDepth,
        ParameterExpression contextParam,
        ParameterExpression atLimitVar,
        bool hasDepthLimit,
        bool allowNullCollections,
        HashSet<Pair> inliningStack)
    {
        var isDestArray = dstDetails.CollectionKind == CollectionKind.Array;
        var emptyExpr = isDestArray
            ? ConvertIfNeeded(Expression.Constant(Array.CreateInstance(dstElem, 0), dstElem.MakeArrayType()), destinationType)
            : ConvertIfNeeded(Expression.New(typeof(List<>).MakeGenericType(dstElem)), destinationType);
        var nullResult = allowNullCollections
            ? (Expression)Expression.Constant(null, destinationType)
            : emptyExpr;

        var srcVar = Expression.Variable(sourceType, "csrc");
        var loopDepthVar = Expression.Variable(typeof(int), "cdepth");
        var resultVar = Expression.Variable(destinationType, "cres");
        var srcListType = typeof(List<>).MakeGenericType(srcElem);
        var srcArrayType = srcElem.MakeArrayType();

        Expression computeResult;
        if (sourceType == srcListType)
        {
            computeResult = BuildInlinedIndexedCollectionLoop(
                configuration, srcVar, isSourceArray: false, isDestArray,
                destinationType, srcElem, dstElem, directElemPlan, loopDepthVar, contextParam, emptyExpr, inliningStack);
        }
        else if (sourceType == srcArrayType)
        {
            computeResult = BuildInlinedIndexedCollectionLoop(
                configuration, srcVar, isSourceArray: true, isDestArray,
                destinationType, srcElem, dstElem, directElemPlan, loopDepthVar, contextParam, emptyExpr, inliningStack);
        }
        else
        {
            var seqType = typeof(IEnumerable<>).MakeGenericType(srcElem);
            var typedSeq = seqType.IsAssignableFrom(sourceType)
                ? (Expression)srcVar
                : Expression.TypeAs(srcVar, seqType);

            var kernelName = isDestArray
                ? nameof(CollectionKernels.MapToArrayWithPlan)
                : nameof(CollectionKernels.MapToListWithPlan);
            var kernelCall = ConvertIfNeeded(
                Expression.Call(
                    typeof(CollectionKernels).GetMethod(kernelName)!.MakeGenericMethod(srcElem, dstElem),
                    typedSeq,
                    Expression.Constant(directElemPlan),
                    loopDepthVar,
                    contextParam,
                    Expression.Constant(allowNullCollections)),
                destinationType);

            var listVar = Expression.Variable(srcListType, "slist");
            var arrVar = Expression.Variable(srcArrayType, "sarr");
            var listBranch = Expression.Block(
                [listVar],
                Expression.Assign(listVar, Expression.Convert(srcVar, srcListType)),
                BuildInlinedIndexedCollectionLoop(
                    configuration, listVar, isSourceArray: false, isDestArray,
                    destinationType, srcElem, dstElem, directElemPlan, loopDepthVar, contextParam, emptyExpr, inliningStack));
            var arrBranch = Expression.Block(
                [arrVar],
                Expression.Assign(arrVar, Expression.Convert(srcVar, srcArrayType)),
                BuildInlinedIndexedCollectionLoop(
                    configuration, arrVar, isSourceArray: true, isDestArray,
                    destinationType, srcElem, dstElem, directElemPlan, loopDepthVar, contextParam, emptyExpr, inliningStack));

            computeResult = Expression.Condition(
                Expression.TypeIs(srcVar, srcListType),
                listBranch,
                Expression.Condition(
                    Expression.TypeIs(srcVar, srcArrayType),
                    arrBranch,
                    kernelCall));
        }

        Expression? skipCond = null;
        if (!sourceType.IsValueType)
            skipCond = Expression.Equal(srcVar, Expression.Constant(null, sourceType));

        if (hasDepthLimit && dstDetails.CollectionKind != CollectionKind.Array)
        {
            skipCond = skipCond is null
                ? atLimitVar
                : Expression.OrElse(skipCond, atLimitVar);
        }

        var mapBlock = Expression.Block(
            [loopDepthVar],
            Expression.Assign(loopDepthVar, nextDepth),
            Expression.IfThen(
                Expression.GreaterThan(loopDepthVar, Expression.Constant(64)),
                Expression.Call(ThrowDepthExceededMethod)),
            Expression.Assign(resultVar, computeResult));

        var stmts = new List<Expression>(3)
        {
            Expression.Assign(srcVar, rawSourceExpr),
            skipCond is null
                ? mapBlock
                : Expression.IfThenElse(
                    skipCond,
                    Expression.Assign(resultVar, nullResult),
                    mapBlock),
            resultVar
        };

        return Expression.Block([srcVar, resultVar], stmts);
    }

    private static Expression BuildInlinedIndexedCollectionLoop(
        MapperConfiguration configuration,
        ParameterExpression typedSourceVar,
        bool isSourceArray,
        bool isDestArray,
        Type destinationType,
        Type srcElem,
        Type dstElem,
        MappingPlan directElemPlan,
        ParameterExpression loopDepthVar,
        ParameterExpression contextParam,
        Expression emptyExpr,
        HashSet<Pair> inliningStack)
    {
        var countVar = Expression.Variable(typeof(int), "cnt");
        var idxVar = Expression.Variable(typeof(int), "i");
        var itemVar = Expression.Variable(srcElem, "item");
        var breakLabel = Expression.Label("loopEnd");

        Expression countExpr;
        Expression readItemExpr;
        if (isSourceArray)
        {
            countExpr = Expression.ArrayLength(typedSourceVar);
            readItemExpr = Expression.ArrayIndex(typedSourceVar, idxVar);
        }
        else
        {
            var srcListType = typeof(List<>).MakeGenericType(srcElem);
            countExpr = Expression.Property(typedSourceVar, srcListType.GetProperty(nameof(List<int>.Count))!);
            readItemExpr = Expression.Call(typedSourceVar, srcListType.GetProperty("Item")!.GetMethod!, idxVar);
        }

        var mappedExpr = BuildInlinedNewElementExpression(
            configuration, directElemPlan, itemVar, loopDepthVar, contextParam, inliningStack);

        if (!srcElem.IsValueType || Nullable.GetUnderlyingType(srcElem) is not null)
        {
            mappedExpr = Expression.Condition(
                Expression.Equal(itemVar, Expression.Constant(null, srcElem)),
                Expression.Default(dstElem),
                mappedExpr);
        }

        if (isDestArray)
        {
            var dstArrType = dstElem.MakeArrayType();
            var dstArrVar = Expression.Variable(dstArrType, "darr");
            var retLabel = Expression.Label(destinationType);

            var body = Expression.Block(
                [countVar, dstArrVar, idxVar, itemVar],
                Expression.Assign(countVar, countExpr),
                Expression.IfThen(
                    Expression.Equal(countVar, Expression.Constant(0)),
                    Expression.Return(retLabel, emptyExpr)),
                Expression.Assign(dstArrVar, Expression.NewArrayBounds(dstElem, countVar)),
                Expression.Assign(idxVar, Expression.Constant(0)),
                Expression.Loop(
                    Expression.IfThenElse(
                        Expression.LessThan(idxVar, Expression.ArrayLength(dstArrVar)),
                        Expression.Block(
                            Expression.Assign(itemVar, readItemExpr),
                            Expression.Assign(Expression.ArrayAccess(dstArrVar, idxVar), mappedExpr),
                            Expression.PreIncrementAssign(idxVar)),
                        Expression.Break(breakLabel)),
                    breakLabel),
                Expression.Label(retLabel, ConvertIfNeeded(dstArrVar, destinationType)));

            return body;
        }

        var dstListType = typeof(List<>).MakeGenericType(dstElem);
        var listCtor = dstListType.GetConstructor([typeof(int)])!;
        var addMethod = dstListType.GetMethod(nameof(List<int>.Add), [dstElem])!;
        var dstListVar = Expression.Variable(dstListType, "dlist");

        return Expression.Block(
            [countVar, dstListVar, idxVar, itemVar],
            Expression.Assign(countVar, countExpr),
            Expression.Assign(dstListVar, Expression.New(listCtor, countVar)),
            Expression.Assign(idxVar, Expression.Constant(0)),
            Expression.Loop(
                Expression.IfThenElse(
                    Expression.LessThan(idxVar, countVar),
                    Expression.Block(
                        Expression.Assign(itemVar, readItemExpr),
                        Expression.Call(dstListVar, addMethod, mappedExpr),
                        Expression.PreIncrementAssign(idxVar)),
                    Expression.Break(breakLabel)),
                breakLabel),
            ConvertIfNeeded(dstListVar, destinationType));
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

    private static Expression ConvertIfNeeded(Expression expr, Type targetType) =>
        expr.Type == targetType ? expr : Expression.Convert(expr, targetType);

    private static Expression InvokeDelegateConverted(Delegate del, params Expression[] args)
    {
        var pInfos = del.GetType().GetMethod("Invoke")!.GetParameters();
        var converted = new Expression[args.Length];
        for (var i = 0; i < args.Length; i++)
            converted[i] = ConvertIfNeeded(args[i], pInfos[i].ParameterType);
        return Expression.Invoke(Expression.Constant(del), converted);
    }

    private static Type GetActionInterface(Type serviceType, Pair pair) =>
        GetClosedInterface(serviceType, typeof(IMappingAction<,>))
        ?? typeof(IMappingAction<,>).MakeGenericType(pair.Source, pair.Destination);

    private static Type? GetClosedInterface(Type type, Type openGenericInterface)
    {
        foreach (var iface in type.GetInterfaces())
        {
            if (iface.IsGenericType && iface.GetGenericTypeDefinition() == openGenericInterface)
                return iface;
        }
        return null;
    }

    public static TDestination ThrowMissingConstructor<TDestination>() =>
        throw new AutoMapperMappingException($"Cannot construct {typeof(TDestination).Name}; provide a public parameterless constructor.");

    public static TDestination ThrowConstructorError<TDestination>(string message) =>
        throw new AutoMapperMappingException(message);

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
