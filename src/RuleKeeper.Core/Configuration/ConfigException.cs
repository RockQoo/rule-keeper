namespace RuleKeeper.Core.Configuration;

// rule-keeper.json을 읽을 수 없거나 값이 틀렸다. 검사를 하지 못한 것(종료 코드 2)으로 다룬다.
public sealed class ConfigException : Exception
{
    public ConfigException(string message)
        : base(message)
    {
    }

    public ConfigException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
