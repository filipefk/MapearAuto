namespace MapearAuto;

public class MapearAutoException : Exception
{
    public MapearAutoException(string message) : base(message)
    {
    }

    public MapearAutoException(string message, Exception innerException) : base(message, innerException)
    {
    }
}

public class MapearAutoConfigurationException : MapearAutoException
{
    public MapearAutoConfigurationException(string message) : base(message)
    {
    }
}
