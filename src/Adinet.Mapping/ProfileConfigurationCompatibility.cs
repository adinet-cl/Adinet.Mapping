namespace AutoMapper.Internal;

public interface IProfileExpressionInternal
{
    void ForAllMaps(Action<TypeMap, IMappingExpression> configuration);
}
