namespace Aspose.Foss.Cli.Core;

/// <summary>
/// The stable error codes. A member's name is the code a caller sees, so the names are written
/// as the wire writes them. The host maps each to an exit code.
/// </summary>
public enum ErrorCode
{
    INTERNAL_ERROR,

    USAGE_ERROR,
    OPTION_INVALID,

    FILE_NOT_FOUND,
    FILE_ACCESS_DENIED,
    FILE_CORRUPT,
    FILE_TOO_LARGE,
    PASSWORD_REQUIRED,
    PASSWORD_INVALID,

    OPS_INVALID,
    ADDRESS_NOT_FOUND,
    ADDRESS_AMBIGUOUS,
    PAGE_NOT_FOUND,

    OUTPUT_EXISTS,
    OUTPUT_UNWRITABLE,

    FORMAT_UNSUPPORTED,
    FEATURE_UNSUPPORTED,
    ENGINE_ERROR,
}
