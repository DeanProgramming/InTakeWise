using InTakeWise.Models;

namespace InTakeWise.Services
{
    public static class MacroTargetCalculator
    {
        public static (int Protein, int Fat, int Carbs, int Fiber) Calculate(int calories, double weightKg, FitnessGoal goal, bool gymDay)
        {
            const int minProtein = 90;
            const int minFat = 40;

            ArgumentOutOfRangeException.ThrowIfLessThan(calories, minProtein * 4 + minFat * 9);
            int AlignDown(int grams) => grams - (grams - calories % 4) % 4;

            var maxFat = AlignDown((calories - minProtein * 4) / 9);
            if (maxFat < minFat)
            {
                throw new ArgumentOutOfRangeException(nameof(calories), "Cannot fit the minimum protein and fat in whole grams.");
            }

            var floor = Math.Max(minFat, (int)Math.Round(weightKg * 0.6));
            var lowestFat = Math.Min(AlignDown(floor + 3), maxFat);
            var preferredProtein = (int)Math.Round(weightKg * ProteinPerKg(goal));
            var protein = Math.Clamp(preferredProtein, minProtein, Math.Min(220, (calories - lowestFat * 9) / 4));

            var preferredFat = (int)Math.Round(weightKg * FatPerKg(goal));
            var available = calories - protein * 4;

            if (gymDay)
            {
                var baseCarbs = Math.Max(0, (int)Math.Round((available - preferredFat * 9) / 4.0));
                var extraCarbs = (int)Math.Round(baseCarbs * 0.15);
                preferredFat -= (int)Math.Round(extraCarbs * 4.0 / 9);
            }

            var fat = Math.Clamp(AlignDown(Math.Max(minFat, preferredFat) + 1), lowestFat, AlignDown(available / 9));
            var carbs = (available - fat * 9) / 4;
            var fiber = Math.Clamp((int)Math.Round(14.0 * (calories / 1000.0)), 25, 45);
            return (protein, fat, carbs, fiber);
        }

        private static double ProteinPerKg(FitnessGoal g) => g switch
        {
            FitnessGoal.HeavyCut => 2.2,
            FitnessGoal.LightCut => 2.0,
            FitnessGoal.Maintain => 1.8,
            FitnessGoal.LightBulk => 1.7,
            FitnessGoal.HeavyBulk => 1.6,
            _ => 1.8
        };

        private static double FatPerKg(FitnessGoal g) => g switch
        {
            FitnessGoal.HeavyCut or FitnessGoal.LightCut => 0.7,
            FitnessGoal.Maintain => 0.8,
            FitnessGoal.LightBulk or FitnessGoal.HeavyBulk => 0.9,
            _ => 0.8
        };
    }
}
