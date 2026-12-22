namespace RestaurantAgent.Application.Abstractions;

public static class ErrorCodes
{
    public const string NotFound = "NOT_FOUND";
    public const string Validation = "VALIDATION";
    public const string ProductUnavailable = "PRODUCT_UNAVAILABLE";
    public const string OptionRules = "OPTION_RULES";
    public const string SummaryStale = "SUMMARY_STALE";
    public const string SummaryChanged = "SUMMARY_CHANGED";
    public const string CartEmpty = "CART_EMPTY";
    public const string MissingDetails = "MISSING_DETAILS";
    public const string OrderTypeNotAccepted = "ORDER_TYPE_NOT_ACCEPTED";
    public const string BelowMinimum = "BELOW_MINIMUM";
    public const string RestaurantClosed = "RESTAURANT_CLOSED";
    public const string ConversationCompleted = "CONVERSATION_COMPLETED";
    public const string ConversationHandedOff = "CONVERSATION_HANDED_OFF";
    public const string InvalidStatusTransition = "INVALID_STATUS_TRANSITION";
    public const string UnknownTool = "UNKNOWN_TOOL";
    public const string TenantRequired = "TENANT_REQUIRED";
    public const string ConcurrentMessage = "CONCURRENT_MESSAGE";
    public const string AiNotConfigured = "AI_NOT_CONFIGURED";
    public const string AiUnavailable = "AI_UNAVAILABLE";
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string Unauthorized = "UNAUTHORIZED";
    public const string Forbidden = "FORBIDDEN";
    public const string Conflict = "CONFLICT";
    public const string TooManyRequests = "TOO_MANY_REQUESTS";
    public const string InvalidCurrentPassword = "INVALID_CURRENT_PASSWORD";
}
