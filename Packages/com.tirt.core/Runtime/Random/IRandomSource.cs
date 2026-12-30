using System.Collections.Generic;

namespace Tirt.Core
{
    /// <summary>
    /// Stateful deterministic random source. Integer ranges are min-inclusive and max-exclusive.
    /// </summary>
    public interface IRandomSource
    {
        int Range(int minInclusive, int maxExclusive);

        float Range(float minInclusive, float maxInclusive);

        bool Chance(float probability);

        void Shuffle<T>(IList<T> values);
    }
}
