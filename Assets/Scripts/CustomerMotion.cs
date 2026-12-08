using System;
using UnityEngine;
using UnityEngine.AI;

public class CustomerMotion : MonoBehaviour
{
    private class Limb
    {
        public Transform bone;
        public Quaternion rest;
        public Quaternion lowerArmPose;
    }

    private readonly Limb[] limbs = new Limb[4];
    private NavMeshAgent agent;
    private SkinnedMeshRenderer face;
    private int blinkIndex = -1;
    private bool textureBlink;
    private Texture2D openEyes;
    private Texture2D closedEyes;
    private int faceMaterial;
    private MaterialPropertyBlock faceProperties;
    private static Texture2D blinkTexture;
    private float nextBlink;
    private float phase;
    private float stride;

    public void Initialize(Transform model, Texture2D faceTexture, string faceMaterialName)
    {
        agent = GetComponent<NavMeshAgent>();
        Transform[] joints = model.GetComponentsInChildren<Transform>(true);
        limbs[0] = FindLimb(joints, "UpperArm.L", true);
        limbs[1] = FindLimb(joints, "UpperArm.R", true);
        limbs[2] = FindLimb(joints, "UpperLeg.L", false) ?? FindLimb(joints, "thigh.L", false);
        limbs[3] = FindLimb(joints, "UpperLeg.R", false) ?? FindLimb(joints, "thigh.R", false);

        face = model.GetComponentInChildren<SkinnedMeshRenderer>();
        if (face != null && face.sharedMesh != null)
            blinkIndex = face.sharedMesh.GetBlendShapeIndex("Blink");
        if (blinkIndex < 0 && face != null && faceTexture != null && faceTexture.isReadable &&
            faceMaterialName == "Face")
        {
            faceMaterial = Array.FindIndex(face.sharedMaterials, material => StationVisuals.MatchesMaterial(material, "Face"));
            if (faceMaterial >= 0)
            {
                openEyes = faceTexture;
                closedEyes = GetClosedEyes(faceTexture);
                faceProperties = new MaterialPropertyBlock();
            }
        }

        nextBlink = Time.time + UnityEngine.Random.Range(1.2f, 4f);
    }

    private Limb FindLimb(Transform[] joints, string jointName, bool arm)
    {
        Transform bone = Array.Find(joints, joint =>
            string.Equals(joint.name, jointName, StringComparison.OrdinalIgnoreCase));
        if (bone == null)
            return null;

        Quaternion relaxed = Quaternion.identity;
        if (arm && bone.childCount > 0)
        {
            Vector3 current = bone.parent.InverseTransformDirection(bone.GetChild(0).position - bone.position);
            float side = jointName.EndsWith(".L", StringComparison.Ordinal) ? 1f : -1f;
            Vector3 desired = bone.parent.InverseTransformDirection(-transform.up + transform.right * side * 0.18f);
            relaxed = Quaternion.FromToRotation(current, desired);
        }
        return new Limb { bone = bone, rest = bone.localRotation, lowerArmPose = relaxed };
    }

    private void LateUpdate()
    {
        bool walking = agent != null && agent.enabled && agent.isOnNavMesh && !agent.isStopped;
        float speed = walking ? Vector3.ProjectOnPlane(agent.velocity, Vector3.up).magnitude : 0f;
        stride = Mathf.MoveTowards(stride, Mathf.Clamp01(speed / 1.5f), Time.deltaTime * 6f);
        if (speed > 0.05f)
            phase = Mathf.Repeat(phase + speed * Time.deltaTime * 5.2f, Mathf.PI * 2f);

        float swing = Mathf.Sin(phase) * stride;
        for (int i = 0; i < limbs.Length; i++)
        {
            Limb limb = limbs[i];
            if (limb == null)
                continue;
            float signed = i % 2 == 0 ? swing : -swing;
            float angle = i < 2 ? signed * 24f : -signed * 26f;
            Vector3 axis = limb.bone.parent.InverseTransformDirection(transform.right);
            limb.bone.localRotation = Quaternion.AngleAxis(angle, axis) * limb.lowerArmPose * limb.rest;
        }

        UpdateBlink();
    }

    private void UpdateBlink()
    {
        float elapsed = Time.time - nextBlink;
        if (elapsed >= 0.16f)
        {
            nextBlink = Time.time + UnityEngine.Random.Range(2.5f, 5.2f);
            elapsed = -1f;
        }
        float amount = elapsed >= 0f ? Mathf.Sin(elapsed / 0.16f * Mathf.PI) : 0f;
        if (blinkIndex >= 0)
        {
            face.SetBlendShapeWeight(blinkIndex, amount * 100f);
        }
        else if (closedEyes != null)
        {
            bool blinking = amount > 0.55f;
            if (blinking == textureBlink)
                return;

            textureBlink = blinking;
            Texture2D texture = blinking ? closedEyes : openEyes;
            face.GetPropertyBlock(faceProperties, faceMaterial);
            faceProperties.SetTexture("_MainTex", texture);
            faceProperties.SetTexture("_BaseMap", texture);
            face.SetPropertyBlock(faceProperties, faceMaterial);
        }
    }

    private static Texture2D GetClosedEyes(Texture2D source)
    {
        if (blinkTexture != null)
            return blinkTexture;

        Color32[] pixels = source.GetPixels32();
        for (int y = 147 * source.height / 256; y < 166 * source.height / 256; y++)
        {
            for (int x = 70 * source.width / 256; x < 189 * source.width / 256; x++)
            {
                if (x > 112 * source.width / 256 && x < 143 * source.width / 256)
                    continue;

                int index = (source.height - 1 - y) * source.width + x;
                pixels[index].a = 0;
            }
        }

        blinkTexture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, true);
        blinkTexture.name = "Customer Closed Eyes";
        blinkTexture.wrapMode = source.wrapMode;
        blinkTexture.SetPixels32(pixels);
        blinkTexture.Apply(true, true);
        return blinkTexture;
    }
}
