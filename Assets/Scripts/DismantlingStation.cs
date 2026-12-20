using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// One bench, with a reusable set of parts for each pooled appliance.
public sealed class DismantlingStation : MonoBehaviour
{
    [SerializeField] private Conveyor conveyor;
    [SerializeField] private XRGrabInteractable screwdriver;
    [SerializeField] private Transform tip;
    [SerializeField] private Transform[] screws;
    [SerializeField] private Transform pointer;
    [SerializeField] private TextMesh instructions;
    [SerializeField] private SortingBin[] bins;
    [SerializeField, Min(.1f)] private float unscrewTime = .65f;

    private sealed class Part
    {
        public XRGrabInteractable grab;
        public BoxCollider box;
        public Rigidbody body;
        public Vector3 localPosition;
        public Quaternion localRotation;
        public string label;
        public SortingBin.Category category;
        public bool sorted;
        public SortingBin pending;
    }

    private sealed class Assembly
    {
        public XRGrabInteractable root;
        public BoxCollider box;
        public Part[] parts;
        public Quaternion orientation;
        public int fasteners;
    }

    private readonly Dictionary<XRGrabInteractable, Assembly> assemblies = new();
    private Assembly active;
    private int removed;
    private int sorted;
    private int remaining;
    private int target = -1;
    private float progress;
    private float finishedAt;
    private Vector3 toolHome;
    private Quaternion toolRotation;
    private Rigidbody toolBody;

    public XRGrabInteractable NextPart => active != null && remaining == 0 && removed < active.parts.Length
        ? active.parts[removed].grab : null;
    public bool Complete => active != null && removed == active.parts.Length;
    public int ScrewsLeft => remaining;
    public int DetachedCount => active == null ? 0 : removed;
    public XRGrabInteractable DetachedPart(int index) => active.parts[index].grab;

    private void Awake()
    {
        toolBody = screwdriver.GetComponent<Rigidbody>();
        toolHome = toolBody.position;
        toolRotation = toolBody.rotation;
        ShowIdle();
    }

    private void ShowIdle()
    {
        pointer.gameObject.SetActive(false);
        foreach (var screw in screws)
            screw.gameObject.SetActive(false);
        instructions.text = "DÉMONTAGE\nPosez un équipement sur l’établi";
    }

    // Work from the outside in. Each sequence includes the final base or frame.
    private static string[] Sequence(Transform model)
    {
        if (model.Find("USB_Gaine"))
            return new[] { "USB_Attache", "USB_A_Connecteur", "USB_A_Embout", "USB_C_Connecteur", "USB_C_Embout", "USB_Gaine" };
        if (model.Find("HDD_Chassis"))
            return new[] { "HDD_Couvercle", "HDD_Tete_lecture", "HDD_Plateau", "HDD_Chassis", "HDD_Carte_controleur" };
        if (model.Find("MON_Cadre"))
            return new[] { "MON_Pied", "MON_Socle", "MON_Coque_arriere", "MON_Carte_video", "MON_Alimentation", "MON_Cadre", "MON_Dalle_LCD" };
        if (model.Find("PC_Chassis"))
            return new[] { "PC_Clavier_et_pave_tactile", "PC_Batterie_Li_ion", "PC_SSD_M2", "PC_RAM", "PC_Refroidissement", "PC_Carte_mere", "PC_Dalle_LCD", "PC_Capot_ecran", "PC_Chassis" };
        if (model.Find("UC_Chassis"))
            return new[] { "UC_Panneau_lateral", "UC_Faisceau", "UC_Disque_SATA", "UC_Carte_graphique", "UC_Alimentation", "UC_Ventirad", "UC_Processeur", "UC_RAM_1", "UC_RAM_2", "UC_Carte_mere", "UC_Connectique", "UC_Facade", "UC_Chassis" };
        return null;
    }

    private static string Label(string name)
    {
        return name switch
        {
            "PC_Clavier_et_pave_tactile" => "Capot clavier et pavé tactile",
            "PC_Batterie_Li_ion" => "Batterie Li-ion",
            "PC_SSD_M2" => "SSD M.2",
            "USB_Attache" => "Attache du câble",
            "USB_A_Connecteur" => "Connecteur USB-A",
            "USB_C_Connecteur" => "Connecteur USB-C",
            "USB_A_Embout" => "Embout USB-A",
            "USB_C_Embout" => "Embout USB-C",
            "HDD_Tete_lecture" => "Tête de lecture",
            "HDD_Carte_controleur" => "Carte contrôleur",
            "MON_Coque_arriere" => "Coque arrière",
            "MON_Carte_video" => "Carte vidéo",
            "UC_Panneau_lateral" => "Panneau latéral",
            "UC_Facade" => "Façade",
            "PC_Capot_ecran" => "Capot de l’écran",
            "UC_Carte_mere" or "PC_Carte_mere" => "Carte mère",
            "UC_Chassis" or "PC_Chassis" or "HDD_Chassis" => "Châssis",
            _ => name.Substring(name.IndexOf('_') + 1).Replace('_', ' ')
        };
    }

    private Assembly Prepare(XRGrabInteractable root)
    {
        var model = root.transform.GetChild(0);
        var order = Sequence(model);
        if (order == null)
            return null;

        var meshes = new Dictionary<string, MeshRenderer>();
        foreach (var mesh in model.GetComponentsInChildren<MeshRenderer>())
            meshes.Add(mesh.name, mesh);

        var assembly = new Assembly
        {
            root = root,
            box = root.GetComponent<BoxCollider>(),
            parts = new Part[order.Length],
            orientation = Quaternion.identity,
            fasteners = 2
        };
        if (model.Find("UC_Chassis"))
            assembly.orientation = Quaternion.Euler(0, 0, -90);
        if (model.Find("PC_Chassis"))
            assembly.orientation = Quaternion.Euler(0, 180, 0);
        if (model.Find("USB_Gaine"))
            assembly.fasteners = 0;

        for (int i = 0; i < order.Length; i++)
        {
            var mesh = meshes[order[i]];
            var t = mesh.transform;
            // Keep each mesh independent even for the screen panel and USB plugs.
            t.SetParent(model, true);
            var box = mesh.gameObject.AddComponent<BoxCollider>();
            box.center = mesh.localBounds.center;
            box.size = Vector3.Max(mesh.localBounds.size, Vector3.one * .012f);
            var body = mesh.gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.mass = .15f;
            var grab = mesh.gameObject.AddComponent<XRGrabInteractable>();
            grab.enabled = false;
            var handle = new GameObject("Point de prise").transform;
            handle.SetParent(t, false);
            handle.localPosition = box.center;
            grab.attachTransform = handle;
            grab.matchAttachPosition = false;
            grab.throwOnDetach = false;
            grab.retainTransformParent = false;
            grab.useDynamicAttach = true;
            grab.attachEaseInTime = .12f;
            grab.movementType = XRBaseInteractable.MovementType.Kinematic;
            grab.selectEntered.AddListener(Detach);
            grab.selectExited.AddListener(Drop);
            box.enabled = false;
            assembly.parts[i] = new Part
            {
                grab = grab, box = box, body = body, label = Label(mesh.name),
                category = SortingBin.ForPart(mesh.name),
                localPosition = t.localPosition, localRotation = t.localRotation
            };
        }
        assemblies.Add(root, assembly);
        return assembly;
    }

    public void Begin(XRGrabInteractable root)
    {
        if (!assemblies.TryGetValue(root, out active))
            active = Prepare(root);
        if (active == null)
            return;

        root.enabled = false;
        active.box.enabled = false;
        var body = root.GetComponent<Rigidbody>();
        var rotation = transform.rotation * active.orientation;
        var offset = active.orientation * active.box.center;
        var height = Mathf.Abs((active.orientation * active.box.size).y) * .5f;
        var position = transform.TransformPoint(Vector3.up * height - offset);
        root.transform.SetPositionAndRotation(position, rotation);
        body.position = position;
        body.rotation = rotation;
        Physics.SyncTransforms();

        removed = 0;
        sorted = 0;
        remaining = active.fasteners;
        target = -1;
        progress = 0;
        if (remaining == 0)
            PresentPart();
        else
            PresentScrews();
    }

    private void PresentScrews()
    {
        var cover = active.parts[0];
        bool monitor = cover.grab.name == "MON_Pied";
        if (monitor)
            cover = active.parts[2];
        var bounds = cover.grab.GetComponent<MeshRenderer>().bounds;
        var normal = monitor ? -transform.forward : Vector3.up;
        var across = transform.right;
        float width = Vector3.Dot(Abs(across), bounds.extents);
        float depth = Vector3.Dot(Abs(transform.forward), bounds.extents);
        float inset = Mathf.Min(.035f, width * .25f);
        for (int i = 0; i < remaining; i++)
        {
            var screw = screws[i];
            var point = bounds.center + normal * ((monitor ? depth : bounds.extents.y) + .005f);
            point += across * ((i == 0 ? -1 : 1) * (width - inset));
            if (!monitor)
                point -= transform.forward * (depth * .60f);
            screw.SetPositionAndRotation(point, Quaternion.LookRotation(normal, across));
            screw.gameObject.SetActive(true);
        }
        instructions.text = "DÉVISSER   0 / 2\nMaintenez la pointe sur chaque vis";
    }

    private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    private void Update()
    {
        if (!screwdriver.isSelected && toolBody.position.y < transform.position.y - .3f)
        {
            toolBody.linearVelocity = Vector3.zero;
            toolBody.angularVelocity = Vector3.zero;
            toolBody.position = toolHome;
            toolBody.rotation = toolRotation;
        }
        if (active == null)
            return;

        if (sorted == active.parts.Length)
        {
            if (Time.time >= finishedAt)
                conveyor.ReturnToPool(active.root);
            return;
        }
        if (remaining > 0)
            DriveScrew();
        for (int i = 0; i < removed; i++)
            CheckDeposit(active.parts[i]);
    }

    private void DriveScrew()
    {
        int aimed = -1;
        float best = .045f;
        if (screwdriver.isSelected)
        {
            for (int i = 0; i < screws.Length; i++)
            {
                if (!screws[i].gameObject.activeSelf)
                    continue;
                var delta = screws[i].position - tip.position;
                float depth = Vector3.Dot(delta, tip.forward);
                if (depth < -.04f || depth > .95f)
                    continue;
                float distance = (delta - tip.forward * Mathf.Max(0, depth)).magnitude;
                if (distance < best)
                {
                    best = distance;
                    aimed = i;
                }
            }
        }
        if (target != aimed)
        {
            target = aimed;
            progress = 0;
            instructions.text = aimed < 0
                ? $"DÉVISSER   {2 - remaining} / 2\nMaintenez la pointe sur chaque vis"
                : "DÉVISSAGE EN COURS\nGardez la pointe alignée";
        }
        if (target < 0)
            return;

        progress += Time.deltaTime;
        var screw = screws[target];
        screw.Rotate(0, 0, 540 * Time.deltaTime);
        if (progress < unscrewTime)
            return;

        screw.gameObject.SetActive(false);
        remaining--;
        target = -1;
        progress = 0;
        if (remaining == 0)
            PresentPart();
        else
            instructions.text = "DÉVISSER   1 / 2\nVisez la seconde vis";
    }

    private void PresentPart()
    {
        var part = active.parts[removed];
        part.box.enabled = true;
        part.grab.enabled = true;
        Physics.SyncTransforms();
        var bounds = part.box.bounds;
        pointer.position = bounds.center + Vector3.up * (bounds.extents.y + .035f);
        pointer.gameObject.SetActive(true);
        instructions.text = $"RETIRER   {removed + 1} / {active.parts.Length}\n{part.label}   ·   Grip";
    }

    private void Detach(SelectEnterEventArgs args)
    {
        if (active == null || !ReferenceEquals(args.interactableObject, NextPart))
            return;

        removed++;
        pointer.gameObject.SetActive(false);
        if (Complete)
            ShowSorting();
        else
            PresentPart();
    }

    private void Drop(SelectExitEventArgs args)
    {
        if (active == null)
            return;

        for (int i = 0; i < removed; i++)
        {
            var part = active.parts[i];
            if (!ReferenceEquals(part.grab, args.interactableObject))
                continue;
            // Defer hiding or moving the part until XRI has finished releasing it.
            part.pending = args.isCanceled ? null :
                SortingBin.Target(bins, part.box.bounds.center, args.interactorObject.transform);
            part.body.isKinematic = part.pending != null;
            part.body.useGravity = !part.pending;
            break;
        }
    }

    private void CheckDeposit(Part part)
    {
        if (part.sorted)
            return;
        if (part.grab.isSelected)
        {
            part.pending = null;
            SortingBin.Target(bins, part.box.bounds.center,
                part.grab.firstInteractorSelecting.transform)?.Highlight();
            return;
        }

        var bin = part.pending;
        part.pending = null;
        if (bin)
        {
            if (bin.Deposit(part.category))
            {
                part.sorted = true;
                part.grab.gameObject.SetActive(false);
                sorted++;
                if (Complete)
                    ShowSorting();
            }
            else
                // Keep the rejected part within reach of the same controller.
                Park(part, bin.transform.position + Vector3.up * .18f);
        }
        else if (part.box.bounds.center.y < .35f)
            Park(part, transform.position - transform.forward * .25f + Vector3.up * .25f);
    }

    private static void Park(Part part, Vector3 center)
    {
        part.body.isKinematic = true;
        part.body.useGravity = false;
        part.body.position += center - part.box.bounds.center;
    }

    private void ShowSorting()
    {
        if (sorted == active.parts.Length)
        {
            instructions.text = "TRI TERMINÉ\nToutes les pièces sont triées";
            finishedAt = Time.time + 1.2f;
        }
        else
            instructions.text = $"TRI   {sorted} / {active.parts.Length}\nVisez un bac et relâchez le Grip";
    }

    public bool ResetEquipment(XRGrabInteractable root)
    {
        if (active == null || root != active.root)
            return true;
        if (sorted != active.parts.Length)
            return false;

        var model = root.transform.GetChild(0);
        foreach (var part in active.parts)
        {
            part.grab.enabled = false;
            part.sorted = false;
            part.box.enabled = false;
            part.body.isKinematic = true;
            part.body.useGravity = false;
            var t = part.grab.transform;
            t.SetParent(model, false);
            t.SetLocalPositionAndRotation(part.localPosition, part.localRotation);
            t.gameObject.SetActive(true);
        }
        active.box.enabled = true;
        active = null;
        ShowIdle();
        return true;
    }
}
