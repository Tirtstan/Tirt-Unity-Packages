using UnityEngine;

namespace Tirt.Core
{
    /// <summary>Allocation-free <see cref="Vector3"/> helpers.</summary>
    public static class Vector3Extensions
    {
        /// <summary>Returns a copy of <paramref name="vector"/> with its X component replaced.</summary>
        public static Vector3 WithX(this Vector3 vector, float x) => new(x, vector.y, vector.z);

        /// <summary>Returns a copy of <paramref name="vector"/> with its Y component replaced.</summary>
        public static Vector3 WithY(this Vector3 vector, float y) => new(vector.x, y, vector.z);

        /// <summary>Returns a copy of <paramref name="vector"/> with its Z component replaced.</summary>
        public static Vector3 WithZ(this Vector3 vector, float z) => new(vector.x, vector.y, z);

        /// <summary>Largest of the X, Y, and Z components without array allocation.</summary>
        public static float MaxComponent(this Vector3 vector) => Mathf.Max(vector.x, Mathf.Max(vector.y, vector.z));

        /// <summary>Largest absolute component without array allocation.</summary>
        public static float MaxAbsComponent(this Vector3 vector) =>
            Mathf.Max(Mathf.Abs(vector.x), Mathf.Max(Mathf.Abs(vector.y), Mathf.Abs(vector.z)));

        /// <summary>Smallest absolute component without array allocation.</summary>
        public static float MinAbsComponent(this Vector3 vector) =>
            Mathf.Min(Mathf.Abs(vector.x), Mathf.Min(Mathf.Abs(vector.y), Mathf.Abs(vector.z)));

        /// <summary>Calculates the squared distance between two vectors.</summary>
        public static float SqrDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dy = a.y - b.y;
            float dz = a.z - b.z;
            return dx * dx + dy * dy + dz * dz;
        }

        /// <summary>Calculates the squared distance from <paramref name="a"/> to <paramref name="b"/>.</summary>
        public static float SqrDistanceTo(this Vector3 a, Vector3 b) => SqrDistance(a, b);

        /// <summary>Returns a normalized random 3D direction vector.</summary>
        public static Vector3 RandomDirection() =>
            new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f)).normalized;
    }
}
