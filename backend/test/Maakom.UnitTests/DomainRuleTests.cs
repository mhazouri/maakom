using Maakom.Cases;
using Maakom.Crash;
using Maakom.Evacuation;
using Maakom.Exceptional;
using Maakom.Gop;
using Maakom.Insurance;
using Maakom.Sla;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace Maakom.UnitTests;

public class DomainRuleTests
{
    private static readonly DateTime Now = new(2026, 12, 3, 10, 0, 0, DateTimeKind.Utc);

    private static EmergencyCase NewCase(CasePriority priority = CasePriority.High) =>
        new(Guid.NewGuid(), "MAK-2026-000001", CaseSource.MobileSos, "fr", "Test Citizen", EmergencyCategory.Accident, priority, Now);

    [Fact]
    public void New_case_starts_in_initial_state_of_every_lifecycle()
    {
        var c = NewCase();
        c.Status.ShouldBe(EmergencyCaseStatus.New);
        c.CoverageStatus.ShouldBe(CoverageVerificationStatus.Pending);
        c.ReferralStatus.ShouldBe(InsuranceReferralStatus.NotReferred);
        c.GopStatus.ShouldBe(GopStatus.NotRequired);
        c.TreatmentStatus.ShouldBe(TreatmentStatus.Pending);
        c.EvacuationStatus.ShouldBe(EvacuationStatus.NotRequired);
        c.CountryCode.ShouldBe("FR");
    }

    [Fact]
    public void Acknowledge_sets_timestamp_and_transition_result()
    {
        var c = NewCase();
        var change = c.ChangeStatus(EmergencyCaseStatus.Acknowledged, Now.AddSeconds(20));
        change.From.ShouldBe("New");
        change.To.ShouldBe("Acknowledged");
        c.AcknowledgedAt.ShouldBe(Now.AddSeconds(20));
    }

    [Fact]
    public void Reopen_increments_counter_and_clears_resolution_times()
    {
        var c = NewCase();
        c.ChangeStatus(EmergencyCaseStatus.Assigned, Now);
        c.ChangeStatus(EmergencyCaseStatus.InProgress, Now);
        c.ChangeStatus(EmergencyCaseStatus.Resolved, Now.AddHours(1));
        c.ChangeStatus(EmergencyCaseStatus.Closed, Now.AddHours(2));
        c.CanBeReopened(Now.AddDays(10), 30).ShouldBeTrue();
        c.CanBeReopened(Now.AddDays(45), 30).ShouldBeFalse();
        c.ChangeStatus(EmergencyCaseStatus.InProgress, Now.AddDays(10));
        c.ReopenCount.ShouldBe(1);
        c.ClosedAt.ShouldBeNull();
    }

    [Fact]
    public void Inactive_case_rejects_operational_changes()
    {
        var c = NewCase();
        c.ChangeStatus(EmergencyCaseStatus.Cancelled, Now);
        Should.Throw<BusinessException>(() => c.Refer(Guid.NewGuid(), Now)).Code.ShouldBe(MaakomErrorCodes.CaseNotActive);
        Should.Throw<BusinessException>(() => c.AssignOfficer(Guid.NewGuid(), "x", Now)).Code.ShouldBe(MaakomErrorCodes.CaseNotActive);
    }

    [Fact]
    public void Invalid_coordinates_are_rejected()
    {
        var c = NewCase();
        Should.Throw<BusinessException>(() => c.SetLocation(91, 10, null, null, null));
        Should.Throw<BusinessException>(() => c.SetLocation(10, 181, null, null, null));
        c.SetLocation(48.85, 2.35, 10, "Paris", "Paris");
        c.Latitude.ShouldBe(48.85);
    }

    [Fact]
    public void Referral_records_insurer_and_resets_references()
    {
        var c = NewCase();
        c.ExternalInsurerReference = "OLD";
        var insurer = Guid.NewGuid();
        c.Refer(insurer, Now);
        c.InsuranceCompanyId.ShouldBe(insurer);
        c.ExternalInsurerReference.ShouldBeNull();
        c.ChangeReferral(InsuranceReferralStatus.Accepted, Now.AddMinutes(5));
        c.InsurerAcknowledgedAt.ShouldBe(Now.AddMinutes(5));
    }

    [Fact]
    public void Gop_requires_positive_amount_valid_currency_and_validity()
    {
        Should.Throw<BusinessException>(() => new GuaranteeOfPayment(Guid.NewGuid(), "GOP-1", Guid.NewGuid(), "MAK", Guid.NewGuid(), Guid.NewGuid(), 10, "EURO", null, null, Now));
        var gop = new GuaranteeOfPayment(Guid.NewGuid(), "GOP-1", Guid.NewGuid(), "MAK", Guid.NewGuid(), Guid.NewGuid(), 1000, "eur", null, null, Now);
        gop.Currency.ShouldBe("EUR");
        Should.Throw<BusinessException>(() => gop.Approve(0, "EUR", Now));
        gop.Approve(900, "EUR", Now);
        Should.Throw<BusinessException>(() => gop.Issue(Now, Now.AddDays(-1), null, null, Now));
        gop.Issue(Now, Now.AddDays(30), null, "Insurer", Now);
        gop.Status.ShouldBe(GopStatus.Issued);
        Should.Throw<BusinessException>(() => gop.Reject("late", Now)).Code.ShouldBe(MaakomErrorCodes.InvalidTransition);
    }

    [Fact]
    public void Evacuation_approval_requires_clinical_and_financial_clearance()
    {
        var e = new MedicalEvacuation(Guid.NewGuid(), Guid.NewGuid(), "repatriation", TransportMode.AirAmbulance, false, Now);
        e.MoveTo(EvacuationStatus.MedicalReview);
        e.MissingPrerequisitesFor(EvacuationStatus.Approved).Count.ShouldBe(2);
        Should.Throw<BusinessException>(() => e.RecordFitToFly(FitToFlyDecision.Pending));
        e.RecordFitToFly(FitToFlyDecision.NotFitToFly);
        e.MissingPrerequisitesFor(EvacuationStatus.Approved).ShouldContain(m => m.Contains("fit-to-fly"));
        e.RecordFitToFly(FitToFlyDecision.FitToFlyWithMedicalEscort);
        e.MedicalEscortRequired.ShouldBeTrue();
        e.RecordFinancialApproval(FinancialApprovalStatus.Approved, "FIN-1", "insurer", Now);
        e.MissingPrerequisitesFor(EvacuationStatus.Approved).ShouldBeEmpty();
    }

    [Fact]
    public void Evacuation_scheduling_requires_provider_receiving_hospital_and_segments()
    {
        var e = new MedicalEvacuation(Guid.NewGuid(), Guid.NewGuid(), "r", TransportMode.AirAmbulance, true, Now);
        e.MissingPrerequisitesFor(EvacuationStatus.Scheduled).Count.ShouldBe(3);
        e.AssignProvider(Guid.NewGuid(), "P1");
        e.ConfirmReceivingHospital(Guid.NewGuid(), Now);
        e.AddSegment(Guid.NewGuid(), TransportMode.GroundAmbulance, "Hospital", "fr", "CDG", "FR", Now.AddHours(1), Now.AddHours(2), null, true);
        e.AddSegment(Guid.NewGuid(), TransportMode.AirAmbulance, "CDG", "FR", "RUH", "sa", Now.AddHours(3), Now.AddHours(9), "SKY1", true);
        e.MissingPrerequisitesFor(EvacuationStatus.Scheduled).ShouldBeEmpty();
        e.Segments[1].Sequence.ShouldBe(2);
        e.Segments[1].ToCountryCode.ShouldBe("SA");
        e.EstimatedDeparture.ShouldBe(Now.AddHours(1));
        e.EstimatedArrival.ShouldBe(Now.AddHours(9));
    }

    [Fact]
    public void Exceptional_request_cannot_be_approved_by_its_requester_and_requires_reason()
    {
        var requester = Guid.NewGuid();
        var r = new ExceptionalCoverageRequest(Guid.NewGuid(), "EXC-1", Guid.NewGuid(), "MAK", "reason", "justification text", 10, "EUR", requester, "Officer", Now);
        Should.Throw<BusinessException>(() => r.Approve(requester, "Officer", "ok", null, null, null, Now));
        Should.Throw<ArgumentException>(() => r.Approve(Guid.NewGuid(), "Approver", "", null, null, null, Now));
        r.Approve(Guid.NewGuid(), "Approver", "Humanitarian", 8, "AUTH", "TBD", Now);
        r.Status.ShouldBe(ExceptionalRequestStatus.Approved);
        Should.Throw<BusinessException>(() => r.Reject(Guid.NewGuid(), "A", "late", Now));
    }

    [Fact]
    public void Sla_instance_applies_acceleration_and_warning_threshold()
    {
        var policy = new SlaPolicy(Guid.NewGuid(), "SLA-ACK-CRIT", "ack", "ack", SlaAction.CriticalAcknowledgement, 60) { WarningPercent = 75 };
        var normal = new SlaInstance(Guid.NewGuid(), Guid.NewGuid(), policy, Now, 1);
        normal.DueAt.ShouldBe(Now.AddSeconds(60));
        normal.WarningAt.ShouldBe(Now.AddSeconds(45));
        var accelerated = new SlaInstance(Guid.NewGuid(), Guid.NewGuid(), policy, Now, 60);
        accelerated.DueAt.ShouldBe(Now.AddSeconds(1));
        accelerated.Meet(Now.AddSeconds(30));
        accelerated.Status.ShouldBe(SlaInstanceStatus.Met);
        accelerated.ElapsedSeconds.ShouldBe(30);
    }

    [Fact]
    public void Breached_sla_stays_breached_when_later_met()
    {
        var policy = new SlaPolicy(Guid.NewGuid(), "P", "p", "p", SlaAction.InitialCitizenContact, 10);
        var i = new SlaInstance(Guid.NewGuid(), Guid.NewGuid(), policy, Now, 1) { Status = SlaInstanceStatus.Breached };
        i.Meet(Now.AddSeconds(100));
        i.Status.ShouldBe(SlaInstanceStatus.Breached);
        i.MetAt.ShouldNotBeNull();
    }

    [Fact]
    public void Sla_policy_priority_filters()
    {
        var critical = new SlaPolicy(Guid.NewGuid(), "C", "c", "c", SlaAction.CriticalCaseUpdate, 1800) { AppliesToPriority = CasePriority.Critical };
        var regular = new SlaPolicy(Guid.NewGuid(), "R", "r", "r", SlaAction.RegularCaseUpdate, 3600) { ExcludesPriority = CasePriority.Critical };
        critical.AppliesTo(CasePriority.Critical).ShouldBeTrue();
        critical.AppliesTo(CasePriority.High).ShouldBeFalse();
        regular.AppliesTo(CasePriority.Critical).ShouldBeFalse();
        regular.AppliesTo(CasePriority.Low).ShouldBeTrue();
    }

    [Fact]
    public void Coverage_effectiveness_window()
    {
        var cov = new CitizenCoverage(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "MKC-1");
        cov.IsEffectiveAt(Now).ShouldBeFalse();
        cov.Activate(Guid.NewGuid(), Guid.NewGuid(), "FR", Now, null, Now);
        cov.Status.ShouldBe(CitizenCoverageStatus.Active);
        cov.IsEffectiveAt(Now.AddDays(3)).ShouldBeTrue();
        cov.Terminate(Now.AddDays(5), "returned", Now.AddDays(4));
        cov.IsEffectiveAt(Now.AddDays(4)).ShouldBeTrue();   // grace period still covers incidents
        cov.IsEffectiveAt(Now.AddDays(6)).ShouldBeFalse();
        var pending = new CitizenCoverage(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "MKC-2");
        pending.Activate(null, Guid.NewGuid(), "FR", Now, null, Now);
        pending.Status.ShouldBe(CitizenCoverageStatus.PendingVerification);
    }

    [Fact]
    public void Crash_event_can_be_answered_only_once()
    {
        var e = new CrashEvent(Guid.NewGuid(), Guid.NewGuid(), "dev", "Simulator", Now, Now.AddSeconds(60), null, null, "TH", true);
        e.Cancel(Now.AddSeconds(5));
        e.Status.ShouldBe(CrashEventStatus.Cancelled);
        e.CaseId.ShouldBeNull();
        Should.Throw<BusinessException>(() => e.Confirm(Guid.NewGuid(), Now.AddSeconds(6)));
    }

    [Theory]
    [InlineData(EmergencyCategory.Cardiac, false, CasePriority.Critical)]
    [InlineData(EmergencyCategory.Accident, false, CasePriority.High)]
    [InlineData(EmergencyCategory.AcuteIllness, false, CasePriority.Medium)]
    [InlineData(EmergencyCategory.AcuteIllness, true, CasePriority.Critical)]
    public void Priority_is_derived_from_category_and_life_threat(EmergencyCategory category, bool lifeThreatening, CasePriority expected) =>
        CaseIntakeService.DerivePriority(category, lifeThreatening).ShouldBe(expected);
}
