using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public sealed class Conveyor : MonoBehaviour
{
    [SerializeField] private Transform entrance;
    [SerializeField] private Transform pickup;
    [SerializeField] private XRGrabInteractable[] prefabs;
    [SerializeField, Min(0.05f)] private float speed = 0.85f;
    [SerializeField, Min(0f)] private float interval = 0.75f;
    [SerializeField, Min(0f)] private float recycleDelay = 5f;

    private sealed class Slot
    {
        public XRGrabInteractable grab;
        public Rigidbody body;
        public float returnAt;
    }

    private Slot[] pool;
    private Slot current;
    private int next;
    private float readyAt;

    private void Awake()
    {
        if (!entrance || !pickup || prefabs == null || prefabs.Length == 0 ||
            System.Array.Exists(prefabs, prefab => !prefab || !prefab.GetComponent<Rigidbody>()))
        {
            Debug.LogError("Configure the conveyor anchors and grabbable prefabs.", this);
            enabled = false;
            return;
        }

        // One reusable instance per entry. Busy slots are skipped until returned.
        pool = new Slot[prefabs.Length];
        for (int i = 0; i < pool.Length; i++)
        {
            var grab = Instantiate(prefabs[i], transform);
            grab.gameObject.SetActive(false);
            grab.selectEntered.AddListener(OnGrabbed);
            pool[i] = new Slot { grab = grab, body = grab.GetComponent<Rigidbody>() };
        }
    }

    private void OnEnable()
    {
        if (pool != null)
            StartCoroutine(Feed());
    }

    private void OnDisable()
    {
        StopAllCoroutines();
    }

    private IEnumerator Feed()
    {
        var tick = new WaitForSeconds(0.1f);
        while (true)
        {
            bool occupied = false;
            foreach (var slot in pool)
            {
                if (!slot.grab.gameObject.activeSelf)
                    continue;

                bool atStation = IsAtStation(slot.body.position);
                if (slot == current)
                    continue;

                occupied |= atStation;
                if (slot.grab.isSelected || atStation)
                    slot.returnAt = float.PositiveInfinity;
                else if (float.IsPositiveInfinity(slot.returnAt))
                    slot.returnAt = Time.time + recycleDelay;
                else if (Time.time >= slot.returnAt)
                    ReturnToPool(slot.grab);
            }

            if (current == null && !occupied && Time.time >= readyAt)
                Dispatch();

            yield return tick;
        }
    }

    private void OnGrabbed(SelectEnterEventArgs args)
    {
        foreach (var slot in pool)
            if (ReferenceEquals(args.interactableObject, slot.grab))
                slot.returnAt = float.PositiveInfinity;

        if (current == null || !ReferenceEquals(args.interactableObject, current.grab))
            return;

        current = null;
        readyAt = Time.time + interval;
    }

    private bool IsAtStation(Vector3 position)
    {
        Vector3 offset = pickup.InverseTransformPoint(position);
        return Mathf.Abs(offset.x) < 0.36f && Mathf.Abs(offset.z) < 0.35f &&
               offset.y > -0.12f && offset.y < 0.55f;
    }

    private void Dispatch()
    {
        for (int i = 0; i < pool.Length; i++)
        {
            var slot = pool[next];
            next = (next + 1) % pool.Length;
            if (slot.grab.gameObject.activeSelf)
                continue;

            current = slot;
            slot.returnAt = float.PositiveInfinity;
            slot.body.isKinematic = true;
            slot.body.useGravity = false;
            slot.body.transform.SetPositionAndRotation(entrance.position, entrance.rotation);
            slot.grab.enabled = false;
            slot.grab.gameObject.SetActive(true);
            return;
        }
    }

    private void FixedUpdate()
    {
        if (current == null)
            return;

        var body = current.body;
        if (current.grab.enabled)
        {
            if (!IsAtStation(body.position))
                current = null;
            return;
        }

        // Let the last physics step finish before giving control to XR.
        var target = pickup.position;
        if (body.position != target)
        {
            body.MovePosition(Vector3.MoveTowards(body.position, target, speed * Time.fixedDeltaTime));
            return;
        }

        body.isKinematic = false;
        body.useGravity = true;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        current.grab.enabled = true;
    }

    public bool ReturnToPool(XRGrabInteractable item)
    {
        if (!item || item.isSelected || pool == null)
            return false;

        foreach (var slot in pool)
        {
            if (slot.grab != item || !item.gameObject.activeSelf)
                continue;

            if (slot == current)
                current = null;
            item.gameObject.SetActive(false);
            item.transform.SetParent(transform, false);
            return true;
        }
        return false;
    }
}
