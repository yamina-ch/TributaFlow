namespace TributaFlow.Api.Domain;

/// <summary>A business rule was broken. The API answers 422.</summary>
public class BusinessException(string message) : Exception(message);

/// <summary>It does not exist, or this user may not know that it exists. The API answers 404.</summary>
public class NotFoundException(string message) : Exception(message);

/// <summary>The user is known but may not do this. The API answers 403.</summary>
public class ForbiddenException(string message) : Exception(message);
