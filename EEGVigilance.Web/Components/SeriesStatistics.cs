namespace EEGVigilance.Web.Components;

public sealed record SeriesStatistics(double Min, double Q1, double Median, double Q3, double Max, double Mean)
{
    public static SeriesStatistics Calculate(IEnumerable<double> values)
    {
        var sorted = values.Order().ToArray();
        if (sorted.Length == 0 || sorted.Any(value => !double.IsFinite(value)))
        {
            throw new ArgumentException("The series must contain finite values.", nameof(values));
        }

        double Quantile(double fraction)
        {
            var position = (sorted.Length - 1) * fraction;
            var lower = (int)position;
            var upper = (int)Math.Ceiling(position);
            return sorted[lower] + (sorted[upper] - sorted[lower]) * (position - lower);
        }

        return new(sorted[0], Quantile(0.25), Quantile(0.5), Quantile(0.75), sorted[^1], sorted.Average());
    }
}
