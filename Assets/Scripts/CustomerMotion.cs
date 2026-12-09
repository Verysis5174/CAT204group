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
        public Transform elbow;
        public Transform hand;
        public Quaternion elbowRest;
    }

    private readonly Limb[] limbs = new Limb[4];
    private NavMeshAgent agent;
    private CustomerAI customer;
    private Transform head;
    private Quaternion headRest;
    private readonly Transform[] brows = new Transform[2];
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

        head = Array.Find(joints, joint => string.Equals(joint.name, "Head", StringComparison.OrdinalIgnoreCase));
        if (head != null)
        {
            headRest = head.localRotation;
            CreateBrows(faceMaterialName == "Face");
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
        Transform elbow = arm && bone.childCount > 0 ? bone.GetChild(0) : null;
        return new Limb
        {
            bone = bone, rest = bone.localRotation, lowerArmPose = relaxed, elbow = elbow,
            hand = elbow != null && elbow.childCount > 0 ? elbow.GetChild(0) : null,
            elbowRest = elbow == null ? Quaternion.identity : elbow.localRotation
        };
    }

    private void LateUpdate()
    {
        bool walking = agent != null && agent.enabled && agent.isOnNavMesh && !agent.isStopped;
        float speed = walking ? Vector3.ProjectOnPlane(agent.velocity, Vector3.up).magnitude : 0f;
        stride = Mathf.MoveTowards(stride, Mathf.Clamp01(speed / 1.5f), Time.deltaTime * 6f);
        if (speed > 0.05f)
            phase = Mathf.Repeat(phase + speed * Time.deltaTime * 5.2f, Mathf.PI * 2f);

        if (customer == null)
            customer = GetComponent<CustomerAI>();
        Package held = customer != null ? customer.GetPackageHeldByCustomer() : null;
        BoxCollider box = held != null ? held.GetComponent<BoxCollider>() : null;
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
            if (limb.elbow != null)
                limb.elbow.localRotation = limb.elbowRest;
            if (i < 2 && box != null && limb.hand != null)
                PoseCarryingArm(limb, box);
        }

        UpdateExpression();
        UpdateBlink();
    }

    private void PoseCarryingArm(Limb arm, BoxCollider box)
    {
        Vector3 half = box.size * 0.5f;
        float side = Mathf.Sign(transform.InverseTransformPoint(arm.bone.position).x);
        Vector3 center = box.transform.TransformPoint(box.center);
        Vector3 scale = box.transform.lossyScale;
        Vector3 grip = center + transform.right * (side * half.x * Mathf.Abs(scale.x))
            - transform.up * (half.y * Mathf.Abs(scale.y) * 0.55f)
            - transform.forward * (half.z * Mathf.Abs(scale.z) * 0.30f);

        Vector3 shoulder = arm.bone.position;
        Vector3 direction = grip - shoulder;
        if (direction.sqrMagnitude < 0.0001f) return;
        float upper = Vector3.Distance(shoulder, arm.elbow.position);
        float lower = Vector3.Distance(arm.elbow.position, arm.hand.position);
        if (upper < 0.001f || lower < 0.001f) return;
        float reach = Mathf.Clamp(direction.magnitude, Mathf.Abs(upper - lower) + 0.001f,
            upper + lower - 0.001f);
        direction.Normalize();
        Vector3 bend = Vector3.ProjectOnPlane(-transform.up + transform.right * side * 0.45f, direction).normalized;
        float along = (upper * upper - lower * lower + reach * reach) / (2f * reach);
        Vector3 elbowAim = shoulder + direction * along + bend * Mathf.Sqrt(Mathf.Max(0, upper * upper - along * along));
        arm.bone.rotation = Quaternion.FromToRotation(arm.elbow.position - shoulder, elbowAim - shoulder) * arm.bone.rotation;
        arm.elbow.rotation = Quaternion.FromToRotation(arm.hand.position - arm.elbow.position,
            grip - arm.elbow.position) * arm.elbow.rotation;
    }

    private void CreateBrows(bool flatFace)
    {
        float y = flatFace ? 1.65f : 1.63f;
        float z = flatFace ? 0.18f : 0.155f;
        for (int i = 0; i < brows.Length; i++)
        {
            float side = i == 0 ? -1f : 1f;
            GameObject brow = GameObject.CreatePrimitive(PrimitiveType.Cube);
            brow.name = "Expression Brow";
            brow.GetComponent<Collider>().enabled = false;
            brow.transform.SetParent(transform, false);
            brow.transform.localPosition = new Vector3(side * 0.076f, y, z);
            brow.transform.localScale = new Vector3(0.085f, 0.017f, 0.015f);
            brow.transform.SetParent(head, true);
            var tint = new MaterialPropertyBlock();
            tint.SetColor("_Color", new Color(0.15f, 0.07f, 0.04f));
            brow.GetComponent<MeshRenderer>().SetPropertyBlock(tint);
            brow.SetActive(false);
            brows[i] = brow.transform;
        }
    }

    private void UpdateExpression()
    {
        if (head == null || customer == null)
            return;

        float impatience = customer.VisibleImpatience;
        head.localRotation = Quaternion.AngleAxis(impatience * 8f,
            head.parent.InverseTransformDirection(transform.right)) * headRest;
        for (int i = 0; i < brows.Length; i++)
        {
            Transform brow = brows[i];
            if (brow == null) continue;
            brow.gameObject.SetActive(impatience >= 0.4f);
            float side = i == 0 ? -1f : 1f;
            brow.rotation = transform.rotation * Quaternion.Euler(0f, 0f,
                side * Mathf.Lerp(8f, 27f, impatience));
        }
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
