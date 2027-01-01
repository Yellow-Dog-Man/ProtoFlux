using System.Collections.Generic;

namespace ProtoFlux.Core
{
    internal delegate bool Equaler<E>(E a, E b);

    // This exists for the sole purpose of ensuring that the Equals and NotEquals nodes can properly compare NaN,
    // according to the IEEE floating point spec.
    public class NanComparer<T> : IEqualityComparer<T>
    {
        public static NanComparer<T> Default = new();

        readonly Equaler<T> _equalityComparator;

        public NanComparer()
        {
            if (typeof(T) == typeof(float))
            {
                static bool e(float a, float b) => a == b;
                _equalityComparator = (Equaler<T>)(object)(Equaler<float>)e;
            } else if (typeof(T) == typeof(double))
            {
                static bool e(double a, double b) => a == b;
                _equalityComparator = (Equaler<T>)(object)(Equaler<double>)e;
            } else
            {
                static bool e(T a, T b) => EqualityComparer<T>.Default.Equals(a, b);
                _equalityComparator = e;
            }
        }

        public bool Equals(T x, T y)
        {
            return _equalityComparator(x, y);
        }

        public int GetHashCode(T obj)
        {
            return EqualityComparer<T>.Default.GetHashCode(obj);
        }
    }
}
