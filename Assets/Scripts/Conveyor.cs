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
    [SerializeField] private Transform workArea;
    public DismantlingStation Station { get; private set; }

    private sealed class Slot
    {
        public XRGrabInteractable grab;
        public Rigidbody body;
        public BoxCollider box;
        public float returnAt = float.PositiveInfinity;
    }

    private Slot[] pool;
    private Slot current;
    private Slot onBench;
    private int next;
    private float readyAt;
    private bool released;

    public XRGrabInteractable Workpiece => onBench?.grab;
    public XRGrabInteractable WaitingItem => current != null && current.grab.enabled ? current.grab : null;

    private void Awake()
    {
        if (!entrance || !pickup || !workArea || prefabs == null || prefabs.Length == 0 ||
            System.Array.Exists(prefabs, p => !p || !p.GetComponent<BoxCollider>() || !p.GetComponent<Rigidbody>()))
        {
            Debug.LogError("Configure the conveyor anchors, work area and equipment prefabs.", this);
            enabled = false;
            return;
        }

        Station = workArea.GetComponent<DismantlingStation>();
        pool = new Slot[prefabs.Length];
        for (int i = 0; i < pool.Length; i++)
        {
            var grab = Instantiate(prefabs[i], transform);
            grab.gameObject.SetActive(false);
            grab.selectEntered.AddListener(OnGrabbed);
            grab.selectExited.AddListener(OnReleased);
            pool[i] = new Slot
            {
                grab = grab,
                body = grab.GetComponent<Rigidbody>(),
                box = grab.GetComponent<BoxCollider>()
            };
        }
    }

    private void OnEnable()
    {
        if (pool != null)
            StartCoroutine(Feed());
    }

    private void OnDisable() => StopAllCoroutines();

    private IEnumerator Feed()
    {
        var tick = new WaitForSeconds(0.1f);
        while (true)
        {
            foreach (var slot in pool)
            {
                if (!slot.grab.gameObject.activeSelf || slot.grab.isSelected || slot == onBench)
                    continue;

                if (slot == current)
                {
                    if (slot.grab.enabled && !released && !AtPickup(slot.body.position))
                        Place(slot, pickup);
                }
                else if (Time.time >= slot.returnAt)
                    ReturnToPool(slot.grab);
            }

            if (current == null && Time.time >= readyAt)
                Dispatch();

            yield return tick;
        }
    }

    private bool AtPickup(Vector3 position)
    {
        var offset = pickup.InverseTransformPoint(position);
        return Mathf.Abs(offset.x) < .36f && Mathf.Abs(offset.z) < .35f &&
               offset.y > -.12f && offset.y < .55f;
    }

    private void OnGrabbed(SelectEnterEventArgs args)
    {
        if (onBench != null && ReferenceEquals(args.interactableObject, onBench.grab))
            onBench.body.constraints = RigidbodyConstraints.None;
    }

    private void OnReleased(SelectExitEventArgs args)
    {
        foreach (var slot in pool)
        {
            if (!ReferenceEquals(args.interactableObject, slot.grab))
                continue;

            slot.returnAt = Time.time + recycleDelay;
            if (slot == current)
                released = !args.isCanceled;
            else if (slot == onBench)
            {
                if (OverBench(slot))
                    SecureOnBench(slot);
                else
                    onBench = null;
            }
            return;
        }
    }

    private bool OverBench(Slot slot)
    {
        var offset = workArea.InverseTransformPoint(slot.box.bounds.center);
        return Mathf.Abs(offset.x) <= .34f && Mathf.Abs(offset.z) <= .38f &&
               offset.y >= -.08f && offset.y <= .45f;
    }

    private void SecureOnBench(Slot slot)
    {
        Place(slot, workArea);
        slot.body.constraints = RigidbodyConstraints.FreezeAll;
        onBench = slot;
        if (Station)
            Station.Begin(slot.grab);
    }

    private static void Place(Slot slot, Transform anchor)
    {
        slot.body.linearVelocity = Vector3.zero;
        slot.body.angularVelocity = Vector3.zero;
        // XRI restores the original parent on release. Update both poses before physics runs.
        slot.body.transform.SetPositionAndRotation(anchor.position, anchor.rotation);
        slot.body.position = anchor.position;
        slot.body.rotation = anchor.rotation;
        Physics.SyncTransforms();
        slot.returnAt = float.PositiveInfinity;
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
            released = false;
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

        if (current.grab.enabled)
        {
            if (!released || current.grab.isSelected)
                return;

            released = false;
            if (onBench == null && OverBench(current))
            {
                SecureOnBench(current);
                current = null;
                readyAt = Time.time + interval;
            }
            else
                Place(current, pickup);
            return;
        }

        var body = current.body;
        if (body.position != pickup.position)
        {
            body.MovePosition(Vector3.MoveTowards(body.position, pickup.position, speed * Time.fixedDeltaTime));
            return;
        }

        body.isKinematic = false;
        body.useGravity = true;
        Place(current, pickup);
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
            if (slot == onBench)
            {
                if (Station && !Station.ResetEquipment(item))
                    return false;
                slot.body.constraints = RigidbodyConstraints.None;
                onBench = null;
            }
            item.gameObject.SetActive(false);
            item.transform.SetParent(transform, false);
            return true;
        }
        return false;
    }
}
