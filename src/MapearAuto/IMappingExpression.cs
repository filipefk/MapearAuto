using System.Linq.Expressions;

namespace MapearAuto;

public interface IMappingExpression<TSource, TDestination>
{
    IMappingExpression<TSource, TDestination> ForMember<TMember>(
        Expression<Func<TDestination, TMember>> destinationMember,
        Action<IMemberConfigurationExpression<TSource, TDestination, TMember>> memberOptions);

    IMappingExpression<TSource, TDestination> ConstructUsing(Func<TSource, TDestination> constructor);

    IMappingExpression<TSource, TDestination> BeforeMap(Action<TSource, TDestination> beforeFunction);

    IMappingExpression<TSource, TDestination> AfterMap(Action<TSource, TDestination> afterFunction);

    void ConvertUsing(Func<TSource, TDestination> converter);

    void ConvertUsing(Func<TSource, TDestination, TDestination> converter);
}

public interface IMemberConfigurationExpression<TSource, TDestination, TMember>
{
    void Ignore();

    void MapFrom<TSourceMember>(Expression<Func<TSource, TSourceMember>> mapExpression);
}
