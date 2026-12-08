using System.Reflection;

namespace MapearAuto.Internal;

internal readonly record struct TypePair(Type SourceType, Type DestinationType);

internal interface ITypeMapDefinition
{
    TypeMap Build();
}

internal sealed class TypeMap
{
    private readonly Func<object, object>? _constructor;
    private readonly ConstructorInfo? _defaultConstructor;

    public TypeMap(
        Type sourceType,
        Type destinationType,
        IReadOnlyList<MemberMap> memberMaps,
        IReadOnlyList<string> unmappedMembers,
        Func<object, object?, object?>? converter,
        Func<object, object>? constructor,
        Action<object, object>? beforeMap,
        Action<object, object>? afterMap)
    {
        SourceType = sourceType;
        DestinationType = destinationType;
        MemberMaps = memberMaps;
        UnmappedMembers = unmappedMembers;
        Converter = converter;
        BeforeMap = beforeMap;
        AfterMap = afterMap;
        _constructor = constructor;

        if (!destinationType.IsAbstract && !destinationType.IsInterface && !destinationType.IsValueType)
        {
            _defaultConstructor = destinationType.GetConstructor(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, Type.EmptyTypes);
        }
    }

    public Type SourceType { get; }

    public Type DestinationType { get; }

    public TypePair Pair => new(SourceType, DestinationType);

    public IReadOnlyList<MemberMap> MemberMaps { get; }

    public IReadOnlyList<string> UnmappedMembers { get; }

    public Func<object, object?, object?>? Converter { get; }

    public Action<object, object>? BeforeMap { get; }

    public Action<object, object>? AfterMap { get; }

    public bool HasConverter => Converter is not null;

    public bool CanCreateDestination =>
        _constructor is not null || _defaultConstructor is not null || DestinationType.IsValueType;

    public object CreateDestination(object source)
    {
        if (_constructor is not null)
            return _constructor(source);

        if (_defaultConstructor is not null)
            return _defaultConstructor.Invoke(null);

        if (DestinationType.IsValueType)
            return Activator.CreateInstance(DestinationType)!;

        throw new MapearAutoException(
            $"Não foi possível criar uma instância de {DestinationType.FullName}: o tipo não possui construtor sem parâmetros. Use ConstructUsing ou ConvertUsing.");
    }
}

internal sealed class MemberMap
{
    public MemberMap(
        PropertyInfo destinationProperty,
        Type sourceValueType,
        Func<object, object?> getSourceValue)
    {
        DestinationProperty = destinationProperty;
        SourceValueType = sourceValueType;
        GetSourceValue = getSourceValue;
        UseDestinationValue = destinationProperty.GetMethod is { IsPublic: true }
            && !destinationProperty.PropertyType.IsValueType
            && destinationProperty.PropertyType != typeof(string);
    }

    public PropertyInfo DestinationProperty { get; }

    public string Name => DestinationProperty.Name;

    public Type DestinationType => DestinationProperty.PropertyType;

    public Type SourceValueType { get; }

    public Func<object, object?> GetSourceValue { get; }

    public bool UseDestinationValue { get; }
}
