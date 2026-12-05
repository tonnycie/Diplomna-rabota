namespace Pero.IntegrationTests.Infrastructure;

/// <summary>
/// Една фабрика за всички тестове: вдигането на приложението и чистенето на
/// базата отнемат секунди. В една колекция xunit пуска тестовете един след
/// друг, значи няма и състезание за същите редове.
/// </summary>
[CollectionDefinition(Ime)]
public sealed class ApiCollection : ICollectionFixture<PeroApiFactory>
{
    public const string Ime = "Pero API";
}
