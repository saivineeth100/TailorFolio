namespace TailorFolio.Persistence.Identity;

internal sealed record ClientGrant(Guid WorkspaceId, Guid Id, string Actor, string Client,
    string Issuer, int Version, DateTimeOffset Expires, string Permissions, DateTimeOffset? Revoked);
