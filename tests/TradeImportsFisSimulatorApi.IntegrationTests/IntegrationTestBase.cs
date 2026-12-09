using MongoDB.Bson;
using MongoDB.Driver;

namespace TradeImportsFisSimulatorApi.IntegrationTests;

/// <summary>
/// Integration tests run against the stack started by compose.yml (API, MongoDB and floci).
/// They share state, so they run in a single non-parallel collection.
/// </summary>
[Trait("Category", "IntegrationTest")]
[Collection(IntegrationTestCollection.Name)]
public abstract class IntegrationTestBase
{
    protected const string TraceHeader = "x-cdp-request-id";

    private const int ApiPort = 8085;
    private const string MongoUri = "mongodb://127.0.0.1:27017/?directConnection=true";
    private const string DatabaseName = "trade-imports-fis-simulator-api";
    private const string IuuNotificationsCollection = "iuunotifications";

    protected static HttpClient CreateHttpClient() => new() { BaseAddress = new Uri($"http://localhost:{ApiPort}") };

    protected static IMongoCollection<BsonDocument> GetIuuNotificationsCollection()
    {
        var settings = MongoClientSettings.FromConnectionString(MongoUri);
        settings.ServerSelectionTimeout = TimeSpan.FromSeconds(5);
        settings.ConnectTimeout = TimeSpan.FromSeconds(5);
        settings.SocketTimeout = TimeSpan.FromSeconds(5);

        return new MongoClient(settings)
            .GetDatabase(DatabaseName)
            .GetCollection<BsonDocument>(IuuNotificationsCollection);
    }

    protected static Task<BsonDocument?> FindIuuNotification(string reference) =>
        GetIuuNotificationsCollection().Find(Builders<BsonDocument>.Filter.Eq("_id", reference)).FirstOrDefaultAsync()!;

    private const string FisAlphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    /// <summary>
    /// The year test references are made in. The next id is for the current year, so references in year 00 do not
    /// move it.
    /// </summary>
    protected const int TestYear = 0;

    protected static int CurrentYear => DateTime.UtcNow.Year % 100;

    /// <summary>A random FIS reference in <see cref="TestYear"/>, e.g. GBN-FIS-00-7K3MZQ.</summary>
    protected static string NewReference() => FisReference(TestYear, Random.Shared.NextInt64(1, 1L << 30));

    /// <summary>The FIS reference for a two digit year and sequence number, e.g. GBN-FIS-26-00001A for 26 and 42.</summary>
    protected static string FisReference(int year, long sequence)
    {
        var characters = new char[6];
        for (var i = characters.Length - 1; i >= 0; i--)
        {
            characters[i] = FisAlphabet[(int)(sequence % FisAlphabet.Length)];
            sequence /= FisAlphabet.Length;
        }

        return $"GBN-FIS-{year:D2}-{new string(characters)}";
    }

    /// <summary>The sequence number of a FIS reference, e.g. 42 for GBN-FIS-26-00001A.</summary>
    protected static long FisSequence(string reference) =>
        reference[^6..]
            .Aggregate(0L, (sequence, character) => sequence * FisAlphabet.Length + FisAlphabet.IndexOf(character));
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class IntegrationTestCollection
{
    public const string Name = "Integration Tests";
}
