namespace 光线追踪.util;

public class Interval
{
    public double Min;
    public double Max;
    public Interval()
    {
        this.Min = double.PositiveInfinity;
        this.Max = double.NegativeInfinity;
    }
    public Interval(double min, double max)
    {
        Min = min;
        Max = max;
    }

    public double Size()
    {
        return Max - Min;
    }

    public bool Contains(double x)
    {
        return x >= Min && x <= Max;
    }

    public bool Surrounds(double x)
    {
        return x > Min && x < Max;
    }

}
