using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Memory;

namespace WissididomApi.Logic;

/// <summary>English definitions from the Free Dictionary API (https://dictionaryapi.dev), which needs no API key.</summary>
public class DictionaryService(IHttpClientFactory httpClientFactory, IMemoryCache cache)
{
    public const string Service = "The dictionary service";
    public const string BaseUrl = "https://api.dictionaryapi.dev/api/v2/entries/en/";

    public record Definition(string Word, string? Phonetic, string? PartOfSpeech, string Text);

    /// <summary>Returns the first definition of a word, or null if the word is unknown.</summary>
    public async Task<Definition?> Define(string word, CancellationToken cancellationToken)
    {
        word = word.Trim();
        var key = $"define:{word.ToLowerInvariant()}";
        if (cache.TryGetValue(key, out Definition? cached))
            return cached;
        var entries = await ExternalJson.Get<Entry[]>(httpClientFactory.CreateClient(ExternalJson.HttpClientName),
            BaseUrl + Uri.EscapeDataString(word), Service, cancellationToken, notFoundAsNull: true);
        Definition? result = null;
        foreach (var entry in entries ?? [])
        {
            var meaning = entry.Meanings?.FirstOrDefault(m => m.Definitions?.Any(d => !string.IsNullOrWhiteSpace(d.Text)) == true);
            var definition = meaning?.Definitions?.First(d => !string.IsNullOrWhiteSpace(d.Text));
            if (definition is null)
                continue;
            var phonetic = entry.Phonetic ?? entry.Phonetics?.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.Text))?.Text;
            result = new Definition(ChatText.Clean(entry.Word ?? word), phonetic is null ? null : ChatText.Clean(phonetic),
                meaning!.PartOfSpeech is null ? null : ChatText.Clean(meaning.PartOfSpeech), ChatText.Clean(definition.Text));
            break;
        }
        cache.Set(key, result, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(1), Size = 1 });
        return result;
    }

    private class Entry
    {
        [JsonPropertyName("word")] public string? Word { get; set; }
        [JsonPropertyName("phonetic")] public string? Phonetic { get; set; }
        [JsonPropertyName("phonetics")] public Phonetic[]? Phonetics { get; set; }
        [JsonPropertyName("meanings")] public Meaning[]? Meanings { get; set; }
    }

    private class Phonetic
    {
        [JsonPropertyName("text")] public string? Text { get; set; }
    }

    private class Meaning
    {
        [JsonPropertyName("partOfSpeech")] public string? PartOfSpeech { get; set; }
        [JsonPropertyName("definitions")] public DefinitionData[]? Definitions { get; set; }
    }

    private class DefinitionData
    {
        [JsonPropertyName("definition")] public string? Text { get; set; }
    }
}
