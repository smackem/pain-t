namespace PainT.Core;

public readonly record struct IntRect(int X, int Y, int Width, int Height)
{
    public static IntRect Empty => default;

    public int Right => X + Width;

    public int Bottom => Y + Height;

    public bool IsEmpty => Width <= 0 || Height <= 0;

    public long Area => IsEmpty ? 0 : (long)Width * Height;

    public static IntRect FromLTRB(int left, int top, int right, int bottom) =>
        new(left, top, right - left, bottom - top);

    public bool Contains(int x, int y) => x >= X && y >= Y && x < Right && y < Bottom;

    public IntRect Intersect(IntRect other)
    {
        int l = Math.Max(X, other.X);
        int t = Math.Max(Y, other.Y);
        int r = Math.Min(Right, other.Right);
        int b = Math.Min(Bottom, other.Bottom);
        return r <= l || b <= t ? Empty : FromLTRB(l, t, r, b);
    }

    public IntRect Union(IntRect other)
    {
        if (IsEmpty)
        {
            return other;
        }

        if (other.IsEmpty)
        {
            return this;
        }

        return FromLTRB(
            Math.Min(X, other.X),
            Math.Min(Y, other.Y),
            Math.Max(Right, other.Right),
            Math.Max(Bottom, other.Bottom));
    }

    public IntRect Inflate(int amount) => IsEmpty
        ? this
        : new IntRect(X - amount, Y - amount, Width + (amount * 2), Height + (amount * 2));

    public IntRect Offset(int dx, int dy) => new(X + dx, Y + dy, Width, Height);
}
