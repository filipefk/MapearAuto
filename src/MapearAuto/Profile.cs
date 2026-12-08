using MapearAuto.Internal;

namespace MapearAuto;

public abstract class Profile
{
    private readonly List<ITypeMapDefinition> _definitions = [];

    internal IReadOnlyList<ITypeMapDefinition> Definitions => _definitions;

    public IMappingExpression<TSource, TDestination> CreateMap<TSource, TDestination>()
    {
        var expression = new MappingExpression<TSource, TDestination>();
        _definitions.Add(expression);
        return expression;
    }
}
