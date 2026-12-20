using UnityEngine;

[RequireComponent(typeof(BoxCollider), typeof(AudioSource), typeof(Light))]
public sealed class SortingBin : MonoBehaviour
{
    public enum Category { Electronics, Battery, Display, Storage, Boards, Cables }

    [SerializeField] private Category category;
    [SerializeField] private AudioClip success;
    [SerializeField] private AudioClip error;
    [SerializeField] private LineRenderer rim;
    [SerializeField] private LineRenderer beam;
    [SerializeField] private BoxCollider aimZone;

    private BoxCollider opening;
    private AudioSource speaker;
    private Light glow;
    private float elapsed = Duration;
    private bool targeted;
    private const float Duration = .95f;

    public Category Destination => category;

    private void Awake()
    {
        opening = GetComponent<BoxCollider>();
        speaker = GetComponent<AudioSource>();
        glow = GetComponent<Light>();
    }

    public static Category ForPart(string part) => part switch
    {
        "PC_Batterie_Li_ion" => Category.Battery,
        "PC_Dalle_LCD" or "MON_Dalle_LCD" => Category.Display,
        "PC_SSD_M2" or "UC_Disque_SATA" or "HDD_Plateau" => Category.Storage,
        "HDD_Carte_controleur" or "MON_Carte_video" or "PC_Carte_mere" or
        "UC_Carte_graphique" or "UC_Carte_mere" or "UC_Processeur" or
        "PC_RAM" or "UC_RAM_1" or "UC_RAM_2" or "HDD_Tete_lecture" or
        "PC_Clavier_et_pave_tactile" => Category.Boards,
        "USB_Attache" or "USB_A_Connecteur" or "USB_A_Embout" or
        "USB_C_Connecteur" or "USB_C_Embout" or "USB_Gaine" or
        "UC_Faisceau" or "UC_Connectique" => Category.Cables,
        _ => Category.Electronics
    };

    // Prefer a physical drop over the mouth, even when the wrist points elsewhere.
    public static SortingBin Target(SortingBin[] bins, Vector3 center, Transform hand)
    {
        var ray = new Ray(hand.position, hand.parent ? hand.parent.forward : hand.forward);
        SortingBin aimed = null;
        float nearest = 2.2f;
        foreach (var bin in bins)
        {
            if (!bin || !bin.isActiveAndEnabled)
                continue;

            var zone = bin.opening.bounds;
            if (zone.Contains(center))
                return bin;

            // Seated reach: aiming at the front pictogram also selects the bin.
            var front = bin.aimZone ? bin.aimZone.bounds :
                new Bounds(bin.transform.position - Vector3.up * .32f,
                    new Vector3(zone.size.x, .85f, zone.size.z));
            if (front.IntersectRay(ray, out float distance) && distance < nearest)
            {
                aimed = bin;
                nearest = distance;
            }
        }
        return aimed;
    }

    public void Highlight() => targeted = true;

    public bool Deposit(Category part)
    {
        bool correct = category == part;
        speaker.clip = correct ? success : error;
        speaker.Play();
        glow.color = correct ? new Color(.05f, 1f, .20f) : new Color(1f, .035f, .015f);
        elapsed = 0f;
        return correct;
    }

    private void LateUpdate()
    {
        bool flashing = elapsed < Duration;
        glow.enabled = beam.enabled = flashing;
        rim.enabled = targeted || flashing;
        if (flashing)
        {
            float t = elapsed / Duration;
            float strength = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.25f, 1f, t));
            glow.intensity = .7f * strength;
            var color = glow.color;
            color.a = strength;
            var core = Color.Lerp(color, Color.white, .34f);
            core.a = strength;
            rim.startColor = rim.endColor = core;
            beam.startColor = core;
            color.a = 0f;
            beam.endColor = color;
            beam.SetPosition(1, Vector3.up * Mathf.Lerp(.12f, .48f, Mathf.Sqrt(t)));
            elapsed += Time.deltaTime;
        }
        else if (targeted)
            rim.startColor = rim.endColor = Color.white;
        targeted = false;
    }
}
