namespace Vairas.DocumentManagement.Business.Services;

/// <summary>
/// The JSON form of everything the service stores or hashes: saved answers of commands, the frozen data of
/// documents, the lists of missing items and the fingerprints. Changing these options changes what was already
/// written to the database and to the file storage.
/// </summary>
public static class StoredJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static string Serialize<T>(T value)
    {
        return JsonSerializer.Serialize(value, Options);
    }

    public static T Deserialize<T>(string json)
    {
        return JsonSerializer.Deserialize<T>(json, Options)
            ?? throw new ServiceUnavailableException(ErrorMessages.StoredAnswerNotValid);
    }
}
