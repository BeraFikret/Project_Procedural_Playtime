using ProjectProceduralPlaytime.Core.Kit;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Havuzdaki tek Rigidbody: kutu ya da (yuvarlanan eşyada) dışbükey silindir; modeli yoktur, çizimi toplu yapılır.</summary>
    internal sealed class KitPropBody
    {
        private readonly GameObject host;
        private readonly Rigidbody body;
        private readonly BoxCollider box;
        private readonly MeshCollider round;

        public KitPropBody(Transform parent)
        {
            host = new GameObject("KitProp");
            host.SetActive(false);
            host.transform.SetParent(parent, false);
            box = host.AddComponent<BoxCollider>();
            round = host.AddComponent<MeshCollider>();
            round.convex = true;
            round.enabled = false;
            body = host.AddComponent<Rigidbody>();
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.maxDepenetrationVelocity = 1.5f;
            body.linearDamping = 0.15f;
        }

        public KitProp Prop { get; private set; }
        public bool IsAwake => !body.IsSleeping();
        public Vector3 Position => body.position;
        public Rigidbody Body => body;

        /// <summary>Uyanık geçen süre (saniye).</summary>
        public float AwakeSeconds { get; set; }

        public void Begin(KitProp prop, Bounds bounds, Mesh hull, float mass)
        {
            Prop = prop;
            AwakeSeconds = 0f;
            box.enabled = hull == null;
            round.enabled = hull != null;
            if (hull != null) round.sharedMesh = hull;
            else
            {
                box.center = bounds.center;
                box.size = bounds.size;
            }

            Matrix4x4 pose = prop.Pose;
            host.transform.SetPositionAndRotation(pose.GetColumn(3), pose.rotation);
            host.SetActive(true);
            body.position = pose.GetColumn(3);
            body.rotation = pose.rotation;
            body.mass = mass;
            body.angularDamping = hull != null ? 1.1f : 0.4f;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.Sleep();
        }

        public void Push(Vector3 velocity, Vector3 spin)
        {
            body.WakeUp();
            body.linearVelocity = velocity;
            body.angularVelocity = spin;
            AwakeSeconds = 0f;
        }

        public Matrix4x4 ReadPose() => Matrix4x4.TRS(host.transform.position, host.transform.rotation, Vector3.one);

        public void Settle() => body.Sleep();

        public void End()
        {
            host.SetActive(false);
            Prop = null;
        }
    }
}
