using UnityEngine;

namespace FPSGame
{
    public partial class BossBrain
    {
        const float MimicStride = 3.3f;
        const float MimicStance = .57f;
        MimicWalkLeg leftMimicLeg, rightMimicLeg;

        void PresentMimicWalk(Vector3 start, Vector3 end, float travel)
        {
            transform.position = Vector3.Lerp(start, end, travel);
            float routeLength = Vector3.Distance(start, end);
            float walked = routeLength * travel;
            float strideBlend = Mathf.SmoothStep(0, 1, Mathf.Min(walked / 1.15f, (routeLength - walked) / 1.6f));
            float cycle = walked / MimicStride + .12f;

            if (strideBlend <= .001f)
            {
                expansionVisual.localPosition = Vector3.zero;
                leftMimicLeg.ResetPose();
                rightMimicLeg.ResetPose();
                SetChestOpening(.13f);
                return;
            }

            float step = cycle * (4 * Mathf.PI);
            expansionVisual.localPosition = new Vector3(Mathf.Sin(cycle * (2 * Mathf.PI)) * .08f,
                (-.13f + Mathf.Cos(step) * .075f), 0) * strideBlend;
            PlaceMimicFoot(leftMimicLeg, Mathf.Repeat(cycle, 1), strideBlend);
            PlaceMimicFoot(rightMimicLeg, Mathf.Repeat(cycle + .5f, 1), strideBlend);
            SetChestOpening(.13f + .055f * strideBlend * (1 + Mathf.Cos(step)));
        }

        void PlaceMimicFoot(MimicWalkLeg leg, float phase, float blend)
        {
            float halfStep = MimicStride * MimicStance * .5f;
            float swing = Mathf.InverseLerp(MimicStance, 1, phase);
            // 디딘 발을 이동 거리만큼 뒤로 보내서 같은 바닥 자리에 머물게 한다.
            float fore = phase <= MimicStance ? halfStep - phase * MimicStride
                : Mathf.SmoothStep(-halfStep, halfStep, swing);
            float lift = Mathf.Sin(Mathf.PI * swing) * .55f;
            float toe = -Mathf.Sin(2 * Mathf.PI * swing) * 9;
            Vector3 ankle = transform.TransformPoint(leg.RestFoot + new Vector3(0, lift, fore) * blend);
            Quaternion flat = transform.rotation * Quaternion.Euler(toe * blend, 0, 0) * leg.RestFootFacing;
            leg.Place(ankle, transform.TransformDirection(leg.RestBend), flat);
        }

        sealed class MimicWalkLeg
        {
            readonly Transform hip, knee, ankle;
            readonly Quaternion hipRest, kneeRest, ankleRest;
            readonly float upperLength, lowerLength;
            public Vector3 RestFoot { get; }
            public Quaternion RestFootFacing { get; }
            public Vector3 RestBend { get; }

            public MimicWalkLeg(Transform root, Transform hip, Transform knee, Transform ankle)
            {
                this.hip = hip; this.knee = knee; this.ankle = ankle;
                hipRest = hip.localRotation;
                kneeRest = knee.localRotation;
                ankleRest = ankle.localRotation;
                upperLength = Vector3.Distance(hip.position, knee.position);
                lowerLength = Vector3.Distance(knee.position, ankle.position);
                RestFoot = root.InverseTransformPoint(ankle.position);
                RestFootFacing = Quaternion.Inverse(root.rotation) * ankle.rotation;
                Vector3 downLeg = (ankle.position - hip.position).normalized;
                RestBend = root.InverseTransformDirection(Vector3.ProjectOnPlane(knee.position - hip.position, downLeg).normalized);
            }

            public void ResetPose()
            {
                hip.localRotation = hipRest;
                knee.localRotation = kneeRest;
                ankle.localRotation = ankleRest;
            }

            public void Place(Vector3 goal, Vector3 bend, Quaternion sole)
            {
                ResetPose();
                Vector3 origin = hip.position;
                Vector3 axis = (goal - origin).normalized;
                float distance = Mathf.Clamp(Vector3.Distance(origin, goal),
                    Mathf.Abs(upperLength - lowerLength) + .002f, upperLength + lowerLength - .002f);
                float along = (upperLength * upperLength + distance * distance - lowerLength * lowerLength) / (2 * distance);
                float height = Mathf.Sqrt(Mathf.Max(0, upperLength * upperLength - along * along));
                Vector3 kneeGoal = origin + axis * along + Vector3.ProjectOnPlane(bend, axis).normalized * height;
                Vector3 ankleGoal = origin + axis * distance;
                hip.rotation = Quaternion.FromToRotation(knee.position - origin, kneeGoal - origin) * hip.rotation;
                knee.rotation = Quaternion.FromToRotation(ankle.position - knee.position, ankleGoal - knee.position) * knee.rotation;
                ankle.rotation = sole;
            }
        }
    }
}
