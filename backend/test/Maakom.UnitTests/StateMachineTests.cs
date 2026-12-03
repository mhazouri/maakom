using Maakom.Cases;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace Maakom.UnitTests;

public class StateMachineTests
{
    [Theory]
    [InlineData(EmergencyCaseStatus.New, EmergencyCaseStatus.Acknowledged)]
    [InlineData(EmergencyCaseStatus.New, EmergencyCaseStatus.Assigned)]
    [InlineData(EmergencyCaseStatus.Acknowledged, EmergencyCaseStatus.Assigned)]
    [InlineData(EmergencyCaseStatus.Assigned, EmergencyCaseStatus.InProgress)]
    [InlineData(EmergencyCaseStatus.InProgress, EmergencyCaseStatus.Resolved)]
    [InlineData(EmergencyCaseStatus.Resolved, EmergencyCaseStatus.Closed)]
    [InlineData(EmergencyCaseStatus.Resolved, EmergencyCaseStatus.InProgress)]
    [InlineData(EmergencyCaseStatus.Closed, EmergencyCaseStatus.InProgress)]
    [InlineData(EmergencyCaseStatus.New, EmergencyCaseStatus.Cancelled)]
    [InlineData(EmergencyCaseStatus.InProgress, EmergencyCaseStatus.Cancelled)]
    public void Case_allows_valid_transitions(EmergencyCaseStatus from, EmergencyCaseStatus to) =>
        CaseStateMachines.Case.CanTransition(from, to).ShouldBeTrue();

    [Theory]
    [InlineData(EmergencyCaseStatus.New, EmergencyCaseStatus.Resolved)]
    [InlineData(EmergencyCaseStatus.New, EmergencyCaseStatus.Closed)]
    [InlineData(EmergencyCaseStatus.Acknowledged, EmergencyCaseStatus.InProgress)]
    [InlineData(EmergencyCaseStatus.Cancelled, EmergencyCaseStatus.New)]
    [InlineData(EmergencyCaseStatus.Cancelled, EmergencyCaseStatus.InProgress)]
    [InlineData(EmergencyCaseStatus.Closed, EmergencyCaseStatus.Resolved)]
    [InlineData(EmergencyCaseStatus.Resolved, EmergencyCaseStatus.Cancelled)]
    public void Case_rejects_invalid_transitions(EmergencyCaseStatus from, EmergencyCaseStatus to)
    {
        CaseStateMachines.Case.CanTransition(from, to).ShouldBeFalse();
        var ex = Should.Throw<BusinessException>(() => CaseStateMachines.Case.EnsureCanTransition(from, to));
        ex.Code.ShouldBe(MaakomErrorCodes.InvalidTransition);
        ex.Data["from"].ShouldBe(from.ToString());
    }

    [Fact]
    public void Coverage_exceptional_approval_only_from_review()
    {
        CaseStateMachines.Coverage.CanTransition(CoverageVerificationStatus.Ineligible, CoverageVerificationStatus.ExceptionalApproval).ShouldBeFalse();
        CaseStateMachines.Coverage.CanTransition(CoverageVerificationStatus.Pending, CoverageVerificationStatus.ExceptionalApproval).ShouldBeFalse();
        CaseStateMachines.Coverage.CanTransition(CoverageVerificationStatus.UnderReview, CoverageVerificationStatus.ExceptionalApproval).ShouldBeTrue();
        CaseStateMachines.Coverage.AllowedFrom(CoverageVerificationStatus.ExceptionalApproval).ShouldBeEmpty();
    }

    [Fact]
    public void Referral_lifecycle()
    {
        var m = CaseStateMachines.Referral;
        m.CanTransition(InsuranceReferralStatus.NotReferred, InsuranceReferralStatus.Accepted).ShouldBeFalse();
        m.CanTransition(InsuranceReferralStatus.Referred, InsuranceReferralStatus.Acknowledged).ShouldBeTrue();
        m.CanTransition(InsuranceReferralStatus.Acknowledged, InsuranceReferralStatus.Accepted).ShouldBeTrue();
        m.CanTransition(InsuranceReferralStatus.Rejected, InsuranceReferralStatus.Referred).ShouldBeTrue();
        m.CanTransition(InsuranceReferralStatus.Accepted, InsuranceReferralStatus.Rejected).ShouldBeFalse();
    }

    [Fact]
    public void Gop_lifecycle()
    {
        var m = CaseStateMachines.Gop;
        m.CanTransition(GopStatus.NotRequired, GopStatus.Issued).ShouldBeFalse();
        m.CanTransition(GopStatus.Requested, GopStatus.Approved).ShouldBeTrue();
        m.CanTransition(GopStatus.Approved, GopStatus.Issued).ShouldBeTrue();
        m.CanTransition(GopStatus.Issued, GopStatus.Expired).ShouldBeTrue();
        m.CanTransition(GopStatus.Rejected, GopStatus.Issued).ShouldBeFalse();
        m.CanTransition(GopStatus.Expired, GopStatus.Requested).ShouldBeTrue();
    }

    [Fact]
    public void Evacuation_is_strictly_ordered()
    {
        var m = CaseStateMachines.Evacuation;
        m.CanTransition(EvacuationStatus.Requested, EvacuationStatus.Scheduled).ShouldBeFalse();
        m.CanTransition(EvacuationStatus.MedicalReview, EvacuationStatus.Approved).ShouldBeTrue();
        m.CanTransition(EvacuationStatus.InTransit, EvacuationStatus.Cancelled).ShouldBeFalse();
        m.CanTransition(EvacuationStatus.Arrived, EvacuationStatus.Completed).ShouldBeTrue();
        m.AllowedFrom(EvacuationStatus.Completed).ShouldBeEmpty();
    }

    [Fact]
    public void Treatment_can_start_admitted_and_proceed_independently()
    {
        CaseStateMachines.Treatment.CanTransition(TreatmentStatus.Pending, TreatmentStatus.Admitted).ShouldBeTrue();
        CaseStateMachines.Treatment.CanTransition(TreatmentStatus.Pending, TreatmentStatus.Discharged).ShouldBeFalse();
    }

    [Fact]
    public void Every_state_of_every_machine_is_declared()
    {
        Enum.GetValues<EmergencyCaseStatus>().ShouldAllBe(s => CaseStateMachines.Case.AllowedFrom(s) != null);
        foreach (var s in Enum.GetValues<EmergencyCaseStatus>())
            CaseStateMachines.Case.AllTransitions().Any(t => t.From == s || t.To == s).ShouldBeTrue($"{s} unreachable");
        foreach (var s in Enum.GetValues<EvacuationStatus>())
            CaseStateMachines.Evacuation.AllTransitions().Any(t => t.From == s || t.To == s).ShouldBeTrue($"{s} unreachable");
        foreach (var s in Enum.GetValues<GopStatus>())
            CaseStateMachines.Gop.AllTransitions().Any(t => t.From == s || t.To == s).ShouldBeTrue($"{s} unreachable");
    }
}
