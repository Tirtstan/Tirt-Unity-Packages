using System;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace Tirt.Core
{
    /// <summary>
    /// Owns deterministic named random streams keyed by an enum <typeparamref name="TStream"/>.
    /// Each stream's seed is derived independently via an integer avalanche hash of the session seed and enum value.
    /// </summary>
    public sealed class SeededRandomRegistry<TStream>
        where TStream : unmanaged, Enum
    {
        private readonly Dictionary<TStream, IRandomSource> streams = new();
        private int sessionSeed;
        private bool hasSeed;

        public int Seed => sessionSeed;
        public bool HasSeed => hasSeed;

        /// <summary>Generates a cryptographically random non-zero 32-bit seed.</summary>
        public static int CreateCryptoSeed()
        {
            byte[] bytes = new byte[sizeof(int)];
            using RandomNumberGenerator generator = RandomNumberGenerator.Create();
            int seed;
            do
            {
                generator.GetBytes(bytes);
                seed = BitConverter.ToInt32(bytes, 0);
            } while (seed == 0);

            return seed;
        }

        /// <summary>Starts or resets all streams using <paramref name="seed"/> (non-zero).</summary>
        public void Begin(int seed)
        {
            if (seed == 0)
                throw new ArgumentOutOfRangeException(nameof(seed), "Seed 0 is reserved for uninitialized state.");

            sessionSeed = seed;
            hasSeed = true;
            streams.Clear();
        }

        /// <summary>Clears all active streams and resets the session seed.</summary>
        public void End()
        {
            streams.Clear();
            sessionSeed = 0;
            hasSeed = false;
        }

        /// <summary>Returns the deterministic random source for <paramref name="stream"/>.</summary>
        public IRandomSource Get(TStream stream)
        {
            if (!hasSeed)
            {
                throw new InvalidOperationException(
                    $"{nameof(SeededRandomRegistry<TStream>)} has no active seed. Call {nameof(Begin)} first."
                );
            }

            if (streams.TryGetValue(stream, out IRandomSource source))
                return source;

            source = new SeededRandomSource(DeriveStreamSeed(sessionSeed, stream));
            streams.Add(stream, source);
            return source;
        }

        /// <summary>
        /// Derives a stable stream seed with an integer avalanche hash. Enum values act as persistent compatibility IDs.
        /// </summary>
        public static int DeriveStreamSeed(int seed, TStream stream)
        {
            uint streamId = Convert.ToUInt32(stream);
            uint value = unchecked((uint)seed);
            value ^= streamId * 0x9E3779B9u;
            value ^= value >> 16;
            value *= 0x7FEB352Du;
            value ^= value >> 15;
            value *= 0x846CA68Bu;
            value ^= value >> 16;
            return unchecked((int)value);
        }
    }
}
