namespace Tellurian.Trains.Dispatch.Diagrams;

// A point or a direction in a diagram, with y downwards.
internal readonly record struct Point(double X, double Y)
{
    public double Length => double.Hypot(X, Y);

    public double Dot(Point other) => X * other.X + Y * other.Y;

    // The same direction with the length 1; to the right when there is none.
    public Point Unit => Length < 0.001 ? new(1, 0) : new(X / Length, Y / Length);

    // To the left, looking in this direction.
    public Point Left => new(Y, -X);

    public static Point operator +(Point a, Point b) => new(a.X + b.X, a.Y + b.Y);

    public static Point operator -(Point a, Point b) => new(a.X - b.X, a.Y - b.Y);

    public static Point operator *(Point a, double factor) => new(a.X * factor, a.Y * factor);
}
