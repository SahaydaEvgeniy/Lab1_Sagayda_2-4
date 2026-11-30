using System.Text.Json.Serialization;

namespace Lab1_Sagayda_2_4.Models;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(AuthLoginRequest))]
[JsonSerializable(typeof(AuthResponse))]
[JsonSerializable(typeof(AuthProfile))]
public partial class AuthJsonContext : JsonSerializerContext;
