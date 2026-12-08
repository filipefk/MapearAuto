using System.Linq.Expressions;
using System.Reflection;

namespace MapearAuto.Internal;

internal sealed class MappingExpression<TSource, TDestination> : IMappingExpression<TSource, TDestination>, ITypeMapDefinition
{
    private readonly Dictionary<string, MemberConfiguration> _members = new(StringComparer.Ordinal);
    private Func<object, object?, object?>? _converter;
    private Func<object, object>? _constructor;
    private Action<object, object>? _beforeMap;
    private Action<object, object>? _afterMap;

    public IMappingExpression<TSource, TDestination> ForMember<TMember>(
        Expression<Func<TDestination, TMember>> destinationMember,
        Action<IMemberConfigurationExpression<TSource, TDestination, TMember>> memberOptions)
    {
        ArgumentNullException.ThrowIfNull(destinationMember);
        ArgumentNullException.ThrowIfNull(memberOptions);

        var memberName = GetDestinationMemberName(destinationMember);
        var configuration = new MemberConfigurationExpression<TSource, TDestination, TMember>();
        memberOptions(configuration);
        _members[memberName] = configuration.Configuration;

        return this;
    }

    public IMappingExpression<TSource, TDestination> ConstructUsing(Func<TSource, TDestination> constructor)
    {
        ArgumentNullException.ThrowIfNull(constructor);
        _constructor = source => constructor((TSource)source)!;
        return this;
    }

    public IMappingExpression<TSource, TDestination> BeforeMap(Action<TSource, TDestination> beforeFunction)
    {
        ArgumentNullException.ThrowIfNull(beforeFunction);
        _beforeMap += (source, destination) => beforeFunction((TSource)source, (TDestination)destination);
        return this;
    }

    public IMappingExpression<TSource, TDestination> AfterMap(Action<TSource, TDestination> afterFunction)
    {
        ArgumentNullException.ThrowIfNull(afterFunction);
        _afterMap += (source, destination) => afterFunction((TSource)source, (TDestination)destination);
        return this;
    }

    public void ConvertUsing(Func<TSource, TDestination> converter)
    {
        ArgumentNullException.ThrowIfNull(converter);
        _converter = (source, _) => converter((TSource)source);
    }

    public void ConvertUsing(Func<TSource, TDestination, TDestination> converter)
    {
        ArgumentNullException.ThrowIfNull(converter);
        _converter = (source, destination) => converter((TSource)source, destination is null ? default! : (TDestination)destination);
    }

    public TypeMap Build()
    {
        var memberMaps = new List<MemberMap>();
        var unmappedMembers = new List<string>();

        if (_converter is null)
        {
            var writableProperties = TypeHelper.GetWritableProperties(typeof(TDestination));

            foreach (var memberName in _members.Keys)
            {
                if (!_members[memberName].Ignored && writableProperties.All(property => property.Name != memberName))
                {
                    throw new MapearAutoConfigurationException(
                        $"{typeof(TSource).Name} -> {typeof(TDestination).Name}: o membro '{memberName}' configurado em ForMember não possui setter público.");
                }
            }

            foreach (var property in writableProperties)
            {
                if (_members.TryGetValue(property.Name, out var configuration))
                {
                    if (configuration.Ignored)
                        continue;

                    if (configuration.ValueResolver is not null)
                    {
                        memberMaps.Add(new MemberMap(property, configuration.SourceValueType!, configuration.ValueResolver));
                        continue;
                    }
                }

                var sourceChain = TypeHelper.FindSourceMemberChain(typeof(TSource), property.Name);
                if (sourceChain is null)
                {
                    unmappedMembers.Add(property.Name);
                    continue;
                }

                memberMaps.Add(new MemberMap(property, TypeHelper.GetMemberType(sourceChain[^1]), CreateChainGetter(sourceChain)));
            }
        }

        return new TypeMap(
            typeof(TSource),
            typeof(TDestination),
            memberMaps,
            unmappedMembers,
            _converter,
            _constructor,
            _beforeMap,
            _afterMap);
    }

    private static Func<object, object?> CreateChainGetter(IReadOnlyList<MemberInfo> chain)
    {
        if (chain.Count == 1)
        {
            var member = chain[0];
            return source => TypeHelper.GetMemberValue(member, source);
        }

        return source =>
        {
            object? value = source;
            foreach (var member in chain)
            {
                if (value is null)
                    return null;

                value = TypeHelper.GetMemberValue(member, value);
            }

            return value;
        };
    }

    private static string GetDestinationMemberName(LambdaExpression expression)
    {
        var body = expression.Body;
        if (body is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } unary)
            body = unary.Operand;

        if (body is MemberExpression { Expression: ParameterExpression, Member: PropertyInfo property })
            return property.Name;

        throw new ArgumentException(
            $"A expressão '{expression}' deve apontar para uma propriedade de primeiro nível do tipo de destino {typeof(TDestination).Name}.",
            nameof(expression));
    }
}

internal sealed class MemberConfiguration
{
    public bool Ignored { get; set; }

    public Type? SourceValueType { get; set; }

    public Func<object, object?>? ValueResolver { get; set; }
}

internal sealed class MemberConfigurationExpression<TSource, TDestination, TMember> : IMemberConfigurationExpression<TSource, TDestination, TMember>
{
    public MemberConfiguration Configuration { get; } = new();

    public void Ignore()
    {
        Configuration.Ignored = true;
        Configuration.ValueResolver = null;
        Configuration.SourceValueType = null;
    }

    public void MapFrom<TSourceMember>(Expression<Func<TSource, TSourceMember>> mapExpression)
    {
        ArgumentNullException.ThrowIfNull(mapExpression);

        var compiled = new Lazy<Func<TSource, TSourceMember>>(mapExpression.Compile, LazyThreadSafetyMode.ExecutionAndPublication);

        Configuration.Ignored = false;
        Configuration.SourceValueType = typeof(TSourceMember);
        Configuration.ValueResolver = source =>
        {
            // Mesmo comportamento do AutoMapper: referências nulas dentro do MapFrom resultam no valor padrão.
            try
            {
                return compiled.Value((TSource)source);
            }
            catch (NullReferenceException)
            {
                return null;
            }
            catch (ArgumentNullException)
            {
                return null;
            }
        };
    }
}
