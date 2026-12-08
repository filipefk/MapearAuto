using System.ComponentModel;
using System.Globalization;

namespace MapearAuto.Internal;

internal static class TypeConversion
{
    public static bool TryConvert(object source, Type destinationType, out object? result)
    {
        var sourceType = source.GetType();
        var underlying = Nullable.GetUnderlyingType(destinationType) ?? destinationType;
        var isNullable = !destinationType.IsValueType || Nullable.GetUnderlyingType(destinationType) is not null;

        if (underlying.IsInstanceOfType(source))
        {
            result = source;
            return true;
        }

        if (underlying == typeof(string))
        {
            result = source.ToString();
            return true;
        }

        if (source is string text && string.IsNullOrWhiteSpace(text) && underlying != typeof(string))
        {
            result = isNullable ? null : Activator.CreateInstance(underlying);
            return true;
        }

        if (underlying.IsEnum)
        {
            switch (source)
            {
                case string enumName:
                    result = Enum.Parse(underlying, enumName.Trim(), ignoreCase: true);
                    return true;
                case Enum:
                    var name = source.ToString();
                    result = Enum.TryParse(underlying, name, ignoreCase: true, out var parsed)
                        ? parsed
                        : Enum.ToObject(underlying, Convert.ToInt64(source, CultureInfo.InvariantCulture));
                    return true;
            }

            if (IsIntegral(sourceType))
            {
                result = Enum.ToObject(underlying, source);
                return true;
            }
        }

        if (source is Enum && IsNumeric(underlying))
        {
            result = Convert.ChangeType(source, underlying, CultureInfo.InvariantCulture);
            return true;
        }

        if (source is string value)
        {
            if (underlying == typeof(Guid))
            {
                result = Guid.Parse(value);
                return true;
            }

            if (underlying == typeof(DateOnly))
            {
                result = DateOnly.Parse(value, CultureInfo.CurrentCulture);
                return true;
            }

            if (underlying == typeof(TimeOnly))
            {
                result = TimeOnly.Parse(value, CultureInfo.CurrentCulture);
                return true;
            }
        }

        if (source is IConvertible && typeof(IConvertible).IsAssignableFrom(underlying))
        {
            result = Convert.ChangeType(source, underlying, CultureInfo.CurrentCulture);
            return true;
        }

        var destinationConverter = TypeDescriptor.GetConverter(underlying);
        if (destinationConverter.CanConvertFrom(sourceType))
        {
            result = destinationConverter.ConvertFrom(null, CultureInfo.CurrentCulture, source);
            return true;
        }

        var sourceConverter = TypeDescriptor.GetConverter(sourceType);
        if (sourceConverter.CanConvertTo(underlying))
        {
            result = sourceConverter.ConvertTo(null, CultureInfo.CurrentCulture, source, underlying);
            return true;
        }

        result = null;
        return false;
    }

    public static bool CanMap(MapperConfiguration configuration, Type sourceType, Type destinationType)
    {
        if (configuration.FindTypeMap(sourceType, destinationType) is not null)
            return true;

        if (TypeHelper.IsCollection(destinationType) && TypeHelper.IsCollection(sourceType))
            return CanMap(configuration, TypeHelper.GetElementType(sourceType), TypeHelper.GetElementType(destinationType));

        var source = Nullable.GetUnderlyingType(sourceType) ?? sourceType;
        var destination = Nullable.GetUnderlyingType(destinationType) ?? destinationType;

        if (destination.IsAssignableFrom(source) || destination == typeof(string))
            return true;

        if (destination.IsEnum && (source == typeof(string) || source.IsEnum || IsIntegral(source)))
            return true;

        if (source.IsEnum && IsNumeric(destination))
            return true;

        if (source == typeof(string) && (destination == typeof(Guid) || destination == typeof(DateOnly) || destination == typeof(TimeOnly)))
            return true;

        if (typeof(IConvertible).IsAssignableFrom(source) && typeof(IConvertible).IsAssignableFrom(destination))
            return true;

        return TypeDescriptor.GetConverter(destination).CanConvertFrom(source)
            || TypeDescriptor.GetConverter(source).CanConvertTo(destination);
    }

    private static bool IsIntegral(Type type)
        => type == typeof(byte) || type == typeof(sbyte) || type == typeof(short) || type == typeof(ushort)
           || type == typeof(int) || type == typeof(uint) || type == typeof(long) || type == typeof(ulong);

    private static bool IsNumeric(Type type)
        => IsIntegral(type) || type == typeof(float) || type == typeof(double) || type == typeof(decimal);
}
