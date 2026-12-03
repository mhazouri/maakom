using Volo.Abp.Settings;

namespace Maakom.Settings;

public class MaakomSettingDefinitionProvider : SettingDefinitionProvider
{
    public override void Define(ISettingDefinitionContext context)
    {
        context.Add(
            new SettingDefinition(MaakomSettingNames.SlaAccelerationFactor, "1", isVisibleToClients: true),
            new SettingDefinition(MaakomSettingNames.InsurerAllocationStrategy, "WeightedPool", isVisibleToClients: true),
            new SettingDefinition(MaakomSettingNames.DefaultInsurerCode, "GSI", isVisibleToClients: true),
            new SettingDefinition(MaakomSettingNames.RoundRobinCursor, "0"),
            new SettingDefinition(MaakomSettingNames.CoverageReturnGraceHours, "24", isVisibleToClients: true),
            new SettingDefinition(MaakomSettingNames.CoverageAutoActivation, "true", isVisibleToClients: true),
            new SettingDefinition(MaakomSettingNames.CrashConfirmationSeconds, "60", isVisibleToClients: true),
            new SettingDefinition(MaakomSettingNames.CrashAutoCreateOnTimeout, "true", isVisibleToClients: true),
            new SettingDefinition(MaakomSettingNames.AttachmentMaxSizeMb, "10", isVisibleToClients: true),
            new SettingDefinition(MaakomSettingNames.RetentionClosedCaseLocationDays, "90", isVisibleToClients: true),
            new SettingDefinition(MaakomSettingNames.RetentionCaseYears, "7", isVisibleToClients: true),
            new SettingDefinition(MaakomSettingNames.ExceptionalFundingModel,
                "Not defined – subject to future authorisation by the competent authorities", isVisibleToClients: true),
            new SettingDefinition(MaakomSettingNames.ReportingCurrency, "SAR", isVisibleToClients: true)
        );
    }
}
