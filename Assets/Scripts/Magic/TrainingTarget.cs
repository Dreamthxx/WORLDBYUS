using System.Collections.Generic;
using UnityEngine;

namespace Boxsand.Magic
{
    public sealed class TrainingTarget : MonoBehaviour
    {
        [SerializeField] Transform board;
        [SerializeField] Renderer center;
        [SerializeField] Material flash;
        static readonly List<TrainingTarget> targets = new();
        public static IReadOnlyList<TrainingTarget> All => targets;
        internal bool Defeated { get; set; }
        internal bool Mobile=>!board;
        internal Vector3 LocalAim {set=>origin=value;}
        public Vector3 Point => transform.TransformPoint(origin);
        public int Hits { get; private set; }
        Vector3 origin;
        Quaternion rest;
        Material normal;
        float age = 1, amplitude;

        void Awake()
        {
            // A mobile practice opponent owns its own recoil and animation.
            if(!board){origin=Vector3.up*.74f;return;}
            origin = board.localPosition;
            rest = board.localRotation;
            normal = center.sharedMaterial;
        }

        void OnEnable() => targets.Add(this);
        void OnDisable() => targets.Remove(this);
        internal Vector3 HitDirection { get; private set; }
        public void Strike(bool direct, Vector3 direction = default)
        {
            HitDirection = direction;
            Hits++;
            if(!board)return;
            amplitude = Mathf.Min(1.35f, amplitude * Mathf.Exp(-age*12) + (direct ? 1 : .47f));
            age = 0;
            center.sharedMaterial = flash;
            Pose();
        }

        public void ResetHits()
        {
            Hits = 0;
            if(!board)return;
            age = 1;
            amplitude = 0;
            board.localRotation = rest;
            board.localPosition = origin;
            center.sharedMaterial = normal;
        }

        void Pose()
        {
            float recoil = age >= .46f ? 0 : amplitude * Mathf.Cos(age*31) * Mathf.Exp(-age*11);
            board.localRotation = rest * Quaternion.Euler(-17*recoil,0,0);
            board.localPosition = origin - Vector3.forward*(recoil*.21f);
        }

        void Update()
        {
            if (age >= .46f) return;
            age += Time.deltaTime;
            Pose();
            if (age >= .1f && center.sharedMaterial != normal) center.sharedMaterial = normal;
        }
    }
}
