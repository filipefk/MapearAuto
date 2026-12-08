using MapearAuto.Internal;
using System.Collections;

namespace MapearAuto;

public sealed class Mapper : IMapper
{
    public Mapper(MapperConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ConfigurationProvider = configuration;
    }

    public MapperConfiguration ConfigurationProvider { get; }

    public TDestination Map<TDestination>(object? source)
        => (TDestination)MapCore(source, null, typeof(TDestination))!;

    public TDestination Map<TSource, TDestination>(TSource source)
        => (TDestination)MapCore(source, null, typeof(TDestination))!;

    public TDestination Map<TSource, TDestination>(TSource source, TDestination destination)
        => (TDestination)MapCore(source, destination, typeof(TDestination))!;

    public object? Map(object? source, Type sourceType, Type destinationType)
    {
        ArgumentNullException.ThrowIfNull(destinationType);
        return MapCore(source, null, destinationType);
    }

    public object? Map(object? source, object? destination, Type sourceType, Type destinationType)
    {
        ArgumentNullException.ThrowIfNull(destinationType);
        return MapCore(source, destination, destinationType);
    }

    private object? MapCore(object? source, object? destination, Type destinationType)
    {
        if (source is null)
            return MapNull(destination, destinationType);

        var sourceType = source.GetType();

        var typeMap = ConfigurationProvider.FindTypeMap(sourceType, destinationType);
        if (typeMap is not null)
            return MapWithTypeMap(typeMap, source, destination);

        if (TypeHelper.IsCollection(destinationType) && source is IEnumerable enumerable)
            return MapCollection(enumerable, destination, destinationType);

        if (TypeConversion.TryConvert(source, destinationType, out var converted))
            return converted;

        throw new MapearAutoException(
            $"Mapeamento não configurado de {sourceType.FullName} para {destinationType.FullName}. Use CreateMap<{sourceType.Name}, {destinationType.Name}>().");
    }

    private object? MapWithTypeMap(TypeMap typeMap, object source, object? destination)
    {
        if (typeMap.Converter is not null)
        {
            try
            {
                return typeMap.Converter(source, destination);
            }
            catch (Exception exception) when (exception is not MapearAutoException)
            {
                throw new MapearAutoException(
                    $"Erro no ConvertUsing de {typeMap.SourceType.Name} para {typeMap.DestinationType.Name}.", exception);
            }
        }

        destination ??= typeMap.CreateDestination(source);

        typeMap.BeforeMap?.Invoke(source, destination);

        foreach (var memberMap in typeMap.MemberMaps)
        {
            try
            {
                var value = memberMap.GetSourceValue(source);
                var currentValue = memberMap.UseDestinationValue ? memberMap.DestinationProperty.GetValue(destination) : null;

                if (currentValue is not null && ReferenceEquals(currentValue, value))
                    currentValue = null;

                var mapped = MapCore(value, currentValue, memberMap.DestinationType);
                memberMap.DestinationProperty.SetValue(destination, mapped);
            }
            catch (Exception exception) when (exception is not MapearAutoException)
            {
                throw new MapearAutoException(
                    $"Erro ao mapear o membro '{memberMap.Name}' de {typeMap.SourceType.Name} para {typeMap.DestinationType.Name}.", exception);
            }
        }

        typeMap.AfterMap?.Invoke(source, destination);

        return destination;
    }

    private object MapCollection(IEnumerable source, object? destination, Type destinationType)
    {
        var elementType = TypeHelper.GetElementType(destinationType);

        if (destinationType.IsArray)
        {
            var items = new List<object?>();
            foreach (var item in source)
                items.Add(MapCore(item, null, elementType));

            var array = Array.CreateInstance(elementType, items.Count);
            for (var index = 0; index < items.Count; index++)
                array.SetValue(items[index], index);

            return array;
        }

        var accessor = TypeHelper.GetCollectionAccessor(elementType);

        object collection;
        if (destination is not null && !ReferenceEquals(destination, source) && accessor.CanWrite(destination))
        {
            accessor.Clear(destination);
            collection = destination;
        }
        else
        {
            collection = TypeHelper.CreateCollection(destinationType, elementType);
        }

        foreach (var item in source)
            accessor.Add(collection, MapCore(item, null, elementType));

        return collection;
    }

    private static object? MapNull(object? destination, Type destinationType)
    {
        if (TypeHelper.IsCollection(destinationType) && !destinationType.IsArray)
        {
            var elementType = TypeHelper.GetElementType(destinationType);
            var accessor = TypeHelper.GetCollectionAccessor(elementType);

            if (destination is not null && accessor.CanWrite(destination))
            {
                accessor.Clear(destination);
                return destination;
            }

            return TypeHelper.CreateCollection(destinationType, elementType);
        }

        if (destinationType.IsArray)
            return Array.CreateInstance(destinationType.GetElementType()!, 0);

        return destinationType.IsValueType && Nullable.GetUnderlyingType(destinationType) is null
            ? Activator.CreateInstance(destinationType)
            : null;
    }
}
