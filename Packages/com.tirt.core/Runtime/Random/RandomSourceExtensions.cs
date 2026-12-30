using UnityEngine;

namespace Tirt.Core
{
    /// <summary>Geometry sampling helpers for <see cref="IRandomSource"/>.</summary>
    public static class RandomSourceExtensions
    {
        public static Vector2 InsideUnitCircle(this IRandomSource randomSource)
        {
            while (true)
            {
                Vector2 value = new(randomSource.Range(-1f, 1f), randomSource.Range(-1f, 1f));
                if (value.sqrMagnitude <= 1f)
                    return value;
            }
        }

        public static Vector3 InsideUnitSphere(this IRandomSource randomSource)
        {
            while (true)
            {
                Vector3 value = new(
                    randomSource.Range(-1f, 1f),
                    randomSource.Range(-1f, 1f),
                    randomSource.Range(-1f, 1f)
                );
                if (value.sqrMagnitude <= 1f)
                    return value;
            }
        }
    }
}
