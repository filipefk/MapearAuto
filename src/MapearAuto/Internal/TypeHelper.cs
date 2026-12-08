using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;

namespace MapearAuto.Internal;

internal static class TypeHelper
{
    private const int MaxFlatteningDepth = 5;

    private static readonly ConcurrentDictionary<Type, IReadOnlyList<MemberInfo>> ReadableMembersCache = new();
    private static readonly ConcurrentDictionary<Type, Type?> ElementTypeCache = new();
    private static readonly ConcurrentDictionary<Type, CollectionAccessor> CollectionAccessorCache = new();

    public static IReadOnlyList<PropertyInfo> GetWritableProperties(Type type)
    {
        var properties = new List<PropertyInfo>();
        var names = new HashSet<string>(StringComparer.Ordinal);

        for (var current = type; current is not null && current != typeof(object); current = current.BaseType)
        {
            foreach (var property in current.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            {
                if (property.GetIndexParameters().Length > 0 || !names.Add(property.Name))
                    continue;

                if (property.SetMethod is { IsPublic: true })
                    properties.Add(property);
            }
        }

        return properties;
    }

    public static IReadOnlyList<MemberInfo> GetReadableMembers(Type type)
    {
        return ReadableMembersCache.GetOrAdd(type, static type =>
        {
            var members = new List<MemberInfo>();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (type.IsInterface)
            {
                foreach (var property in new[] { type }.Concat(type.GetInterfaces()).SelectMany(i => i.GetProperties()))
                {
                    if (property.GetIndexParameters().Length == 0 && property.CanRead && names.Add(property.Name))
                        members.Add(property);
                }

                return members;
            }

            for (var current = type; current is not null && current != typeof(object); current = current.BaseType)
            {
                foreach (var property in current.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
                {
                    if (property.GetIndexParameters().Length == 0 && property.GetMethod is { IsPublic: true } && names.Add(property.Name))
                        members.Add(property);
                }

                foreach (var field in current.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
                {
                    if (names.Add(field.Name))
                        members.Add(field);
                }
            }

            return members;
        });
    }

    public static IReadOnlyList<MemberInfo>? FindSourceMemberChain(Type sourceType, string destinationMemberName)
        => FindSourceMemberChain(sourceType, destinationMemberName, 0);

    private static IReadOnlyList<MemberInfo>? FindSourceMemberChain(Type sourceType, string name, int depth)
    {
        var members = GetReadableMembers(sourceType);

        var exact = members.FirstOrDefault(member => string.Equals(member.Name, name, StringComparison.OrdinalIgnoreCase));
        if (exact is not null)
            return [exact];

        if (depth >= MaxFlatteningDepth)
            return null;

        // Flattening: "CidadeNome" -> Cidade.Nome
        foreach (var member in members.OrderByDescending(member => member.Name.Length))
        {
            if (name.Length <= member.Name.Length
                || !name.StartsWith(member.Name, StringComparison.OrdinalIgnoreCase)
                || !char.IsUpper(name[member.Name.Length]))
            {
                continue;
            }

            var memberType = GetMemberType(member);
            if (!IsComplexType(memberType))
                continue;

            var rest = FindSourceMemberChain(memberType, name[member.Name.Length..], depth + 1);
            if (rest is not null)
                return [member, .. rest];
        }

        return null;
    }

    public static Type GetMemberType(MemberInfo member) => member switch
    {
        PropertyInfo property => property.PropertyType,
        FieldInfo field => field.FieldType,
        _ => throw new NotSupportedException($"Membro não suportado: {member.Name}."),
    };

    public static object? GetMemberValue(MemberInfo member, object source) => member switch
    {
        PropertyInfo property => property.GetValue(source),
        FieldInfo field => field.GetValue(source),
        _ => throw new NotSupportedException($"Membro não suportado: {member.Name}."),
    };

    public static bool IsComplexType(Type type)
        => !type.IsPrimitive && !type.IsEnum && type != typeof(string) && Nullable.GetUnderlyingType(type) is null && !IsCollection(type)
           && type != typeof(decimal) && type != typeof(DateTime) && type != typeof(DateTimeOffset) && type != typeof(Guid)
           && type != typeof(TimeSpan) && type != typeof(DateOnly) && type != typeof(TimeOnly);

    public static bool IsCollection(Type type)
        => type != typeof(string) && typeof(IEnumerable).IsAssignableFrom(type);

    public static Type GetElementType(Type collectionType)
    {
        return ElementTypeCache.GetOrAdd(collectionType, static type =>
        {
            if (type.IsArray)
                return type.GetElementType();

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>))
                return type.GetGenericArguments()[0];

            var enumerable = type.GetInterfaces()
                .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>));

            return enumerable?.GetGenericArguments()[0];
        }) ?? typeof(object);
    }

    public static object CreateCollection(Type collectionType, Type elementType)
    {
        if (collectionType.IsInterface || collectionType.IsAbstract)
        {
            var listType = typeof(List<>).MakeGenericType(elementType);
            if (collectionType.IsAssignableFrom(listType))
                return Activator.CreateInstance(listType)!;

            var setType = typeof(HashSet<>).MakeGenericType(elementType);
            if (collectionType.IsAssignableFrom(setType))
                return Activator.CreateInstance(setType)!;

            throw new MapearAutoException($"Não foi possível criar uma coleção do tipo {collectionType.FullName}.");
        }

        return Activator.CreateInstance(collectionType)
            ?? throw new MapearAutoException($"Não foi possível criar uma coleção do tipo {collectionType.FullName}.");
    }

    public static CollectionAccessor GetCollectionAccessor(Type elementType)
        => CollectionAccessorCache.GetOrAdd(elementType, static type => new CollectionAccessor(type));
}

internal sealed class CollectionAccessor
{
    private readonly Type _collectionInterface;
    private readonly MethodInfo _add;
    private readonly MethodInfo _clear;
    private readonly PropertyInfo _isReadOnly;

    public CollectionAccessor(Type elementType)
    {
        _collectionInterface = typeof(ICollection<>).MakeGenericType(elementType);
        _add = _collectionInterface.GetMethod(nameof(ICollection<object>.Add))!;
        _clear = _collectionInterface.GetMethod(nameof(ICollection<object>.Clear))!;
        _isReadOnly = _collectionInterface.GetProperty(nameof(ICollection<object>.IsReadOnly))!;
    }

    public bool CanWrite(object collection)
        => _collectionInterface.IsInstanceOfType(collection) && !(bool)_isReadOnly.GetValue(collection)!;

    public void Clear(object collection) => _clear.Invoke(collection, null);

    public void Add(object collection, object? item)
    {
        if (collection is IList list && !collection.GetType().IsArray)
        {
            list.Add(item);
            return;
        }

        _add.Invoke(collection, [item]);
    }
}
