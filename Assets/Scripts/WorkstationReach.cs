using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Keep the existing grip bindings and direct touch. Assist seated users with distant items.
public sealed class WorkstationReach : XRBaseTargetFilter
{
    [SerializeField] private Conveyor conveyor;
    [SerializeField] private XRGrabInteractable screwdriver;
    [SerializeField] private ProtectiveEquipment equipment;
    [SerializeField, Min(0f)] private float range = 2.2f;

    public override void Process(IXRInteractor interactor, List<IXRInteractable> targets, List<IXRInteractable> results)
    {
        results.Clear();
        var hand = interactor.transform;
        var origin = hand.position;
        foreach (var target in targets)
        {
            int index = 0;
            float distance = (target.transform.position - origin).sqrMagnitude;
            while (index < results.Count && (results[index].transform.position - origin).sqrMagnitude <= distance)
                index++;
            results.Insert(index, target);
        }

        if (results.Count != 0 || !conveyor)
            return;

        Vector3 direction = hand.parent.forward;
        float best = .9659f; // 15 degrees around the controller axis.
        XRBaseInteractable candidate = null;
        if (conveyor.Station)
        {
            Consider(conveyor.Station.NextPart, origin, direction, ref best, ref candidate);
            for (int i = 0; i < conveyor.Station.DetachedCount; i++)
                Consider(conveyor.Station.DetachedPart(i), origin, direction, ref best, ref candidate);
        }
        Consider(conveyor.WaitingItem, origin, direction, ref best, ref candidate);
        Consider(conveyor.Workpiece, origin, direction, ref best, ref candidate);
        Consider(screwdriver, origin, direction, ref best, ref candidate);
        if (equipment)
        {
            Consider(equipment.Gloves, origin, direction, ref best, ref candidate);
            Consider(equipment.Helmet, origin, direction, ref best, ref candidate);
        }
        if (candidate)
            results.Add(candidate);
    }

    private void Consider(XRBaseInteractable item, Vector3 origin, Vector3 direction,
        ref float best, ref XRBaseInteractable candidate)
    {
        if (!item || !item.isActiveAndEnabled || item.isSelected || item.colliders.Count == 0)
            return;

        var offset = item.colliders[0].bounds.center - origin;
        float alignment = Vector3.Dot(direction, offset.normalized);
        if (offset.sqrMagnitude <= range * range && alignment > best)
        {
            best = alignment;
            candidate = item;
        }
    }
}
