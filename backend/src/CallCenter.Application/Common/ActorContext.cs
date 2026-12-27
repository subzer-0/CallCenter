using CallCenter.Domain.Users;

namespace CallCenter.Application.Common;

public sealed record ActorContext(Guid UserId, UserRole Role);