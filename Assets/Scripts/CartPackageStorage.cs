using System.Collections.Generic;
using UnityEngine;

public class CartPackageStorage : MonoBehaviour
{
    [SerializeField] private Transform cartRoot;
    private Transform packageParent;

    private readonly HashSet<Package> packagesInZone = new HashSet<Package>();
    private readonly Dictionary<Package, float> stillTimers =
        new Dictionary<Package, float>();

    private void Awake()
    {
        if (cartRoot == null)
            cartRoot = transform.parent;

        if (cartRoot == null)
            return;

        packageParent = cartRoot.Find("CartPackageStorageRoot");

        if (packageParent == null)
            return;

        packageParent.localPosition = Vector3.zero;
        packageParent.localRotation = Quaternion.identity;

        Vector3 scale = cartRoot.lossyScale;

        packageParent.localScale = new Vector3(
            1f / scale.x,
            1f / scale.y,
            1f / scale.z);
    }

    private void OnTriggerEnter(Collider other)
    {
        TrackPackage(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TrackPackage(other);
    }

    private void OnTriggerExit(Collider other)
    {
        Package package = other.GetComponentInParent<Package>();

        if (package != null)
        {
            packagesInZone.Remove(package);
            stillTimers.Remove(package);
        }
    }

    private void TrackPackage(Collider other)
    {
        Package package = other.GetComponentInParent<Package>();

        if (!CanStore(package))
            return;

        // 已经收纳到这辆车里的包裹不需要重复检测。
        if (package.transform.IsChildOf(cartRoot))
            return;

        packagesInZone.Add(package);
    }

    private bool CanStore(Package package)
    {
        if (package == null || cartRoot == null || package.holder != null)
            return false;

        return package.currentState == PackageState.InWarehouse ||
               package.currentState == PackageState.HeldByPlayer;
    }

    private void Update()
    {
        List<Package> candidates = new List<Package>(packagesInZone);
        List<Package> readyToStore = new List<Package>();

        foreach (Package package in candidates)
        {
            if (!CanStore(package))
            {
                RemovePackage(package);
                continue;
            }

            Rigidbody body = package.GetComponent<Rigidbody>();

            bool nearlyStill =
                body == null ||
                (body.velocity.sqrMagnitude <= 0.04f &&
                 body.angularVelocity.sqrMagnitude <= 0.25f);

            if (nearlyStill && HasSupportBelow(package))
            {
                if (!stillTimers.ContainsKey(package))
                    stillTimers[package] = 0f;

                stillTimers[package] += Time.deltaTime;

                if (stillTimers[package] >= 0.2f)
                    readyToStore.Add(package);
            }
            else
            {
                stillTimers[package] = 0f;
            }
        }

        foreach (Package package in readyToStore)
        {
            if (package != null)
                package.StoreInCart(cartRoot, packageParent);

            RemovePackage(package);
        }
    }

    private bool HasSupportBelow(Package package)
    {
        Collider packageCollider = package.GetComponent<Collider>();

        if (packageCollider == null)
            return false;

        Bounds bounds = packageCollider.bounds;
        float offsetX = bounds.extents.x * 0.6f;
        float offsetZ = bounds.extents.z * 0.6f;
        float rayDistance = 0.15f;

        Vector3[] sampleOffsets =
        {
            Vector3.zero,
            new Vector3(offsetX, 0f, offsetZ),
            new Vector3(offsetX, 0f, -offsetZ),
            new Vector3(-offsetX, 0f, offsetZ),
            new Vector3(-offsetX, 0f, -offsetZ)
        };

        foreach (Vector3 offset in sampleOffsets)
        {
            Vector3 origin = new Vector3(
                bounds.center.x + offset.x,
                bounds.min.y + 0.02f,
                bounds.center.z + offset.z);

            RaycastHit[] hits = Physics.RaycastAll(
                origin,
                Vector3.down,
                rayDistance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.GetComponentInParent<Package>() == package)
                    continue;

                bool supportedByPackage =
                    hit.collider.GetComponentInParent<Package>() != null;

                bool supportedByCart =
                    hit.collider.transform.IsChildOf(cartRoot);

                if (supportedByPackage || supportedByCart)
                    return true;
            }
        }

        return false;
    }

    private void RemovePackage(Package package)
    {
        packagesInZone.Remove(package);
        stillTimers.Remove(package);
    }
}