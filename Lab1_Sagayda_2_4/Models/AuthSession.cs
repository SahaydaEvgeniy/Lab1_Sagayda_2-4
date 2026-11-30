namespace Lab1_Sagayda_2_4.Models;

public enum UserRole { Student, Administrator }
public sealed record AuthProfile(string Username, string Role);
public sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAtUtc, AuthProfile Profile);
public sealed record AuthLoginRequest(string Username, string Password);
