using System;
using MongoDB.Bson.Serialization.Attributes;

namespace dndhelper.Authentication;

public record AuthSession(string Token, string? RefreshToken = null, DateTime? RefreshExpiresAt = null);

internal sealed class RefreshSession
{
    [BsonId]
    public required string Id { get; init; }
    public required string UserId { get; init; }
    public required string PasswordVersion { get; init; }
    public required string TokenHash { get; init; }
    public string? PreviousTokenHash { get; init; }
    public DateTime RotatedAt { get; init; } = DateTime.UnixEpoch;
    public DateTime ExpiresAt { get; init; }
}
