namespace Tracewarden.Core.Model;

public enum EntryCategory
{
    RunKey,
    StartupFolder,
    Service,
    Driver,
    ScheduledTask,
    Winlogon,
    ImageHijack,
    WmiSubscription,
}

public enum EntryState
{
    Enabled,
    Disabled,
    Unknown,
}

public enum TargetStatus
{
    Present,
    Missing,
    AccessDenied,
    NetworkPath,
    CloudPlaceholder,
    Unresolved,
    NotApplicable,
    Unreadable,
}

public enum SignatureStatus
{
    Trusted,
    NotSigned,
    HashMismatch,
    UntrustedChain,
    Expired,
    Revoked,
    Distrusted,
    Error,
    NotChecked,
}

public enum RiskLevel
{
    Clear,
    Notice,
    Review,
    High,
    Critical,
}

public enum CoverageStatus
{
    Complete,
    Partial,
    Unavailable,
}

public enum GapReason
{
    AccessDenied,
    NotLoaded,
    NetworkPath,
    Malformed,
    Failed,
    NotVerifiable,
}
