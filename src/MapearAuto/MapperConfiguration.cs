using MapearAuto.Internal;
using System.Collections.Concurrent;
using System.Reflection;
using System.Text;

namespace MapearAuto;

public interface IMapperConfigurationExpression
{
    void AddProfile(Profile profile);

    void AddProfile<TProfile>() where TProfile : Profile, new();

    void AddProfile(Type profileType);

    void AddMaps(params Assembly[] assemblies);

    IMappingExpression<TSource, TDestination> CreateMap<TSource, TDestination>();
}

public sealed class MapperConfiguration
{
    private readonly Dictionary<TypePair, TypeMap> _typeMaps = new();
    private readonly ConcurrentDictionary<TypePair, TypeMap?> _resolvedTypeMaps = new();

    public MapperConfiguration(Action<IMapperConfigurationExpression> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);

        var expression = new MapperConfigurationExpression();
        configure(expression);

        foreach (var profile in expression.Profiles)
        {
            foreach (var definition in profile.Definitions)
            {
                var typeMap = definition.Build();
                _typeMaps[typeMap.Pair] = typeMap;
            }
        }
    }

    public IMapper CreateMapper() => new Mapper(this);

    public void AssertConfigurationIsValid()
    {
        var errors = new StringBuilder();

        foreach (var typeMap in _typeMaps.Values)
        {
            if (typeMap.HasConverter)
                continue;

            var typeName = $"{typeMap.SourceType.Name} -> {typeMap.DestinationType.Name}";

            if (!typeMap.CanCreateDestination)
                errors.AppendLine($"{typeName}: o destino não possui construtor sem parâmetros (use ConstructUsing ou ConvertUsing).");

            foreach (var unmapped in typeMap.UnmappedMembers)
                errors.AppendLine($"{typeName}: o membro '{unmapped}' não foi mapeado (use ForMember com Ignore ou MapFrom).");

            foreach (var memberMap in typeMap.MemberMaps)
            {
                if (!TypeConversion.CanMap(this, memberMap.SourceValueType, memberMap.DestinationType))
                    errors.AppendLine($"{typeName}: o membro '{memberMap.Name}' não pode ser mapeado de {memberMap.SourceValueType.Name} para {memberMap.DestinationType.Name}.");
            }
        }

        if (errors.Length > 0)
            throw new MapearAutoConfigurationException("Configuração de mapeamento inválida:" + Environment.NewLine + errors);
    }

    internal TypeMap? FindTypeMap(Type sourceType, Type destinationType)
    {
        return _resolvedTypeMaps.GetOrAdd(new TypePair(sourceType, destinationType), ResolveTypeMap);
    }

    private TypeMap? ResolveTypeMap(TypePair pair)
    {
        for (var type = pair.SourceType; type is not null; type = type.BaseType)
        {
            if (_typeMaps.TryGetValue(new TypePair(type, pair.DestinationType), out var typeMap))
                return typeMap;
        }

        foreach (var interfaceType in pair.SourceType.GetInterfaces())
        {
            if (_typeMaps.TryGetValue(new TypePair(interfaceType, pair.DestinationType), out var typeMap))
                return typeMap;
        }

        return null;
    }

    private sealed class MapperConfigurationExpression : IMapperConfigurationExpression
    {
        private readonly DefaultProfile _defaultProfile = new();
        private readonly List<Profile> _profiles = [];

        public IEnumerable<Profile> Profiles => _profiles.Prepend(_defaultProfile);

        public void AddProfile(Profile profile)
        {
            ArgumentNullException.ThrowIfNull(profile);
            _profiles.Add(profile);
        }

        public void AddProfile<TProfile>() where TProfile : Profile, new() => AddProfile(new TProfile());

        public void AddProfile(Type profileType)
        {
            ArgumentNullException.ThrowIfNull(profileType);

            if (!typeof(Profile).IsAssignableFrom(profileType))
                throw new ArgumentException($"O tipo {profileType.FullName} não herda de {nameof(Profile)}.", nameof(profileType));

            AddProfile((Profile)Activator.CreateInstance(profileType, nonPublic: true)!);
        }

        public void AddMaps(params Assembly[] assemblies)
        {
            foreach (var assembly in assemblies)
            {
                var profileTypes = assembly.GetTypes()
                    .Where(type => typeof(Profile).IsAssignableFrom(type)
                        && type is { IsAbstract: false, IsGenericTypeDefinition: false }
                        && type.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, Type.EmptyTypes) is not null);

                foreach (var profileType in profileTypes)
                    AddProfile(profileType);
            }
        }

        public IMappingExpression<TSource, TDestination> CreateMap<TSource, TDestination>()
            => _defaultProfile.CreateMap<TSource, TDestination>();
    }

    private sealed class DefaultProfile : Profile
    {
    }
}
