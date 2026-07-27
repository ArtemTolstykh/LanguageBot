using System.Text.Json.Serialization;

namespace LanguageBot0._0.Models.DTOs;

public class ExtractedFactsDto
{
    [JsonPropertyName("facts")]
    public List<string> Facts { get; set; } = new();
}