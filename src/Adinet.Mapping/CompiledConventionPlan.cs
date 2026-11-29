using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using static AutoMapper.MapperConfiguration;

namespace AutoMapper;

internal static class CompiledConventionPlan
{
    public static Lazy<Action<object, object, Pair>>? TryCreate(Pair pair, Binding[] bindings)
    {
        if (!RuntimeFeature.IsDynamicCodeSupported || !RuntimeFeature.IsDynamicCodeCompiled ||
            !pair.Source.IsClass || !pair.Destination.IsClass ||
            !pair.Source.IsVisible || !pair.Destination.IsVisible || bindings.Length == 0)
            return null;

        foreach (var binding in bindings)
        {
            var target = binding.Target;
            if (binding.Rule?.ConventionSource is not { } source ||
                binding.MayUsePlan || binding.CollectionElement is not null ||
                source.GetMethod?.ReturnType != target.PropertyType ||
                !IsScalar(target.PropertyType))
                return null;
        }

        // Compile once on first use, rather than charging every map at configuration time.
        return new(() => Compile(pair, bindings));
    }

    private static bool IsScalar(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal) ||
            type == typeof(Guid) || type == typeof(DateTime) || type == typeof(DateTimeOffset) ||
            type == typeof(TimeSpan) || type == typeof(DateOnly) || type == typeof(TimeOnly);
    }

    private static Action<object, object, Pair> Compile(Pair pair, Binding[] bindings)
    {
        var source = Expression.Parameter(typeof(object), "source");
        var destination = Expression.Parameter(typeof(object), "destination");
        var runtimePair = Expression.Parameter(typeof(Pair), "pair");
        var typedSource = Expression.Variable(pair.Source, "typedSource");
        var typedDestination = Expression.Variable(pair.Destination, "typedDestination");
        var statements = new List<Expression>(bindings.Length + 2)
        {
            Expression.Assign(typedSource, Expression.Convert(source, pair.Source)),
            Expression.Assign(typedDestination, Expression.Convert(destination, pair.Destination))
        };

        foreach (var binding in bindings)
        {
            var getter = Expression.Property(typedSource, binding.Rule!.ConventionSource!);
            var setter = Expression.Call(typedDestination, binding.Target.SetMethod!, getter);
            var error = Expression.Parameter(typeof(Exception));
            statements.Add(Expression.TryCatch(setter, Expression.Catch(error,
                Expression.Call(typeof(CompiledConventionPlan), nameof(ThrowMemberFailure), null,
                    runtimePair, Expression.Constant(binding.Target.Name), error))));
        }

        var body = Expression.Block([typedSource, typedDestination], statements);
        return Expression.Lambda<Action<object, object, Pair>>(body, source, destination, runtimePair).Compile();
    }

    public static void ThrowMemberFailure(Pair pair, string member, Exception error)
    {
        // Match the exception chain emitted by PropertyInfo.GetValue/SetValue.
        var invocation = new TargetInvocationException(error);
        throw new AutoMapperMappingException($"Cannot map {pair}.{member}: {invocation.Message}", invocation);
    }
}
