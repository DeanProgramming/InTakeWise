using InTakeWise.Models;
using InTakeWise.Services;
using Xunit;

namespace InTakeWise.Tests;

public class MacroTargetCalculatorTests
{
    [Theory]
    [InlineData(1500, 220, 68, 2)] // Original 220 g protein + 70 g fat cost 1510 kcal.
    [InlineData(1200, 165, 60, 0)] // Protein must also drop to keep the fat floor.
    [InlineData(2500, 220, 68, 252)] // A half-gram carb remainder used to round up.
    public void HeavyCutFitsWholeGrams(int calories, int protein, int fat, int carbs)
    {
        var result = MacroTargetCalculator.Calculate(calories, 100, FitnessGoal.HeavyCut, false);

        Assert.Equal((protein, fat, carbs), (result.Protein, result.Fat, result.Carbs));
    }

    [Fact]
    public void GymCarbIncreaseIsFundedByFat()
    {
        var rest = MacroTargetCalculator.Calculate(2400, 80, FitnessGoal.Maintain, false);
        var gym = MacroTargetCalculator.Calculate(2400, 80, FitnessGoal.Maintain, true);

        Assert.Equal((144, 64, 312, 34), rest);
        Assert.Equal((144, 48, 348, 34), gym);
    }

    [Fact]
    public void AllGoalsAndBothDayTypesMatchCalorieTargets()
    {
        foreach (var goal in Enum.GetValues<FitnessGoal>())
            foreach (var gymDay in new[] { false, true })
                foreach (var weight in new[] { 30, 65, 86, 100, 125, 175, 350 })
                    foreach (var calories in new[] { 1200, 1201, 1202, 1203, 1500, 1855, 2334, 3001, 6000 })
                    {
                        var (protein, fat, carbs, fiber) =
                            MacroTargetCalculator.Calculate(calories, weight, goal, gymDay);

                        Assert.InRange(protein, 90, 220);
                        Assert.True(fat >= 40);
                        Assert.True(carbs >= 0);
                        Assert.InRange(fiber, 25, 45);
                        Assert.Equal(calories, 4 * protein + 9 * fat + 4 * carbs);
                    }
    }

    [Theory]
    [InlineData(719)]
    [InlineData(721)]
    public void RejectsImpossibleWholeGramTargets(int calories)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MacroTargetCalculator.Calculate(calories, 80, FitnessGoal.Maintain, false));
    }
}
