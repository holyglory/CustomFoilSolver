using CustomFoilSolver.Benchmarks;
using CustomFoilSolver.Cases.Contracts;

namespace CustomFoilSolver.Tests;

public sealed class BenchmarkConditionMappingTests
{
    [Fact]
    public void ResolveRuntimeState_uses_explicit_tunnel_properties_when_present()
    {
        var mapping = new BenchmarkConditionMapping(
            PublishedMachNumber: 0.20,
            PublishedReynoldsNumber: 300_000.0,
            RuntimeReferenceChordMeters: 0.5,
            SpeedPolicy: BenchmarkSpeedPolicy.MatchMach,
            ExplicitSpeedMetersPerSecond: null,
            MeshPresetRationale: "Unit test",
            Notes: "Unit test",
            StaticPressurePascal: 98_500.0,
            StaticTemperatureKelvin: 281.0,
            DensityKilogramsPerCubicMeter: 1.18,
            DynamicViscosityPascalSeconds: 1.76e-5,
            SpeedOfSoundMetersPerSecond: 330.0,
            RuntimeMediumProvenance: "Wind tunnel data sheet");

        var resolved = mapping.ResolveRuntimeState(WorkingMediumDefinition.FromPreset(WorkingMediumPreset.Air));

        Assert.Equal(66.0, resolved.Conditions.SpeedMetersPerSecond, 12);
        Assert.Equal(0.20, resolved.Conditions.AchievedMachNumber, 12);
        Assert.Equal(1.18, resolved.Medium.DensityKilogramsPerCubicMeter, 12);
        Assert.Equal(1.76e-5, resolved.Medium.DynamicViscosityPascalSeconds, 12);
        Assert.Equal(330.0, resolved.Medium.ReferenceSpeedOfSoundMetersPerSecond, 12);
        Assert.Equal("Wind tunnel data sheet", resolved.Conditions.MediumPropertyProvenance);
        Assert.NotNull(resolved.Medium.ThermodynamicState);
        Assert.Equal(98_500.0, resolved.Medium.ThermodynamicState!.StaticPressurePascal!.Value, 12);
    }
}
