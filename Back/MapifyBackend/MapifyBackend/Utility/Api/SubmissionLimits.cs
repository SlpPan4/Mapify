namespace MapifyBackend.Utility.Api;

public static class SubmissionLimits
{
    public const long MaxRequestBodyBytes = 512 * 1024;
    public const int MaxCategoryIds = 64;
    public const int MaxOperatorIds = 64;
}
