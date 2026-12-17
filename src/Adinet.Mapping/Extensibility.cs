using System.Linq.Expressions;

namespace AutoMapper
{
    /// <summary>Specifies which member list is validated during <see cref="IConfigurationProvider.AssertConfigurationIsValid"/>.</summary>
    public enum MemberList
    {
        /// <summary>Check that all destination members are mapped.</summary>
        Destination = 0,
        /// <summary>Check that all source members are mapped.</summary>
        Source = 1,
        /// <summary>Skip unmapped member validation.</summary>
        None = 2
    }

    /// <summary>Resolves a destination member value from a source and destination object.</summary>
    public interface IValueResolver<in TSource, in TDestination, TDestMember>
    {
        /// <summary>Resolves the destination member value.</summary>
        TDestMember Resolve(TSource source, TDestination destination, TDestMember destMember, ResolutionContext context);
    }

    /// <summary>Resolves a destination member value from a specific source member.</summary>
    public interface IMemberValueResolver<in TSource, in TDestination, in TSourceMember, TDestMember>
    {
        /// <summary>Resolves the destination member value.</summary>
        TDestMember Resolve(TSource source, TDestination destination, TSourceMember sourceMember, TDestMember destMember, ResolutionContext context);
    }

    /// <summary>Converts a source member value into a destination member value.</summary>
    public interface IValueConverter<in TSourceMember, out TDestinationMember>
    {
        /// <summary>Converts <paramref name="sourceMember"/> into <typeparamref name="TDestinationMember"/>.</summary>
        TDestinationMember Convert(TSourceMember sourceMember, ResolutionContext context);
    }

    /// <summary>Converts a <typeparamref name="TSource"/> instance into a <typeparamref name="TDestination"/> instance.</summary>
    public interface ITypeConverter<in TSource, TDestination>
    {
        /// <summary>Performs conversion from <paramref name="source"/> to <typeparamref name="TDestination"/>.</summary>
        TDestination Convert(TSource source, TDestination destination, ResolutionContext context);
    }

    /// <summary>Custom action executed before or after mapping.</summary>
    public interface IMappingAction<in TSource, in TDestination>
    {
        /// <summary>Executes the mapping action.</summary>
        void Process(TSource source, TDestination destination, ResolutionContext context);
    }
}

namespace AutoMapper.Configuration
{
    /// <summary>Parameters passed to a path condition predicate.</summary>
    public readonly record struct ConditionParameters<TSource, TDestination, TMember>(
        TSource Source,
        TDestination Destination,
        TMember SourceMember,
        TMember DestinationMember,
        ResolutionContext Context);

    /// <summary>Configures a constructor parameter mapping.</summary>
    public interface ICtorParamConfigurationExpression<TSource>
    {
        /// <summary>Maps the constructor parameter from a source expression.</summary>
        void MapFrom<TMember>(Expression<Func<TSource, TMember>> source);

        /// <summary>Maps the constructor parameter from a contextual delegate.</summary>
        void MapFrom<TMember>(Func<TSource, ResolutionContext, TMember> resolver);
    }

    /// <summary>Configures a nested destination path mapping via <c>ForPath</c>.</summary>
    public interface IPathConfigurationExpression<TSource, TDestination, TMember>
    {
        /// <summary>Maps the destination path from a source expression.</summary>
        void MapFrom<TSourceMember>(Expression<Func<TSource, TSourceMember>> source);

        /// <summary>Ignores the destination path.</summary>
        void Ignore();

        /// <summary>Applies a condition predicate before assigning the destination path.</summary>
        void Condition(Func<ConditionParameters<TSource, TDestination, TMember>, bool> condition);
    }

    /// <summary>Configures a source member for <see cref="MemberList.Source"/> validation.</summary>
    public interface ISourceMemberConfigurationExpression
    {
        /// <summary>Skips validation for this source member.</summary>
        void DoNotValidate();

        /// <summary>Ignores this source member during <see cref="MemberList.Source"/> validation.</summary>
        void Ignore() => DoNotValidate();
    }
}
