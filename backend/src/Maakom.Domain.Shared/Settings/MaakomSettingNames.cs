namespace Maakom.Settings;

/// <summary>Configurable platform settings (stored by the ABP setting management module, editable in the administration portal).</summary>
public static class MaakomSettingNames
{
    private const string Prefix = "Maakom";

    /// <summary>Divides SLA targets in demonstration mode so the committee can observe escalation quickly (1 = real time).</summary>
    public const string SlaAccelerationFactor = Prefix + ".Sla.AccelerationFactor";

    public const string InsurerAllocationStrategy = Prefix + ".Insurance.AllocationStrategy";
    public const string DefaultInsurerCode = Prefix + ".Insurance.DefaultInsurerCode";
    public const string RoundRobinCursor = Prefix + ".Insurance.RoundRobinCursor";

    public const string CoverageReturnGraceHours = Prefix + ".Coverage.ReturnGraceHours";
    public const string CoverageAutoActivation = Prefix + ".Coverage.AutoActivationOnDeparture";

    public const string CrashConfirmationSeconds = Prefix + ".Crash.ConfirmationSeconds";
    public const string CrashAutoCreateOnTimeout = Prefix + ".Crash.AutoCreateCaseOnTimeout";

    public const string AttachmentMaxSizeMb = Prefix + ".Attachments.MaxSizeMb";

    public const string RetentionClosedCaseLocationDays = Prefix + ".Retention.ClosedCaseLocationDays";
    public const string RetentionCaseYears = Prefix + ".Retention.CaseYears";

    public const string ExceptionalFundingModel = Prefix + ".Exceptional.FundingModel";

    public const string ReportingCurrency = Prefix + ".Reporting.Currency";
}
