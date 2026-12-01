namespace AgenticLab.Examples.ProspectEvaluation.Process;

/// <summary>Deterministic screening formulas over the synthetic fixtures. Illustrative only, not engineering or investment guidance.</summary>
internal static class ProspectEstimator
{
    public const int MinProducers = 2;
    public const int MaxProducers = 12;
    public const int BaseYear = 2027;
    private const int MaxProductionYears = 25;
    private const double VariableOpexUsdPerBoe = 2.5;

    private sealed record Technical(SubsurfaceSlice Subsurface, WellsSlice Wells, SurfSlice Surf, ProcessSlice Process, FacilitiesSlice Facilities,
        CostScheduleSlice CostSchedule, OperationsSlice Operations, CommercialSlice Commercial, double[] Volumes, double[] Opex, double[] Capex,
        int FirstProductionIndex, double CapexTotal, double Abandonment, string Limit, string LargestCost);

    private readonly record struct Row(double Production, double Revenue, double Capex, double Opex, double Tax, double Net);

    public static ConceptLimits Limits(Prospect prospect)
    {
        var sea = prospect.Metocean;
        var unavailable = new List<string>();
        if (sea.WaterDepthMetres > 200) unavailable.Add($"FixedPlatform: water depth {sea.WaterDepthMetres} m exceeds the 200 m jacket limit.");
        if (sea.DistanceToHostKm > 60) unavailable.Add($"SubseaTieback: the nearest host is {sea.DistanceToHostKm} km away; the tie-back limit is 60 km.");
        if (sea.DistanceToShoreKm > 200) unavailable.Add($"PowerFromShore: {sea.DistanceToShoreKm} km to shore exceeds the 200 km cable limit.");
        if (prospect.Reservoir.GasFraction > 0.5) unavailable.Add("ShuttleTanker: a gas-dominated stream needs pipeline export.");
        string[] rules = sea.DistanceToHostKm > 60 ? [] :
            [T($"A SubseaTieback uses the host's processing, export and power: at most {sea.HostSpareCapacityKboed:0} kboed, exportRoute Pipeline and powerSource GasTurbine.")];
        return new(MinProducers, MaxProducers, prospect.MinCapacityKboed, prospect.MaxCapacityKboed, unavailable.ToArray(), rules);
    }

    /// <summary>Reasons the concept cannot be evaluated; empty when it is feasible.</summary>
    public static IReadOnlyList<string> Check(Prospect prospect, Concept concept)
    {
        var sea = prospect.Metocean;
        var reasons = new List<string>();
        if (!Enum.IsDefined(concept.DevelopmentType) || !Enum.IsDefined(concept.WellType)
            || !Enum.IsDefined(concept.ExportRoute) || !Enum.IsDefined(concept.PowerSource))
            return ["Unknown concept option."];
        if (concept.ProducerCount is < MinProducers or > MaxProducers)
            reasons.Add($"Producer count must be between {MinProducers} and {MaxProducers}.");
        if (!double.IsFinite(concept.ProcessingCapacityKboed) || concept.ProcessingCapacityKboed < prospect.MinCapacityKboed
            || concept.ProcessingCapacityKboed > prospect.MaxCapacityKboed)
            reasons.Add(T($"Processing capacity must be between {prospect.MinCapacityKboed:0} and {prospect.MaxCapacityKboed:0} kboed."));
        if (concept.DevelopmentType == DevelopmentType.FixedPlatform && sea.WaterDepthMetres > 200)
            reasons.Add($"A fixed platform is not available in {sea.WaterDepthMetres} m of water.");
        if (concept.DevelopmentType == DevelopmentType.SubseaTieback)
        {
            if (sea.DistanceToHostKm > 60) reasons.Add($"A tie-back is not available: the nearest host is {sea.DistanceToHostKm} km away.");
            if (concept.ProcessingCapacityKboed > sea.HostSpareCapacityKboed)
                reasons.Add(T($"A tie-back cannot process more than the host's spare capacity of {sea.HostSpareCapacityKboed:0} kboed."));
            if (concept.ExportRoute != ExportRoute.Pipeline) reasons.Add("A tie-back exports through the host; choose Pipeline.");
            if (concept.PowerSource != PowerSource.GasTurbine) reasons.Add("A tie-back takes power from the host; choose GasTurbine.");
        }
        if (concept.PowerSource == PowerSource.PowerFromShore && sea.DistanceToShoreKm > 200)
            reasons.Add($"Power from shore is not available {sea.DistanceToShoreKm} km from shore.");
        if (concept.ExportRoute == ExportRoute.ShuttleTanker && prospect.Reservoir.GasFraction > 0.5)
            reasons.Add("A gas-dominated stream needs pipeline export.");
        return reasons;
    }

    /// <summary>Evaluates all nine discipline slices for a feasible concept.</summary>
    public static Evaluation Evaluate(Prospect prospect, Concept concept)
    {
        if (Check(prospect, concept) is { Count: > 0 } reasons) throw new ProspectException(409, string.Join(" ", reasons));
        var terms = prospect.Commercial;
        var technical = Build(prospect, concept, 1);
        var rows = Rows(technical, terms.PriceUsdPerBoe, 1, terms.TaxRate);
        var npv = Npv(rows, terms.DiscountRate);
        var breakEven = BreakEven(technical, terms);
        var recovered = technical.Volumes.Sum();
        var chance = prospect.Resources.ProbabilityOfSuccess;
        var risked = chance * npv - (1 - chance) * prospect.Resources.ExplorationCostMusd;
        var kpis = new Kpis(R(npv), Irr(rows) is { } irr ? R(irr * 100) : null, breakEven is { } price ? R(price) : null,
            R((technical.CapexTotal + technical.Abandonment + technical.Opex.Sum()) / recovered), R(risked), chance,
            technical.CostSchedule.CapexMusd, R(recovered), technical.Process.PlateauKboed, technical.CostSchedule.FirstProductionYear);

        var cumulative = 0.0;
        var cashFlow = rows.Select((row, index) =>
        {
            cumulative += row.Net / Math.Pow(1 + terms.DiscountRate, index);
            return new CashFlowYear(BaseYear + index, R(row.Production, 2), R(row.Revenue), R(row.Capex), R(row.Opex), R(row.Tax), R(row.Net), R(cumulative));
        }).ToArray();

        double Case(Technical basis, double priceFactor, double capexFactor) =>
            Npv(Rows(basis, terms.PriceUsdPerBoe * priceFactor, capexFactor, terms.TaxRate), terms.DiscountRate);
        Sensitivity Entry(string name, double value) => new(name, R(value), R(value - npv));
        Sensitivity[] sensitivities =
        [
            Entry("Price -20%", Case(technical, 0.8, 1)), Entry("Price +20%", Case(technical, 1.2, 1)),
            Entry("CAPEX +20%", Case(technical, 1, 1.2)), Entry("Volumes -20%", Case(Build(prospect, concept, 0.8), 1, 1)),
        ];

        var notes = new List<string>
        {
            $"Plateau is limited by {technical.Limit}.",
            technical.LargestCost,
            T($"Risked NPV = {chance:0.##} x NPV - {1 - chance:0.##} x {prospect.Resources.ExplorationCostMusd:0} MUSD exploration cost."),
        };
        if (npv <= 0) notes.Add("NPV is not positive at the base price.");
        if (breakEven is null) notes.Add("No break-even price below 400 USD/boe.");
        var economics = new EconomicsSlice([terms.Source.Id, prospect.Resources.Source.Id], concept, kpis, cashFlow, sensitivities, notes.ToArray());
        return new(technical.Subsurface, technical.Wells, technical.Surf, technical.Process, technical.Facilities,
            technical.CostSchedule, technical.Operations, technical.Commercial, economics);
    }

    /// <summary>Net present value of yearly amounts, discounted to the first year.</summary>
    public static double Npv(IReadOnlyList<double> amounts, double rate) =>
        amounts.Select((amount, index) => amount / Math.Pow(1 + rate, index)).Sum();

    /// <summary>Internal rate of return as a fraction, or null when the series never repays its outlays.</summary>
    public static double? Irr(IReadOnlyList<double> amounts)
    {
        if (!amounts.Any(amount => amount < 0) || Npv(amounts, 0) <= 0) return null;
        double low = 0, high = 10;
        if (Npv(amounts, high) > 0) return null;
        for (var step = 0; step < 60; step++)
        {
            var middle = (low + high) / 2;
            if (Npv(amounts, middle) > 0) low = middle; else high = middle;
        }
        return low;
    }

    private static double Npv(Row[] rows, double rate) => Npv(rows.Select(row => row.Net).ToArray(), rate);
    private static double? Irr(Row[] rows) => Irr(rows.Select(row => row.Net).ToArray());

    private static double? BreakEven(Technical technical, CommercialTerms terms)
    {
        double low = 0, high = 400;
        if (Npv(Rows(technical, high, 1, terms.TaxRate), terms.DiscountRate) < 0) return null;
        for (var step = 0; step < 50; step++)
        {
            var middle = (low + high) / 2;
            if (Npv(Rows(technical, middle, 1, terms.TaxRate), terms.DiscountRate) >= 0) high = middle; else low = middle;
        }
        return high;
    }

    // Losses are carried forward and offset later taxable income; the final year holds abandonment only.
    private static Row[] Rows(Technical technical, double price, double capexFactor, double taxRate)
    {
        var first = technical.FirstProductionIndex;
        var rows = new Row[first + technical.Volumes.Length + 1];
        var losses = 0.0;
        for (var index = 0; index < rows.Length; index++)
        {
            var producing = index >= first && index - first < technical.Volumes.Length;
            var production = producing ? technical.Volumes[index - first] : 0;
            var opex = producing ? technical.Opex[index - first] : 0;
            var capex = ((index < technical.Capex.Length ? technical.Capex[index] : 0) + (index == rows.Length - 1 ? technical.Abandonment : 0)) * capexFactor;
            var revenue = production * price;
            var beforeTax = revenue - capex - opex;
            var tax = 0.0;
            if (beforeTax < 0) losses -= beforeTax;
            else
            {
                var offset = Math.Min(losses, beforeTax);
                losses -= offset;
                tax = (beforeTax - offset) * taxRate;
            }
            rows[index] = new(production, revenue, capex, opex, tax, beforeTax - tax);
        }
        return rows;
    }

    private static Technical Build(Prospect prospect, Concept concept, double volumeFactor)
    {
        var (resources, rock, sea, bench, terms) = (prospect.Resources, prospect.Reservoir, prospect.Metocean, prospect.Benchmarks, prospect.Commercial);
        var tieback = concept.DevelopmentType == DevelopmentType.SubseaTieback;
        var platform = concept.DevelopmentType == DevelopmentType.FixedPlatform;
        var oil = rock.GasFraction <= 0.5;
        var shorePower = concept.PowerSource == PowerSource.PowerFromShore;
        var shuttle = concept.ExportRoute == ExportRoute.ShuttleTanker;

        // Subsurface: more and longer wells drain more of the mean resource, with diminishing returns.
        var ratePerWell = rock.VerticalWellRateKboed * concept.WellType switch { WellType.Vertical => 1.0, WellType.Deviated => 1.25, _ => 1.6 };
        var potential = ratePerWell * concept.ProducerCount;
        var drainage = Math.Min(1, 0.40 + 0.07 * concept.ProducerCount * concept.WellType switch { WellType.Vertical => 1.0, WellType.Deviated => 1.1, _ => 1.3 });
        var recoverable = resources.MeanMmboe * drainage * volumeFactor;
        var subsurfaceNotes = new List<string>();
        if (drainage < 0.7) subsurfaceNotes.Add(T($"The wells drain {drainage * 100:0}% of the mean resource; more or longer wells would recover more."));
        if (drainage >= 1) subsurfaceNotes.Add("The wells already drain the full mean resource; further wells add rate, not volume.");
        if (rock.PermeabilityMd < 100 && concept.WellType == WellType.Vertical) subsurfaceNotes.Add($"Permeability of {rock.PermeabilityMd} mD favours deviated or horizontal wells.");
        var subsurface = new SubsurfaceSlice([resources.Source.Id, rock.Source.Id], concept.ProducerCount, concept.WellType, R(ratePerWell),
            R(potential), R(drainage, 3), R(recoverable), R(resources.P90Mmboe * drainage), R(resources.P10Mmboe * drainage), subsurfaceNotes.ToArray());

        // Wells: one rig drills all wells in sequence; oil cases add one injector per three producers.
        var injectors = oil ? (int)Math.Ceiling(concept.ProducerCount / 3.0) : 0;
        var wellCount = concept.ProducerCount + injectors;
        var highPressure = rock.PressureBar > 690;
        var costPerWell = bench.WellCostMusd * concept.WellType switch { WellType.Vertical => 1.0, WellType.Deviated => 1.2, _ => 1.45 }
            * (1 + rock.DepthMetres / 10000.0) * (highPressure ? 1.3 : 1);
        var wellCost = costPerWell * wellCount;
        var daysPerWell = 50 * concept.WellType switch { WellType.Vertical => 1.0, WellType.Deviated => 1.15, _ => 1.3 } * (highPressure ? 1.4 : 1);
        var drillingMonths = (int)Math.Ceiling(wellCount * daysPerWell / 30);
        var wellNotes = new List<string> { "One rig drills all wells in sequence." };
        if (highPressure) wellNotes.Add($"Reservoir pressure of {rock.PressureBar} bar is treated as high pressure; cost and drilling time include an allowance.");
        var wells = new WellsSlice([rock.Source.Id, bench.Source.Id], concept.ProducerCount, injectors, concept.WellType, highPressure,
            R(costPerWell), R(wellCost), drillingMonths, wellNotes.ToArray());

        // SURF: every well is subsea unless a fixed platform carries dry trees.
        var trees = platform ? 0 : wellCount;
        var manifolds = platform ? 0 : (int)Math.Ceiling(trees / 4.0);
        var flowlineKm = tieback ? sea.DistanceToHostKm : platform ? 0 : 3.0 * manifolds;
        var surfCost = (trees * bench.TreeCostMusd + manifolds * bench.ManifoldCostMusd
            + flowlineKm * (bench.FlowlineCostMusdPerKm + bench.UmbilicalCostMusdPerKm)) * (1 + sea.WaterDepthMetres / 3000.0);
        var tieIn = tieback ? $"Tie-back to the existing host {sea.DistanceToHostKm} km away"
            : platform ? "Dry trees on the platform; no subsea system" : "Infield flowlines to the new FPSO";
        var surfNotes = new List<string>();
        if (!platform && sea.WaterDepthMetres > 500) surfNotes.Add($"Water depth of {sea.WaterDepthMetres} m adds a deep-water installation allowance.");
        if (tieback && sea.DistanceToHostKm > 40) surfNotes.Add($"A {sea.DistanceToHostKm} km tie-back is long; flow assurance is not modelled here.");
        var surf = new SurfSlice([sea.Source.Id, bench.Source.Id], concept.DevelopmentType, trees, manifolds, R(flowlineKm), R(flowlineKm),
            tieIn, R(surfCost), surfNotes.ToArray());

        // Process: plateau is the lower of well potential and processing capacity.
        var capacity = concept.ProcessingCapacityKboed;
        var plateau = Math.Min(potential, capacity);
        var gasRich = rock.GasFraction > 0.3;
        var processWeight = tieback ? 0 : capacity * 110 * (gasRich ? 1.2 : 1);
        string[] equipment = tieback ? ["Host inlet separator and metering upgrade"] :
        [
            $"{(int)Math.Ceiling(capacity / 60)} separation train(s)",
            gasRich ? "Gas compression and dehydration" : "Gas handling for fuel and export",
            oil ? "Water injection" : "Condensate stabilisation",
        ];
        var processNotes = new List<string>();
        if (potential > capacity) processNotes.Add(T($"Well potential exceeds capacity by {potential - capacity:0.#} kboed; wells are choked back at plateau."));
        if (plateau / capacity < 0.75) processNotes.Add(T($"Only {plateau / capacity * 100:0}% of the processing capacity is used at plateau."));
        if (tieback) processNotes.Add("Capacity is booked on the existing host; no new process plant is built.");
        var process = new ProcessSlice([rock.Source.Id, sea.Source.Id], concept.DevelopmentType, R(capacity), R(plateau), R(plateau / capacity, 3),
            equipment, R(processWeight, 0), processNotes.ToArray());

        // Facilities: topside weight follows process capacity; a tie-back reuses the host.
        var topsideWeight = tieback ? 0 : processWeight + 4000 + (shorePower ? 600 : 1500);
        var topsideCost = topsideWeight * bench.TopsideCostMusdPerTonne;
        var (substructure, substructureCost) = concept.DevelopmentType switch
        {
            DevelopmentType.SubseaTieback => ("Existing host platform", 0.0),
            DevelopmentType.FixedPlatform => ("Steel jacket", sea.WaterDepthMetres * bench.JacketCostMusdPerMetre),
            _ => ("Ship-shaped FPSO with turret mooring", bench.FpsoHullCostMusd + sea.WaterDepthMetres * 0.15),
        };
        var exportCost = tieback ? 0 : !shuttle ? sea.DistanceToShoreKm * bench.ExportPipelineCostMusdPerKm : platform ? 250 : 0;
        var powerCost = shorePower ? sea.DistanceToShoreKm * bench.PowerCableCostMusdPerKm : 0;
        var hostCost = tieback ? bench.HostModificationCostMusd * (0.5 + 0.5 * capacity / sea.HostSpareCapacityKboed) : 0;
        var facilitiesCost = topsideCost + substructureCost + exportCost + powerCost + hostCost;
        var facilityNotes = new List<string>();
        if (shuttle && platform) facilityNotes.Add("Shuttle export from a fixed platform needs a storage unit (250 MUSD allowance).");
        if (shuttle && sea.SignificantWaveHeightMetres > 3.5) facilityNotes.Add(T($"Significant wave height of {sea.SignificantWaveHeightMetres:0.#} m causes offloading downtime."));
        if (tieback) facilityNotes.Add("Processing, power and export use the existing host; its modification cost grows with the capacity booked.");
        var facilities = new FacilitiesSlice([sea.Source.Id, bench.Source.Id], concept.DevelopmentType, substructure, R(topsideWeight, 0),
            R(topsideCost), R(substructureCost), concept.ExportRoute, R(exportCost), concept.PowerSource, R(powerCost), R(hostCost),
            R(facilitiesCost), facilityNotes.ToArray());

        // Cost and schedule: months count from the start of the base year.
        var direct = wellCost + surfCost + facilitiesCost;
        var capexTotal = direct * 1.23;
        var sanction = 12 + Math.Max(12, terms.PermittingMonths);
        var fabrication = concept.DevelopmentType switch { DevelopmentType.SubseaTieback => 18, DevelopmentType.FixedPlatform => 30, _ => 36 };
        var installation = sea.SeasonalIce ? 12 : 6;
        var drillStart = sanction + 9;
        var mechanical = Math.Max(sanction + fabrication + installation, drillStart + (int)Math.Ceiling(drillingMonths / 2.0));
        var firstProductionMonth = mechanical + 3;
        var firstIndex = firstProductionMonth / 12;
        var sanctionIndex = sanction / 12;
        var capex = new double[firstIndex + 1];
        for (var index = 0; index < sanctionIndex; index++) capex[index] = capexTotal * 0.03 / sanctionIndex;
        var span = firstIndex - sanctionIndex + 1;
        var weights = Enumerable.Range(0, span).Select(index => (double)(index + 1) * (span - index)).ToArray();
        for (var index = 0; index < span; index++) capex[sanctionIndex + index] += capexTotal * 0.97 * weights[index] / weights.Sum();
        SchedulePhase[] phases =
        [
            new("Concept", 0, 12), new("FEED and permitting", 12, sanction), new("Drilling", drillStart, drillStart + drillingMonths),
            new("Fabrication", sanction, sanction + fabrication), new("Installation", sanction + fabrication, sanction + fabrication + installation),
            new("Commissioning", mechanical, firstProductionMonth),
        ];
        var scheduleNotes = new List<string>();
        if (terms.PermittingMonths > 12) scheduleNotes.Add($"Permitting of {terms.PermittingMonths} months sets the investment decision date.");
        if (drillStart + (int)Math.Ceiling(drillingMonths / 2.0) > sanction + fabrication + installation) scheduleNotes.Add("Drilling, not fabrication, is on the critical path to first production.");
        if (sea.SeasonalIce) scheduleNotes.Add("Seasonal ice limits the installation window.");
        var costSchedule = new CostScheduleSlice([bench.Source.Id, terms.Source.Id], R(wellCost), R(surfCost), R(facilitiesCost), R(direct * 0.15),
            R(direct * 0.08), R(capexTotal), capex.Select((amount, index) => new YearAmount(BaseYear + index, R(amount))).ToArray(), phases,
            BaseYear + 1, BaseYear + sanctionIndex, BaseYear + firstIndex, scheduleNotes.ToArray());

        // Operations: plateau until 60% of the recoverable volume is produced, then an 18% yearly decline.
        var uptime = concept.DevelopmentType switch { DevelopmentType.SubseaTieback => 0.90, DevelopmentType.FixedPlatform => 0.94, _ => 0.92 }
            + (shorePower ? 0.01 : 0) - (shuttle && sea.SignificantWaveHeightMetres > 3.5 ? 0.02 : 0);
        var fixedOpex = concept.DevelopmentType switch
        {
            DevelopmentType.SubseaTieback => 25 + 2.0 * wellCount, DevelopmentType.FixedPlatform => 70 + 2.5 * wellCount, _ => 110 + 3.0 * wellCount,
        };
        var tariff = tieback ? terms.HostTariffUsdPerBoe : shuttle ? terms.ShuttleCostUsdPerBoe : terms.PipelineTariffUsdPerBoe;
        var powerOpex = shorePower ? 12.0 : 0;
        var carbon = shorePower ? 2.0 : concept.DevelopmentType switch { DevelopmentType.SubseaTieback => 8.0, DevelopmentType.FixedPlatform => 11.0, _ => 14.0 };
        var perBoe = VariableOpexUsdPerBoe + tariff + carbon * terms.Co2CostUsdPerTonne / 1000;
        var volumes = new List<double>();
        var (produced, rate) = (0.0, plateau);
        for (var year = 0; year < MaxProductionYears && recoverable - produced > 0.01; year++)
        {
            if (year > 0 && produced >= 0.6 * recoverable) rate *= 0.82;
            if (rate < 0.1 * plateau) break;
            var volume = Math.Min(recoverable - produced, rate * 0.365 * uptime * (year == 0 ? (12 - firstProductionMonth % 12) / 12.0 : 1));
            volumes.Add(volume);
            produced += volume;
        }
        var operationNotes = new List<string> { T($"Emissions are {carbon:0.#} kg CO2 per boe at {terms.Co2CostUsdPerTonne:0} USD per tonne.") };
        if (tieback) operationNotes.Add("Uptime depends on the host's availability.");
        var operations = new OperationsSlice([sea.Source.Id, bench.Source.Id], R(uptime, 2), R(fixedOpex), VariableOpexUsdPerBoe, tariff, powerOpex,
            R(fixedOpex + powerOpex + plateau * 0.365 * uptime * perBoe), volumes.Count, operationNotes.ToArray());

        var commercialNotes = new List<string>();
        if (!oil) commercialNotes.Add("Gas sales need a transport and processing agreement before the investment decision.");
        if (tieback) commercialNotes.Add(T($"A tie-back needs an agreement with the host owner; the tariff is {terms.HostTariffUsdPerBoe:0.#} USD/boe."));
        if (!shorePower && carbon > 10) commercialNotes.Add("Gas-turbine power gives the highest emissions of the available options.");
        var commercial = new CommercialSlice([terms.Source.Id, resources.Source.Id], terms.Licence, terms.PriceUsdPerBoe, terms.TaxRate,
            terms.DiscountRate, tariff, carbon, terms.Co2CostUsdPerTonne, terms.PermittingMonths, commercialNotes.ToArray());

        var limit = potential < capacity ? "well potential" : tieback && capacity >= sea.HostSpareCapacityKboed ? "the host's spare capacity" : "processing capacity";
        var (largestName, largestCost) = new[] { ("Wells", wellCost), ("SURF", surfCost), ("Facilities", facilitiesCost) }.MaxBy(item => item.Item2);
        return new(subsurface, wells, surf, process, facilities, costSchedule, operations, commercial, volumes.ToArray(),
            volumes.Select(volume => fixedOpex + powerOpex + volume * perBoe).ToArray(), capex, firstIndex, capexTotal, capexTotal * 0.08, limit,
            T($"Largest cost element: {largestName} at {largestCost:0} MUSD ({largestCost / direct * 100:0}% of direct cost)."));
    }

    private static double R(double value, int digits = 1) => Math.Round(value, digits, MidpointRounding.AwayFromZero);
    private static string T(FormattableString text) => FormattableString.Invariant(text);
}
