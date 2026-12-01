using AgenticLab.Examples.ProspectEvaluation.Data;
using AgenticLab.Examples.ProspectEvaluation.Process;
using Xunit;

namespace AgenticLab.Examples.ProspectEvaluation.Tests;

public sealed class ProspectEstimatorTests
{
    internal static readonly Concept Platform = new(DevelopmentType.FixedPlatform, 9, WellType.Vertical, 72.5, ExportRoute.Pipeline, PowerSource.GasTurbine);
    internal static readonly Concept Tieback = new(DevelopmentType.SubseaTieback, 4, WellType.Horizontal, 40, ExportRoute.Pipeline, PowerSource.GasTurbine);

    [Fact]
    public void NpvAndIrrMatchHandCalculations()
    {
        Assert.Equal(0, ProspectEstimator.Npv([-100, 110], 0.10), 9);
        Assert.Equal(-100 + 60 / 1.1 + 60 / 1.21, ProspectEstimator.Npv([-100, 60, 60], 0.10), 9);
        Assert.Equal(0.10, ProspectEstimator.Irr([-100, 110])!.Value, 6);
        Assert.Null(ProspectEstimator.Irr([-100, 50]));
        Assert.Null(ProspectEstimator.Irr([10, 20]));
    }

    [Fact]
    public void EvaluationIsDeterministicAndInternallyConsistent()
    {
        var prospect = ProspectFixtures.Get("lyngholm");
        var evaluation = ProspectEstimator.Evaluate(prospect, Tieback);
        Assert.Equal(ProspectJson.Serialize(evaluation), ProspectJson.Serialize(ProspectEstimator.Evaluate(prospect, Tieback)));

        var cost = evaluation.CostSchedule;
        var economics = evaluation.Economics!;
        Assert.Equal(cost.CapexMusd, cost.WellCostMusd + cost.SurfCostMusd + cost.FacilitiesCostMusd + cost.ContingencyMusd + cost.OwnerCostMusd, 0.5);
        Assert.Equal(cost.CapexMusd, cost.Phasing.Sum(year => year.Musd), 0.5);
        Assert.Equal(economics.Kpis.NpvMusd, economics.CashFlow[^1].CumulativeDiscountedMusd, 0.2);
        Assert.Equal(economics.Kpis.RecoveredMmboe, economics.CashFlow.Sum(year => year.ProductionMmboe), 0.5);
        Assert.True(evaluation.Process.PlateauKboed <= evaluation.Process.CapacityKboed);
        Assert.True(evaluation.Subsurface.LowCaseMmboe < evaluation.Subsurface.RecoverableMmboe && evaluation.Subsurface.RecoverableMmboe < evaluation.Subsurface.HighCaseMmboe);
        Assert.True(cost.Dg2Year <= cost.Dg3Year && cost.Dg3Year < cost.FirstProductionYear);
        Assert.Equal(cost.FirstProductionYear, economics.CashFlow.First(year => year.ProductionMmboe > 0).Year);
        Assert.True(economics.Kpis.NpvMusd > 0);
        Assert.True(economics.Kpis.BreakEvenUsdPerBoe < prospect.Commercial.PriceUsdPerBoe);
        Assert.Equal(economics.Kpis.RiskedNpvMusd, 0.42 * economics.Kpis.NpvMusd - 0.58 * prospect.Resources.ExplorationCostMusd, 0.5);
        Assert.All(prospect.Sources, source => Assert.True(source.Synthetic));
    }

    [Fact]
    public void ATiebackPaysForTheHostCapacityItBooks()
    {
        var prospect = ProspectFixtures.Get("lyngholm");
        var full = ProspectEstimator.Evaluate(prospect, Tieback);
        var smaller = ProspectEstimator.Evaluate(prospect, Tieback with { ProcessingCapacityKboed = 30 });
        Assert.Equal(160, full.Facilities.HostModificationCostMusd);
        Assert.Equal(140, smaller.Facilities.HostModificationCostMusd);
        Assert.True(smaller.CostSchedule.CapexMusd < full.CostSchedule.CapexMusd);
        Assert.True(smaller.Process.PlateauKboed < full.Process.PlateauKboed);
    }

    [Fact]
    public void SensitivitiesMoveInTheExpectedDirection()
    {
        var sensitivities = ProspectEstimator.Evaluate(ProspectFixtures.Get("dypmark"),
            new(DevelopmentType.Fpso, 7, WellType.Horizontal, 180, ExportRoute.Pipeline, PowerSource.GasTurbine)).Economics!.Sensitivities;
        Assert.Equal(new[] { "Price -20%", "Price +20%", "CAPEX +20%", "Volumes -20%" }, sensitivities.Select(item => item.Name).ToArray());
        Assert.True(sensitivities[0].DeltaMusd < 0 && sensitivities[1].DeltaMusd > 0 && sensitivities[2].DeltaMusd < 0 && sensitivities[3].DeltaMusd < 0);
    }

    [Fact]
    public void UnavailableOptionsAreRejectedWithReasons()
    {
        var deep = ProspectFixtures.Get("dypmark");
        var limits = ProspectEstimator.Limits(deep);
        Assert.Contains(limits.Unavailable, reason => reason.StartsWith("FixedPlatform"));
        Assert.Contains(limits.Unavailable, reason => reason.StartsWith("SubseaTieback"));
        Assert.Contains(limits.Unavailable, reason => reason.StartsWith("ShuttleTanker"));
        var error = Assert.Throws<ProspectException>(() => ProspectEstimator.Evaluate(deep, Platform with { ProcessingCapacityKboed = 100 }));
        Assert.Equal(409, error.StatusCode);
        Assert.Contains("fixed platform", error.Message);

        Assert.Empty(limits.Rules);

        var near = ProspectFixtures.Get("lyngholm");
        Assert.Empty(ProspectEstimator.Limits(near).Unavailable);
        Assert.Contains("at most 40 kboed", Assert.Single(ProspectEstimator.Limits(near).Rules));
        Assert.Contains(ProspectEstimator.Check(near, Tieback with { ProcessingCapacityKboed = 60 }), reason => reason.Contains("spare capacity of 40 kboed"));
        Assert.Contains(ProspectEstimator.Check(near, Tieback with { PowerSource = PowerSource.PowerFromShore }), reason => reason.Contains("power from the host"));
        Assert.Contains(ProspectEstimator.Check(near, Tieback with { ProducerCount = 1 }), reason => reason.Contains("between 2 and 12"));
        Assert.Contains(ProspectEstimator.Check(near, Tieback with { ProcessingCapacityKboed = double.NaN }), reason => reason.Contains("Processing capacity"));
        Assert.Equal("Unknown concept option.", Assert.Single(ProspectEstimator.Check(near, Tieback with { WellType = (WellType)9 })));
    }

    [Fact]
    public void OnlyTheMarginalProspectHasNoConceptWithPositiveRiskedNpv()
    {
        Assert.True(Best("tangvik").Kpis.RiskedNpvMusd < 0);
        Assert.True(Best("dypmark").Kpis.RiskedNpvMusd > 0);
        var near = Best("lyngholm");
        Assert.True(near.Kpis.RiskedNpvMusd > 0);
        Assert.Equal(DevelopmentType.SubseaTieback, near.Concept.DevelopmentType);
    }

    [Fact]
    public void ChangingThePowerSourceLeavesFourDisciplineEstimatesUnchanged()
    {
        var prospect = ProspectFixtures.Get("lyngholm");
        var gas = ProspectEstimator.Evaluate(prospect, Platform);
        var shore = ProspectEstimator.Evaluate(prospect, Platform with { PowerSource = PowerSource.PowerFromShore });
        var changed = ProspectDisciplines.All.Where(discipline => ProspectJson.Hash(discipline.Slice(gas)!) != ProspectJson.Hash(discipline.Slice(shore)!))
            .Select(discipline => discipline.Key);
        Assert.Equal(new[] { "facilities", "costSchedule", "operations", "commercial", "economics" }, changed.ToArray());
    }

    private static (Concept Concept, Kpis Kpis) Best(string id)
    {
        var prospect = ProspectFixtures.Get(id);
        return (from type in Enum.GetValues<DevelopmentType>()
                from wells in Enumerable.Range(ProspectEstimator.MinProducers, ProspectEstimator.MaxProducers - ProspectEstimator.MinProducers + 1)
                from well in Enum.GetValues<WellType>()
                from capacity in Enumerable.Range(0, 9).Select(step => prospect.MinCapacityKboed + step * (prospect.MaxCapacityKboed - prospect.MinCapacityKboed) / 8)
                    .Append(Math.Min(prospect.MaxCapacityKboed, prospect.Metocean.HostSpareCapacityKboed))
                from export in Enum.GetValues<ExportRoute>()
                from power in Enum.GetValues<PowerSource>()
                select new Concept(type, wells, well, capacity, export, power))
            .Where(concept => ProspectEstimator.Check(prospect, concept).Count == 0)
            .Select(concept => (concept, ProspectEstimator.Evaluate(prospect, concept).Economics!.Kpis))
            .MaxBy(item => item.Kpis.RiskedNpvMusd);
    }
}
